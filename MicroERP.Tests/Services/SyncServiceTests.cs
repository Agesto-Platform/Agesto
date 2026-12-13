using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.EntityFrameworkCore.Diagnostics;
using MicroERP.Api.Data;
using MicroERP.Api.DTOs;
using MicroERP.Api.Enums;
using MicroERP.Api.Models;
using MicroERP.Api.Repositories;
using MicroERP.Api.Services;

namespace MicroERP.Tests.Services;

public sealed class SyncServiceTests
{
    [Fact]
    public async Task CargaAsync_TrazOrcamentosAtualizadosDaEmpresaComItens()
    {
        await using var db = CreateContext();
        var antiga = DateTime.UtcNow.AddDays(-10);
        db.Clientes.Add(new Cliente { Id = 1, Uuid = Guid.NewGuid(), Nome = "Maria", Cpf = "1", EmpresaId = 1 });
        db.Servicos.Add(new Servico { Id = 5, Uuid = Guid.NewGuid(), Descricao = "Instalação", TipoCobranca = TipoCobranca.Empreitada, EmpresaId = 1 });

        // Recente, empresa 1 -> deve vir (com item)
        db.Orcamentos.Add(new Orcamento
        {
            Id = 1,
            Uuid = Guid.NewGuid(),
            EmpresaId = 1,
            UsuarioId = 1,
            ClienteId = 1,
            Status = StatusOrcamento.Enviado,
            DataRegistro = DateTime.UtcNow,
            ValorTotal = 100m,
            UpdatedAt = DateTime.UtcNow,
            Itens = new List<ItemOrcamento>
            {
                new() { Uuid = Guid.NewGuid(), ServicoId = 5, Quantidade = 1, PrecoUnitario = 100m, Subtotal = 100m }
            }
        });
        // Antigo (antes do 'desde') -> nao vem
        db.Orcamentos.Add(new Orcamento { Id = 2, Uuid = Guid.NewGuid(), EmpresaId = 1, UsuarioId = 1, ClienteId = 1, Status = StatusOrcamento.Rascunho, DataRegistro = antiga, ValorTotal = 50m, UpdatedAt = antiga });
        // Outra empresa -> nao vem
        db.Orcamentos.Add(new Orcamento { Id = 3, Uuid = Guid.NewGuid(), EmpresaId = 2, UsuarioId = 1, ClienteId = 1, Status = StatusOrcamento.Enviado, DataRegistro = DateTime.UtcNow, ValorTotal = 999m, UpdatedAt = DateTime.UtcNow });
        await db.SaveChangesAsync();

        var service = BuildSync(db);
        var carga = await service.CargaAsync(1, DateTime.UtcNow.AddDays(-1), CancellationToken.None);

        Assert.Single(carga.Orcamentos);
        Assert.Equal(1, carga.Orcamentos[0].Id);
        Assert.Equal(StatusOrcamento.Enviado, carga.Orcamentos[0].Status);
        Assert.Single(carga.Orcamentos[0].Itens);
        Assert.Equal(5, carga.Orcamentos[0].Itens[0].ServicoId);
        // PAG-01: o mesmo mapeamento do web, com cliente e rótulo do serviço.
        Assert.Equal("Maria", carga.Orcamentos[0].ClienteNome);
        Assert.Equal("Instalação", carga.Orcamentos[0].Itens[0].ServicoDescricao);
        Assert.Equal(TipoCobranca.Empreitada, carga.Orcamentos[0].Itens[0].TipoCobranca);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CargaAsync_ParaAgente_MascaraCpfEOcultaCusto(bool agente)
    {
        await using var db = CreateContext();
        db.Clientes.Add(new Cliente { Id = 1, Uuid = Guid.NewGuid(), Nome = "Maria", Cpf = "12345678901", EmpresaId = 1 });
        db.Orcamentos.Add(new Orcamento
        {
            Id = 1, Uuid = Guid.NewGuid(), EmpresaId = 1, UsuarioId = 1, ClienteId = 1,
            Status = StatusOrcamento.Enviado, DataRegistro = DateTime.UtcNow, ValorTotal = 100m, UpdatedAt = DateTime.UtcNow,
            Itens = new List<ItemOrcamento> { new() { Uuid = Guid.NewGuid(), Quantidade = 1, PrecoUnitario = 100m, Subtotal = 100m, Custo = 60m } }
        });
        await db.SaveChangesAsync();

        var carga = await BuildSync(db).CargaAsync(1, null, CancellationToken.None, restringirDadosSensiveis: agente);

        Assert.Equal(agente ? "***.456.789-**" : "12345678901", carga.Clientes.Single().Cpf);
        Assert.Equal(agente ? null : 60m, carga.Orcamentos.Single().Itens.Single().Custo);
    }

    [Fact]
    public async Task CargaAsync_IncluiConfiguracaoDaEmpresa()
    {
        await using var db = CreateContext();
        db.Configuracoes.Add(new Configuracao
        {
            Id = 1,
            EmpresaId = 1,
            TipoOperacao = TipoOperacao.Servico,
            ModoAgendaAgente = ModoAgendaAgente.Fixa,
            ControlaEstoque = false,
        });
        await db.SaveChangesAsync();

        var carga = await BuildSync(db).CargaAsync(1, null, CancellationToken.None);

        Assert.NotNull(carga.Configuracao);
        Assert.Equal(ModoAgendaAgente.Fixa, carga.Configuracao!.ModoAgendaAgente);
        Assert.False(carga.Configuracao.ControlaEstoque);
    }

    // PERF-01: com ultimaSincronizacao, só o que mudou desde então (com margem) e os
    // ids excluídos, para o app apagar do SQLite.
    [Fact]
    public async Task CargaAsync_Incremental_TrazSoOQueMudouEOsExcluidos()
    {
        await using var db = CreateContext();
        var ultima = new DateTime(2026, 11, 10, 12, 0, 0, DateTimeKind.Utc);
        var antes = ultima.AddHours(-1);
        var depois = ultima.AddMinutes(10);
        var dentroDaMargem = ultima.AddMinutes(-2);
        db.Clientes.AddRange(
            new Cliente { Id = 1, Uuid = Guid.NewGuid(), Nome = "Sem mudança", Cpf = "1", EmpresaId = 1, UpdatedAt = antes },
            new Cliente { Id = 2, Uuid = Guid.NewGuid(), Nome = "Editado", Cpf = "2", EmpresaId = 1, UpdatedAt = depois },
            new Cliente { Id = 3, Uuid = Guid.NewGuid(), Nome = "Na margem", Cpf = "3", EmpresaId = 1, UpdatedAt = dentroDaMargem },
            new Cliente { Id = 4, Uuid = Guid.NewGuid(), Nome = "Excluído", Cpf = "4", EmpresaId = 1, UpdatedAt = depois, DeletedAt = depois },
            new Cliente { Id = 5, Uuid = Guid.NewGuid(), Nome = "Excluído antes", Cpf = "5", EmpresaId = 1, UpdatedAt = antes, DeletedAt = antes },
            new Cliente { Id = 6, Uuid = Guid.NewGuid(), Nome = "Outra empresa", Cpf = "6", EmpresaId = 2, UpdatedAt = depois, DeletedAt = depois });
        db.Produtos.Add(new Produto { Id = 10, Uuid = Guid.NewGuid(), Nome = "Excluído", EmpresaId = 1, UpdatedAt = depois, DeletedAt = depois });
        db.Servicos.Add(new Servico { Id = 20, Uuid = Guid.NewGuid(), Descricao = "Editado", EmpresaId = 1, UpdatedAt = depois });
        await db.SaveChangesAsync();

        var carga = await BuildSync(db).CargaAsync(1, ultima, CancellationToken.None);

        Assert.Equal([2, 3], carga.Clientes.Select(c => c.Id).Order().ToArray());
        Assert.Empty(carga.Produtos);
        Assert.Equal([20], carga.Servicos.Select(s => s.Id).ToArray());
        Assert.NotNull(carga.Removidos);
        Assert.Equal([4], carga.Removidos!.Clientes);
        Assert.Equal([10], carga.Removidos.Produtos);
        Assert.Empty(carga.Removidos.Servicos);
    }

    [Fact]
    public async Task CargaAsync_Completa_NaoTrazRemovidosEMarcaOInicio()
    {
        await using var db = CreateContext();
        db.Clientes.Add(new Cliente { Id = 4, Uuid = Guid.NewGuid(), Nome = "Excluído", Cpf = "4", EmpresaId = 1, DeletedAt = DateTime.UtcNow });
        await db.SaveChangesAsync();
        var antesDaCarga = DateTime.UtcNow;

        var carga = await BuildSync(db).CargaAsync(1, null, CancellationToken.None);

        Assert.Null(carga.Removidos);
        Assert.Empty(carga.Clientes);
        Assert.InRange(carga.SincronizadoEm, antesDaCarga, DateTime.UtcNow);
    }

    [Fact]
    public async Task CargaAsync_SemConfiguracao_RetornaPadraoSeguro()
    {
        await using var db = CreateContext();

        var carga = await BuildSync(db).CargaAsync(1, null, CancellationToken.None);

        Assert.NotNull(carga.Configuracao);
        Assert.Equal(ModoAgendaAgente.Flexivel, carga.Configuracao!.ModoAgendaAgente);
        Assert.True(carga.Configuracao.ControlaEstoque);
    }

    [Fact]
    public async Task CargaAsync_TrazAgendaEHistoricoSoDoAgente()
    {
        await using var db = CreateContext();
        var agora = DateTime.UtcNow;
        db.Clientes.Add(new Cliente { Id = 1, Uuid = Guid.NewGuid(), Nome = "Maria", Cpf = "1", Telefone = "(34) 99999-0000", EmpresaId = 1 });
        db.Servicos.Add(new Servico { Id = 5, Uuid = Guid.NewGuid(), Descricao = "Instalação", EmpresaId = 1 });
        Atendimento A(long id, long usuarioId, DateTime? agendada, DateTime registro, long empresaId = 1, DateTime? excluido = null) => new()
        {
            Id = id, Uuid = Guid.NewGuid(), EmpresaId = empresaId, UsuarioId = usuarioId, ClienteId = 1,
            Status = StatusAtendimento.Pendente, DataAgendada = agendada, DataRegistro = registro, DeletedAt = excluido,
        };
        db.Atendimentos.AddRange(
            A(1, 7, agora.AddDays(2), agora.AddDays(-1)),            // agenda do agente 7
            A(2, 7, agora.AddDays(20), agora),                       // além dos 14 dias: fora da agenda
            A(3, 8, agora.AddDays(1), agora),                        // de outro agente
            A(4, 7, null, agora.AddDays(-3)),                        // histórico (registrado sem agenda)
            A(5, 7, agora.AddDays(-10), agora.AddDays(-12)),         // histórico (agendado no passado)
            A(6, 7, null, agora.AddDays(-40)),                       // mais de 30 dias: fora do histórico
            A(7, 7, null, agora.AddDays(-1), excluido: agora),       // excluído
            A(8, 7, agora.AddDays(1), agora, empresaId: 2));         // outra empresa
        db.ItemServicos.Add(new ItemServico { Id = 1, Uuid = Guid.NewGuid(), AtendimentoId = 1, ServicoId = 5, Quantidade = 1, PrecoUnitario = 350m, Subtotal = 350m });
        await db.SaveChangesAsync();

        var carga = await BuildSync(db).CargaAsync(1, null, CancellationToken.None, restringirDadosSensiveis: true, agenteId: 7);

        var agenda = Assert.Single(carga.Agenda);
        Assert.Equal(1, agenda.Id);
        Assert.Equal("Maria", agenda.ClienteNome);
        Assert.Equal("Instalação", Assert.Single(agenda.Itens).Descricao);
        Assert.Equal([4L, 5L], carga.Historico.Select(h => h.Id).ToList());
        Assert.Equal(agora.AddDays(-3), carga.Historico[0].DataRegistro);
    }

    [Fact]
    public async Task CargaAsync_DoDono_TrazAgendaDeTodos()
    {
        await using var db = CreateContext();
        var agora = DateTime.UtcNow;
        db.Clientes.Add(new Cliente { Id = 1, Uuid = Guid.NewGuid(), Nome = "Maria", Cpf = "1", EmpresaId = 1 });
        db.Atendimentos.AddRange(
            new Atendimento { Id = 1, Uuid = Guid.NewGuid(), EmpresaId = 1, UsuarioId = 7, ClienteId = 1, DataAgendada = agora.AddDays(1), DataRegistro = agora },
            new Atendimento { Id = 2, Uuid = Guid.NewGuid(), EmpresaId = 1, UsuarioId = 8, ClienteId = 1, DataAgendada = agora.AddDays(2), DataRegistro = agora });
        await db.SaveChangesAsync();

        var carga = await BuildSync(db).CargaAsync(1, null, CancellationToken.None);

        Assert.Equal([1L, 2L], carga.Agenda.Select(a => a.Id).ToList());
    }

    [Fact]
    public async Task CargaAsync_IncluiMateriaisSugeridosDosServicos()
    {
        await using var db = CreateContext();
        db.ServicoItemSugeridos.Add(new ServicoItemSugerido { Id = 1, EmpresaId = 1, ServicoId = 5, ProdutoId = 10, QuantidadePadrao = 2 });
        db.ServicoItemSugeridos.Add(new ServicoItemSugerido { Id = 2, EmpresaId = 2, ServicoId = 9, ProdutoId = 99, QuantidadePadrao = 1 }); // outra empresa
        await db.SaveChangesAsync();

        var carga = await BuildSync(db).CargaAsync(1, null, CancellationToken.None);

        Assert.Single(carga.Sugeridos);
        Assert.Equal(5, carga.Sugeridos[0].ServicoId);
        Assert.Equal(10, carga.Sugeridos[0].ProdutoId);
        Assert.Equal(2, carga.Sugeridos[0].QuantidadePadrao);
    }

    [Fact]
    public async Task DescargaAsync_ModoFixa_IgnoraDataAgendada()
    {
        await using var db = CreateContext();
        db.Configuracoes.Add(new Configuracao { Id = 1, EmpresaId = 1, ModoAgendaAgente = ModoAgendaAgente.Fixa, ControlaEstoque = true });
        SeedCliente(db, id: 1, empresaId: 1);
        await db.SaveChangesAsync();

        var req = new SyncDescargaRequest
        {
            Clientes = [],
            Atendimentos =
            [
                new AtendimentoSyncRequest
                {
                    Uuid = Guid.NewGuid(),
                    DataRegistro = DateTime.UtcNow,
                    DataAgendada = DateTime.UtcNow.AddDays(2),
                    Status = StatusAtendimento.Pendente,
                    ClienteId = 1,
                    ItensProduto = [],
                    ItensServico = [],
                },
            ],
        };

        var res = await BuildSync(db).DescargaAsync(1, 1, req, CancellationToken.None);

        Assert.Equal(1, res.AtendimentosImportados);
        var at = await db.Atendimentos.FirstAsync();
        Assert.Null(at.DataAgendada); // Fixa: agendamento vindo do agente é ignorado no servidor
    }

    // API-05/MOB-03: um registro inválido é recusado sozinho; o resto da leva entra.
    [Fact]
    public async Task DescargaAsync_ClienteInvalido_RecusaSoEleEGravaORestoDaLeva()
    {
        await using var db = CreateContext();
        SeedCliente(db, id: 1, empresaId: 1);
        await db.SaveChangesAsync();
        var clienteRuim = Guid.NewGuid();
        var atendimento = Guid.NewGuid();

        var req = new SyncDescargaRequest
        {
            Clientes = [new ClienteCreateRequest { Uuid = clienteRuim, Nome = "Telefone longo", Cpf = "52998224725", Telefone = new string('9', 28) }],
            Atendimentos = [new AtendimentoSyncRequest { Uuid = atendimento, DataRegistro = DateTime.UtcNow, Status = StatusAtendimento.Pendente, ClienteId = 1 }],
        };

        var res = await BuildSync(db).DescargaAsync(1, 1, req, CancellationToken.None);

        Assert.Equal(1, res.AtendimentosImportados);
        Assert.Contains(atendimento, res.AtendimentosSincronizados);
        Assert.Equal(0, res.ClientesImportados);
        var recusa = Assert.Single(res.Recusas);
        Assert.Equal(clienteRuim, recusa.Uuid);
        Assert.Equal("Telefone deve ter no máximo 20 caracteres.", recusa.Motivo);
    }

    [Fact]
    public async Task DescargaAsync_ItemInvalido_RecusaSoOAtendimentoDele()
    {
        await using var db = CreateContext();
        SeedCliente(db, id: 1, empresaId: 1);
        await db.SaveChangesAsync();
        var ruim = Guid.NewGuid();
        var bom = Guid.NewGuid();

        var req = new SyncDescargaRequest
        {
            Atendimentos =
            [
                new AtendimentoSyncRequest
                {
                    Uuid = ruim, DataRegistro = DateTime.UtcNow, Status = StatusAtendimento.Pendente, ClienteId = 1,
                    ItensProduto = [new ItemProdutoSyncRequest { Descricao = "Cabo", PrecoUnitario = -5m, Quantidade = 1 }],
                },
                new AtendimentoSyncRequest { Uuid = bom, DataRegistro = DateTime.UtcNow, Status = StatusAtendimento.Pendente, ClienteId = 1 },
            ],
        };

        var res = await BuildSync(db).DescargaAsync(1, 1, req, CancellationToken.None);

        Assert.Equal([bom], res.AtendimentosSincronizados);
        var recusa = Assert.Single(res.Recusas);
        Assert.Equal(ruim, recusa.Uuid);
        Assert.Equal("Valor unitário inválido.", recusa.Motivo);
    }

    // API-04: sem uuid, o reenvio seria tomado por duplicata e o atendimento se perderia.
    [Fact]
    public async Task DescargaAsync_AtendimentoSemUuid_EhRecusado()
    {
        await using var db = CreateContext();
        SeedCliente(db, id: 1, empresaId: 1);
        await db.SaveChangesAsync();

        var req = new SyncDescargaRequest
        {
            Atendimentos = [new AtendimentoSyncRequest { Uuid = Guid.Empty, DataRegistro = DateTime.UtcNow, Status = StatusAtendimento.Pendente, ClienteId = 1 }],
        };

        var res = await BuildSync(db).DescargaAsync(1, 1, req, CancellationToken.None);

        Assert.Equal(0, res.AtendimentosImportados);
        Assert.Empty(res.AtendimentosSincronizados);
        Assert.Contains(res.Erros, e => e.Contains("identificador inválido."));
        Assert.Equal(0, await db.Atendimentos.CountAsync());
    }

    [Fact]
    public void DescargaRequest_LevaAcimaDoLimite_EhInvalida()
    {
        var req = new SyncDescargaRequest
        {
            Atendimentos = Enumerable.Range(0, SyncDescargaRequest.MaxAtendimentos + 1)
                .Select(_ => new AtendimentoSyncRequest { Uuid = Guid.NewGuid() }).ToList(),
        };

        var erros = req.Validate(new System.ComponentModel.DataAnnotations.ValidationContext(req)).ToList();

        Assert.Equal("Máximo de 500 atendimentos por sincronização.", Assert.Single(erros).ErrorMessage);
    }

    [Theory]
    [InlineData(1900)]
    [InlineData(2999)]
    public async Task DescargaAsync_DataRegistroImplausivel_RejeitaAtendimento(int ano)
    {
        await using var db = CreateContext();
        SeedCliente(db, id: 1, empresaId: 1);
        await db.SaveChangesAsync();

        var uuid = Guid.NewGuid();
        var req = new SyncDescargaRequest
        {
            Atendimentos =
            [
                new AtendimentoSyncRequest
                {
                    Uuid = uuid,
                    DataRegistro = new DateTime(ano, 1, 1, 0, 0, 0, DateTimeKind.Utc),
                    Status = StatusAtendimento.Concluido,
                    ClienteId = 1,
                },
            ],
        };

        var res = await BuildSync(db).DescargaAsync(1, 1, req, CancellationToken.None);

        Assert.Equal(0, res.AtendimentosImportados);
        Assert.DoesNotContain(uuid, res.AtendimentosSincronizados);
        Assert.Contains(res.Erros, e => e.Contains("Data de registro inválida."));
    }

    [Fact]
    public async Task DescargaAsync_ModoFlexivel_MantemDataAgendada()
    {
        await using var db = CreateContext();
        db.Configuracoes.Add(new Configuracao { Id = 1, EmpresaId = 1, ModoAgendaAgente = ModoAgendaAgente.Flexivel });
        SeedCliente(db, id: 1, empresaId: 1);
        await db.SaveChangesAsync();

        var req = new SyncDescargaRequest
        {
            Clientes = [],
            Atendimentos =
            [
                new AtendimentoSyncRequest
                {
                    Uuid = Guid.NewGuid(),
                    DataRegistro = DateTime.UtcNow,
                    DataAgendada = DateTime.UtcNow.AddDays(2),
                    Status = StatusAtendimento.Pendente,
                    ClienteId = 1,
                    ItensProduto = [],
                    ItensServico = [],
                },
            ],
        };

        await BuildSync(db).DescargaAsync(1, 1, req, CancellationToken.None);

        var at = await db.Atendimentos.FirstAsync();
        Assert.NotNull(at.DataAgendada); // Flexível: agendamento do agente é preservado
    }

    [Fact]
    public async Task DescargaAsync_Sucesso_GravaItensBaixaEstoqueERetornaUuid()
    {
        await using var db = CreateContext();
        SeedCliente(db, id: 1, empresaId: 1);
        SeedProduto(db, id: 10, empresaId: 1, preco: 25m, estoque: 5);
        await db.SaveChangesAsync();
        var uuid = Guid.NewGuid();

        var res = await BuildSync(db).DescargaAsync(1, 1, Descarga(Atendimento(uuid, clienteId: 1, (10, 2))), CancellationToken.None);

        Assert.Equal(1, res.AtendimentosImportados);
        Assert.Equal([uuid], res.AtendimentosSincronizados);
        Assert.Empty(res.Erros);
        var at = await db.Atendimentos.Include(a => a.ItensProduto).SingleAsync();
        Assert.Equal(50m, at.ValorTotal);
        Assert.Single(at.ItensProduto);
        Assert.Equal(3, (await db.Produtos.SingleAsync()).QuantidadeEstoque);
    }

    [Fact]
    public async Task DescargaAsync_ItemAvulso_GravaSemProdutoESemMexerNoEstoque()
    {
        await using var db = CreateContext();
        SeedCliente(db, id: 1, empresaId: 1);
        SeedProduto(db, id: 10, empresaId: 1, preco: 25m, estoque: 5);
        await db.SaveChangesAsync();
        var at = Atendimento(Guid.NewGuid(), clienteId: 1, (10, 1));
        at.ItensProduto = [.. at.ItensProduto, new ItemProdutoSyncRequest { Descricao = "  Tubo de cobre 1/4  ", PrecoUnitario = 30m, Quantidade = 2 }];

        var res = await BuildSync(db).DescargaAsync(1, 1, Descarga(at), CancellationToken.None);

        Assert.Empty(res.Erros);
        var gravado = await db.Atendimentos.Include(a => a.ItensProduto).SingleAsync();
        Assert.Equal(85m, gravado.ValorTotal);
        var avulso = Assert.Single(gravado.ItensProduto, i => i.ProdutoId == null);
        Assert.Equal("Tubo de cobre 1/4", avulso.Descricao);
        Assert.Equal(60m, avulso.Subtotal);
        Assert.Equal(4, (await db.Produtos.SingleAsync()).QuantidadeEstoque); // so o item de catalogo baixou
    }

    [Theory]
    [InlineData(" ", 10.0, 1)]
    [InlineData("Conexao", null, 1)]
    [InlineData("Conexao", 10.0, 0)]
    public async Task DescargaAsync_ItemAvulsoIncompleto_RejeitaAtendimento(string descricao, double? preco, int quantidade)
    {
        await using var db = CreateContext();
        SeedCliente(db, id: 1, empresaId: 1);
        await db.SaveChangesAsync();
        var at = Atendimento(Guid.NewGuid(), clienteId: 1);
        at.ItensProduto = [new ItemProdutoSyncRequest { Descricao = descricao, PrecoUnitario = (decimal?)preco, Quantidade = quantidade }];

        var res = await BuildSync(db).DescargaAsync(1, 1, Descarga(at), CancellationToken.None);

        Assert.Empty(res.AtendimentosSincronizados);
        Assert.Contains(res.Erros, e => e.Contains("avulso"));
        Assert.False(await db.Atendimentos.AnyAsync());
    }

    [Fact]
    public async Task DescargaAsync_ProdutoInexistente_RejeitaAtendimentoInteiro()
    {
        await using var db = CreateContext();
        SeedCliente(db, id: 1, empresaId: 1);
        SeedProduto(db, id: 10, empresaId: 1, preco: 25m, estoque: 5);
        await db.SaveChangesAsync();
        var uuid = Guid.NewGuid();

        var res = await BuildSync(db).DescargaAsync(1, 1, Descarga(Atendimento(uuid, clienteId: 1, (10, 1), (999, 1))), CancellationToken.None);

        Assert.Equal(0, res.AtendimentosImportados);
        Assert.Empty(res.AtendimentosSincronizados); // segue pendente no device
        Assert.Contains(res.Erros, e => e.Contains("Produto 999"));
        Assert.False(await db.Atendimentos.AnyAsync());
        Assert.Equal(5, (await db.Produtos.SingleAsync()).QuantidadeEstoque); // item valido nao baixou
    }

    [Fact]
    public async Task DescargaAsync_EstoqueInsuficienteSomandoItens_RejeitaSemBaixarEstoque()
    {
        await using var db = CreateContext();
        db.Configuracoes.Add(new Configuracao { Id = 1, EmpresaId = 1, ControlaEstoque = true });
        SeedCliente(db, id: 1, empresaId: 1);
        SeedProduto(db, id: 10, empresaId: 1, preco: 10m, estoque: 3);
        await db.SaveChangesAsync();

        // 2 + 2 do mesmo produto excede o estoque de 3, mesmo cada item cabendo sozinho
        var res = await BuildSync(db).DescargaAsync(1, 1, Descarga(Atendimento(Guid.NewGuid(), clienteId: 1, (10, 2), (10, 2))), CancellationToken.None);

        Assert.Empty(res.AtendimentosSincronizados);
        Assert.Contains(res.Erros, e => e.Contains("Estoque insuficiente"));
        Assert.False(await db.Atendimentos.AnyAsync());
        Assert.Equal(3, (await db.Produtos.SingleAsync()).QuantidadeEstoque);
    }

    [Fact]
    public async Task DescargaAsync_QuantidadeNegativa_RejeitaSemAumentarEstoque()
    {
        await using var db = CreateContext();
        SeedCliente(db, id: 1, empresaId: 1);
        SeedProduto(db, id: 10, empresaId: 1, preco: 10m, estoque: 3);
        await db.SaveChangesAsync();

        var res = await BuildSync(db).DescargaAsync(1, 1, Descarga(Atendimento(Guid.NewGuid(), clienteId: 1, (10, -5))), CancellationToken.None);

        Assert.Empty(res.AtendimentosSincronizados);
        Assert.False(await db.Atendimentos.AnyAsync());
        Assert.Equal(3, (await db.Produtos.SingleAsync()).QuantidadeEstoque);
    }

    [Fact]
    public async Task DescargaAsync_ClienteDeOutraEmpresa_Rejeita()
    {
        await using var db = CreateContext();
        SeedCliente(db, id: 7, empresaId: 2);
        await db.SaveChangesAsync();

        var res = await BuildSync(db).DescargaAsync(1, 1, Descarga(Atendimento(Guid.NewGuid(), clienteId: 7)), CancellationToken.None);

        Assert.Empty(res.AtendimentosSincronizados);
        Assert.Contains(res.Erros, e => e.Contains("Cliente 7"));
        Assert.False(await db.Atendimentos.AnyAsync());
    }

    [Fact]
    public async Task DescargaAsync_FalhaEmUmAtendimento_NaoImpedeOsDemais()
    {
        await using var db = CreateContext();
        SeedCliente(db, id: 1, empresaId: 1);
        await db.SaveChangesAsync();
        var ok = Guid.NewGuid();
        var ruim = Guid.NewGuid();

        var res = await BuildSync(db).DescargaAsync(1, 1, Descarga(
            Atendimento(ruim, clienteId: 999),
            Atendimento(ok, clienteId: 1)), CancellationToken.None);

        Assert.Equal([ok], res.AtendimentosSincronizados);
        Assert.Single(await db.Atendimentos.ToListAsync());
    }

    [Fact]
    public async Task DescargaAsync_AtendimentoJaSincronizado_RetornaComoSincronizadoSemDuplicar()
    {
        await using var db = CreateContext();
        SeedCliente(db, id: 1, empresaId: 1);
        await db.SaveChangesAsync();
        var uuid = Guid.NewGuid();
        var service = BuildSync(db);

        await service.DescargaAsync(1, 1, Descarga(Atendimento(uuid, clienteId: 1)), CancellationToken.None);
        var reenvio = await service.DescargaAsync(1, 1, Descarga(Atendimento(uuid, clienteId: 1)), CancellationToken.None);

        Assert.Equal(0, reenvio.AtendimentosImportados);
        Assert.Equal([uuid], reenvio.AtendimentosSincronizados);
        Assert.Single(await db.Atendimentos.ToListAsync());
    }

    [Fact]
    public async Task DescargaAsync_ClienteComUuidDoDevice_PreservaUuidEReenvioEIdempotente()
    {
        await using var db = CreateContext();
        var uuid = Guid.NewGuid();
        var cliente = new ClienteCreateRequest { Uuid = uuid, Nome = "Maria", Cpf = "52998224725" };
        var service = BuildSync(db);

        var primeira = await service.DescargaAsync(1, 1, new SyncDescargaRequest { Clientes = [cliente] }, CancellationToken.None);
        var reenvio = await service.DescargaAsync(1, 1, new SyncDescargaRequest { Clientes = [cliente] }, CancellationToken.None);

        Assert.Empty(primeira.Erros);
        Assert.Equal([uuid], primeira.ClientesSincronizados);
        Assert.Equal([uuid], reenvio.ClientesSincronizados);
        var salvo = await db.Clientes.SingleAsync();
        Assert.Equal(uuid, salvo.Uuid);
    }

    [Fact]
    public async Task DescargaAsync_AtendimentoComClienteCriadoOfflineNaMesmaLeva_ResolvePeloUuid()
    {
        await using var db = CreateContext();
        var clienteUuid = Guid.NewGuid();
        var atendimento = Atendimento(Guid.NewGuid(), clienteId: 0);
        atendimento.ClienteId = null;
        atendimento.ClienteUuid = clienteUuid;

        var res = await BuildSync(db).DescargaAsync(1, 1, new SyncDescargaRequest
        {
            Clientes = [new ClienteCreateRequest { Uuid = clienteUuid, Nome = "Maria", Cpf = "52998224725" }],
            Atendimentos = [atendimento],
        }, CancellationToken.None);

        Assert.Empty(res.Erros);
        var cliente = await db.Clientes.SingleAsync();
        Assert.Equal(cliente.Id, (await db.Atendimentos.SingleAsync()).ClienteId);
        Assert.Contains(res.ClientesMapeados, m => m.Uuid == clienteUuid && m.Id == cliente.Id);
    }

    [Fact]
    public async Task DescargaAsync_ClienteOfflineComCpfJaExistente_MapeiaUuidParaClienteExistente()
    {
        await using var db = CreateContext();
        db.Clientes.Add(new Cliente { Id = 42, Uuid = Guid.NewGuid(), EmpresaId = 1, Nome = "Maria (web)", Cpf = "52998224725" });
        await db.SaveChangesAsync();
        var clienteUuid = Guid.NewGuid();
        var atendimento = Atendimento(Guid.NewGuid(), clienteId: 0);
        atendimento.ClienteId = null;
        atendimento.ClienteUuid = clienteUuid;

        var res = await BuildSync(db).DescargaAsync(1, 1, new SyncDescargaRequest
        {
            Clientes = [new ClienteCreateRequest { Uuid = clienteUuid, Nome = "Maria", Cpf = "529.982.247-25" }],
            Atendimentos = [atendimento],
        }, CancellationToken.None);

        Assert.Equal([clienteUuid], res.ClientesSincronizados);
        Assert.Contains(res.ClientesMapeados, m => m.Uuid == clienteUuid && m.Id == 42);
        Assert.Equal(42, (await db.Atendimentos.SingleAsync()).ClienteId);
    }

    [Fact]
    public async Task DescargaAsync_ClienteUuidDeOutraEmpresa_Rejeita()
    {
        await using var db = CreateContext();
        var alheio = Guid.NewGuid();
        db.Clientes.Add(new Cliente { Id = 7, Uuid = alheio, EmpresaId = 2, Nome = "Outro", Cpf = "52998224725" });
        await db.SaveChangesAsync();
        var atendimento = Atendimento(Guid.NewGuid(), clienteId: 0);
        atendimento.ClienteId = null;
        atendimento.ClienteUuid = alheio;

        var res = await BuildSync(db).DescargaAsync(1, 1, Descarga(atendimento), CancellationToken.None);

        Assert.Empty(res.AtendimentosSincronizados);
        Assert.False(await db.Atendimentos.AnyAsync());
    }

    [Fact]
    public async Task DescargaAsync_ServicoNovoDoAgente_CriaParaRevisaoEAtendimentoResolvePeloUuid()
    {
        await using var db = CreateContext();
        SeedCliente(db, id: 1, empresaId: 1);
        await db.SaveChangesAsync();
        var servicoUuid = Guid.NewGuid();
        var atendimento = Atendimento(Guid.NewGuid(), clienteId: 1);
        atendimento.ItensServico = [new ItemServicoSyncRequest { ServicoUuid = servicoUuid, Quantidade = 1 }];

        var res = await BuildSync(db).DescargaAsync(1, 1, new SyncDescargaRequest
        {
            Servicos = [ServicoNovo(servicoUuid, "Limpeza de dreno", empreitada: 150m)],
            Atendimentos = [atendimento],
        }, CancellationToken.None);

        Assert.Empty(res.Erros);
        var servico = await db.Servicos.SingleAsync();
        Assert.Equal(servicoUuid, servico.Uuid);
        Assert.False(servico.Revisado);
        Assert.Equal(1, servico.CriadoPorUsuarioId);
        Assert.Equal([servicoUuid], res.ServicosSincronizados);
        Assert.Contains(res.ServicosMapeados, m => m.Uuid == servicoUuid && m.Id == servico.Id);
        var at = await db.Atendimentos.Include(a => a.ItensServico).SingleAsync();
        Assert.Equal(servico.Id, at.ItensServico.Single().ServicoId);
        Assert.Equal(150m, at.ValorTotal);
    }

    [Fact]
    public async Task DescargaAsync_ServicoNovoReenviado_NaoDuplica()
    {
        await using var db = CreateContext();
        var service = BuildSync(db);
        var req = new SyncDescargaRequest { Servicos = [ServicoNovo(Guid.NewGuid(), "Higienizacao", hora: 80m)] };

        await service.DescargaAsync(1, 1, req, CancellationToken.None);
        var reenvio = await service.DescargaAsync(1, 1, req, CancellationToken.None);

        Assert.Equal(1, await db.Servicos.CountAsync());
        Assert.Equal(0, reenvio.ServicosImportados);
        Assert.Single(reenvio.ServicosSincronizados);
    }

    [Fact]
    public async Task DescargaAsync_ServicoComMesmaDescricao_ReaproveitaOExistente()
    {
        await using var db = CreateContext();
        db.Servicos.Add(new Servico { Id = 30, Uuid = Guid.NewGuid(), EmpresaId = 1, Descricao = "Limpeza de Dreno", TipoCobranca = TipoCobranca.Empreitada, ValorEmpreitada = 120m });
        await db.SaveChangesAsync();
        var servicoUuid = Guid.NewGuid();

        var res = await BuildSync(db).DescargaAsync(1, 1, new SyncDescargaRequest
        {
            Servicos = [ServicoNovo(servicoUuid, "  limpeza de dreno ", empreitada: 150m)],
        }, CancellationToken.None);

        Assert.Equal(1, await db.Servicos.CountAsync());
        Assert.Equal(0, res.ServicosImportados);
        Assert.Contains(res.ServicosMapeados, m => m.Uuid == servicoUuid && m.Id == 30);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public async Task DescargaAsync_CadastroDeServicoDesligado_SoODonoCria(bool porDono, bool criado)
    {
        await using var db = CreateContext();
        db.Configuracoes.Add(new Configuracao { Id = 1, EmpresaId = 1, AgenteCadastraServico = false });
        await db.SaveChangesAsync();

        var res = await BuildSync(db).DescargaAsync(1, 1, new SyncDescargaRequest
        {
            Servicos = [ServicoNovo(Guid.NewGuid(), "Troca de capacitor", hora: 90m)],
        }, CancellationToken.None, porDono);

        Assert.Equal(criado, await db.Servicos.AnyAsync());
        Assert.Equal(criado, res.Erros.Count == 0);
        if (criado) Assert.True((await db.Servicos.SingleAsync()).Revisado);
    }

    [Fact]
    public async Task DescargaAsync_ServicoNaoAceito_RejeitaOAtendimentoQueOUsa()
    {
        await using var db = CreateContext();
        SeedCliente(db, id: 1, empresaId: 1);
        await db.SaveChangesAsync();
        var servicoUuid = Guid.NewGuid();
        var atendimento = Atendimento(Guid.NewGuid(), clienteId: 1);
        atendimento.ItensServico = [new ItemServicoSyncRequest { ServicoUuid = servicoUuid, Quantidade = 1 }];

        var res = await BuildSync(db).DescargaAsync(1, 1, new SyncDescargaRequest
        {
            Servicos = [new ServicoSyncRequest { Uuid = servicoUuid, Descricao = "Sem valor", TipoCobranca = TipoCobranca.PorHora }],
            Atendimentos = [atendimento],
        }, CancellationToken.None);

        Assert.Empty(res.ServicosSincronizados);
        Assert.Empty(res.AtendimentosSincronizados);
        Assert.False(await db.Atendimentos.AnyAsync());
        Assert.Equal(2, res.Erros.Count);
    }

    [Fact]
    public async Task DescargaAsync_ValorAjustadoNoApp_CobraOValorInformado()
    {
        await using var db = CreateContext();
        SeedCliente(db, id: 1, empresaId: 1);
        SeedProduto(db, id: 10, empresaId: 1, preco: 25m, estoque: 5);
        SeedServico(db, id: 20, empresaId: 1, empreitada: 100m);
        await db.SaveChangesAsync();
        var at = Atendimento(Guid.NewGuid(), clienteId: 1);
        at.ItensProduto = [new ItemProdutoSyncRequest { ProdutoId = 10, PrecoUnitario = 20m, Quantidade = 2 }];
        at.ItensServico = [new ItemServicoSyncRequest { ServicoId = 20, PrecoUnitario = 150m, Quantidade = 1 }];

        var res = await BuildSync(db).DescargaAsync(1, 1, Descarga(at), CancellationToken.None);

        Assert.Empty(res.Erros);
        var gravado = await db.Atendimentos.Include(a => a.ItensProduto).Include(a => a.ItensServico).SingleAsync();
        Assert.Equal(20m, Assert.Single(gravado.ItensProduto).PrecoUnitario);
        Assert.Equal(150m, Assert.Single(gravado.ItensServico).Subtotal);
        Assert.Equal(190m, gravado.ValorTotal);
        Assert.Equal(3, (await db.Produtos.SingleAsync()).QuantidadeEstoque);
    }

    [Fact]
    public async Task DescargaAsync_ConclusaoDeAtendimentoAgendado_AcrescentaItensEReenvioNaoDuplica()
    {
        await using var db = CreateContext();
        SeedCliente(db, id: 1, empresaId: 1);
        SeedProduto(db, id: 10, empresaId: 1, preco: 25m, estoque: 5);
        SeedServico(db, id: 20, empresaId: 1, empreitada: 100m);
        var uuid = SeedAgendado(db, responsavelId: 1, servicoId: 20, valor: 100m);
        await db.SaveChangesAsync();
        var conclusao = Conclusao(uuid, StatusAtendimento.Concluido, new ItemProdutoSyncRequest { Uuid = Guid.NewGuid(), ProdutoId = 10, Quantidade = 1 });

        var res = await BuildSync(db).DescargaAsync(1, 1, Descarga(conclusao), CancellationToken.None);
        var reenvio = await BuildSync(db).DescargaAsync(1, 1, Descarga(conclusao), CancellationToken.None);

        Assert.Empty(res.Erros);
        Assert.Equal(1, res.ConclusoesImportadas);
        Assert.Equal([uuid], res.ConclusoesSincronizadas);
        Assert.Empty(reenvio.Erros);
        Assert.Equal(0, reenvio.ConclusoesImportadas);
        Assert.Equal([uuid], reenvio.ConclusoesSincronizadas);
        var at = await db.Atendimentos.Include(a => a.ItensProduto).Include(a => a.ItensServico).SingleAsync();
        Assert.Equal(StatusAtendimento.Concluido, at.Status);
        Assert.Single(at.ItensProduto);
        Assert.Single(at.ItensServico);
        Assert.Equal(125m, at.ValorTotal);
        Assert.Equal(4, (await db.Produtos.SingleAsync()).QuantidadeEstoque);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public async Task DescargaAsync_ConclusaoDeAtendimentoDeOutroResponsavel_SoODonoConclui(bool porDono, bool concluido)
    {
        await using var db = CreateContext();
        SeedCliente(db, id: 1, empresaId: 1);
        SeedServico(db, id: 20, empresaId: 1, empreitada: 100m);
        var uuid = SeedAgendado(db, responsavelId: 2, servicoId: 20, valor: 100m);
        await db.SaveChangesAsync();

        var res = await BuildSync(db).DescargaAsync(1, 1, Descarga(Conclusao(uuid, StatusAtendimento.Concluido)), CancellationToken.None, porDono);

        Assert.Equal(concluido, res.Erros.Count == 0);
        Assert.Equal(concluido ? StatusAtendimento.Concluido : StatusAtendimento.Pendente, (await db.Atendimentos.SingleAsync()).Status);
    }

    [Fact]
    public async Task DescargaAsync_ConclusaoDeAtendimentoJaConcluidoNoWeb_RejeitaItensNovos()
    {
        await using var db = CreateContext();
        SeedCliente(db, id: 1, empresaId: 1);
        SeedProduto(db, id: 10, empresaId: 1, preco: 25m, estoque: 5);
        SeedServico(db, id: 20, empresaId: 1, empreitada: 100m);
        var uuid = SeedAgendado(db, responsavelId: 1, servicoId: 20, valor: 100m, status: StatusAtendimento.Concluido);
        await db.SaveChangesAsync();
        var comItem = Conclusao(uuid, StatusAtendimento.Concluido, new ItemProdutoSyncRequest { Uuid = Guid.NewGuid(), ProdutoId = 10, Quantidade = 1 });
        var soStatus = Conclusao(uuid, StatusAtendimento.Concluido);

        var res = await BuildSync(db).DescargaAsync(1, 1, new SyncDescargaRequest { Conclusoes = [comItem, soStatus] }, CancellationToken.None);

        Assert.Single(res.Erros);
        Assert.Equal([uuid], res.ConclusoesSincronizadas); // a que so repete o status ja vale
        Assert.Equal(5, (await db.Produtos.SingleAsync()).QuantidadeEstoque);
    }

    [Fact]
    public async Task DescargaAsync_ConclusaoComItemSemUuid_Rejeita()
    {
        await using var db = CreateContext();
        SeedCliente(db, id: 1, empresaId: 1);
        SeedProduto(db, id: 10, empresaId: 1, preco: 25m, estoque: 5);
        SeedServico(db, id: 20, empresaId: 1, empreitada: 100m);
        var uuid = SeedAgendado(db, responsavelId: 1, servicoId: 20, valor: 100m);
        await db.SaveChangesAsync();

        var res = await BuildSync(db).DescargaAsync(1, 1, Descarga(Conclusao(uuid, StatusAtendimento.Concluido, new ItemProdutoSyncRequest { ProdutoId = 10, Quantidade = 1 })), CancellationToken.None);

        Assert.Single(res.Erros);
        Assert.Empty(res.ConclusoesSincronizadas);
        Assert.Equal(StatusAtendimento.Pendente, (await db.Atendimentos.SingleAsync()).Status);
    }

    [Fact]
    public async Task DescargaAsync_Recusas_TrazemOMotivoPeloUuidDeCadaPendencia()
    {
        await using var db = CreateContext();
        SeedCliente(db, id: 1, empresaId: 1);
        SeedProduto(db, id: 10, empresaId: 1, preco: 10m, estoque: 1);
        await db.SaveChangesAsync();
        var aceito = Guid.NewGuid();
        var semEstoque = Guid.NewGuid();
        var clienteRecusado = Guid.NewGuid();

        var res = await BuildSync(db).DescargaAsync(1, 1, new SyncDescargaRequest
        {
            Clientes = [new ClienteCreateRequest { Uuid = clienteRecusado, Nome = "Joana", Cpf = "11111111111" }],
            Atendimentos = [Atendimento(aceito, clienteId: 1), Atendimento(semEstoque, clienteId: 1, (10, 5))],
        }, CancellationToken.None);

        Assert.Equal(res.Erros.Count, res.Recusas.Count);
        Assert.Equal("CPF inválido.", Assert.Single(res.Recusas, r => r.Uuid == clienteRecusado).Motivo);
        Assert.Contains("Estoque insuficiente", Assert.Single(res.Recusas, r => r.Uuid == semEstoque).Motivo);
        Assert.DoesNotContain(res.Recusas, r => r.Uuid == aceito);
    }

    [Fact]
    public async Task DescargaAsync_CancelamentoNoApp_CancelaOAgendadoSemMexerNosItens()
    {
        await using var db = CreateContext();
        SeedCliente(db, id: 1, empresaId: 1);
        SeedServico(db, id: 20, empresaId: 1, empreitada: 100m);
        var uuid = SeedAgendado(db, responsavelId: 1, servicoId: 20, valor: 100m);
        await db.SaveChangesAsync();
        var cancelamento = Conclusao(uuid, StatusAtendimento.Cancelado);

        var res = await BuildSync(db).DescargaAsync(1, 1, Descarga(cancelamento), CancellationToken.None);
        var reenvio = await BuildSync(db).DescargaAsync(1, 1, Descarga(cancelamento), CancellationToken.None);

        Assert.Empty(res.Erros);
        Assert.Equal([uuid], res.ConclusoesSincronizadas);
        Assert.Empty(reenvio.Erros);
        Assert.Equal([uuid], reenvio.ConclusoesSincronizadas);
        var at = await db.Atendimentos.Include(a => a.ItensServico).SingleAsync();
        Assert.Equal(StatusAtendimento.Cancelado, at.Status);
        Assert.Single(at.ItensServico);
    }

    private static void SeedServico(AppDbContext db, long id, long empresaId, decimal empreitada) =>
        db.Servicos.Add(new Servico { Id = id, Uuid = Guid.NewGuid(), EmpresaId = empresaId, Descricao = $"Servico {id}", TipoCobranca = TipoCobranca.Empreitada, ValorEmpreitada = empreitada });

    // Atendimento agendado no web para o responsavel, ja com um servico lancado.
    private static Guid SeedAgendado(AppDbContext db, long responsavelId, long servicoId, decimal valor, StatusAtendimento status = StatusAtendimento.Pendente)
    {
        var uuid = Guid.NewGuid();
        db.Atendimentos.Add(new Atendimento
        {
            Id = 50, Uuid = uuid, EmpresaId = 1, UsuarioId = responsavelId, ClienteId = 1, Status = status,
            DataRegistro = DateTime.UtcNow, DataAgendada = DateTime.UtcNow.AddHours(2), ValorTotal = valor,
            ItensServico = [new ItemServico { Uuid = Guid.NewGuid(), ServicoId = servicoId, Quantidade = 1, PrecoUnitario = valor, Subtotal = valor }],
        });
        return uuid;
    }

    private static AtendimentoConclusaoSyncRequest Conclusao(Guid uuid, StatusAtendimento status, params ItemProdutoSyncRequest[] itens) => new()
    {
        Uuid = uuid,
        Status = status,
        ItensProduto = itens,
        ItensServico = [],
    };

    private static SyncDescargaRequest Descarga(params AtendimentoConclusaoSyncRequest[] conclusoes) =>
        new() { Clientes = [], Conclusoes = conclusoes };

    private static void SeedCliente(AppDbContext db, long id, long empresaId) =>
        db.Clientes.Add(new Cliente { Id = id, Uuid = Guid.NewGuid(), EmpresaId = empresaId, Nome = $"Cliente {id}", Cpf = $"{id:D11}" });

    private static void SeedProduto(AppDbContext db, long id, long empresaId, decimal preco, int estoque) =>
        db.Produtos.Add(new Produto { Id = id, Uuid = Guid.NewGuid(), EmpresaId = empresaId, Nome = $"Produto {id}", Preco = preco, QuantidadeEstoque = estoque });

    private static AtendimentoSyncRequest Atendimento(Guid uuid, long clienteId, params (long ProdutoId, int Quantidade)[] itens) => new()
    {
        Uuid = uuid,
        DataRegistro = DateTime.UtcNow,
        Status = StatusAtendimento.Concluido,
        ClienteId = clienteId,
        ItensProduto = itens.Select(i => new ItemProdutoSyncRequest { ProdutoId = i.ProdutoId, Quantidade = i.Quantidade }).ToList(),
        ItensServico = [],
    };

    private static ServicoSyncRequest ServicoNovo(Guid uuid, string descricao, decimal? hora = null, decimal? empreitada = null) => new()
    {
        Uuid = uuid,
        Descricao = descricao,
        TipoCobranca = empreitada is null ? TipoCobranca.PorHora : TipoCobranca.Empreitada,
        ValorHora = hora,
        ValorEmpreitada = empreitada,
    };

    private static SyncDescargaRequest Descarga(params AtendimentoSyncRequest[] atendimentos) =>
        new() { Clientes = [], Atendimentos = atendimentos };

    private static SyncService BuildSync(AppDbContext db)
    {
        var clienteRepo = new ClienteRepository(db);
        return new SyncService(
            new SyncRepository(db),
            new ClienteService(clienteRepo),
            clienteRepo,
            new ProdutoRepository(db),
            new ServicoRepository(db),
            new AtendimentoRepository(db),
            new ItemProdutoRepository(db),
            new ItemServicoRepository(db),
            NullLogger<SyncService>.Instance);
    }

    private static AppDbContext CreateContext() =>
        new(new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))
            .Options);
}
