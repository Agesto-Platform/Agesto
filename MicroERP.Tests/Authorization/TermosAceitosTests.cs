using System.Reflection;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using MicroERP.Api.Authorization;
using MicroERP.Api.Controllers;
using MicroERP.Api.Data;
using MicroERP.Api.DTOs;
using MicroERP.Api.Enums;
using MicroERP.Api.Models;
using MicroERP.Api.Services;

namespace MicroERP.Tests.Authorization;

/// <summary>SEG-01 (aceite dos termos exigido pela API) e SEG-03 (Sair encerra a sessão).</summary>
public sealed class TermosAceitosTests
{
    private const string Vigente = "2026-12-01";

    [Theory]
    [InlineData(null, true)]
    [InlineData("2026-01-01", true)]
    [InlineData(Vigente, false)]
    public void MarcaSoQuemNaoAceitouAVersaoVigente(string? aceita, bool pendente)
    {
        var principal = Usuario();
        TermosAceitos.MarcarSePendente(principal, new SessaoRevalidada(aceita), Config(Vigente));
        Assert.Equal(pendente, principal.HasClaim(TermosAceitos.ClaimPendente, Vigente));
    }

    [Fact]
    public void SemTermosPublicados_NinguemFicaPendente()
    {
        var principal = Usuario();
        TermosAceitos.MarcarSePendente(principal, new SessaoRevalidada(null), Config(null));
        Assert.False(principal.HasClaim(c => c.Type == TermosAceitos.ClaimPendente));
    }

    [Fact]
    public void Pendente_Recebe428ComOsDadosDosTermos()
    {
        var contexto = Contexto(Pendente());
        new TermosPendentesFilter(Config(Vigente)).OnAuthorization(contexto);

        var resultado = Assert.IsType<ObjectResult>(contexto.Result);
        Assert.Equal(StatusCodes.Status428PreconditionRequired, resultado.StatusCode);
        var corpo = Assert.IsType<ApiResponse>(resultado.Value);
        Assert.False(corpo.Success);
        var termos = Assert.IsType<TermosResponse>(corpo.Data);
        Assert.Equal(Vigente, termos.Versao);
        Assert.Equal("https://agesto.test/termos", termos.UrlTermos);
    }

    [Fact]
    public void RotaLiberadaOuAnonima_PassaMesmoPendente()
    {
        var liberada = Contexto(Pendente(), new PermiteTermosPendentesAttribute());
        new TermosPendentesFilter(Config(Vigente)).OnAuthorization(liberada);
        Assert.Null(liberada.Result);

        var anonima = Contexto(Pendente(), new AllowAnonymousAttribute());
        new TermosPendentesFilter(Config(Vigente)).OnAuthorization(anonima);
        Assert.Null(anonima.Result);
    }

    [Fact]
    public void QuemJaAceitou_Passa()
    {
        var contexto = Contexto(Usuario());
        new TermosPendentesFilter(Config(Vigente)).OnAuthorization(contexto);
        Assert.Null(contexto.Result);
    }

    /// <summary>Antes do aceite só funcionam entrar, sair, trocar a senha, aceitar e excluir a conta.</summary>
    [Fact]
    public void SoAuthEExclusaoDaContaFuncionamAntesDoAceite()
    {
        var liberadas = typeof(AuthController).Assembly.GetTypes()
            .Where(t => typeof(ControllerBase).IsAssignableFrom(t) && !t.IsAbstract)
            .SelectMany(t => t.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
                .Where(m => t.GetCustomAttribute<PermiteTermosPendentesAttribute>() is not null
                    || m.GetCustomAttribute<PermiteTermosPendentesAttribute>() is not null)
                .Select(m => $"{t.Name}.{m.Name}"))
            .Where(n => !n.StartsWith("AuthController.", StringComparison.Ordinal))
            .ToList();

        Assert.Equal(["UsuarioController.Delete"], liberadas);
    }

    [Fact]
    public async Task Revalidacao_TrazAVersaoAceita()
    {
        await using var db = await Seed(aceita: "2026-01-01");
        var sessao = await TokenRevalidator.RevalidarAsync(db, Usuario(), CancellationToken.None);
        Assert.Equal("2026-01-01", sessao?.TermosVersaoAceita);
    }

    [Fact]
    public async Task Sair_DerrubaOsTokensJaEmitidos()
    {
        await using var db = await Seed(aceita: null);
        var tokenAntigo = Usuario();
        Assert.True(await TokenRevalidator.IsValidAsync(db, tokenAntigo, CancellationToken.None));

        await new AuthService(db, Config(null)).EncerrarSessoesAsync(1, CancellationToken.None);

        Assert.False(await TokenRevalidator.IsValidAsync(db, tokenAntigo, CancellationToken.None));
        Assert.Equal(1, (await db.Usuarios.SingleAsync()).VersaoSessao);
    }

    [Fact]
    public async Task Sair_DeUsuarioInexistente_NaoFalha()
    {
        await using var db = await Seed(aceita: null);
        await new AuthService(db, Config(null)).EncerrarSessoesAsync(99, CancellationToken.None);
        Assert.Equal(0, (await db.Usuarios.SingleAsync()).VersaoSessao);
    }

    private static AuthorizationFilterContext Contexto(ClaimsPrincipal usuario, params object[] metadados)
    {
        var http = new DefaultHttpContext { User = usuario };
        var acao = new ActionDescriptor { EndpointMetadata = metadados.ToList() };
        return new AuthorizationFilterContext(new ActionContext(http, new RouteData(), acao), []);
    }

    private static ClaimsPrincipal Usuario() => new(new ClaimsIdentity(
    [
        new Claim(ClaimTypes.NameIdentifier, "1"),
        new Claim("empresaId", "10"),
        new Claim("perfil", "Dono"),
        new Claim(TokenRevalidator.ClaimVersaoSessao, "0")
    ], "test"));

    private static ClaimsPrincipal Pendente()
    {
        var principal = Usuario();
        ((ClaimsIdentity)principal.Identity!).AddClaim(new Claim(TermosAceitos.ClaimPendente, Vigente));
        return principal;
    }

    private static IConfiguration Config(string? versao) => new ConfigurationBuilder()
        .AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Termos:Versao"] = versao,
            ["Termos:UrlTermos"] = "https://agesto.test/termos",
            ["Termos:UrlPrivacidade"] = "https://agesto.test/privacidade"
        })
        .Build();

    private static async Task<AppDbContext> Seed(string? aceita)
    {
        var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        db.Empresas.Add(new Empresa { Id = 10, Nome = "Empresa" });
        db.Usuarios.Add(new Usuario
        {
            Id = 1, Nome = "Dono", Email = "dono@teste.com", EmpresaId = 10,
            Perfil = PerfilUsuario.Dono, TermosVersaoAceita = aceita
        });
        await db.SaveChangesAsync();
        return db;
    }
}
