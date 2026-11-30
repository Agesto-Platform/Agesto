using Microsoft.EntityFrameworkCore;
using MicroERP.Api.Models;
using MicroERP.Api.Repositories;
using Npgsql;

namespace MicroERP.Tests.Postgres;

// KAN-19: o que SQLite e InMemory não provam. As migrations (com o SQL do RLS)
// aplicam num Postgres vazio, toda tabela fica com RLS ligado e a busca sem
// acento usa o translate() nativo do Postgres.
[Collection(PostgresCollection.Nome)]
public sealed class PostgresTests(PostgresFixture postgres)
{
    private const long EmpresaId = 1001;
    private const long OutraEmpresaId = 1002;

    [FactPostgres]
    public async Task Migrations_AplicamTodasNumBancoVazio()
    {
        await using var db = postgres.NovoContexto();

        Assert.Empty(await db.Database.GetPendingMigrationsAsync());
        Assert.Equal(db.Database.GetMigrations().Count(), (await db.Database.GetAppliedMigrationsAsync()).Count());
    }

    [FactPostgres]
    public async Task Rls_LigadoEmTodasAsTabelasDoSchemaPublic()
    {
        await using var conexao = new NpgsqlConnection(postgres.ConnectionString);
        await conexao.OpenAsync();
        await using var comando = new NpgsqlCommand("""
            SELECT c.relname
            FROM pg_class c JOIN pg_namespace n ON n.oid = c.relnamespace
            WHERE n.nspname = 'public' AND c.relkind = 'r' AND NOT c.relrowsecurity
            ORDER BY c.relname
            """, conexao);

        var semRls = new List<string>();
        await using (var leitor = await comando.ExecuteReaderAsync())
            while (await leitor.ReadAsync())
                semRls.Add(leitor.GetString(0));

        // Tabela nova precisa de ENABLE ROW LEVEL SECURITY na migration (DEC-34).
        Assert.Empty(semRls);
    }

    [TheoryPostgres]
    [InlineData("joao", new long[] { 1001 })]          // sem acento acha "João"
    [InlineData("JOÃO", new long[] { 1001 })]          // maiúsculas e acento no termo
    [InlineData("acacias", new long[] { 1001 })]       // logradouro "R. das Acácias"
    [InlineData("fabricio", new long[] { 1002 })]      // bairro
    [InlineData("99990", new long[] { 1001 })]         // dígitos do telefone formatado
    [InlineData("99", new long[0])]                    // menos de 3 dígitos não busca no telefone
    public async Task Clientes_Busca_SemAcentoNoPostgres(string busca, long[] esperados)
    {
        await SeedAsync();
        await using var db = postgres.NovoContexto();

        var (itens, total) = await new ClienteRepository(db).GetPaginaAsync(EmpresaId, 1, 50, busca, CancellationToken.None);

        Assert.Equal(esperados, itens.Select(c => c.Id).Order().ToArray());
        Assert.Equal(esperados.Length, total);
    }

    // Os testes da coleção rodam em sequência; o seed entra uma vez só.
    private async Task SeedAsync()
    {
        await using var db = postgres.NovoContexto();
        if (await db.Empresas.AnyAsync(e => e.Id == EmpresaId))
            return;

        db.Empresas.AddRange(
            new Empresa { Id = EmpresaId, Nome = "Empresa" },
            new Empresa { Id = OutraEmpresaId, Nome = "Outra" });
        db.Clientes.AddRange(
            new Cliente { Id = 1001, Uuid = Guid.NewGuid(), Nome = "João Silva", Cpf = "1", Telefone = "(34) 99990-0000", Logradouro = "R. das Acácias", Bairro = "Centro", Cidade = "Uberaba", EmpresaId = EmpresaId },
            new Cliente { Id = 1002, Uuid = Guid.NewGuid(), Nome = "Marina Alves", Cpf = "2", Telefone = "(34) 98888-1010", Bairro = "Fabrício", Cidade = "Uberaba", EmpresaId = EmpresaId },
            new Cliente { Id = 1003, Uuid = Guid.NewGuid(), Nome = "Renata", Cpf = "3", EmpresaId = EmpresaId },
            // Mesmo nome em outra empresa: a busca não pode vazar entre empresas.
            new Cliente { Id = 1009, Uuid = Guid.NewGuid(), Nome = "João de Outra", Cpf = "9", EmpresaId = OutraEmpresaId });
        await db.SaveChangesAsync();
    }
}
