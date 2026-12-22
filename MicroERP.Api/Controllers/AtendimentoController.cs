using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MicroERP.Api.Authorization;
using MicroERP.Api.DTOs;
using MicroERP.Api.Enums;
using MicroERP.Api.Http;
using MicroERP.Api.Services.Exceptions;
using MicroERP.Api.Services.Interfaces;

namespace MicroERP.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/[controller]")]
// A agenda é liberada ao Agente (só a própria); o restante é gestão do Dono.
public sealed class AtendimentoController : ApiControllerBase
{
    private readonly IAtendimentoService _atendimentoService;
    private readonly IItensAtendimentoService _itensAtendimentoService;

    public AtendimentoController(IAtendimentoService atendimentoService, IItensAtendimentoService itensAtendimentoService)
    {
        _atendimentoService = atendimentoService;
        _itensAtendimentoService = itensAtendimentoService;
    }

    [HttpGet]
    [Authorize(Policy = Policies.Dono)]
    [Documentar("Lista os atendimentos, por página.", typeof(PaginaResponse<AtendimentoResponse>))]
    public async Task<ActionResult<ApiResponse>> GetAll([FromQuery] PaginacaoQuery paginacao, [FromQuery] AtendimentoFiltroQuery filtro, CancellationToken cancellationToken)
    {
        if (!TryGetEmpresaId(out var empresaId))
            return Unauthorized(new ApiResponse { Success = false, Message = "Empresa não identificada no token." });

        // PAG-01 fase 3: a lista é sempre paginada (sem parâmetros, página 1 com 20).
        var pagina = await _atendimentoService.GetPaginaAsync(empresaId, paginacao, filtro, cancellationToken);
        return Ok(new ApiResponse { Success = true, Message = "Atendimentos encontrados.", Data = pagina });
    }

    // PAG-01: os números das abas da tela de Atendimentos, sem baixar a lista inteira.
    [HttpGet("contagem")]
    [Authorize(Policy = Policies.Dono)]
    [Documentar("Quantidade de atendimentos por status.", typeof(AtendimentoContagemResponse))]
    public async Task<ActionResult<ApiResponse>> Contagem(CancellationToken cancellationToken)
    {
        if (!TryGetEmpresaId(out var empresaId))
            return Unauthorized(new ApiResponse { Success = false, Message = "Empresa não identificada no token." });

        var contagem = await _atendimentoService.ContarPorStatusAsync(empresaId, cancellationToken);
        return Ok(new ApiResponse { Success = true, Message = "Contagem encontrada.", Data = contagem });
    }

    // historico=true: o atendimento sem agendamento entra no dia em que foi registrado
    // (a Agenda do web mostra o histórico desde a criação da empresa).
    [HttpGet("agenda")]
    [Documentar("Agenda do período. O Agente vê só a própria.", typeof(IReadOnlyList<AgendaItemResponse>))]
    public async Task<ActionResult<ApiResponse>> GetAgenda([FromQuery] DateTime? de, [FromQuery] DateTime? ate, [FromQuery] long? agenteId, [FromQuery] bool historico, CancellationToken cancellationToken)
    {
        if (!TryGetEmpresaId(out var empresaId))
            return Unauthorized(new ApiResponse { Success = false, Message = "Empresa não identificada no token." });

        // Fail-safe: sem perfil identificavel no token, nao libera a agenda.
        if (!TryGetPerfil(out var perfil))
            return Unauthorized(new ApiResponse { Success = false, Message = "Perfil não identificado no token." });

        // Agente ve apenas a propria agenda; Dono ve todos ou filtra por agente.
        var filtroAgente = agenteId;
        if (perfil == PerfilUsuario.Agente)
        {
            if (!TryGetUsuarioId(out var usuarioId))
                return Unauthorized(new ApiResponse { Success = false, Message = "Token inválido." });
            filtroAgente = usuarioId;
        }

        try
        {
            var agenda = await _atendimentoService.GetAgendaAsync(empresaId, de, ate, filtroAgente, historico, cancellationToken);
            return Ok(new ApiResponse { Success = true, Message = "Agenda encontrada.", Data = agenda });
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new ApiResponse { Success = false, Message = ex.Message });
        }
    }

    // Sino do web (só o Dono entra no painel): pendentes de hoje e atrasados da empresa.
    // O app avisa o agente com a agenda que já está no aparelho, sem este endpoint.
    [HttpGet("avisos")]
    [Authorize(Policy = Policies.Dono)]
    [Documentar("Atendimentos pendentes de hoje e atrasados.", typeof(AvisosAgendaResponse))]
    public async Task<ActionResult<ApiResponse>> GetAvisos(CancellationToken cancellationToken)
    {
        if (!TryGetEmpresaId(out var empresaId))
            return Unauthorized(new ApiResponse { Success = false, Message = "Empresa não identificada no token." });

        var avisos = await _atendimentoService.GetAvisosAsync(empresaId, agenteId: null, cancellationToken);
        return Ok(new ApiResponse { Success = true, Message = "Avisos encontrados.", Data = avisos });
    }

    // Visão geral: só o próximo pendente, sem baixar a agenda do mês. Data nula = nada agendado.
    [HttpGet("proximo")]
    [Authorize(Policy = Policies.Dono)]
    [Documentar("Próximo atendimento pendente agendado, ou nulo.", typeof(ProximoAtendimentoResponse))]
    public async Task<ActionResult<ApiResponse>> GetProximo(CancellationToken cancellationToken)
    {
        if (!TryGetEmpresaId(out var empresaId))
            return Unauthorized(new ApiResponse { Success = false, Message = "Empresa não identificada no token." });

        var proximo = await _atendimentoService.GetProximoAsync(empresaId, cancellationToken);
        var mensagem = proximo is null ? "Nenhum atendimento agendado." : "Próximo atendimento encontrado.";
        return Ok(new ApiResponse { Success = true, Message = mensagem, Data = proximo });
    }

    [HttpGet("{id:long}")]
    [Authorize(Policy = Policies.Dono)]
    [Documentar("Um atendimento, com os itens.", typeof(AtendimentoResponse), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ApiResponse>> GetById(long id, CancellationToken cancellationToken)
    {
        if (!TryGetEmpresaId(out var empresaId))
            return Unauthorized(new ApiResponse { Success = false, Message = "Empresa não identificada no token." });

        try
        {
            var atendimento = await _atendimentoService.GetByIdAsync(empresaId, id, cancellationToken);
            return Ok(new ApiResponse { Success = true, Message = "Atendimento encontrado.", Data = atendimento });
        }
        catch (NotFoundException ex)
        {
            return NotFound(new ApiResponse { Success = false, Message = ex.Message });
        }
    }

    [HttpPost]
    [Authorize(Policy = Policies.Dono)]
    [Documentar("Cria um atendimento.", typeof(AtendimentoResponse), StatusCodes.Status404NotFound, Status = StatusCodes.Status201Created)]
    public async Task<ActionResult<ApiResponse>> Create([FromBody] AtendimentoCreateRequest request, CancellationToken cancellationToken)
    {
        if (!TryGetEmpresaId(out var empresaId) || !TryGetUsuarioId(out var usuarioId))
            return Unauthorized(new ApiResponse { Success = false, Message = "Token inválido." });

        try
        {
            var atendimento = await _atendimentoService.CreateAsync(empresaId, usuarioId, request, cancellationToken);
            return CreatedAtAction(nameof(GetById), new { id = atendimento.Id }, new ApiResponse
            {
                Success = true,
                Message = "Atendimento criado com sucesso.",
                Data = atendimento
            });
        }
        catch (NotFoundException ex)
        {
            return NotFound(new ApiResponse { Success = false, Message = ex.Message });
        }
    }

    // Vários itens de uma vez (materiais sugeridos, empreitada): todos ou nenhum.
    [HttpPost("{id:long}/itens")]
    [Authorize(Policy = Policies.Dono)]
    [Documentar("Adiciona vários itens ao atendimento, todos ou nenhum. Produtos baixam o estoque.", typeof(ItensAtendimentoResponse), StatusCodes.Status404NotFound, StatusCodes.Status409Conflict, Status = StatusCodes.Status201Created)]
    public async Task<ActionResult<ApiResponse>> AdicionarItens(long id, [FromBody] ItensAtendimentoCreateRequest request, CancellationToken cancellationToken)
    {
        if (!TryGetEmpresaId(out var empresaId))
            return Unauthorized(new ApiResponse { Success = false, Message = "Empresa não identificada no token." });

        try
        {
            var itens = await _itensAtendimentoService.AdicionarAsync(empresaId, id, request.Itens, cancellationToken);
            return StatusCode(StatusCodes.Status201Created, new ApiResponse { Success = true, Message = "Itens adicionados com sucesso.", Data = itens });
        }
        catch (NotFoundException ex)
        {
            return NotFound(new ApiResponse { Success = false, Message = ex.Message });
        }
        catch (Exception ex) when (ex is ArgumentException or EstoqueInsuficienteException)
        {
            return BadRequest(new ApiResponse { Success = false, Message = ex.Message });
        }
        catch (EstoqueAlteradoException ex)
        {
            return Conflict(new ApiResponse { Success = false, Message = ex.Message });
        }
    }

    [HttpPut("{id:long}")]
    [Authorize(Policy = Policies.Dono)]
    [Documentar("Atualiza um atendimento. Cancelar devolve os itens ao estoque.", typeof(AtendimentoResponse), StatusCodes.Status404NotFound, StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ApiResponse>> Update(long id, [FromBody] AtendimentoUpdateRequest request, CancellationToken cancellationToken)
    {
        if (!TryGetEmpresaId(out var empresaId))
            return Unauthorized(new ApiResponse { Success = false, Message = "Empresa não identificada no token." });

        try
        {
            var atendimento = await _atendimentoService.UpdateAsync(empresaId, id, request, cancellationToken);
            return Ok(new ApiResponse { Success = true, Message = "Atendimento atualizado com sucesso.", Data = atendimento });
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
    }

    // Cobrança mínima (TASKS L5): quando e como o cliente pagou o atendimento.
    [HttpPut("{id:long}/recebimento")]
    [Authorize(Policy = Policies.Dono)]
    [Documentar("Registra ou desfaz o recebimento do atendimento.", typeof(AtendimentoResponse), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ApiResponse>> Recebimento(long id, [FromBody] AtendimentoRecebimentoRequest request, CancellationToken cancellationToken)
    {
        if (!TryGetEmpresaId(out var empresaId))
            return Unauthorized(new ApiResponse { Success = false, Message = "Empresa não identificada no token." });

        try
        {
            var atendimento = await _atendimentoService.RegistrarRecebimentoAsync(empresaId, id, request, cancellationToken);
            var mensagem = atendimento.PagoEm is null ? "Atendimento de volta para a receber." : "Recebimento registrado.";
            return Ok(new ApiResponse { Success = true, Message = mensagem, Data = atendimento });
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

    [HttpDelete("{id:long}")]
    [Authorize(Policy = Policies.Dono)]
    [Documentar("Exclui um atendimento.", StatusCodes.Status404NotFound, StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ApiResponse>> Delete(long id, CancellationToken cancellationToken)
    {
        if (!TryGetEmpresaId(out var empresaId))
            return Unauthorized(new ApiResponse { Success = false, Message = "Empresa não identificada no token." });

        try
        {
            await _atendimentoService.DeleteAsync(empresaId, id, cancellationToken);
            return Ok(new ApiResponse { Success = true, Message = "Atendimento removido com sucesso." });
        }
        catch (NotFoundException ex)
        {
            return NotFound(new ApiResponse { Success = false, Message = ex.Message });
        }
        catch (EstoqueAlteradoException ex)
        {
            return Conflict(new ApiResponse { Success = false, Message = ex.Message });
        }
    }
}
