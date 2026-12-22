using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.OpenApi;
using MicroERP.Api.Authorization;
using MicroERP.Api.DTOs;
using Swashbuckle.AspNetCore.Swagger;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace MicroERP.Api.Http;

/// <summary>
/// O que a rota faz e o que volta em <c>data</c>, para a documentação da API (KAN-46).
/// O envelope <see cref="ApiResponse"/> não diz o tipo de <c>data</c>, então ele é declarado
/// aqui. Os erros comuns (400 de validação, 401, 403, 428 e 429) entram sozinhos; em
/// <paramref name="erros"/> vão só os que são próprios da rota.
/// </summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class DocumentarAttribute(string resumo, Type? dados, params int[] erros) : Attribute
{
    /// <summary>Rota que não devolve nada em <c>data</c>.</summary>
    public DocumentarAttribute(string resumo, params int[] erros) : this(resumo, null, erros) { }

    public string Resumo { get; } = resumo;
    public Type? Dados { get; } = dados;
    public IReadOnlyList<int> Erros { get; } = erros;

    /// <summary>Status de sucesso: 200, ou 201 nas rotas que criam.</summary>
    public int Status { get; set; } = StatusCodes.Status200OK;
}

/// <summary>
/// Documentação da API em /swagger, também em produção (KAN-46). As rotas do superadmin
/// (api/admin) ficam de fora. Em produção a tela é só de leitura: sem o "Try it out",
/// ninguém grava em dados reais por engano.
/// </summary>
public static class DocumentacaoDaApi
{
    public const string Versao = "v1";
    private const string EsquemaJwt = "Bearer";

    // A tela carrega só arquivos da própria API; o estilo em linha vem do Swagger UI.
    private const string CspDaTela =
        "default-src 'none'; script-src 'self'; style-src 'self' 'unsafe-inline'; img-src 'self' data:; " +
        "connect-src 'self'; base-uri 'none'; form-action 'none'; frame-ancestors 'none'";
    private const string CspDaApi = "default-src 'none'; frame-ancestors 'none'";

    public static IServiceCollection AddDocumentacaoDaApi(this IServiceCollection services)
    {
        services.AddEndpointsApiExplorer();
        services.AddSwaggerGen(options =>
        {
            options.SwaggerDoc(Versao, new OpenApiInfo
            {
                Title = "Agesto API",
                Version = Versao,
                Description =
                    "API do painel do Dono e do app do Agente.\n\n" +
                    "**Entrar:** `POST /api/Auth/login` devolve o token em `data.token`. Envie-o nas outras " +
                    "rotas no cabeçalho `Authorization: Bearer {token}`. A empresa e o usuário vêm sempre do " +
                    "token, nunca do corpo.\n\n" +
                    "**Respostas:** todas vêm no envelope `{ success, message, data, errors }`, inclusive os erros."
            });
            options.AddSecurityDefinition(EsquemaJwt, new OpenApiSecurityScheme
            {
                Type = SecuritySchemeType.Http,
                Scheme = "bearer",
                BearerFormat = "JWT",
                Description = "Token devolvido por POST /api/Auth/login."
            });
            options.DocInclusionPredicate((_, rota) => !EhDoSuperadmin(rota.RelativePath));
            options.OperationFilter<DocumentarFilter>();
        });
        services.AddSingleton<DocumentoOpenApi>();
        return services;
    }

    public static WebApplication UseDocumentacaoDaApi(this WebApplication app)
    {
        app.UseSwaggerUI(options =>
        {
            options.DocumentTitle = "Agesto API";
            options.SwaggerEndpoint($"{Versao}/swagger.json", "Agesto API");
            if (!app.Environment.IsDevelopment())
                options.SupportedSubmitMethods();
        });
        app.MapGet($"/swagger/{Versao}/swagger.json", async (DocumentoOpenApi documento, HttpContext contexto) =>
        {
            contexto.Response.Headers.CacheControl = "public, max-age=300";
            return Results.Bytes(await documento.ObterAsync(), "application/json; charset=utf-8");
        }).ExcludeFromDescription();
        return app;
    }

    public static string CspDe(PathString caminho)
        => caminho.StartsWithSegments("/swagger", StringComparison.OrdinalIgnoreCase) ? CspDaTela : CspDaApi;

    private static bool EhDoSuperadmin(string? caminho)
        => new PathString("/" + caminho).StartsWithSegments("/api/admin", StringComparison.OrdinalIgnoreCase);

    private sealed class DocumentarFilter : IOperationFilter
    {
        public void Apply(OpenApiOperation operation, OperationFilterContext context)
        {
            var metadados = context.ApiDescription.ActionDescriptor.EndpointMetadata;
            var rota = metadados.OfType<DocumentarAttribute>().LastOrDefault();
            if (rota is null) return;

            operation.Summary = rota.Resumo;

            // Propriedade calculada (PaginaOuPadrao) não é parâmetro de quem chama.
            var calculadas = context.ApiDescription.ParameterDescriptions
                .Where(p => p.ModelMetadata?.IsReadOnly == true).Select(p => p.Name).ToHashSet();
            operation.Parameters = operation.Parameters?.Where(p => !calculadas.Contains(p.Name!)).ToList();

            // text/json e application/*+json repetem o mesmo corpo.
            if (operation.RequestBody?.Content is { } corpo && corpo.ContainsKey("application/json"))
                foreach (var tipo in corpo.Keys.Where(t => t != "application/json").ToList())
                    corpo.Remove(tipo);

            var exigeLogin = metadados.OfType<IAuthorizeData>().Any() && !metadados.OfType<IAllowAnonymous>().Any();
            if (exigeLogin)
                operation.Security =
                [
                    new OpenApiSecurityRequirement { [new OpenApiSecuritySchemeReference(EsquemaJwt, context.Document)] = [] }
                ];

            var envelope = context.SchemaGenerator.GenerateSchema(typeof(ApiResponse), context.SchemaRepository);
            operation.Responses = new OpenApiResponses
            {
                [rota.Status.ToString()] = Resposta(rota.Status == StatusCodes.Status201Created ? "Criado." : "Sucesso.",
                    rota.Dados is null ? envelope : new OpenApiSchema
                    {
                        AllOf =
                        [
                            envelope,
                            new OpenApiSchema
                            {
                                Type = JsonSchemaType.Object,
                                Properties = new Dictionary<string, IOpenApiSchema>
                                {
                                    ["data"] = context.SchemaGenerator.GenerateSchema(rota.Dados, context.SchemaRepository)
                                }
                            }
                        ]
                    })
            };

            var erros = new SortedSet<int>(rota.Erros);
            if (operation.RequestBody is not null || operation.Parameters?.Any(p => p.In == ParameterLocation.Query) == true)
                erros.Add(StatusCodes.Status400BadRequest);
            if (exigeLogin)
            {
                erros.Add(StatusCodes.Status401Unauthorized);
                if (metadados.OfType<IAuthorizeData>().Any(a => a.Policy == Policies.Dono))
                    erros.Add(StatusCodes.Status403Forbidden);
                if (!metadados.OfType<PermiteTermosPendentesAttribute>().Any())
                    erros.Add(StatusCodes.Status428PreconditionRequired);
            }
            if (metadados.OfType<EnableRateLimitingAttribute>().Any())
                erros.Add(StatusCodes.Status429TooManyRequests);
            foreach (var status in erros)
                operation.Responses[status.ToString()] = Resposta(DescricaoDoErro(status), envelope);
        }

        private static OpenApiResponse Resposta(string descricao, IOpenApiSchema schema) => new()
        {
            Description = descricao,
            Content = new Dictionary<string, OpenApiMediaType> { ["application/json"] = new() { Schema = schema } }
        };

        private static string DescricaoDoErro(int status) => status switch
        {
            StatusCodes.Status400BadRequest => "Dados inválidos. Os detalhes vêm em message e errors.",
            StatusCodes.Status401Unauthorized => "Sem login, sessão expirada ou credenciais inválidas.",
            StatusCodes.Status403Forbidden => "Sem permissão para esta ação.",
            StatusCodes.Status404NotFound => "Não encontrado nesta empresa.",
            StatusCodes.Status409Conflict => "Conflito com o que já está gravado. O motivo vem em message.",
            StatusCodes.Status413PayloadTooLarge => "Envio grande demais.",
            StatusCodes.Status422UnprocessableEntity => "Dado recusado pela regra de negócio. O motivo vem em message.",
            StatusCodes.Status423Locked => "Conta bloqueada por um tempo, depois de muitas tentativas.",
            StatusCodes.Status428PreconditionRequired => "Falta aceitar a versão vigente dos termos de uso.",
            StatusCodes.Status429TooManyRequests => "Muitas chamadas. Aguarde e tente de novo.",
            StatusCodes.Status503ServiceUnavailable => "Serviço de IA indisponível.",
            _ => RespostasDeErro.MensagemDoStatus(status)
        };
    }
}

/// <summary>
/// O swagger.json pronto, gerado uma vez só. A rota é pública: gerar a cada chamada gastaria
/// o 0,1 CPU do Render.
/// </summary>
public sealed class DocumentoOpenApi(IServiceScopeFactory escopos)
{
    private readonly Lazy<Task<byte[]>> _json = new(() => GerarAsync(escopos));

    public Task<byte[]> ObterAsync() => _json.Value;

    private static async Task<byte[]> GerarAsync(IServiceScopeFactory escopos)
    {
        using var escopo = escopos.CreateScope();
        var documento = escopo.ServiceProvider.GetRequiredService<ISwaggerProvider>().GetSwagger(DocumentacaoDaApi.Versao);
        using var memoria = new MemoryStream();
        await documento.SerializeAsJsonAsync(memoria, OpenApiSpecVersion.OpenApi3_0);
        return memoria.ToArray();
    }
}
