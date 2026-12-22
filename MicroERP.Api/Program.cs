using System.Text;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using MicroERP.Api.Authorization;
using MicroERP.Api.Data;
using MicroERP.Api.DTOs;
using MicroERP.Api.Http;
using MicroERP.Api.Repositories;
using MicroERP.Api.Repositories.Interfaces;
using MicroERP.Api.Services;
using MicroERP.Api.Services.Arquivos;
using MicroERP.Api.Services.Email;
using MicroERP.Api.Services.Geocodificacao;
using MicroERP.Api.Services.Insights;
using MicroERP.Api.Services.Interfaces;

var builder = WebApplication.CreateBuilder(args);

// Teto global do corpo da requisição (padrão do Kestrel é 30 MB). A Descarga
// do sync tem limite próprio no controller.
builder.WebHost.ConfigureKestrel(options => options.Limits.MaxRequestBodySize = 2 * 1024 * 1024);

// SEG-01: rotas autenticadas exigem o aceite da versão vigente dos termos.
builder.Services.AddControllers(options =>
    {
        options.Filters.Add<TermosPendentesFilter>();
        // SEG-06: data sem fuso na URL vale como UTC.
        options.ModelBinderProviders.Insert(0, new DataUtcModelBinderProvider());
    })
    .ConfigureApiBehaviorOptions(options =>
    {
        // SEG-06: NotFound(), Forbid() e afins sem corpo saem no envelope (UseRespostasDeErro),
        // não como ProblemDetails.
        options.SuppressMapClientErrors = true;
        options.InvalidModelStateResponseFactory = context =>
        {
            var errors = context.ModelState.Values
                .SelectMany(v => v.Errors)
                .Select(e => string.IsNullOrWhiteSpace(e.ErrorMessage) ? "Requisição inválida." : e.ErrorMessage)
                .ToList();

            return new BadRequestObjectResult(new ApiResponse
            {
                Success = false,
                Message = "Falha de validação.",
                Errors = errors
            });
        };
    })
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter());
        // SEG-06: data sem fuso no corpo vale como UTC.
        options.JsonSerializerOptions.Converters.Add(new DataUtcJsonConverter());
    });

builder.Services.AddDocumentacaoDaApi();

// PERF-01: teto no pool de conexões, abaixo do limite do pooler do Supabase.
// Database__MaxPoolSize muda o teto; "Maximum Pool Size" na connection string vence.
var connectionString = ConexaoBanco.LimitarPool(
    builder.Configuration.GetConnectionString("DefaultConnection"),
    builder.Configuration.GetValue("Database:MaxPoolSize", ConexaoBanco.MaxPoolSizePadrao));
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseNpgsql(connectionString));

builder.Services.AddMemoryCache();
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ITentativasDeLogin, TentativasDeLogin>();
builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.AddScoped<IClienteRepository, ClienteRepository>();
builder.Services.AddScoped<IClienteService, ClienteService>();
builder.Services.AddScoped<IServicoRepository, ServicoRepository>();
builder.Services.AddScoped<IServicoService, ServicoService>();
builder.Services.AddScoped<IServicoSugeridoRepository, ServicoSugeridoRepository>();
builder.Services.AddScoped<IServicoSugeridoService, ServicoSugeridoService>();
builder.Services.AddScoped<IProdutoRepository, ProdutoRepository>();
builder.Services.AddScoped<IProdutoService, ProdutoService>();
builder.Services.AddScoped<IAtendimentoRepository, AtendimentoRepository>();
builder.Services.AddScoped<IAtendimentoService, AtendimentoService>();
builder.Services.AddScoped<IItemProdutoRepository, ItemProdutoRepository>();
builder.Services.AddScoped<IItemProdutoService, ItemProdutoService>();
builder.Services.AddScoped<IItemServicoRepository, ItemServicoRepository>();
builder.Services.AddScoped<IItemServicoService, ItemServicoService>();
builder.Services.AddScoped<IItensAtendimentoService, ItensAtendimentoService>();
builder.Services.AddScoped<IConfiguracaoRepository, ConfiguracaoRepository>();
builder.Services.AddScoped<IConfiguracaoService, ConfiguracaoService>();
builder.Services.AddScoped<IUsuarioRepository, UsuarioRepository>();
builder.Services.AddScoped<IUsuarioService, UsuarioService>();
builder.Services.AddScoped<ISyncRepository, SyncRepository>();
builder.Services.AddScoped<ISyncService, SyncService>();
builder.Services.AddScoped<IMetricasRepository, MetricasRepository>();
builder.Services.AddScoped<IMetricasService, MetricasService>();
builder.Services.AddScoped<IOrcamentoRepository, OrcamentoRepository>();
builder.Services.AddScoped<IOrcamentoService, OrcamentoService>();

// Geocodificação dos clientes para o mapa da agenda (DEC-38). Sem chave, fica desligada.
builder.Services.Configure<GeocodificacaoOptions>(builder.Configuration.GetSection(GeocodificacaoOptions.Secao));
builder.Services.AddHttpClient<IGeocodificador, OpenRouteServiceGeocodificador>(client => client.Timeout = TimeSpan.FromSeconds(10));
builder.Services.AddHostedService<GeocodificacaoWorker>();

// IA nativa (DEC-21). A chave vem de Insights:AnthropicApiKey ou, se ausente, da
// variável padrão ANTHROPIC_API_KEY. Sem chave, o endpoint responde 503.
builder.Services.Configure<InsightsOptions>(builder.Configuration.GetSection(InsightsOptions.Secao));
builder.Services.PostConfigure<InsightsOptions>(options =>
{
    if (string.IsNullOrWhiteSpace(options.AnthropicApiKey))
        options.AnthropicApiKey = Environment.GetEnvironmentVariable("ANTHROPIC_API_KEY");
    // Chave colada com espaço ou quebra de linha no painel do Render vira 401.
    options.AnthropicApiKey = options.AnthropicApiKey?.Trim();
});
// Singleton: o cliente da Anthropic reaproveita conexões HTTP entre requisições.
builder.Services.AddSingleton<IInsightsGerador, ClaudeInsightsGerador>();
builder.Services.AddScoped<IInsightsService, InsightsService>();
builder.Services.AddScoped<IAgenteService, AgenteService>();
builder.Services.AddScoped<IAgenteFerramentasFactory, AgenteFerramentasFactory>();
builder.Services.AddScoped<IUsoIaService, UsoIaService>();
builder.Services.AddScoped<IEnvioCodigoAdmin, EnvioCodigoAdmin>();
builder.Services.AddScoped<IAssinaturaService, AssinaturaService>();
builder.Services.AddScoped<ISuporteService, SuporteService>();
// Anexos dos chamados no Supabase Storage (DEC-60). Sem URL e chave, ficam desligados.
builder.Services.Configure<ArmazenamentoOptions>(builder.Configuration.GetSection(ArmazenamentoOptions.Secao));
builder.Services.PostConfigure<ArmazenamentoOptions>(options => options.ChaveSecreta = options.ChaveSecreta?.Trim());
builder.Services.AddHttpClient<IArmazenamentoArquivos, SupabaseStorage>(client => client.Timeout = TimeSpan.FromSeconds(30));
// Bloqueio automático por atraso da assinatura (DEC-58), de hora em hora.
builder.Services.AddHostedService<AssinaturaWorker>();
builder.Services.AddSingleton(TimeProvider.System);

// Email transacional pelo Brevo e "Esqueci a senha" do Dono (DEC-54). Sem chave,
// o envio fica desligado. A fila é única (singleton) e o worker a esvazia.
builder.Services.Configure<EmailOptions>(builder.Configuration.GetSection(EmailOptions.Secao));
builder.Services.PostConfigure<EmailOptions>(options => options.BrevoApiKey = options.BrevoApiKey?.Trim());
builder.Services.AddHttpClient<IEmailEnviador, BrevoEmailEnviador>(client => client.Timeout = TimeSpan.FromSeconds(15));
builder.Services.AddSingleton<FilaDeEmails>();
builder.Services.AddSingleton<IFilaDeEmails>(sp => sp.GetRequiredService<FilaDeEmails>());
builder.Services.AddHostedService<EnvioDeEmailWorker>();
builder.Services.AddScoped<IRedefinicaoSenhaService, RedefinicaoSenhaService>();
// Convites por email da equipe do Agesto (DEC-55).
builder.Services.AddScoped<IConviteService, ConviteService>();

// Área de superadmin (equipe do Agesto).
builder.Services.AddScoped<IAdminAuthService, AdminAuthService>();
builder.Services.AddScoped<IAdminEmpresaService, AdminEmpresaService>();
var insightsConfig = builder.Configuration.GetSection(InsightsOptions.Secao).Get<InsightsOptions>() ?? new InsightsOptions();

var jwtSection = builder.Configuration.GetSection("Jwt");
var jwtSecret = jwtSection["Secret"] ?? throw new InvalidOperationException("JWT secret not configured.");
var jwtIssuer = jwtSection["Issuer"];
var jwtAudience = jwtSection["Audience"];
// Falha no startup em vez de subir com validação enfraquecida.
if (Encoding.UTF8.GetByteCount(jwtSecret) < 32)
    throw new InvalidOperationException("JWT secret deve ter pelo menos 32 bytes.");
if (string.IsNullOrWhiteSpace(jwtIssuer) || string.IsNullOrWhiteSpace(jwtAudience))
    throw new InvalidOperationException("JWT Issuer e Audience devem ser configurados.");
var signingKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSecret));

builder.Services.AddAuthentication(options =>
    {
        options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
        options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
    })
    .AddJwtBearer(options =>
    {
        options.RequireHttpsMetadata = true;
        options.SaveToken = true;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = signingKey,
            ValidateIssuer = true,
            ValidIssuer = jwtIssuer,
            ValidateAudience = true,
            ValidAudience = jwtAudience,
            ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromMinutes(2)
        };
        options.Events = new JwtBearerEvents
        {
            // Cookie httpOnly do web (KAN-33), só com Auth:CookieSessao=true; sem ele, nada muda.
            OnMessageReceived = context =>
            {
                var token = CookieDeSessao.TokenDaRequisicao(context.Request, builder.Configuration);
                if (token is not null)
                    context.Token = token;
                return Task.CompletedTask;
            },
            OnTokenValidated = async context =>
            {
                var db = context.HttpContext.RequestServices.GetRequiredService<AppDbContext>();
                var sessao = await TokenRevalidator.RevalidarAsync(db, context.Principal!, context.HttpContext.RequestAborted);
                if (sessao is null)
                {
                    context.Fail("Sessao revogada.");
                    return;
                }
                // SEG-01: marca quem ainda não aceitou os termos vigentes; o filtro barra com 428.
                TermosAceitos.MarcarSePendente(context.Principal!, sessao, builder.Configuration);
            }
        };
    })
    // Área de superadmin: mesma chave, audiência própria. O token de cliente
    // não passa aqui e o de admin não passa no esquema padrão.
    .AddJwtBearer(AdminAuth.Esquema, options =>
    {
        options.RequireHttpsMetadata = true;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = signingKey,
            ValidateIssuer = true,
            ValidIssuer = jwtIssuer,
            ValidateAudience = true,
            ValidAudience = AdminAuth.Audiencia(jwtAudience),
            ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromMinutes(2)
        };
        options.Events = new JwtBearerEvents
        {
            OnTokenValidated = async context =>
            {
                var db = context.HttpContext.RequestServices.GetRequiredService<AppDbContext>();
                if (!await TokenRevalidator.IsAdminValidAsync(db, context.Principal!, context.HttpContext.RequestAborted))
                {
                    context.Fail("Sessao revogada.");
                }
            }
        };
    });

builder.Services.AddAuthorization(options =>
{
    // Telas e ações de gestão são do Dono; o Agente usa só o app (sync e agenda).
    options.AddPolicy(Policies.Dono, policy => policy.RequireClaim("perfil", "Dono"));
    options.AddPolicy(Policies.AdminPlataforma, policy => policy
        .AddAuthenticationSchemes(AdminAuth.Esquema)
        .RequireAuthenticatedUser()
        .RequireClaim(AdminAuth.ClaimEscopo, AdminAuth.EscopoPlataforma));
});

// Limites por IP contra força bruta e abuso; a Descarga é limitada por usuário.
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.OnRejected = async (context, ct) =>
        await context.HttpContext.Response.WriteAsJsonAsync(new ApiResponse
        {
            Success = false,
            Message = "Muitas tentativas. Aguarde alguns minutos e tente novamente."
        }, ct);

    options.AddPolicy(RateLimits.Login, http => RateLimitPartition.GetFixedWindowLimiter(
        http.Connection.RemoteIpAddress?.ToString() ?? "desconhecido",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 10, Window = TimeSpan.FromMinutes(5) }));

    options.AddPolicy(RateLimits.Register, http => RateLimitPartition.GetFixedWindowLimiter(
        http.Connection.RemoteIpAddress?.ToString() ?? "desconhecido",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 5, Window = TimeSpan.FromHours(1) }));

    options.AddPolicy(RateLimits.Sync, http => RateLimitPartition.GetFixedWindowLimiter(
        http.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? http.Connection.RemoteIpAddress?.ToString() ?? "desconhecido",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 30, Window = TimeSpan.FromMinutes(1) }));

    // Por empresa, não por IP: a IA gasta o dinheiro do operador (DEC-21).
    options.AddPolicy(RateLimits.Insights, http => RateLimitPartition.GetFixedWindowLimiter(
        http.User.FindFirst("empresaId")?.Value ?? http.Connection.RemoteIpAddress?.ToString() ?? "desconhecido",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = insightsConfig.LimitePorHora, Window = TimeSpan.FromHours(1) }));

    options.AddPolicy(RateLimits.Agente, http => RateLimitPartition.GetFixedWindowLimiter(
        http.User.FindFirst("empresaId")?.Value ?? http.Connection.RemoteIpAddress?.ToString() ?? "desconhecido",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = insightsConfig.LimitePerguntasPorHora, Window = TimeSpan.FromHours(1) }));
});

// Origens liberadas vêm da configuração (Cors:AllowedOrigins); em produção,
// o domínio da Cloudflare Pages é passado por variável de ambiente. Cada item
// aceita várias origens separadas por vírgula; espaços e "/" final são
// removidos, porque o navegador envia a origem sem barra.
var allowedOrigins = (builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [])
    .SelectMany(o => o.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
    .Select(o => o.TrimEnd('/'))
    .Distinct(StringComparer.OrdinalIgnoreCase)
    .ToArray();

builder.Services.AddCors(options =>
{
    options.AddPolicy("Web", policy =>
    {
        policy.WithOrigins(allowedOrigins)
              .AllowAnyHeader()
              .AllowAnyMethod()
              // Sem isto o navegador repete o OPTIONS a cada 5 s; 2 h é o teto do Chrome.
              .SetPreflightMaxAge(TimeSpan.FromHours(2));
        // O cookie de sessão (KAN-33) só vai nas chamadas do web com credenciais liberadas.
        if (CookieDeSessao.Ligado(builder.Configuration))
            policy.AllowCredentials();
    });
});

// Em produção a API roda atrás do proxy do Render, que termina o TLS; confia nos
// cabeçalhos X-Forwarded-* para o esquema HTTPS e o IP real do cliente. Usa só a
// última entrada (ForwardLimit = 1), que é a adicionada pelo proxy: valores
// forjados pelo cliente ficam à esquerda e não burlam o rate limit por IP.
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    options.ForwardLimit = 1;
    options.KnownIPNetworks.Clear();
    options.KnownProxies.Clear();
});

builder.Services.AddHsts(options =>
{
    options.MaxAge = TimeSpan.FromDays(365);
    options.IncludeSubDomains = true;
});

builder.Services.AddCompressaoDeRespostas();

// Aquecimento depois do deploy (KAN-116): as rotas principais rodam uma vez antes de
// o /health liberar a instância nova para o tráfego.
var aquecimento = builder.Configuration.GetSection(AquecimentoOptions.Secao).Get<AquecimentoOptions>() ?? new AquecimentoOptions();
builder.Services.AddSingleton(sp => new EstadoDoAquecimento(sp.GetRequiredService<TimeProvider>(), aquecimento));
if (aquecimento.Ativo)
    builder.Services.AddHostedService<AquecimentoWorker>();

// SELECT 1 em vez de só abrir conexão: gera atividade real no banco, o que
// também evita a pausa por inatividade do Supabase Free (DEC-30, DEC-32).
builder.Services.AddHealthChecks()
    .AddDbContextCheck<AppDbContext>(customTestQuery: async (db, ct) =>
    {
        await db.Database.ExecuteSqlRawAsync("SELECT 1", ct);
        return true;
    })
    .AddCheck<AquecimentoHealthCheck>("aquecimento");

var app = builder.Build();

app.Logger.LogInformation("CORS liberado para: {Origins}",
    allowedOrigins.Length > 0 ? string.Join(", ", allowedOrigins) : "(nenhuma origem)");

// SEG-06: todo erro no envelope ApiResponse, inclusive exceção e resposta sem corpo.
app.UseRespostasDeErro();

app.UseForwardedHeaders();

if (!app.Environment.IsDevelopment())
    app.UseHsts();

// A API só devolve JSON: nada dela deve ser interpretado como HTML nem embutido. A
// exceção é a tela da documentação (/swagger), que carrega só arquivos da própria API.
app.Use(async (context, next) =>
{
    var headers = context.Response.Headers;
    headers["X-Content-Type-Options"] = "nosniff";
    headers["X-Frame-Options"] = "DENY";
    headers["Referrer-Policy"] = "no-referrer";
    headers["Content-Security-Policy"] = DocumentacaoDaApi.CspDe(context.Request.Path);
    await next();
});

app.UseCompressaoDeRespostas();
app.UseHttpsRedirection();
app.UseDocumentacaoDaApi();
app.UseCors("Web");
app.UseAuthentication();
app.UseRateLimiter();
app.UseAuthorization();
app.MapHealthChecks("/health");
app.MapControllers();

app.Run();
