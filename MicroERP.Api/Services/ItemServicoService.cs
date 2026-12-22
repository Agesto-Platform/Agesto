using MicroERP.Api.DTOs;
using MicroERP.Api.Enums;
using MicroERP.Api.Models;
using MicroERP.Api.Repositories.Interfaces;
using MicroERP.Api.Services.Exceptions;
using MicroERP.Api.Services.Interfaces;

namespace MicroERP.Api.Services;

public sealed class ItemServicoService : IItemServicoService
{
    private readonly IItemServicoRepository _itemServicoRepository;
    private readonly IAtendimentoRepository _atendimentoRepository;
    private readonly IServicoRepository _servicoRepository;
    private readonly IItemProdutoRepository _itemProdutoRepository;

    public ItemServicoService(
        IItemServicoRepository itemServicoRepository,
        IAtendimentoRepository atendimentoRepository,
        IServicoRepository servicoRepository,
        IItemProdutoRepository itemProdutoRepository)
    {
        _itemServicoRepository = itemServicoRepository;
        _atendimentoRepository = atendimentoRepository;
        _servicoRepository = servicoRepository;
        _itemProdutoRepository = itemProdutoRepository;
    }

    public async Task<IReadOnlyList<ItemServicoResponse>> GetAllByAtendimentoAsync(long empresaId, long atendimentoId, CancellationToken cancellationToken)
    {
        var itens = await _itemServicoRepository.GetAllByAtendimentoAsync(empresaId, atendimentoId, cancellationToken);
        return itens.Select(MapResponse).ToList();
    }

    public async Task<ItemServicoResponse> GetByIdAsync(long empresaId, long id, CancellationToken cancellationToken)
    {
        var item = await _itemServicoRepository.GetByIdAsync(empresaId, id, false, cancellationToken);
        if (item is null) throw new NotFoundException("Item de serviço não encontrado.");
        return MapResponse(item);
    }

    public async Task<ItemServicoResponse> CreateAsync(long empresaId, ItemServicoCreateRequest request, CancellationToken cancellationToken)
    {
        // CARGA-01: segura o atendimento até o fim, para a sincronização não gravar no meio.
        await using var trava = await _atendimentoRepository.TravarParaAlteracaoAsync(empresaId, request.AtendimentoId, cancellationToken);
        var atendimento = await _atendimentoRepository.GetByIdAsync(empresaId, request.AtendimentoId, true, cancellationToken);
        if (atendimento is null) throw new NotFoundException("Atendimento não encontrado.");

        var servico = await _servicoRepository.GetByIdAsync(empresaId, request.ServicoId, false, cancellationToken);
        if (servico is null) throw new NotFoundException("Serviço não encontrado.");

        var item = NovoItem(request.AtendimentoId, servico, request.PrecoUnitario, request.Quantidade);

        await _itemServicoRepository.AddAsync(item, cancellationToken);
        await _itemServicoRepository.SaveChangesAsync(cancellationToken);

        await RecalculateTotalAsync(atendimento, cancellationToken);
        await trava.ConfirmarAsync(cancellationToken);

        return MapResponse(item, servico);
    }

    internal static ItemServico NovoItem(long atendimentoId, Servico servico, decimal? precoUnitario, int quantidade)
    {
        // Valor editavel (DEC-23): o catalogo sugere o valor; o prestador pode sobrescrever.
        var preco = precoUnitario ?? DefaultValorCatalogo(servico);
        return new ItemServico
        {
            Uuid = Guid.NewGuid(),
            AtendimentoId = atendimentoId,
            ServicoId = servico.Id,
            Quantidade = quantidade,
            PrecoUnitario = preco,
            TipoCobranca = servico.TipoCobranca,
            // Empreitada nao multiplica por quantidade (DEC-04).
            Subtotal = servico.TipoCobranca == TipoCobranca.Empreitada ? preco : quantidade * preco,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
    }

    public async Task<ItemServicoResponse> UpdateAsync(long empresaId, long id, ItemServicoUpdateRequest request, CancellationToken cancellationToken)
    {
        var item = await _itemServicoRepository.GetByIdAsync(empresaId, id, true, cancellationToken);
        if (item is null) throw new NotFoundException("Item de serviço não encontrado.");

        // CARGA-01: segura o atendimento até o fim, para a sincronização não gravar no meio.
        await using var trava = await _atendimentoRepository.TravarParaAlteracaoAsync(empresaId, item.AtendimentoId, cancellationToken);

        var servico = await _servicoRepository.GetByIdAsync(empresaId, item.ServicoId, false, cancellationToken);
        if (servico is null) throw new NotFoundException("Serviço não encontrado.");

        // Valor editavel (DEC-23): sobrescreve se informado, senao mantem o snapshot atual.
        var precoUnitario = request.PrecoUnitario ?? item.PrecoUnitario;
        item.Quantidade = request.Quantidade;
        item.PrecoUnitario = precoUnitario;
        // Regra do tipo da época do lançamento, não a do catálogo de hoje (E2E-12).
        item.Subtotal = item.TipoCobranca == TipoCobranca.Empreitada
            ? precoUnitario
            : item.Quantidade * precoUnitario;
        item.UpdatedAt = DateTime.UtcNow;

        await _itemServicoRepository.SaveChangesAsync(cancellationToken);

        var atendimento = await _atendimentoRepository.GetByIdAsync(empresaId, item.AtendimentoId, true, cancellationToken);
        if (atendimento is not null)
        {
            await RecalculateTotalAsync(atendimento, cancellationToken);
        }

        await trava.ConfirmarAsync(cancellationToken);

        return MapResponse(item, servico);
    }

    public async Task DeleteAsync(long empresaId, long id, CancellationToken cancellationToken)
    {
        var item = await _itemServicoRepository.GetByIdAsync(empresaId, id, true, cancellationToken);
        if (item is null) throw new NotFoundException("Item de serviço não encontrado.");

        // CARGA-01: segura o atendimento até o fim, para a sincronização não gravar no meio.
        await using var trava = await _atendimentoRepository.TravarParaAlteracaoAsync(empresaId, item.AtendimentoId, cancellationToken);

        item.DeletedAt = DateTime.UtcNow;
        item.UpdatedAt = DateTime.UtcNow;

        await _itemServicoRepository.SaveChangesAsync(cancellationToken);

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

    private static decimal DefaultValorCatalogo(Servico servico) =>
        servico.TipoCobranca == TipoCobranca.Empreitada
            ? servico.ValorEmpreitada ?? 0m
            : servico.ValorHora ?? 0m;

    // servico: o já carregado pela operação; senão o que veio junto na consulta do item.
    private static ItemServicoResponse MapResponse(ItemServico item) => MapResponse(item, item.Servico);

    internal static ItemServicoResponse MapResponse(ItemServico item, Servico? servico)
    {
        return new ItemServicoResponse
        {
            Id = item.Id,
            Uuid = item.Uuid.ToString(),
            Quantidade = item.Quantidade,
            PrecoUnitario = item.PrecoUnitario,
            Subtotal = item.Subtotal,
            AtendimentoId = item.AtendimentoId,
            ServicoId = item.ServicoId,
            ServicoDescricao = servico?.Descricao,
            TipoCobranca = item.TipoCobranca,
            CreatedAt = item.CreatedAt,
            UpdatedAt = item.UpdatedAt
        };
    }
}