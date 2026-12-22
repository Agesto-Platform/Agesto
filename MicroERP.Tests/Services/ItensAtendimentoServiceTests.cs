using System.Data.Common;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using MicroERP.Api.Data;
using MicroERP.Api.DTOs;
using MicroERP.Api.Enums;
using MicroERP.Api.Models;
using MicroERP.Api.Repositories;
using MicroERP.Api.Services;
using MicroERP.Api.Services.Exceptions;

namespace MicroERP.Tests.Services;

// Vários itens de uma vez no atendimento: uma transação, uma baixa por produto e um
// recálculo no fim. SQLite: SQL e transação de verdade.
public sealed class ItensAtendimentoServiceTests
{
    [Fact]
    public async Task Adicionar_GravaTodosNaOrdem_BaixaEstoqueERecalcula()
    {
        await using var connection = AbrirSqlite(out var options);
        await SeedAsync(options);

        await using var db = new AppDbContext(options);
        var resposta = await Build(db).AdicionarAsync(1, 50,
        [
            new() { ProdutoId = 10, Quantidade = 2 },                                       // 2 x 20 (catálogo)
            new() { ProdutoId = 11, Quantidade = 1, PrecoUnitario = 7m, Custo = 3m },       // 7
            new() { Descricao = "Fita", Quantidade = 1, PrecoUnitario = 5m, Custo = 2m },   // 5, avulso
            new() { ProdutoId = 10, Quantidade = 3, PrecoUnitario = 10m },                  // 30, mesmo produto
            new() { ServicoId = 20, Quantidade = 2 },                                       // 2 x 100 (por hora)
            new() { ServicoId = 21, Quantidade = 4, PrecoUnitario = 500m }                  // 500: empreitada não multiplica
        ], CancellationToken.None);

        Assert.Equal(782m, resposta.ValorTotal);
        Assert.Equal(5m, resposta.CustoTotal);
        Assert.Equal(["Produto 10", "Produto 11", "-", "Produto 10"], resposta.Produtos.Select(p => p.ProdutoNome ?? "-").ToArray());
        Assert.Equal(["Limpeza", "Instalação"], resposta.Servicos.Select(s => s.ServicoDescricao ?? "-").ToArray());
        Assert.All(resposta.Produtos, p => Assert.True(p.Id > 0));

        await using var conferir = new AppDbContext(options);
        var itens = await conferir.ItemProdutos.OrderBy(i => i.Id).ToListAsync();
        Assert.Equal([2, 1, 1, 3], itens.Select(i => i.Quantidade).ToArray());
        Assert.Equal([true, true, false, true], itens.Select(i => i.EstoqueBaixado).ToArray());
        Assert.Equal(5, (await conferir.Produtos.SingleAsync(p => p.Id == 10)).QuantidadeEstoque); // 10 - (2 + 3)
        Assert.Equal(9, (await conferir.Produtos.SingleAsync(p => p.Id == 11)).QuantidadeEstoque);
        var atendimento = await conferir.Atendimentos.SingleAsync(a => a.Id == 50);
        Assert.Equal((782m, 5m), (atendimento.ValorTotal, atendimento.CustoTotal));
    }

    [Fact]
    public async Task Adicionar_SomaComOsItensQueJaExistiam_SemOsExcluidos()
    {
        await using var connection = AbrirSqlite(out var options);
        await SeedAsync(options);
        await using (var antes = new AppDbContext(options))
        {
            antes.ItemProdutos.AddRange(
                new ItemProduto { Uuid = Guid.NewGuid(), AtendimentoId = 50, Descricao = "Antigo", Quantidade = 1, PrecoUnitario = 40m, Subtotal = 40m, Custo = 15m },
                new ItemProduto { Uuid = Guid.NewGuid(), AtendimentoId = 50, Descricao = "Excluído", Quantidade = 1, PrecoUnitario = 99m, Subtotal = 99m, Custo = 99m, DeletedAt = DateTime.UtcNow });
            antes.ItemServicos.Add(new ItemServico { Uuid = Guid.NewGuid(), AtendimentoId = 50, ServicoId = 20, Quantidade = 1, PrecoUnitario = 100m, Subtotal = 100m });
            await antes.SaveChangesAsync();
        }

        await using var db = new AppDbContext(options);
        var resposta = await Build(db).AdicionarAsync(1, 50, [new() { ProdutoId = 10, Quantidade = 1, Custo = 4m }], CancellationToken.None);

        Assert.Equal(160m, resposta.ValorTotal); // 40 + 100 + 20
        Assert.Equal(19m, resposta.CustoTotal);  // 15 + 4
    }

    [Fact]
    public async Task Adicionar_SaldoInsuficienteSomandoAsLinhas_NaoGravaNada()
    {
        await using var connection = AbrirSqlite(out var options);
        await SeedAsync(options);

        await using var db = new AppDbContext(options);
        await Assert.ThrowsAsync<EstoqueInsuficienteException>(() => Build(db).AdicionarAsync(1, 50,
        [
            new() { ProdutoId = 11, Quantidade = 1 },
            new() { ProdutoId = 10, Quantidade = 6 },
            new() { ProdutoId = 10, Quantidade = 5 } // cada linha cabe em 10; as duas juntas, não
        ], CancellationToken.None));

        await ConferirNadaGravadoAsync(options);
    }

    [Theory]
    [InlineData(12L, null, 1L)] // produto de outra empresa
    [InlineData(null, 22L, 1L)] // serviço de outra empresa
    [InlineData(10L, null, 2L)] // atendimento de outra empresa
    public async Task Adicionar_DeOutraEmpresa_NaoEncontraENaoGrava(long? produtoId, long? servicoId, long empresaId)
    {
        await using var connection = AbrirSqlite(out var options);
        await SeedAsync(options);

        await using var db = new AppDbContext(options);
        await Assert.ThrowsAsync<NotFoundException>(() => Build(db).AdicionarAsync(empresaId, 50,
        [
            new() { Descricao = "Fita", Quantidade = 1, PrecoUnitario = 5m },
            new() { ProdutoId = produtoId, ServicoId = servicoId, Quantidade = 1 }
        ], CancellationToken.None));

        await ConferirNadaGravadoAsync(options);
    }

    [Fact]
    public async Task Adicionar_ProdutoEServicoJuntos_OuAvulsoSemDescricao_Recusa()
    {
        await using var connection = AbrirSqlite(out var options);
        await SeedAsync(options);

        await using var db = new AppDbContext(options);
        await Assert.ThrowsAsync<ArgumentException>(() => Build(db).AdicionarAsync(1, 50,
            [new() { ProdutoId = 10, ServicoId = 20, Quantidade = 1 }], CancellationToken.None));
        await Assert.ThrowsAsync<ArgumentException>(() => Build(db).AdicionarAsync(1, 50,
            [new() { ProdutoId = 10, Quantidade = 1 }, new() { Quantidade = 1 }], CancellationToken.None));

        await ConferirNadaGravadoAsync(options);
    }

    [Theory]
    [InlineData(StatusAtendimento.Cancelado, true)]
    [InlineData(StatusAtendimento.Pendente, false)]
    public async Task Adicionar_CanceladoOuSemControleDeEstoque_NaoBaixa(StatusAtendimento status, bool controlaEstoque)
    {
        await using var connection = AbrirSqlite(out var options);
        await SeedAsync(options, status, controlaEstoque);

        await using var db = new AppDbContext(options);
        await Build(db).AdicionarAsync(1, 50, [new() { ProdutoId = 10, Quantidade = 50 }], CancellationToken.None);

        await using var conferir = new AppDbContext(options);
        Assert.Equal(10, (await conferir.Produtos.SingleAsync(p => p.Id == 10)).QuantidadeEstoque);
        Assert.False((await conferir.ItemProdutos.SingleAsync()).EstoqueBaixado);
    }

    // O motivo do lote: o número de leituras não cresce com o número de itens.
    [Fact]
    public async Task Adicionar_AsLeiturasNaoCrescemComOsItens()
    {
        Assert.Equal(await LeiturasAsync(1), await LeiturasAsync(8));

        static async Task<int> LeiturasAsync(int itens)
        {
            await using var connection = AbrirSqlite(out var options);
            await SeedAsync(options);
            var contador = new ContadorDeLeituras();
            await using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>()
                .UseSqlite(connection).AddInterceptors(contador).Options);
            await Build(db).AdicionarAsync(1, 50, Enumerable.Range(0, itens)
                .Select(i => new ItemAtendimentoRequest { ProdutoId = 10 + i % 2, Quantidade = 1 }).ToList(), CancellationToken.None);
            return contador.Total;
        }
    }

    // ---- helpers ----

    private sealed class ContadorDeLeituras : DbCommandInterceptor
    {
        public int Total { get; private set; }

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command, CommandEventData eventData,
            InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
        {
            if (command.CommandText.StartsWith("SELECT", StringComparison.Ordinal)) Total++;
            return base.ReaderExecutingAsync(command, eventData, result, cancellationToken);
        }
    }

    private static async Task ConferirNadaGravadoAsync(DbContextOptions<AppDbContext> options)
    {
        await using var db = new AppDbContext(options);
        Assert.Empty(await db.ItemProdutos.ToListAsync());
        Assert.Empty(await db.ItemServicos.ToListAsync());
        Assert.All(await db.Produtos.ToListAsync(), p => Assert.Equal(10, p.QuantidadeEstoque));
        Assert.Equal(0m, (await db.Atendimentos.SingleAsync()).ValorTotal);
    }

    private static ItensAtendimentoService Build(AppDbContext db) =>
        new(new AtendimentoRepository(db), new ItemProdutoRepository(db), new ItemServicoRepository(db),
            new ProdutoRepository(db), new ServicoRepository(db), new ConfiguracaoRepository(db));

    private static async Task SeedAsync(DbContextOptions<AppDbContext> options,
        StatusAtendimento status = StatusAtendimento.Pendente, bool controlaEstoque = true)
    {
        await using var db = new AppDbContext(options);
        db.Empresas.AddRange(new Empresa { Id = 1, Nome = "Empresa" }, new Empresa { Id = 2, Nome = "Outra" });
        db.Configuracoes.Add(new Configuracao { Id = 1, EmpresaId = 1, ControlaEstoque = controlaEstoque });
        db.Usuarios.Add(new Usuario { Id = 1, Nome = "Dono", Email = "dono@teste.com", Senha = "x", EmpresaId = 1, Perfil = PerfilUsuario.Dono });
        db.Clientes.Add(new Cliente { Id = 1, Uuid = Guid.NewGuid(), Nome = "Cliente", Cpf = "1", EmpresaId = 1 });
        db.Produtos.AddRange(Produto(10, 1), Produto(11, 1), Produto(12, 2));
        db.Servicos.AddRange(
            new Servico { Id = 20, Uuid = Guid.NewGuid(), Descricao = "Limpeza", TipoCobranca = TipoCobranca.PorHora, ValorHora = 100m, EmpresaId = 1 },
            new Servico { Id = 21, Uuid = Guid.NewGuid(), Descricao = "Instalação", TipoCobranca = TipoCobranca.Empreitada, ValorEmpreitada = 400m, EmpresaId = 1 },
            new Servico { Id = 22, Uuid = Guid.NewGuid(), Descricao = "De outra", TipoCobranca = TipoCobranca.PorHora, ValorHora = 1m, EmpresaId = 2 });
        db.Atendimentos.Add(new Atendimento
        {
            Id = 50, Uuid = Guid.NewGuid(), EmpresaId = 1, UsuarioId = 1, ClienteId = 1, Status = status, DataRegistro = DateTime.UtcNow
        });
        await db.SaveChangesAsync();
    }

    private static Produto Produto(long id, long empresaId) =>
        new() { Id = id, Uuid = Guid.NewGuid(), Nome = $"Produto {id}", Preco = 20m, QuantidadeEstoque = 10, EmpresaId = empresaId };

    private static SqliteConnection AbrirSqlite(out DbContextOptions<AppDbContext> options)
    {
        var connection = new SqliteConnection("DataSource=:memory:");
        connection.Open();
        options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).Options;
        using var db = new AppDbContext(options);
        db.Database.EnsureCreated();
        return connection;
    }
}
