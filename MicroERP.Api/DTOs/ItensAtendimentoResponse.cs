namespace MicroERP.Api.DTOs;

// Os itens criados e os totais do atendimento já recalculados.
public sealed class ItensAtendimentoResponse
{
    public decimal ValorTotal { get; set; }
    public decimal CustoTotal { get; set; }
    public IReadOnlyList<ItemProdutoResponse> Produtos { get; set; } = [];
    public IReadOnlyList<ItemServicoResponse> Servicos { get; set; } = [];
}
