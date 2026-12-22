using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using MicroERP.Api.Data;
using MicroERP.Api.Enums;
using MicroERP.Api.Models;
using MicroERP.Api.Repositories;
using MicroERP.Api.Services;

namespace MicroERP.Tests.Repositories;

// Agenda com histórico (o registrado sem agendamento entra no dia do registro) e os
// avisos do sino: pendentes de hoje e atrasados. SQLite: SQL de verdade.
public sealed class AgendaHistoricoAvisosTests
{
    private static readonly DateTime De = new(2026, 11, 1, 3, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime Ate = new(2026, 12, 1, 2, 59, 59, DateTimeKind.Utc);

    [Fact]
    public async Task Agenda_ComHistorico_IncluiORegistradoSemAgendamento_SemHistoricoNao()
    {
        await using var connection = AbrirSqlite(out var options);
        await SeedAsync(options);
        await using var db = new AppDbContext(options);
        var repo = new AtendimentoRepository(db);

        var comHistorico = await repo.GetAgendaAsync(1, De, Ate, null, historico: true, CancellationToken.None);
        var semHistorico = await repo.GetAgendaAsync(1, De, Ate, null, historico: false, CancellationToken.None);

        // 3: registrado em 05/11 sem agendamento; ordem pela data de referência; todos
        // os status (é histórico), sem o excluído (7) nem o de outra empresa (8)
        Assert.Equal([3, 6, 2, 1, 4, 5], comHistorico.Select(a => a.Id).ToArray());
        Assert.Equal([6, 2, 1, 4, 5], semHistorico.Select(a => a.Id).ToArray());
    }

    [Fact]
    public async Task Pendentes_DeHoje_EAtrasados_DoMaisRecente()
    {
        await using var connection = AbrirSqlite(out var options);
        await SeedAsync(options);
        await using var db = new AppDbContext(options);
        var repo = new AtendimentoRepository(db);
        var inicioHoje = new DateTime(2026, 11, 14, 3, 0, 0, DateTimeKind.Utc); // 00:00 em Brasília

        var hoje = await repo.GetPendentesAgendadosAsync(1, inicioHoje, inicioHoje.AddDays(1), null, 50, CancellationToken.None);
        var atrasados = await repo.GetPendentesAgendadosAsync(1, null, inicioHoje, null, 50, CancellationToken.None);
        var umAtrasado = await repo.GetPendentesAgendadosAsync(1, null, inicioHoje, null, 1, CancellationToken.None);
        var totalAtrasados = await repo.ContarPendentesAgendadosAsync(1, null, inicioHoje, null, CancellationToken.None);
        var doAgente9 = await repo.GetPendentesAgendadosAsync(1, inicioHoje, inicioHoje.AddDays(1), 9, 50, CancellationToken.None);

        Assert.Equal([4], hoje.Select(a => a.Id).ToArray());              // o concluído de hoje não entra
        Assert.Equal([1, 2], atrasados.Select(a => a.Id).ToArray());       // 12/11 antes de 10/11; sem o cancelado
        Assert.Equal([1], umAtrasado.Select(a => a.Id).ToArray());
        Assert.Equal(2, totalAtrasados);
        Assert.Empty(doAgente9);
    }

    [Fact]
    public async Task Avisos_UsamODiaDeBrasilia()
    {
        await using var connection = AbrirSqlite(out var options);
        await SeedAsync(options);
        await using var db = new AppDbContext(options);
        // 14/11 às 01:30 em Brasília = 04:30 UTC; às 02:30 UTC ainda seria 13/11 lá.
        var service = BuildService(db, new DateTimeOffset(2026, 11, 14, 4, 30, 0, TimeSpan.Zero));

        var avisos = await service.GetAvisosAsync(1, null, CancellationToken.None);

        Assert.Equal([4], avisos.Hoje.Select(a => a.Id).ToArray());
        Assert.Equal("Vó Joana", avisos.Hoje[0].ClienteNome);
        Assert.Equal([1, 2], avisos.Atrasados.Select(a => a.Id).ToArray());
        Assert.Equal(2, avisos.TotalAtrasados);
    }

    [Fact]
    public async Task Proximo_OPendenteMaisPertoDeAgora_DaEmpresa()
    {
        await using var connection = AbrirSqlite(out var options);
        await SeedAsync(options);
        await using var db = new AppDbContext(options);

        // De manhã, o 4 (pendente, 14/11 13h UTC): nem o cancelado, nem o excluído, nem o da outra empresa.
        var proximo = await BuildService(db, new DateTimeOffset(2026, 11, 13, 12, 0, 0, TimeSpan.Zero)).GetProximoAsync(1, CancellationToken.None);
        Assert.Equal((4L, "Vó Joana", Utc(2026, 11, 14, 13)), (proximo!.Id, proximo.ClienteNome, proximo.DataAgendada));

        // Depois dele não sobra pendente.
        Assert.Null(await BuildService(db, new DateTimeOffset(2026, 11, 14, 13, 1, 0, TimeSpan.Zero)).GetProximoAsync(1, CancellationToken.None));
    }

    // Serviços e produtos vêm em consultas separadas: nada se repete nem some, e o que a
    // agenda mostra continua igual.
    [Fact]
    public async Task Agenda_ComVariosItens_TrazCadaUmUmaVez_SemOsExcluidos()
    {
        await using var connection = AbrirSqlite(out var options);
        await SeedAsync(options);
        await using (var seed = new AppDbContext(options))
        {
            var cliente = await seed.Clientes.SingleAsync(c => c.Id == 1);
            (cliente.Logradouro, cliente.Numero, cliente.Bairro, cliente.Telefone, cliente.Latitude) = ("Rua A", "10", "Centro", "85999", -3.7);
            seed.Servicos.AddRange(
                new Servico { Id = 1, Uuid = Guid.NewGuid(), Descricao = "Limpeza", EmpresaId = 1 },
                new Servico { Id = 2, Uuid = Guid.NewGuid(), Descricao = "Carga de gás", EmpresaId = 1 });
            seed.Produtos.Add(new Produto { Id = 1, Uuid = Guid.NewGuid(), Nome = "Gás", Preco = 1m, EmpresaId = 1 });
            await seed.SaveChangesAsync(); // o catálogo antes, para os itens manterem a ordem
            seed.ItemServicos.AddRange(
                new ItemServico { Uuid = Guid.NewGuid(), AtendimentoId = 4, ServicoId = 1, Quantidade = 1, Subtotal = 1m, DeletedAt = DateTime.UtcNow },
                new ItemServico { Uuid = Guid.NewGuid(), AtendimentoId = 4, ServicoId = 2, Quantidade = 2, PrecoUnitario = 5m, Subtotal = 10m },
                new ItemServico { Uuid = Guid.NewGuid(), AtendimentoId = 4, ServicoId = 1, Quantidade = 1, Subtotal = 1m });
            seed.ItemProdutos.AddRange(
                new ItemProduto { Uuid = Guid.NewGuid(), AtendimentoId = 4, ProdutoId = 1, Quantidade = 3, Subtotal = 3m },
                new ItemProduto { Uuid = Guid.NewGuid(), AtendimentoId = 4, Descricao = "Fita", Quantidade = 1, Subtotal = 2m },
                new ItemProduto { Uuid = Guid.NewGuid(), AtendimentoId = 1, Descricao = "De outro atendimento", Quantidade = 1, Subtotal = 2m });
            await seed.SaveChangesAsync();
        }
        await using var db = new AppDbContext(options);

        var agenda = await BuildService(db, DateTimeOffset.UtcNow).GetAgendaAsync(1, De, Ate, null, historico: true, CancellationToken.None);

        var item = agenda.Single(a => a.Id == 4);
        Assert.Equal(["Carga de gás", "Limpeza", "Gás", "Fita"], item.Itens.Select(i => i.Descricao).ToArray());
        Assert.Equal((2, 5m, 10m), (item.Itens[0].Quantidade, item.Itens[0].PrecoUnitario, item.Itens[0].Subtotal));
        Assert.Equal("Carga de gás", item.Resumo);
        Assert.Equal(("Vó Joana", "85999", "Rua A, 10 — Centro", "Rua A, 10, Centro", -3.7),
            (item.ClienteNome, item.ClienteTelefone, item.EnderecoResumo, item.EnderecoCompleto, item.Latitude));
        Assert.Equal("De outro atendimento", agenda.Single(a => a.Id == 1).Resumo);
        Assert.Equal("Atendimento", agenda.Single(a => a.Id == 5).Resumo);
    }

    // Empresa 1, agente 5:
    // 1 pendente agendado 12/11 (atrasado), 2 pendente agendado 10/11 (atrasado),
    // 3 concluído registrado 05/11 sem agendamento (histórico), 4 pendente hoje 14/11 10h,
    // 5 concluído hoje, 6 cancelado 09/11, 7 excluído hoje, 8 de outra empresa hoje.
    private static async Task SeedAsync(DbContextOptions<AppDbContext> options)
    {
        await using var db = new AppDbContext(options);
        db.Empresas.AddRange(new Empresa { Id = 1, Nome = "Empresa" }, new Empresa { Id = 2, Nome = "Outra" });
        db.Usuarios.Add(new Usuario { Id = 5, Nome = "Agente", Email = "a@t.com", Senha = "x", EmpresaId = 1, Perfil = PerfilUsuario.Agente });
        db.Clientes.AddRange(
            new Cliente { Id = 1, Uuid = Guid.NewGuid(), Nome = "Vó Joana", Cpf = "1", EmpresaId = 1 },
            new Cliente { Id = 2, Uuid = Guid.NewGuid(), Nome = "Outra", Cpf = "2", EmpresaId = 2 });
        db.Atendimentos.AddRange(
            At(1, StatusAtendimento.Pendente, Utc(2026, 11, 2, 9), Utc(2026, 11, 12, 13)),
            At(2, StatusAtendimento.Pendente, Utc(2026, 11, 2, 9), Utc(2026, 11, 10, 13)),
            At(3, StatusAtendimento.Concluido, Utc(2026, 11, 5, 15), null),
            At(4, StatusAtendimento.Pendente, Utc(2026, 11, 2, 9), Utc(2026, 11, 14, 13)),
            At(5, StatusAtendimento.Concluido, Utc(2026, 11, 2, 9), Utc(2026, 11, 14, 15)),
            At(6, StatusAtendimento.Cancelado, Utc(2026, 11, 2, 9), Utc(2026, 11, 9, 13)),
            At(7, StatusAtendimento.Pendente, Utc(2026, 11, 2, 9), Utc(2026, 11, 14, 16), excluido: true),
            At(8, StatusAtendimento.Pendente, Utc(2026, 11, 2, 9), Utc(2026, 11, 14, 13), empresaId: 2, clienteId: 2));
        await db.SaveChangesAsync();
    }

    private static DateTime Utc(int y, int m, int d, int h) => new(y, m, d, h, 0, 0, DateTimeKind.Utc);

    private static Atendimento At(long id, StatusAtendimento status, DateTime registro, DateTime? agendada,
        bool excluido = false, long empresaId = 1, long clienteId = 1) => new()
        {
            Id = id,
            Uuid = Guid.NewGuid(),
            EmpresaId = empresaId,
            UsuarioId = 5,
            ClienteId = clienteId,
            Status = status,
            DataRegistro = registro,
            DataAgendada = agendada,
            DeletedAt = excluido ? DateTime.UtcNow : null
        };

    private static AtendimentoService BuildService(AppDbContext db, DateTimeOffset agora) =>
        new(new AtendimentoRepository(db), new ClienteRepository(db), new ItemProdutoRepository(db),
            new ItemServicoRepository(db), new ProdutoRepository(db), new ConfiguracaoRepository(db),
            new UsuarioRepository(db), new RelogioFixo(agora));

    private sealed class RelogioFixo(DateTimeOffset agora) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => agora;
    }

    private static SqliteConnection AbrirSqlite(out DbContextOptions<AppDbContext> options)
    {
        var connection = new SqliteConnection("DataSource=:memory:");
        connection.Open();
        connection.CreateFunction("translate", (string? texto, string de, string para) => FuncoesSql.TranslateEmMemoria(texto, de, para));
        options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).Options;
        using var db = new AppDbContext(options);
        db.Database.EnsureCreated();
        return connection;
    }
}
