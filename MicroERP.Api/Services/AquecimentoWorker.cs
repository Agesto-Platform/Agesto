using System.Diagnostics;
using System.Text.Json;
using MicroERP.Api.DTOs;
using MicroERP.Api.Enums;
using MicroERP.Api.Services.Interfaces;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace MicroERP.Api.Services;

// Aquecimento depois do deploy (KAN-116, R4 do teste de carga de 10/12/2026). Com 0,1 CPU,
// a primeira chamada de cada rota paga a compilação do código (JIT) e das consultas do EF
// Core: a API ficava lenta de 3 a 5 minutos depois de cada deploy. Aqui as rotas principais
// rodam uma vez antes de o /health liberar a instância nova para o tráfego.
//
// Tudo roda numa empresa que não existe (Id 0): as consultas voltam vazias e nada é gravado.
// A Descarga recusa o atendimento de teste (cliente inexistente) e desfaz a transação.
public sealed class AquecimentoWorker : BackgroundService
{
    // Empresa e usuário que não existem: os ids do banco começam em 1.
    private const long EmpresaInexistente = 0;
    private const long UsuarioInexistente = 0;

    private readonly IServiceScopeFactory _escopos;
    private readonly IHostApplicationLifetime _ciclo;
    private readonly IServer _servidor;
    private readonly IHttpClientFactory _clientes;
    private readonly EstadoDoAquecimento _estado;
    private readonly JsonSerializerOptions _json;
    private readonly ILogger<AquecimentoWorker> _logger;

    public AquecimentoWorker(
        IServiceScopeFactory escopos,
        IHostApplicationLifetime ciclo,
        IServer servidor,
        IHttpClientFactory clientes,
        EstadoDoAquecimento estado,
        IOptions<JsonOptions> json,
        ILogger<AquecimentoWorker> logger)
    {
        _escopos = escopos;
        _ciclo = ciclo;
        _servidor = servidor;
        _clientes = clientes;
        _estado = estado;
        _json = json.Value.JsonSerializerOptions;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            // Espera o Kestrel escutar: a parte final aquece o pipeline HTTP de verdade.
            await EsperarApiNoAr(stoppingToken);
            var relogio = Stopwatch.StartNew();
            var falhas = 0;
            foreach (var (nome, passo) in Passos())
            {
                if (!await RodarAsync(nome, passo, stoppingToken)) falhas++;
            }
            if (!await AquecerHttpAsync(stoppingToken)) falhas++;
            _logger.LogInformation("API aquecida em {Ms} ms ({Falhas} passo(s) com falha).", relogio.ElapsedMilliseconds, falhas);
        }
        catch (OperationCanceledException)
        {
            // API desligando.
        }
        finally
        {
            // Mesmo com falha, o aquecimento não pode prender a instância fora do ar.
            _estado.MarcarConcluido();
        }
    }

    private Task EsperarApiNoAr(CancellationToken stoppingToken)
    {
        var noAr = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _ciclo.ApplicationStarted.Register(() => noAr.TrySetResult());
        stoppingToken.Register(() => noAr.TrySetCanceled(stoppingToken));
        return noAr.Task;
    }

    // As rotas que o painel do Dono e o app do Agente chamam ao abrir.
    private static IEnumerable<(string Nome, Func<IServiceProvider, CancellationToken, Task<object?>> Passo)> Passos()
    {
        var pagina = new PaginacaoQuery { Pagina = 1, Tamanho = 50 };
        var hoje = DateTime.UtcNow.Date;
        yield return ("dashboard", async (sp, ct) =>
            await sp.GetRequiredService<IMetricasService>().GetDashboardAsync(EmpresaInexistente, null, null, ct));
        yield return ("rentabilidade", async (sp, ct) =>
            await sp.GetRequiredService<IMetricasService>().GetRentabilidadeAsync(EmpresaInexistente, null, null, ct));
        yield return ("atendimentos", async (sp, ct) =>
            await sp.GetRequiredService<IAtendimentoService>().GetPaginaAsync(EmpresaInexistente, pagina, new AtendimentoFiltroQuery(), ct));
        yield return ("agenda", async (sp, ct) =>
            await sp.GetRequiredService<IAtendimentoService>().GetAgendaAsync(EmpresaInexistente, hoje.AddDays(-7), hoje.AddDays(30), null, false, ct));
        yield return ("proximo", async (sp, ct) =>
            await sp.GetRequiredService<IAtendimentoService>().GetProximoAsync(EmpresaInexistente, ct));
        yield return ("avisos", async (sp, ct) =>
            await sp.GetRequiredService<IAtendimentoService>().GetAvisosAsync(EmpresaInexistente, null, ct));
        yield return ("clientes", async (sp, ct) =>
            await sp.GetRequiredService<IClienteService>().GetPaginaAsync(EmpresaInexistente, pagina, null, ct));
        yield return ("produtos", async (sp, ct) =>
            await sp.GetRequiredService<IProdutoService>().GetPaginaAsync(EmpresaInexistente, pagina, null, ct));
        yield return ("carga", async (sp, ct) =>
            await sp.GetRequiredService<ISyncService>().CargaAsync(EmpresaInexistente, null, ct));
        yield return ("descarga", async (sp, ct) =>
            await sp.GetRequiredService<ISyncService>().DescargaAsync(EmpresaInexistente, UsuarioInexistente, new SyncDescargaRequest
            {
                Atendimentos =
                [
                    new AtendimentoSyncRequest
                    {
                        Uuid = Guid.NewGuid(),
                        DataRegistro = DateTime.UtcNow,
                        Status = StatusAtendimento.Concluido,
                        ClienteId = 0,
                        ItensProduto = [new ItemProdutoSyncRequest { Uuid = Guid.NewGuid(), ProdutoId = 0, Quantidade = 1 }],
                    },
                ],
            }, ct));
        // E-mail que não existe: só confere o hash fictício (o código da senha compila aqui).
        yield return ("login", async (sp, ct) =>
            await sp.GetRequiredService<IAuthService>().LoginAsync(
                new AuthLoginRequest { Email = "aquecimento@agesto.invalid", Senha = "aquecimento" }, ct));
    }

    private async Task<bool> RodarAsync(string nome, Func<IServiceProvider, CancellationToken, Task<object?>> passo, CancellationToken ct)
    {
        try
        {
            using var escopo = _escopos.CreateScope();
            var resultado = await passo(escopo.ServiceProvider, ct);
            // Serializa como a resposta da API, para aquecer também o JSON.
            if (resultado is not null) JsonSerializer.Serialize(resultado, resultado.GetType(), _json);
            return true;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning(ex, "Aquecimento: falha no passo {Passo}.", nome);
            return false;
        }
    }

    // Uma rota pública e uma protegida sem token: aquece roteamento, MVC, autenticação,
    // envelope de erro e compressão, sem precisar de usuário.
    private async Task<bool> AquecerHttpAsync(CancellationToken ct)
    {
        var endereco = EnderecoLocal();
        if (endereco is null) return true;
        try
        {
            var http = _clientes.CreateClient(nameof(AquecimentoWorker));
            http.BaseAddress = endereco;
            http.Timeout = TimeSpan.FromSeconds(60);
            http.DefaultRequestHeaders.AcceptEncoding.ParseAdd("gzip");
            using (await http.GetAsync("/api/app/versao", ct)) { }
            using (await http.GetAsync("/api/cliente", ct)) { }
            return true;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning(ex, "Aquecimento: falha nas chamadas HTTP locais.");
            return false;
        }
    }

    // "http://[::]:8080" ou "http://+:8080" viram "http://127.0.0.1:8080".
    private Uri? EnderecoLocal()
    {
        var enderecos = _servidor.Features.Get<IServerAddressesFeature>()?.Addresses ?? [];
        foreach (var texto in enderecos)
        {
            var normalizado = texto.Replace("://+", "://127.0.0.1").Replace("://*", "://127.0.0.1");
            if (!Uri.TryCreate(normalizado, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttp) continue;
            var host = uri.Host is "[::]" or "::" or "0.0.0.0" or "localhost" ? "127.0.0.1" : uri.Host;
            return new UriBuilder(uri) { Host = host }.Uri;
        }
        return null;
    }
}
