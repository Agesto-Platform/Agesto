using MicroERP.Api.DTOs;

namespace MicroERP.Api.Services.Interfaces;

public interface IItensAtendimentoService
{
    /// <summary>
    /// Adiciona vários itens ao atendimento numa transação só: uma baixa de estoque por
    /// produto e um recálculo dos totais. Se um item falhar, nenhum é gravado.
    /// </summary>
    Task<ItensAtendimentoResponse> AdicionarAsync(long empresaId, long atendimentoId, IReadOnlyCollection<ItemAtendimentoRequest> itens, CancellationToken cancellationToken);
}
