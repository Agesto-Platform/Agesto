using MicroERP.Api.DTOs;
using MicroERP.Api.Enums;
using MicroERP.Api.Models;
using MicroERP.Api.Repositories.Interfaces;
using MicroERP.Api.Services.Exceptions;
using MicroERP.Api.Services.Interfaces;

namespace MicroERP.Api.Services;

public sealed class ItensAtendimentoService : IItensAtendimentoService
{
    private readonly IAtendimentoRepository _atendimentoRepository;
    private readonly IItemProdutoRepository _itemProdutoRepository;
    private readonly IItemServicoRepository _itemServicoRepository;
    private readonly IProdutoRepository _produtoRepository;
    private readonly IServicoRepository _servicoRepository;
    private readonly IConfiguracaoRepository _configuracaoRepository;

    public ItensAtendimentoService(
        IAtendimentoRepository atendimentoRepository,
        IItemProdutoRepository itemProdutoRepository,
        IItemServicoRepository itemServicoRepository,
        IProdutoRepository produtoRepository,
        IServicoRepository servicoRepository,
        IConfiguracaoRepository configuracaoRepository)
    {
        _atendimentoRepository = atendimentoRepository;
        _itemProdutoRepository = itemProdutoRepository;
        _itemServicoRepository = itemServicoRepository;
        _produtoRepository = produtoRepository;
        _servicoRepository = servicoRepository;
        _configuracaoRepository = configuracaoRepository;
    }

    public async Task<ItensAtendimentoResponse> AdicionarAsync(long empresaId, long atendimentoId, IReadOnlyCollection<ItemAtendimentoRequest> itens, CancellationToken cancellationToken)
    {
        if (itens.Any(i => i.ProdutoId.HasValue && i.ServicoId.HasValue))
            throw new ArgumentException("Item não pode ter produto e serviço ao mesmo tempo.");

        // CARGA-01: segura o atendimento até o fim, para a sincronização não gravar no meio.
        await using var trava = await _atendimentoRepository.TravarParaAlteracaoAsync(empresaId, atendimentoId, cancellationToken);
        var atendimento = await _atendimentoRepository.GetByIdAsync(empresaId, atendimentoId, true, cancellationToken)
            ?? throw new NotFoundException("Atendimento não encontrado.");

        var produtoIds = itens.Where(i => i.ProdutoId.HasValue).Select(i => i.ProdutoId!.Value).Distinct().ToList();
        var servicoIds = itens.Where(i => i.ServicoId.HasValue).Select(i => i.ServicoId!.Value).Distinct().ToList();
        var produtos = produtoIds.Count == 0
            ? []
            : (await _produtoRepository.GetPorIdsAsync(empresaId, produtoIds, true, cancellationToken)).ToDictionary(p => p.Id);
        var servicos = servicoIds.Count == 0
            ? []
            : (await _servicoRepository.GetPorIdsAsync(empresaId, servicoIds, cancellationToken)).ToDictionary(s => s.Id);
        if (produtos.Count < produtoIds.Count) throw new NotFoundException("Produto não encontrado.");
        if (servicos.Count < servicoIds.Count) throw new NotFoundException("Serviço não encontrado.");

        var novosServicos = itens.Where(i => i.ServicoId.HasValue)
            .Select(i => ItemServicoService.NovoItem(atendimentoId, servicos[i.ServicoId!.Value], i.PrecoUnitario, i.Quantidade))
            .ToList();
        var novosProdutos = itens.Where(i => !i.ServicoId.HasValue)
            .Select(i => ItemProdutoService.NovoItem(atendimentoId, i.ProdutoId is { } id ? produtos[id] : null,
                i.Descricao, i.PrecoUnitario, i.Custo, i.Quantidade))
            .ToList();

        // Atendimento cancelado nao consome estoque (E2E-04).
        if (produtos.Count > 0 && atendimento.Status != StatusAtendimento.Cancelado)
        {
            var config = await _configuracaoRepository.GetByEmpresaAsync(empresaId, false, cancellationToken);
            if (config?.ControlaEstoque ?? true) EstoqueDosItens.Baixar(novosProdutos, produtos);
        }

        // Com a linha do atendimento travada, os itens já gravados não mudam até o fim:
        // dá para somar antes e gravar itens, estoque e totais de uma vez.
        var (subtotalProdutos, custo) = await _itemProdutoRepository.SomarPorAtendimentoAsync(atendimentoId, cancellationToken);
        var subtotalServicos = await _itemServicoRepository.SumSubtotalByAtendimentoAsync(atendimentoId, cancellationToken);
        atendimento.ValorTotal = subtotalProdutos + subtotalServicos
            + novosProdutos.Sum(i => i.Subtotal) + novosServicos.Sum(i => i.Subtotal);
        atendimento.CustoTotal = custo + novosProdutos.Sum(i => i.Custo ?? 0m);
        atendimento.UpdatedAt = DateTime.UtcNow;

        foreach (var item in novosServicos) await _itemServicoRepository.AddAsync(item, cancellationToken);
        foreach (var item in novosProdutos) await _itemProdutoRepository.AddAsync(item, cancellationToken);
        await _atendimentoRepository.SaveChangesAsync(cancellationToken);
        await trava.ConfirmarAsync(cancellationToken);

        return new ItensAtendimentoResponse
        {
            ValorTotal = atendimento.ValorTotal,
            CustoTotal = atendimento.CustoTotal,
            Produtos = novosProdutos
                .Select(i => ItemProdutoService.MapResponse(i, i.ProdutoId is { } id ? produtos[id].Nome : null)).ToList(),
            Servicos = novosServicos.Select(i => ItemServicoService.MapResponse(i, servicos[i.ServicoId])).ToList()
        };
    }
}
