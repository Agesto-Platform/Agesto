using System.ComponentModel.DataAnnotations;

namespace MicroERP.Api.DTOs;

// Vários itens de uma vez no mesmo atendimento: entram todos ou nenhum.
public sealed class ItensAtendimentoCreateRequest
{
    public const int MaxItens = 100;

    [MinLength(1, ErrorMessage = "Informe ao menos um item.")]
    [MaxLength(MaxItens, ErrorMessage = "Envie no máximo 100 itens por vez.")]
    public List<ItemAtendimentoRequest> Itens { get; set; } = new();
}

// Produto do catálogo (ProdutoId), serviço (ServicoId) ou avulso (os dois nulos + Descricao).
public sealed class ItemAtendimentoRequest
{
    [Range(1, long.MaxValue, ErrorMessage = "Produto inválido.")]
    public long? ProdutoId { get; set; }

    [Range(1, long.MaxValue, ErrorMessage = "Serviço inválido.")]
    public long? ServicoId { get; set; }

    [MaxLength(200, ErrorMessage = "Descrição deve ter no máximo 200 caracteres.")]
    public string? Descricao { get; set; }

    // Opcional: sem ele, vale o preço do catálogo (DEC-23).
    [Range(0, 999999.99, ErrorMessage = "Valor unitário inválido.")]
    public decimal? PrecoUnitario { get; set; }

    // Só existe em produto e avulso; item de serviço não guarda custo (DEC-19).
    [Range(0, 999999.99, ErrorMessage = "Custo inválido.")]
    public decimal? Custo { get; set; }

    [Range(1, 9999, ErrorMessage = "Quantidade inválida.")]
    public int Quantidade { get; set; }
}
