using Microsoft.EntityFrameworkCore.Storage;
using MicroERP.Api.DTOs;
using MicroERP.Api.Models;

namespace MicroERP.Api.Repositories.Interfaces;

/// <summary>Dono de um uuid já gravado, de qualquer empresa: só para detectar colisão na Descarga.</summary>
public sealed record UuidGravado(long Id, long EmpresaId, DateTime? DeletedAt);

/// <summary>
/// Consultas da sincronização (COD-01, DEC-10): a Carga do app e as checagens da
/// Descarga. Tudo filtra a empresa, menos a procura de uuid, que precisa ver as
/// outras empresas para recusar um uuid que já é delas (e devolve só ids).
/// </summary>
public interface ISyncRepository
{
    Task<List<ClienteResponse>> ClientesDesdeAsync(long empresaId, DateTime desde, CancellationToken cancellationToken);
    Task<List<ProdutoResponse>> ProdutosDesdeAsync(long empresaId, DateTime desde, CancellationToken cancellationToken);
    Task<List<ServicoResponse>> ServicosDesdeAsync(long empresaId, DateTime desde, CancellationToken cancellationToken);
    Task<List<Orcamento>> OrcamentosDesdeAsync(long empresaId, DateTime desde, CancellationToken cancellationToken);
    Task<RotulosItensOrcamento> RotulosAsync(long empresaId, IEnumerable<ItemOrcamento> itens, CancellationToken cancellationToken);
    Task<List<SyncSugeridoResponse>> SugeridosAsync(long empresaId, CancellationToken cancellationToken);
    Task<ConfiguracaoResponse?> ConfiguracaoResponseAsync(long empresaId, CancellationToken cancellationToken);
    Task<SyncRemovidosResponse> RemovidosDesdeAsync(long empresaId, DateTime desde, CancellationToken cancellationToken);

    Task<Configuracao?> ConfiguracaoAsync(long empresaId, CancellationToken cancellationToken);
    Task<UuidGravado?> ClientePorUuidAsync(Guid uuid, CancellationToken cancellationToken);
    Task<UuidGravado?> ServicoPorUuidAsync(Guid uuid, CancellationToken cancellationToken);
    Task<long?> EmpresaDoAtendimentoAsync(Guid uuid, CancellationToken cancellationToken);
    Task<long?> ClienteIdAsync(long empresaId, Guid uuid, CancellationToken cancellationToken);
    Task<long?> ServicoIdAsync(long empresaId, Guid uuid, CancellationToken cancellationToken);
    /// <summary>Trava a linha (CARGA-01) e traz o atendimento com os itens, rastreado.</summary>
    Task<Atendimento?> AtendimentoParaConcluirAsync(long empresaId, Guid uuid, CancellationToken cancellationToken);

    Task<IDbContextTransaction> BeginTransactionAsync(CancellationToken cancellationToken);
    Task SaveChangesAsync(CancellationToken cancellationToken);
    /// <summary>Esquece o que foi carregado ou alterado (depois de desfazer uma transação).</summary>
    void LimparRastreamento();
}
