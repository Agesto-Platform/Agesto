using MicroERP.Api.DTOs;
using MicroERP.Api.Enums;
using MicroERP.Api.Models;
using MicroERP.Api.Repositories.Interfaces;
using MicroERP.Api.Services.Exceptions;
using MicroERP.Api.Services.Interfaces;

namespace MicroERP.Api.Services;

public sealed class ServicoService : IServicoService
{
    private readonly IServicoRepository _servicoRepository;

    public ServicoService(IServicoRepository servicoRepository)
    {
        _servicoRepository = servicoRepository;
    }

    public async Task<PaginaResponse<ServicoResponse>> GetPaginaAsync(long empresaId, PaginacaoQuery paginacao, ServicoFiltroQuery? filtro, CancellationToken cancellationToken)
    {
        var (itens, total) = await _servicoRepository.GetPaginaAsync(
            empresaId, paginacao.PaginaOuPadrao, paginacao.TamanhoOuPadrao, filtro?.Busca, filtro?.Revisado, cancellationToken);
        return new PaginaResponse<ServicoResponse>
        {
            Itens = itens.Select(MapResponse).ToList(),
            Pagina = paginacao.PaginaOuPadrao,
            Tamanho = paginacao.TamanhoOuPadrao,
            Total = total
        };
    }

    public async Task<ServicoResponse> GetByIdAsync(long empresaId, long id, CancellationToken cancellationToken)
    {
        var servico = await _servicoRepository.GetByIdAsync(empresaId, id, false, cancellationToken);
        if (servico is null) throw new NotFoundException("Serviço não encontrado.");
        return MapResponse(servico);
    }

    public async Task<ServicoResponse> CreateAsync(long empresaId, ServicoCreateRequest request, CancellationToken cancellationToken)
    {
        ValidarValores(request.TipoCobranca, request.ValorHora, request.ValorEmpreitada);

        var servico = new Servico
        {
            Uuid = Guid.NewGuid(),
            Descricao = request.Descricao,
            TipoCobranca = request.TipoCobranca,
            ValorHora = request.ValorHora,
            ValorEmpreitada = request.ValorEmpreitada,
            DuracaoMinutos = request.DuracaoMinutos,
            EmpresaId = empresaId,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };


        await _servicoRepository.AddAsync(servico, cancellationToken);
        await _servicoRepository.SaveChangesAsync(cancellationToken);

        return MapResponse(servico);
    }

    public async Task<ServicoResponse> UpdateAsync(long empresaId, long id, ServicoUpdateRequest request, CancellationToken cancellationToken)
    {
        var servico = await _servicoRepository.GetByIdAsync(empresaId, id, true, cancellationToken);
        if (servico is null) throw new NotFoundException("Serviço não encontrado.");
        // Editar exige o mesmo que criar (E2E-12): empreitada sem valor sairia a R$ 0.
        ValidarValores(request.TipoCobranca, request.ValorHora, request.ValorEmpreitada);

        servico.Descricao = request.Descricao;
        servico.TipoCobranca = request.TipoCobranca;
        servico.ValorEmpreitada = request.ValorEmpreitada;
        servico.ValorHora = request.ValorHora;
        servico.DuracaoMinutos = request.DuracaoMinutos;
        // Editar pelo web é o Dono revisando: tira o selo de "criado pelo agente".
        servico.Revisado = true;
        servico.UpdatedAt = DateTime.UtcNow;

        await _servicoRepository.SaveChangesAsync(cancellationToken);

        return MapResponse(servico);
    }

    private static void ValidarValores(TipoCobranca tipo, decimal? valorHora, decimal? valorEmpreitada)
    {
        if (tipo == TipoCobranca.Empreitada && valorEmpreitada is null)
            throw new ArgumentException("Informe o valor da empreitada.");
        if (tipo == TipoCobranca.PorHora && valorHora is null)
            throw new ArgumentException("Informe o valor por hora.");
    }

    public async Task<ServicoResponse> MarcarRevisadoAsync(long empresaId, long id, CancellationToken cancellationToken)
    {
        var servico = await _servicoRepository.GetByIdAsync(empresaId, id, true, cancellationToken);
        if (servico is null) throw new NotFoundException("Serviço não encontrado.");

        servico.Revisado = true;
        servico.UpdatedAt = DateTime.UtcNow;
        await _servicoRepository.SaveChangesAsync(cancellationToken);

        return MapResponse(servico);
    }

    public async Task DeleteAsync(long empresaId, long id, CancellationToken cancellationToken)
    {
        var servico = await _servicoRepository.GetByIdAsync(empresaId, id, true, cancellationToken);
        if (servico is null) throw new NotFoundException("Serviço não encontrado.");

        servico.DeletedAt = DateTime.UtcNow;
        servico.UpdatedAt = DateTime.UtcNow;

        await _servicoRepository.SaveChangesAsync(cancellationToken);
    }

    private static ServicoResponse MapResponse(Servico servico)
    {
        return new ServicoResponse
        {
            Id = servico.Id,
            Uuid = servico.Uuid.ToString(),
            Descricao = servico.Descricao,
            TipoCobranca = servico.TipoCobranca,
            ValorHora = servico.ValorHora,
            ValorEmpreitada = servico.ValorEmpreitada,
            DuracaoMinutos = servico.DuracaoMinutos,
            Revisado = servico.Revisado,
            CriadoPorUsuarioId = servico.CriadoPorUsuarioId,
            CriadoPorNome = servico.CriadoPor?.Nome,
            CreatedAt = servico.CreatedAt,
            UpdatedAt = servico.UpdatedAt
        };
    }
}
