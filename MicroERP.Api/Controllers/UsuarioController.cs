using MicroERP.Api.Authorization;
using MicroERP.Api.DTOs;
using MicroERP.Api.Http;
using MicroERP.Api.Services.Exceptions;
using MicroERP.Api.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MicroERP.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/[controller]")]
public sealed class UsuarioController : ApiControllerBase
{
    private readonly IUsuarioService _usuarioService;

    public UsuarioController(IUsuarioService usuarioService)
    {
        _usuarioService = usuarioService;
    }

    [HttpGet]
    [Authorize(Policy = Policies.Dono)]
    [Documentar("Lista os usuários da empresa.", typeof(IReadOnlyList<UsuarioResponse>))]
    public async Task<ActionResult<ApiResponse>> GetAll(CancellationToken cancellationToken)
    {
        if (!TryGetEmpresaId(out var empresaId))
            return Unauthorized(new ApiResponse { Success = false, Message = "Empresa não identificada no token." });

        var usuarios = await _usuarioService.GetAllAsync(empresaId, cancellationToken);
        return Ok(new ApiResponse { Success = true, Message = "Usuários encontrados.", Data = usuarios });
    }

    // O Dono cria o acesso. Outro Dono recebe o convite por email (DEC-55); o Agente
    // já sai com a senha que o Dono definiu (DEC-59).
    [HttpPost]
    [Authorize(Policy = Policies.Dono)]
    [Documentar("Cria um acesso. Outro Dono recebe convite por email; o Agente já entra com a senha definida.", typeof(UsuarioConviteResponse), StatusCodes.Status409Conflict, Status = StatusCodes.Status201Created)]
    public async Task<ActionResult<ApiResponse>> Create([FromBody] UsuarioCreateRequest request, CancellationToken cancellationToken)
    {
        if (!TryGetEmpresaId(out var empresaId))
            return Unauthorized(new ApiResponse { Success = false, Message = "Empresa não identificada no token." });

        try
        {
            var criado = await _usuarioService.CreateAsync(empresaId, request, cancellationToken);
            return StatusCode(StatusCodes.Status201Created, new ApiResponse
            {
                Success = true,
                Message = criado.ConviteEnviado
                    ? "Acesso criado. Enviamos o convite por email."
                    : "Acesso criado. O agente já pode entrar com o email e a senha definidos.",
                Data = criado
            });
        }
        catch (EmailAlreadyExistsException ex)
        {
            return Conflict(new ApiResponse { Success = false, Message = ex.Message });
        }
        catch (RegraUsuarioException ex)
        {
            return Conflict(new ApiResponse { Success = false, Message = ex.Message });
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new ApiResponse { Success = false, Message = ex.Message });
        }
    }

    [HttpPost("{id:long}/reenviar-convite")]
    [Authorize(Policy = Policies.Dono)]
    [Documentar("Reenvia o convite por email.", typeof(UsuarioConviteResponse), StatusCodes.Status400BadRequest, StatusCodes.Status404NotFound, StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ApiResponse>> ReenviarConvite(long id, CancellationToken cancellationToken)
    {
        if (!TryGetEmpresaId(out var empresaId))
            return Unauthorized(new ApiResponse { Success = false, Message = "Empresa não identificada no token." });

        return await Executar(
            () => _usuarioService.ReenviarConviteAsync(empresaId, id, cancellationToken),
            "Convite reenviado.");
    }

    // O Dono define a senha do Agente (DEC-59).
    [HttpPost("{id:long}/senha")]
    [Authorize(Policy = Policies.Dono)]
    [Documentar("Define a senha do Agente.", typeof(UsuarioResponse), StatusCodes.Status404NotFound, StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ApiResponse>> DefinirSenha(long id, [FromBody] DefinirSenhaUsuarioRequest request, CancellationToken cancellationToken)
    {
        if (!TryGetEmpresaId(out var empresaId))
            return Unauthorized(new ApiResponse { Success = false, Message = "Empresa não identificada no token." });

        return await Executar(
            () => _usuarioService.DefinirSenhaAsync(empresaId, id, request, cancellationToken),
            "Senha definida. Passe a nova senha para o agente.");
    }

    [HttpPut("{id:long}")]
    [Authorize(Policy = Policies.Dono)]
    [Documentar("Atualiza um usuário.", typeof(UsuarioResponse), StatusCodes.Status404NotFound, StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ApiResponse>> Update(long id, [FromBody] UsuarioUpdateRequest request, CancellationToken cancellationToken)
    {
        if (!TryGetEmpresaId(out var empresaId) || !TryGetUsuarioId(out var donoId))
            return Unauthorized(new ApiResponse { Success = false, Message = "Token inválido." });

        return await Executar(
            () => _usuarioService.UpdateAsync(empresaId, donoId, id, request, cancellationToken),
            "Usuário atualizado com sucesso.");
    }

    [HttpPost("{id:long}/desativar")]
    [Authorize(Policy = Policies.Dono)]
    [Documentar("Desativa um usuário.", typeof(UsuarioResponse), StatusCodes.Status400BadRequest, StatusCodes.Status404NotFound, StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ApiResponse>> Desativar(long id, CancellationToken cancellationToken)
    {
        if (!TryGetEmpresaId(out var empresaId) || !TryGetUsuarioId(out var donoId))
            return Unauthorized(new ApiResponse { Success = false, Message = "Token inválido." });

        return await Executar(
            () => _usuarioService.SetAtivoAsync(empresaId, donoId, id, false, cancellationToken),
            "Usuário desativado.");
    }

    [HttpPost("{id:long}/reativar")]
    [Authorize(Policy = Policies.Dono)]
    [Documentar("Reativa um usuário.", typeof(UsuarioResponse), StatusCodes.Status400BadRequest, StatusCodes.Status404NotFound, StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ApiResponse>> Reativar(long id, CancellationToken cancellationToken)
    {
        if (!TryGetEmpresaId(out var empresaId) || !TryGetUsuarioId(out var donoId))
            return Unauthorized(new ApiResponse { Success = false, Message = "Token inválido." });

        return await Executar(
            () => _usuarioService.SetAtivoAsync(empresaId, donoId, id, true, cancellationToken),
            "Usuário reativado.");
    }

    // Exclusão da própria conta (LGPD). Liberada para qualquer perfil, mesmo sem aceitar os termos.
    [HttpDelete]
    [PermiteTermosPendentes]
    [Documentar("Exclui a própria conta.", StatusCodes.Status404NotFound, StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ApiResponse>> Delete(CancellationToken cancellationToken)
    {
        if (!TryGetUsuarioId(out var usuarioId) || !TryGetEmpresaId(out var empresaId))
        {
            return Unauthorized(new ApiResponse { Success = false, Message = "Token inválido." });
        }

        try
        {
            var deleted = await _usuarioService.DeleteAsync(usuarioId, empresaId, cancellationToken);
            if (!deleted)
            {
                return NotFound(new ApiResponse { Success = false, Message = "Usuário não encontrado." });
            }

            return Ok(new ApiResponse
            {
                Success = true,
                Message = "Conta removida com sucesso."
            });
        }
        catch (UltimoDonoDaEmpresaException ex)
        {
            return Conflict(new ApiResponse { Success = false, Message = ex.Message });
        }
    }

    private async Task<ActionResult<ApiResponse>> Executar<T>(Func<Task<T>> acao, string mensagem)
    {
        try
        {
            var data = await acao();
            return Ok(new ApiResponse { Success = true, Message = mensagem, Data = data });
        }
        catch (NotFoundException ex)
        {
            return NotFound(new ApiResponse { Success = false, Message = ex.Message });
        }
        catch (RegraUsuarioException ex)
        {
            return Conflict(new ApiResponse { Success = false, Message = ex.Message });
        }
        catch (EmailAlreadyExistsException ex)
        {
            return Conflict(new ApiResponse { Success = false, Message = ex.Message });
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new ApiResponse { Success = false, Message = ex.Message });
        }
    }
}
