using MicroERP.Api.Models;
using MicroERP.Api.Repositories.Interfaces;
using MicroERP.Api.Services.Exceptions;

namespace MicroERP.Api.Services;

// Baixa e devolução do estoque dos itens de produto de um atendimento, guiadas pela
// marca EstoqueBaixado de cada item. Usado ao cancelar, ao sair de Cancelado e na
// conclusão vinda do app. Só mexe nas entidades rastreadas; quem chama salva.
internal static class EstoqueDosItens
{
    public static async Task DevolverAsync(IEnumerable<ItemProduto> itens, long empresaId,
        IProdutoRepository produtoRepository, CancellationToken cancellationToken)
    {
        foreach (var item in itens.Where(i => i.EstoqueBaixado && i.ProdutoId.HasValue && i.DeletedAt == null))
        {
            var produto = await produtoRepository.GetByIdAsync(empresaId, item.ProdutoId!.Value, true, cancellationToken);
            if (produto is not null)
            {
                produto.QuantidadeEstoque += item.Quantidade;
                produto.UpdatedAt = DateTime.UtcNow;
            }
            item.EstoqueBaixado = false;
        }
    }

    // Tudo ou nada: confere o saldo de cada produto (somando as linhas) antes de baixar.
    public static async Task BaixarAsync(IEnumerable<ItemProduto> itens, long empresaId,
        IProdutoRepository produtoRepository, CancellationToken cancellationToken)
    {
        var pendentes = Pendentes(itens);
        var produtos = new Dictionary<long, Produto>();
        foreach (var produtoId in pendentes.Select(i => i.ProdutoId!.Value).Distinct())
        {
            var produto = await produtoRepository.GetByIdAsync(empresaId, produtoId, true, cancellationToken);
            if (produto is not null) produtos[produto.Id] = produto; // excluído: não há o que baixar
        }

        Baixar(pendentes, produtos);
    }

    // O mesmo, com os produtos (rastreados) já carregados por quem chama.
    public static void Baixar(IEnumerable<ItemProduto> itens, IReadOnlyDictionary<long, Produto> produtos)
    {
        var pendentes = Pendentes(itens).Where(i => produtos.ContainsKey(i.ProdutoId!.Value)).ToList();
        foreach (var grupo in pendentes.GroupBy(i => i.ProdutoId!.Value))
        {
            var produto = produtos[grupo.Key];
            if (produto.QuantidadeEstoque < grupo.Sum(i => i.Quantidade))
                throw new EstoqueInsuficienteException(produto.Nome);
        }

        foreach (var item in pendentes)
        {
            var produto = produtos[item.ProdutoId!.Value];
            produto.QuantidadeEstoque -= item.Quantidade;
            produto.UpdatedAt = DateTime.UtcNow;
            item.EstoqueBaixado = true;
        }
    }

    private static List<ItemProduto> Pendentes(IEnumerable<ItemProduto> itens) =>
        itens.Where(i => !i.EstoqueBaixado && i.ProdutoId.HasValue && i.DeletedAt == null).ToList();
}
