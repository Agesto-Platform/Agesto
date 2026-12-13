using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using MicroERP.Api.DTOs;

namespace MicroERP.Api.Authorization;

/// <summary>
/// Aceite dos termos exigido pela API, não só pelas telas (SEG-01). Com Termos:Versao
/// configurada, quem ainda não aceitou essa versão recebe 428 em toda rota autenticada,
/// com os dados dos termos para a tela de aceite. Sem Termos:Versao, nada muda.
/// </summary>
public static class TermosAceitos
{
    /// <summary>Claim posta no token já validado quando falta aceitar a versão vigente.</summary>
    public const string ClaimPendente = "termos_pendentes";

    /// <summary>Versão vigente dos termos; vazia = ainda não há termos publicados.</summary>
    public static string? VersaoVigente(IConfiguration configuration)
    {
        var versao = configuration["Termos:Versao"];
        return string.IsNullOrWhiteSpace(versao) ? null : versao.Trim();
    }

    /// <summary>Marca o usuário do token quando ele ainda não aceitou a versão vigente.</summary>
    public static void MarcarSePendente(ClaimsPrincipal principal, SessaoRevalidada sessao, IConfiguration configuration)
    {
        var vigente = VersaoVigente(configuration);
        if (vigente is null || sessao.TermosVersaoAceita == vigente) return;
        if (principal.Identity is ClaimsIdentity identidade)
            identidade.AddClaim(new Claim(ClaimPendente, vigente));
    }
}

/// <summary>Rota que funciona antes do aceite dos termos: entrar, sair, trocar senha, aceitar e excluir a conta.</summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class PermiteTermosPendentesAttribute : Attribute;

/// <summary>Filtro global que barra com 428 quem ainda não aceitou os termos (SEG-01).</summary>
public sealed class TermosPendentesFilter : IAuthorizationFilter
{
    private readonly IConfiguration _configuration;

    public TermosPendentesFilter(IConfiguration configuration) => _configuration = configuration;

    public void OnAuthorization(AuthorizationFilterContext context)
    {
        var versao = context.HttpContext.User.FindFirstValue(TermosAceitos.ClaimPendente);
        if (versao is null) return;

        var metadados = context.ActionDescriptor.EndpointMetadata;
        if (metadados.OfType<PermiteTermosPendentesAttribute>().Any() || metadados.OfType<IAllowAnonymous>().Any())
            return;

        context.Result = new ObjectResult(new ApiResponse
        {
            Success = false,
            Message = "Aceite os termos de uso e a política de privacidade para continuar.",
            Data = new TermosResponse
            {
                Versao = versao,
                UrlTermos = _configuration["Termos:UrlTermos"],
                UrlPrivacidade = _configuration["Termos:UrlPrivacidade"]
            }
        })
        { StatusCode = StatusCodes.Status428PreconditionRequired };
    }
}
