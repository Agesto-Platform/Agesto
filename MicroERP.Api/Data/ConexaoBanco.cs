using System.Data.Common;
using Npgsql;

namespace MicroERP.Api.Data;

/// <summary>
/// Ajustes na connection string do Postgres antes de entregar ao EF Core.
/// </summary>
public static class ConexaoBanco
{
    /// <summary>
    /// Teto padrão do pool de conexões da API (PERF-01). O pooler do Supabase em modo
    /// sessão (porta 5432) aceita 15 conexões por usuário do banco; o padrão do Npgsql
    /// é 100, e acima de 15 as requisições esperavam e terminavam em erro 500. Com 10
    /// sobra folga para a sobreposição de instâncias num deploy do Render. No modo
    /// transação (porta 6543) o teto também é seguro.
    /// </summary>
    public const int MaxPoolSizePadrao = 10;

    /// <summary>
    /// Aplica o teto do pool quando a connection string não define
    /// <c>Maximum Pool Size</c>. Um valor explícito na connection string sempre vence.
    /// </summary>
    public static string? LimitarPool(string? connectionString, int maxPoolSize = MaxPoolSizePadrao)
    {
        if (string.IsNullOrWhiteSpace(connectionString) || DefinePool(connectionString))
            return connectionString;

        var builder = new NpgsqlConnectionStringBuilder(connectionString) { MaxPoolSize = maxPoolSize };
        return builder.ConnectionString;
    }

    private static bool DefinePool(string connectionString)
    {
        var chaves = new DbConnectionStringBuilder { ConnectionString = connectionString }.Keys;
        foreach (string chave in chaves)
        {
            var normalizada = chave.Replace(" ", string.Empty).ToLowerInvariant();
            if (normalizada is "maximumpoolsize" or "maxpoolsize")
                return true;
        }
        return false;
    }
}
