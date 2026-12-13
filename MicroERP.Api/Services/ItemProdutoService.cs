using MicroERP.Api.DTOs;
using MicroERP.Api.Enums;
using MicroERP.Api.Models;
using MicroERP.Api.Repositories.Interfaces;
using MicroERP.Api.Services.Interfaces;
using MicroERP.Api.Services.Exceptions;

namespace MicroERP.Api.Services;

public sealed class ItemProdutoService : IItemProdutoService
{
    private readonly IItemProdutoRepository _itemProdutoRepository;
    private readonly IAtendimentoRepository _atendimentoRepository;
    private readonly IProdutoRepository _produtoRepository;
    private readonly IItemServicoRepository _itemServicoRepository;
    private readonly IConfiguracaoRepository _configuracaoRepository;

    public ItemProdutoService(
        IItemProdutoRepository itemProdutoRepository,
        IAtendimentoRepository atendimentoRepository,
        IProdutoRepository produtoRepository,
        IItemServicoRepository itemServicoRepository,
        IConfiguracaoRepository configuracaoRepository)
    {
        _itemProdutoRepository = itemProdutoRepository;
        _atendimentoRepository = atendimentoRepository;
        _produtoRepository = produtoRepository;
        _itemServicoRepository = itemServicoRepository;
        _configuracaoRepository = configuracaoRepository;
    }

    // Se a empresa controla estoque (default seguro: sim). Quando false, itens
    // de catalogo nao baixam/devolvem estoque nem validam saldo (DEC-parametrizacao).
    private async Task<bool> ControlaEstoqueAsync(long empresaId, CancellationToken cancellationToken)
    {
        var config = await _configuracaoRepository.GetByEmpresaAsync(empresaId, false, cancellationToken);
        return config?.ControlaEstoque ?? true;
    }

    public async Task<IReadOnlyList<ItemProdutoResponse>> GetAllByAtendimentoAsync(long empresaId, long atendimentoId, CancellationToken cancellationToken)
    {
        var itens = await _itemProdutoRepository.GetAllByAtendimentoAsync(empresaId, atendimentoId, cancellationToken);
        return itens.Select(MapResponse).ToList();
    }

    public async Task<ItemProdutoResponse> GetByIdAsync(long empresaId, long id, CancellationToken cancellationToken)
    {
        var item = await _itemProdutoRepository.GetByIdAsync(empresaId, id, false, cancellationToken);
        if (item is null) throw new NotFoundException("Item de produto não encontrado.");
        return MapResponse(item);
    }

    public async Task<ItemProdutoResponse> CreateAsync(long empresaId, ItemProdutoCreateRequest request, CancellationToken cancellationToken)
    {
        // CARGA-01: segura o atendimento até o fim, para a sincronização não gravar no meio.
        await using var trava = await _atendimentoRepository.TravarParaAlteracaoAsync(empresaId, request.AtendimentoId, cancellationToken);
        var atendimento = await _atendimentoRepository.GetByIdAsync(empresaId, request.AtendimentoId, true, cancellationToken);
        if (atendimento is null) throw new NotFoundException("Atendimento não encontrado.");

        decimal precoUnitario;
        string? descricao;
        string? produtoNome = null;
        var baixouEstoque = false;

        if (request.ProdutoId.HasValue)
        {
            // Item de catalogo: baixa estoque; catalogo sugere o valor (editavel).
            // Atendimento cancelado nao consome estoque (E2E-04).
            var produto = await _produtoRepository.GetByIdAsync(empresaId, request.ProdutoId.Value, true, cancellationToken);
            if (produto is null) throw new NotFoundException("Produto não encontrado.");

            if (atendimento.Status != StatusAtendimento.Cancelado && await ControlaEstoqueAsync(empresaId, cancellationToken))
            {
                if (produto.QuantidadeEstoque < request.Quantidade)
                {
                    throw new EstoqueInsuficienteException(produto.Nome);
                }

                produto.QuantidadeEstoque -= request.Quantidade;
                produto.UpdatedAt = DateTime.UtcNow;
                baixouEstoque = true;
            }

            precoUnitario = request.PrecoUnitario ?? produto.Preco;
            descricao = string.IsNullOrWhiteSpace(request.Descricao) ? produto.Nome : request.Descricao;
            produtoNome = produto.Nome;
        }
        else
        {
            // Item avulso (ex: material comprado na loja): nao baixa estoque, exige descricao.
            if (string.IsNullOrWhiteSpace(request.Descricao))
                throw new ArgumentException("Descrição obrigatória para item avulso.");

            precoUnitario = request.PrecoUnitario ?? 0m;
            descricao = request.Descricao;
        }

        var item = new ItemProduto
        {
            Uuid = Guid.NewGuid(),
            AtendimentoId = request.AtendimentoId,
            ProdutoId = request.ProdutoId,
            EstoqueBaixado = baixouEstoque,
            Descricao = descricao,
            Custo = request.Custo,
            Quantidade = request.Quantidade,
            PrecoUnitario = precoUnitario,
            Subtotal = request.Quantidade * precoUnitario,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };

        await _itemProdutoRepository.AddAsync(item, cancellationToken);
        await _itemProdutoRepository.SaveChangesAsync(cancellationToken);

        await RecalculateTotalAsync(atendimento, cancellationToken);
        await trava.ConfirmarAsync(cancellationToken);

        return MapResponse(item, produtoNome);
    }

    public async Task<ItemProdutoResponse> UpdateAsync(long empresaId, long id, ItemProdutoUpdateRequest request, CancellationToken cancellationToken)
    {
        var item = await _itemProdutoRepository.GetByIdAsync(empresaId, id, true, cancellationToken);
        if (item is null) throw new NotFoundException("Item de produto não encontrado.");

        // CARGA-01: segura o atendimento até o fim, para a sincronização não gravar no meio.
        await using var trava = await _atendimentoRepository.TravarParaAlteracaoAsync(empresaId, item.AtendimentoId, cancellationToken);
        // Relê o item depois da trava: um cancelamento no meio pode ter devolvido o estoque dele.
        await _itemProdutoRepository.RecarregarAsync(item, cancellationToken);

        // Ajusta o estoque so de quem baixou ao ser lancado (E2E-03): a chave de
        // estoque do momento nao decide, para nao criar nem sumir unidades.
        if (item.EstoqueBaixado && item.ProdutoId.HasValue)
        {
            var produto = await _produtoRepository.GetByIdAsync(empresaId, item.ProdutoId.Value, true, cancellationToken);
            if (produto is null) throw new NotFoundException("Produto não encontrado.");

            var diferenca = request.Quantidade - item.Quantidade;
            if (diferenca > 0 && produto.QuantidadeEstoque < diferenca)
            {
                throw new EstoqueInsuficienteException(produto.Nome);
            }

            produto.QuantidadeEstoque -= diferenca;
            produto.UpdatedAt = DateTime.UtcNow;
        }

        // Valor editavel (DEC-23): sobrescreve se informado, senao mantem o snapshot atual.
        var precoUnitario = request.PrecoUnitario ?? item.PrecoUnitario;

        item.Quantidade = request.Quantidade;
        item.PrecoUnitario = precoUnitario;
        item.Subtotal = request.Quantidade * precoUnitario;
        if (request.Custo.HasValue) item.Custo = request.Custo;
        if (!string.IsNullOrWhiteSpace(request.Descricao)) item.Descricao = request.Descricao;
        item.UpdatedAt = DateTime.UtcNow;

        await _itemProdutoRepository.SaveChangesAsync(cancellationToken);

        var atendimento = await _atendimentoRepository.GetByIdAsync(empresaId, item.AtendimentoId, true, cancellationToken);
        if (atendimento is not null)
        {
            await RecalculateTotalAsync(atendimento, cancellationToken);
        }

        await trava.ConfirmarAsync(cancellationToken);

        return MapResponse(item);
    }

    public async Task DeleteAsync(long empresaId, long id, CancellationToken cancellationToken)
    {
        var item = await _itemProdutoRepository.GetByIdAsync(empresaId, id, true, cancellationToken);
        if (item is null) throw new NotFoundException("Item de produto não encontrado.");

        // CARGA-01: segura o atendimento até o fim, para a sincronização não gravar no meio.
        await using var trava = await _atendimentoRepository.TravarParaAlteracaoAsync(empresaId, item.AtendimentoId, cancellationToken);
        // Relê o item depois da trava: um cancelamento no meio pode ter devolvido o estoque dele.
        await _itemProdutoRepository.RecarregarAsync(item, cancellationToken);

        // Devolve so o que este item baixou (E2E-03): avulso, lancado com a chave
        // desligada ou em atendimento cancelado nao movimentou estoque.
        if (item.EstoqueBaixado && item.ProdutoId.HasValue)
        {
            var produto = await _produtoRepository.GetByIdAsync(empresaId, item.ProdutoId.Value, true, cancellationToken);
            if (produto is not null)
            {
                produto.QuantidadeEstoque += item.Quantidade;
                produto.UpdatedAt = DateTime.UtcNow;
            }
            item.EstoqueBaixado = false;
        }

        item.DeletedAt = DateTime.UtcNow;
        item.UpdatedAt = DateTime.UtcNow;

        await _itemProdutoRepository.SaveChangesAsync(cancellationToken);

        var atendimento = await _atendimentoRepository.GetByIdAsync(empresaId, item.AtendimentoId, true, cancellationToken);
        if (atendimento is not null)
        {
            await RecalculateTotalAsync(atendimento, cancellationToken);
        }

        await trava.ConfirmarAsync(cancellationToken);
    }

    private async Task RecalculateTotalAsync(Atendimento atendimento, CancellationToken cancellationToken)
    {
        var totalProdutos = await _itemProdutoRepository.SumSubtotalByAtendimentoAsync(atendimento.Id, cancellationToken);
        var totalServicos = await _itemServicoRepository.SumSubtotalByAtendimentoAsync(atendimento.Id, cancellationToken);

        atendimento.ValorTotal = totalProdutos + totalServicos;
        // Custo so existe em itens de produto (material); custo de servico entra como avulso (DEC-19).
        atendimento.CustoTotal = await _itemProdutoRepository.SumCustoByAtendimentoAsync(atendimento.Id, cancellationToken);
        atendimento.UpdatedAt = DateTime.UtcNow;

        await _atendimentoRepository.SaveChangesAsync(cancellationToken);
    }

    // produtoNome: o já carregado pela operação; senão o que veio junto na consulta do item.
    private static ItemProdutoResponse MapResponse(ItemProduto item) => MapResponse(item, item.Produto?.Nome);

    private static ItemProdutoResponse MapResponse(ItemProduto item, string? produtoNome)
    {
        return new ItemProdutoResponse
        {
            Id = item.Id,
            Uuid = item.Uuid.ToString(),
            Quantidade = item.Quantidade,
            PrecoUnitario = item.PrecoUnitario,
            Subtotal = item.Subtotal,
            Custo = item.Custo,
            Descricao = item.Descricao,
            AtendimentoId = item.AtendimentoId,
            ProdutoId = item.ProdutoId,
            ProdutoNome = item.ProdutoId.HasValue ? produtoNome : null,
            CreatedAt = item.CreatedAt,
            UpdatedAt = item.UpdatedAt
        };
    }
}