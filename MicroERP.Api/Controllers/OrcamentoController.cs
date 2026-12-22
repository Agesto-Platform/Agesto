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
public sealed class OrcamentoController : ApiControllerBase
{
    private readonly IOrcamentoService _orcamentoService;

    public OrcamentoController(IOrcamentoService orcamentoService)
    {
        _orcamentoService = orcamentoService;
    }

    [HttpGet]
    [Documentar("Lista os orçamentos, por página.", typeof(PaginaResponse<OrcamentoResponse>))]
    public async Task<ActionResult<ApiResponse>> GetAll([FromQuery] PaginacaoQuery paginacao, [FromQuery] OrcamentoFiltroQuery filtro, CancellationToken cancellationToken)
    {
        if (!TryGetEmpresaId(out var empresaId))
            return Unauthorized(new ApiResponse { Success = false, Message = "Empresa não identificada no token." });

        // PAG-01 fase 3: a lista é sempre paginada (sem parâmetros, página 1 com 20).
        var pagina = await _orcamentoService.GetPaginaAsync(empresaId, paginacao, filtro, cancellationToken);
        return Ok(new ApiResponse { Success = true, Message = "Orçamentos encontrados.", Data = pagina });
    }

    // PAG-01: card de funil da tela de Orçamentos (quantidade e valor por status).
    [HttpGet("resumo")]
    [Documentar("Quantidade e valor dos orçamentos por status.", typeof(IReadOnlyList<OrcamentoResumoResponse>))]
    public async Task<ActionResult<ApiResponse>> Resumo(CancellationToken cancellationToken)
    {
        if (!TryGetEmpresaId(out var empresaId))
            return Unauthorized(new ApiResponse { Success = false, Message = "Empresa não identificada no token." });

        var resumo = await _orcamentoService.ResumirPorStatusAsync(empresaId, cancellationToken);
        return Ok(new ApiResponse { Success = true, Message = "Resumo encontrado.", Data = resumo });
    }

    [HttpGet("{id:long}")]
    [Documentar("Um orçamento, com os itens.", typeof(OrcamentoResponse), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ApiResponse>> GetById(long id, CancellationToken cancellationToken)
    {
        if (!TryGetEmpresaId(out var empresaId))
            return Unauthorized(new ApiResponse { Success = false, Message = "Empresa não identificada no token." });

        try
        {
            var orcamento = await _orcamentoService.GetByIdAsync(empresaId, id, cancellationToken);
            return Ok(new ApiResponse { Success = true, Message = "Orçamento encontrado.", Data = orcamento });
        }
        catch (NotFoundException ex)
        {
            return NotFound(new ApiResponse { Success = false, Message = ex.Message });
        }
    }

    [HttpPost]
    [Documentar("Cria um orçamento.", typeof(OrcamentoResponse), StatusCodes.Status404NotFound, Status = StatusCodes.Status201Created)]
    public async Task<ActionResult<ApiResponse>> Create([FromBody] OrcamentoCreateRequest request, CancellationToken cancellationToken)
    {
        if (!TryGetEmpresaId(out var empresaId) || !TryGetUsuarioId(out var usuarioId))
            return Unauthorized(new ApiResponse { Success = false, Message = "Token inválido." });

        try
        {
            var orcamento = await _orcamentoService.CreateAsync(empresaId, usuarioId, request, cancellationToken);
            return CreatedAtAction(nameof(GetById), new { id = orcamento.Id }, new ApiResponse
            {
                Success = true,
                Message = "Orçamento criado com sucesso.",
                Data = orcamento
            });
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

    [HttpPut("{id:long}")]
    [Documentar("Muda o status de um orçamento.", typeof(OrcamentoResponse), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ApiResponse>> Update(long id, [FromBody] OrcamentoUpdateRequest request, CancellationToken cancellationToken)
    {
        if (!TryGetEmpresaId(out var empresaId))
            return Unauthorized(new ApiResponse { Success = false, Message = "Empresa não identificada no token." });

        try
        {
            var orcamento = await _orcamentoService.UpdateStatusAsync(empresaId, id, request, cancellationToken);
            return Ok(new ApiResponse { Success = true, Message = "Orçamento atualizado com sucesso.", Data = orcamento });
        }
        catch (NotFoundException ex)
        {
            return NotFound(new ApiResponse { Success = false, Message = ex.Message });
        }
    }

    [HttpDelete("{id:long}")]
    [Documentar("Exclui um orçamento.", StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ApiResponse>> Delete(long id, CancellationToken cancellationToken)
    {
        if (!TryGetEmpresaId(out var empresaId))
            return Unauthorized(new ApiResponse { Success = false, Message = "Empresa não identificada no token." });

        try
        {
            await _orcamentoService.DeleteAsync(empresaId, id, cancellationToken);
            return Ok(new ApiResponse { Success = true, Message = "Orçamento removido com sucesso." });
        }
        catch (NotFoundException ex)
        {
            return NotFound(new ApiResponse { Success = false, Message = ex.Message });
        }
    }

    [HttpPost("{id:long}/converter")]
    [Documentar("Converte o orçamento em atendimento.", typeof(AtendimentoResponse), StatusCodes.Status400BadRequest, StatusCodes.Status404NotFound, StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ApiResponse>> Converter(long id, CancellationToken cancellationToken)
    {
        if (!TryGetEmpresaId(out var empresaId) || !TryGetUsuarioId(out var usuarioId))
            return Unauthorized(new ApiResponse { Success = false, Message = "Token inválido." });

        try
        {
            var atendimento = await _orcamentoService.ConverterAsync(empresaId, usuarioId, id, cancellationToken);
            return Ok(new ApiResponse { Success = true, Message = "Orçamento convertido em atendimento.", Data = atendimento });
        }
        catch (NotFoundException ex)
        {
            return NotFound(new ApiResponse { Success = false, Message = ex.Message });
        }
        catch (EstoqueInsuficienteException ex)
        {
            return BadRequest(new ApiResponse { Success = false, Message = ex.Message });
        }
        catch (EstoqueAlteradoException ex)
        {
            return Conflict(new ApiResponse { Success = false, Message = ex.Message });
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new ApiResponse { Success = false, Message = ex.Message });
        }
    }
}
