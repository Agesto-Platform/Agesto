using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace MicroERP.Api.Data;

/// <summary>
/// Transação que segura a linha de um atendimento enquanto ele é alterado (CARGA-01).
/// Sem confirmar, o descarte desfaz tudo. Quando a transação é de quem chamou, ou o
/// provedor não tem transação (InMemory dos testes), não faz nada.
/// </summary>
public sealed class TravaAtendimento : IAsyncDisposable
{
    /// <summary>Trava que não faz nada: provedor sem transação ou transação de quem chamou.</summary>
    public static readonly TravaAtendimento Nenhuma = new(null);

    private readonly IDbContextTransaction? _transacao;

    internal TravaAtendimento(IDbContextTransaction? transacao) => _transacao = transacao;

    public Task ConfirmarAsync(CancellationToken cancellationToken) =>
        _transacao?.CommitAsync(cancellationToken) ?? Task.CompletedTask;

    public ValueTask DisposeAsync() => _transacao?.DisposeAsync() ?? ValueTask.CompletedTask;

    /// <summary>
    /// SELECT ... FOR UPDATE na linha do atendimento: outra alteração do mesmo atendimento
    /// espera esta transação terminar e lê o que ela gravou (CARGA-01). Só no Postgres.
    /// </summary>
    public static async Task TravarLinhaAsync(AppDbContext dbContext, long empresaId, long id, CancellationToken cancellationToken)
    {
        if (!dbContext.Database.IsNpgsql()) return;
        await dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT 1 FROM \"Atendimentos\" WHERE \"Id\" = {id} AND \"EmpresaId\" = {empresaId} FOR UPDATE",
            cancellationToken);
    }

    /// <summary>O mesmo, pelo uuid (a sincronização identifica o atendimento assim).</summary>
    public static async Task TravarLinhaAsync(AppDbContext dbContext, long empresaId, Guid uuid, CancellationToken cancellationToken)
    {
        if (!dbContext.Database.IsNpgsql()) return;
        await dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT 1 FROM \"Atendimentos\" WHERE \"Uuid\" = {uuid} AND \"EmpresaId\" = {empresaId} FOR UPDATE",
            cancellationToken);
    }
}
