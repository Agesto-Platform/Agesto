using Microsoft.EntityFrameworkCore;
using MicroERP.Api.Data;
using Npgsql;
using Testcontainers.PostgreSql;

namespace MicroERP.Tests.Postgres;

// KAN-19: um PostgreSQL 17 de verdade (a mesma versão do Supabase e do
// docker-compose.yml), subido pelo Testcontainers e com todas as migrations
// aplicadas. Precisa de Docker: roda no CI (GitHub Actions define CI=true) e,
// na máquina, com AGESTO_TESTES_POSTGRES=1. Sem isso, os testes ficam como
// ignorados e os demais seguem em SQLite/InMemory.
public sealed class PostgresFixture : IAsyncLifetime
{
    public static bool Habilitado =>
        Environment.GetEnvironmentVariable("CI") == "true"
        || Environment.GetEnvironmentVariable("AGESTO_TESTES_POSTGRES") == "1";

    private PostgreSqlContainer? _container;

    public string ConnectionString => _container?.GetConnectionString()
        ?? throw new InvalidOperationException("O Postgres de teste não foi iniciado.");

    public AppDbContext NovoContexto() =>
        new(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(ConnectionString).Options);

    public async Task InitializeAsync()
    {
        if (!Habilitado)
            return;

        _container = new PostgreSqlBuilder().WithImage("postgres:17").Build();
        await _container.StartAsync();

        // Papéis do Supabase e o agesto_api (deploy/api-role.sql): as migrations
        // do RLS só revogam e criam policies quando eles existem.
        await using (var conexao = new NpgsqlConnection(ConnectionString))
        {
            await conexao.OpenAsync();
            await using var comando = new NpgsqlCommand(
                "CREATE ROLE anon NOLOGIN; CREATE ROLE authenticated NOLOGIN; CREATE ROLE agesto_api NOLOGIN;",
                conexao);
            await comando.ExecuteNonQueryAsync();
        }

        await using var db = NovoContexto();
        await db.Database.MigrateAsync();
    }

    public async Task DisposeAsync()
    {
        if (_container is not null)
            await _container.DisposeAsync();
    }
}

[CollectionDefinition(Nome)]
public sealed class PostgresCollection : ICollectionFixture<PostgresFixture>
{
    public const string Nome = "Postgres";
}

/// <summary>Fact que só roda quando o Postgres de teste está habilitado.</summary>
public sealed class FactPostgresAttribute : FactAttribute
{
    public FactPostgresAttribute()
    {
        if (!PostgresFixture.Habilitado)
            Skip = "Precisa de Docker: roda no CI ou com AGESTO_TESTES_POSTGRES=1.";
    }
}

/// <summary>Theory que só roda quando o Postgres de teste está habilitado.</summary>
public sealed class TheoryPostgresAttribute : TheoryAttribute
{
    public TheoryPostgresAttribute()
    {
        if (!PostgresFixture.Habilitado)
            Skip = "Precisa de Docker: roda no CI ou com AGESTO_TESTES_POSTGRES=1.";
    }
}
