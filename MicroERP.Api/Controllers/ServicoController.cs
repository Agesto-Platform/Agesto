using MicroERP.Api.DTOs;
using MicroERP.Api.Http;
using MicroERP.Api.Services.Exceptions;
using MicroERP.Api.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MicroERP.Api.Authorization;

namespace MicroERP.Api.Controllers;

[ApiController]
[Authorize(Policy = Policies.Dono)]
[Route("api/[controller]")]
public sealed class ServicoController : ApiControllerBase
{
    private readonly IServicoService _servicoService;
    private readonly IServicoSugeridoService _servicoSugeridoService;

    public ServicoController(IServicoService servicoService, IServicoSugeridoService servicoSugeridoService)
    {
        _servicoService = servicoService;
        _servicoSugeridoService = servicoSugeridoService;
    }

    [HttpGet]
    [Documentar("Lista os serviços, por página.", typeof(PaginaResponse<ServicoResponse>))]
    public async Task<ActionResult<ApiResponse>> GetAll([FromQuery] PaginacaoQuery paginacao, [FromQuery] ServicoFiltroQuery filtro, CancellationToken cancellationToken)
    {
        if (!TryGetEmpresaId(out var empresaId))
            return Unauthorized(new ApiResponse { Success = false, Message = "Empresa não identificada no token." });

        // PAG-01 fase 3: a lista é sempre paginada (sem parâmetros, página 1 com 20).
        var pagina = await _servicoService.GetPaginaAsync(empresaId, paginacao, filtro, cancellationToken);
        return Ok(new ApiResponse { Success = true, Message = "Serviços encontrados.", Data = pagina });
    }

    [HttpGet("{id:long}")]
    [Documentar("Um serviço.", typeof(ServicoResponse), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ApiResponse>> GetById(long id, CancellationToken cancellationToken)
    {
        if (!TryGetEmpresaId(out var empresaId))
            return Unauthorized(new ApiResponse { Success = false, Message = "Empresa não identificada no token." });

        try
        {
            var servico = await _servicoService.GetByIdAsync(empresaId, id, cancellationToken);
            return Ok(new ApiResponse { Success = true, Message = "Serviço encontrado.", Data = servico });
        }
        catch (NotFoundException ex)
        {
            return NotFound(new ApiResponse { Success = false, Message = ex.Message });
        }
    }

    [HttpPost]
    [Documentar("Cadastra um serviço.", typeof(ServicoResponse), Status = StatusCodes.Status201Created)]
    public async Task<ActionResult<ApiResponse>> Create([FromBody] ServicoCreateRequest request, CancellationToken cancellationToken)
    {
        if (!TryGetEmpresaId(out var empresaId))
            return Unauthorized(new ApiResponse { Success = false, Message = "Empresa não identificada no token." });

        try
        {
            var servico = await _servicoService.CreateAsync(empresaId, request, cancellationToken);
            return CreatedAtAction(nameof(GetById), new { id = servico.Id }, new ApiResponse
            {
                Success = true,
                Message = "Serviço criado com sucesso.",
                Data = servico
            });
        }
        catch (ArgumentException ex)
        {
            // Falta o valor do tipo de cobrança: erro de quem preencheu, não do servidor (E2E-12).
            return BadRequest(new ApiResponse { Success = false, Message = ex.Message });
        }
    }

    [HttpPut("{id:long}")]
    [Documentar("Atualiza um serviço.", typeof(ServicoResponse), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ApiResponse>> Update(long id, [FromBody] ServicoUpdateRequest request, CancellationToken cancellationToken)
    {
        if (!TryGetEmpresaId(out var empresaId))
            return Unauthorized(new ApiResponse { Success = false, Message = "Empresa não identificada no token." });

        try
        {
            var servico = await _servicoService.UpdateAsync(empresaId, id, request, cancellationToken);
            return Ok(new ApiResponse { Success = true, Message = "Serviço atualizado com sucesso.", Data = servico });
        }
        catch (NotFoundException ex)
        {
            return NotFound(new ApiResponse { Success = false, Message = ex.Message });
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new ApiResponse { Success = false, Message = ex.Message });
        }
    }

    [HttpPost("{id:long}/revisar")]
    [Documentar("Marca o serviço como revisado.", typeof(ServicoResponse), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ApiResponse>> MarcarRevisado(long id, CancellationToken cancellationToken)
    {
        if (!TryGetEmpresaId(out var empresaId))
            return Unauthorized(new ApiResponse { Success = false, Message = "Empresa não identificada no token." });

        try
        {
            var servico = await _servicoService.MarcarRevisadoAsync(empresaId, id, cancellationToken);
            return Ok(new ApiResponse { Success = true, Message = "Serviço revisado.", Data = servico });
        }
        catch (NotFoundException ex)
        {
            return NotFound(new ApiResponse { Success = false, Message = ex.Message });
        }
    }

    [HttpDelete("{id:long}")]
    [Documentar("Exclui um serviço.", StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ApiResponse>> Delete(long id, CancellationToken cancellationToken)
    {
        if (!TryGetEmpresaId(out var empresaId))
            return Unauthorized(new ApiResponse { Success = false, Message = "Empresa não identificada no token." });

        try
        {
            await _servicoService.DeleteAsync(empresaId, id, cancellationToken);
            return Ok(new ApiResponse { Success = true, Message = "Serviço removido com sucesso." });
        }
        catch (NotFoundException ex)
        {
            return NotFound(new ApiResponse { Success = false, Message = ex.Message });
        }
    }

    // ---- Materiais sugeridos (kit) do serviço ----

    [HttpGet("{id:long}/sugeridos")]
    [Documentar("Materiais sugeridos do serviço.", typeof(IReadOnlyList<ServicoSugeridoResponse>), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ApiResponse>> GetSugeridos(long id, CancellationToken cancellationToken)
    {
        if (!TryGetEmpresaId(out var empresaId))
            return Unauthorized(new ApiResponse { Success = false, Message = "Empresa não identificada no token." });

        try
        {
            var sugeridos = await _servicoSugeridoService.GetByServicoAsync(empresaId, id, cancellationToken);
            return Ok(new ApiResponse { Success = true, Message = "Materiais sugeridos encontrados.", Data = sugeridos });
        }
        catch (NotFoundException ex)
        {
            return NotFound(new ApiResponse { Success = false, Message = ex.Message });
        }
    }

    [HttpPut("{id:long}/sugeridos")]
    [Documentar("Troca a lista de materiais sugeridos do serviço.", typeof(IReadOnlyList<ServicoSugeridoResponse>), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ApiResponse>> PutSugeridos(long id, [FromBody] List<ServicoSugeridoRequest> request, CancellationToken cancellationToken)
    {
        if (!TryGetEmpresaId(out var empresaId))
            return Unauthorized(new ApiResponse { Success = false, Message = "Empresa não identificada no token." });

        try
        {
            var sugeridos = await _servicoSugeridoService.ReplaceAsync(empresaId, id, request, cancellationToken);
            return Ok(new ApiResponse { Success = true, Message = "Materiais sugeridos atualizados.", Data = sugeridos });
        }
        catch (NotFoundException ex)
        {
            return NotFound(new ApiResponse { Success = false, Message = ex.Message });
        }
    }
}
