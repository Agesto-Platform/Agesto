using System.Reflection;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Routing;
using Microsoft.Extensions.DependencyInjection;
using MicroERP.Api.Controllers;
using MicroERP.Api.Http;

namespace MicroERP.Tests.Http;

/// <summary>Documentação publicada em /swagger (KAN-46).</summary>
public sealed class DocumentacaoDaApiTests
{
    private static readonly Lazy<Task<JsonDocument>> Documento = new(GerarAsync);

    [Fact]
    public void TodaRotaForaDoSuperadmin_TemDescricaoEResposta()
    {
        var semDocumentacao = typeof(ApiControllerBase).Assembly.GetTypes()
            .Where(t => typeof(ControllerBase).IsAssignableFrom(t) && !t.IsAbstract)
            .Where(t => !typeof(AdminControllerBase).IsAssignableFrom(t))
            .SelectMany(t => t.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly))
            .Where(m => m.GetCustomAttributes<HttpMethodAttribute>().Any())
            .Where(m => m.GetCustomAttribute<DocumentarAttribute>() is null)
            .Select(m => $"{m.DeclaringType!.Name}.{m.Name}");

        // Rota nova: ponha [Documentar("o que ela faz", typeof(o que volta em data))].
        Assert.Empty(semDocumentacao);
    }

    [Fact]
    public async Task Documento_NaoMostraAsRotasDoSuperadmin()
    {
        var caminhos = (await Documento.Value).RootElement.GetProperty("paths").EnumerateObject().Select(p => p.Name).ToList();

        Assert.Contains("/api/Cliente", caminhos);
        Assert.DoesNotContain(caminhos, c => c.StartsWith("/api/admin", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain((await Documento.Value).RootElement.GetProperty("components").GetProperty("schemas")
            .EnumerateObject(), s => s.Name.Contains("Admin", StringComparison.Ordinal));
    }

    [Fact]
    public async Task RotaDoDono_MostraLoginDadosEErros()
    {
        var lista = await Operacao("/api/Cliente", "get");

        Assert.Equal("Lista os clientes, por página.", lista.GetProperty("summary").GetString());
        Assert.True(lista.GetProperty("security")[0].TryGetProperty("Bearer", out _));
        Assert.Equal(["200", "400", "401", "403", "428"], Status(lista));
        Assert.Equal("#/components/schemas/ClienteResponsePaginaResponse", RefDeData(lista, "200"));
        // As propriedades calculadas da paginação não são parâmetros.
        Assert.Equal(["Pagina", "Tamanho", "Busca"],
            lista.GetProperty("parameters").EnumerateArray().Select(p => p.GetProperty("name").GetString()));
    }

    [Fact]
    public async Task RotaQueCria_Devolve201()
        => Assert.Equal(["201", "400", "401", "403", "409", "422", "428"], Status(await Operacao("/api/Cliente", "post")));

    [Fact]
    public async Task Login_NaoExigeTokenEDevolveOToken()
    {
        var login = await Operacao("/api/Auth/login", "post");

        Assert.False(login.TryGetProperty("security", out _));
        Assert.Equal("#/components/schemas/AuthResponse", RefDeData(login, "200"));
        Assert.Equal(["200", "400", "401", "403", "423", "429"], Status(login));
    }

    [Theory]
    [InlineData("/swagger/index.html", true)]
    [InlineData("/swagger/v1/swagger.json", true)]
    [InlineData("/swaggerx", false)]
    [InlineData("/api/cliente", false)]
    public void Csp_SoAbreParaATelaDaDocumentacao(string caminho, bool permiteScript)
    {
        var csp = DocumentacaoDaApi.CspDe(new PathString(caminho));

        Assert.Equal(permiteScript, csp.Contains("script-src 'self'"));
        Assert.Contains("frame-ancestors 'none'", csp);
    }

    private static async Task<JsonElement> Operacao(string caminho, string metodo)
        => (await Documento.Value).RootElement.GetProperty("paths").GetProperty(caminho).GetProperty(metodo);

    private static IEnumerable<string> Status(JsonElement operacao)
        => operacao.GetProperty("responses").EnumerateObject().Select(r => r.Name).Order();

    private static string? RefDeData(JsonElement operacao, string status)
        => operacao.GetProperty("responses").GetProperty(status).GetProperty("content").GetProperty("application/json")
            .GetProperty("schema").GetProperty("allOf")[1].GetProperty("properties").GetProperty("data")
            .GetProperty("$ref").GetString();

    private static async Task<JsonDocument> GerarAsync()
    {
        var builder = WebApplication.CreateBuilder();
        builder.Services.AddControllers().AddApplicationPart(typeof(ApiControllerBase).Assembly);
        builder.Services.AddDocumentacaoDaApi();
        await using var app = builder.Build();
        return JsonDocument.Parse(await app.Services.GetRequiredService<DocumentoOpenApi>().ObterAsync());
    }
}
