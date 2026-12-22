using MicroERP.Api.Data;
using MicroERP.Api.DTOs;
using MicroERP.Api.Enums;
using MicroERP.Api.Models;

namespace MicroERP.Api.Repositories.Interfaces;

public interface IAtendimentoRepository
{
    Task<(int Quantidade, decimal Valor)> ContarAReceberAsync(long empresaId, CancellationToken cancellationToken);
    Task<(List<Atendimento> Itens, int Total)> GetPaginaAsync(long empresaId, int pagina, int tamanho,
        string? busca, StatusAtendimento? status, long? clienteId, bool porRegistro, CancellationToken cancellationToken, string? recebimento = null);
    Task<Dictionary<StatusAtendimento, int>> ContarPorStatusAsync(long empresaId, CancellationToken cancellationToken);
    Task<Dictionary<long, string?>> GetResumosAsync(long empresaId, IReadOnlyCollection<long> ids, CancellationToken cancellationToken);
    // Agenda, pendentes e histórico trazem só os campos que a agenda mostra (não servem para gravar).
    Task<List<Atendimento>> GetAgendaAsync(long empresaId, DateTime de, DateTime ate, long? usuarioId, bool historico, CancellationToken cancellationToken);
    Task<List<Atendimento>> GetPendentesAgendadosAsync(long empresaId, DateTime? de, DateTime ate, long? usuarioId, int limite, CancellationToken cancellationToken);
    Task<ProximoAtendimentoResponse?> GetProximoAsync(long empresaId, DateTime aPartirDe, CancellationToken cancellationToken);
    Task<int> ContarPendentesAgendadosAsync(long empresaId, DateTime? de, DateTime ate, long? usuarioId, CancellationToken cancellationToken);
    // Histórico do app: pela data agendada ou, sem ela, pela de registro; mais recentes primeiro.
    Task<List<Atendimento>> GetHistoricoAsync(long empresaId, DateTime de, DateTime ate, long? usuarioId, int limite, CancellationToken cancellationToken);
    Task<Atendimento?> GetByIdAsync(long empresaId, long id, bool track, CancellationToken cancellationToken);
    /// <summary>
    /// Abre uma transação e segura a linha do atendimento até confirmar ou descartar (CARGA-01).
    /// Chame antes de ler o atendimento que vai ser alterado.
    /// </summary>
    Task<TravaAtendimento> TravarParaAlteracaoAsync(long empresaId, long id, CancellationToken cancellationToken);
    Task AddAsync(Atendimento atendimento, CancellationToken cancellationToken);
    Task SaveChangesAsync(CancellationToken cancellationToken);
}