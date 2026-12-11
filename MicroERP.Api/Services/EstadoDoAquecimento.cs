using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace MicroERP.Api.Services;

// Configuração do aquecimento (KAN-116). Ativo por padrão; em testes locais pode ser
// desligado com Aquecimento__Ativo=false.
public sealed class AquecimentoOptions
{
    public const string Secao = "Aquecimento";

    public bool Ativo { get; set; } = true;

    // Teto da espera: passado esse tempo, o /health libera a instância mesmo sem
    // terminar, para o deploy nunca ficar preso por causa do aquecimento.
    public int EsperaMaximaSegundos { get; set; } = 120;
}

// Diz ao /health se a API já aqueceu. Singleton: o worker marca, o health check lê.
public sealed class EstadoDoAquecimento
{
    private readonly TimeProvider _relogio;
    private readonly DateTimeOffset _inicio;
    private readonly TimeSpan _esperaMaxima;
    private volatile bool _concluido;

    public EstadoDoAquecimento(TimeProvider relogio, AquecimentoOptions opcoes)
    {
        _relogio = relogio;
        _inicio = relogio.GetUtcNow();
        _esperaMaxima = TimeSpan.FromSeconds(Math.Max(0, opcoes.EsperaMaximaSegundos));
        _concluido = !opcoes.Ativo;
    }

    public void MarcarConcluido() => _concluido = true;

    public bool Pronto => _concluido || _relogio.GetUtcNow() - _inicio >= _esperaMaxima;
}

// Enquanto aquece, o /health responde 503: o Render mantém a instância anterior
// atendendo e só troca quando a nova responder 200.
public sealed class AquecimentoHealthCheck : IHealthCheck
{
    private readonly EstadoDoAquecimento _estado;

    public AquecimentoHealthCheck(EstadoDoAquecimento estado) => _estado = estado;

    public Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
        => Task.FromResult(_estado.Pronto
            ? HealthCheckResult.Healthy()
            : HealthCheckResult.Unhealthy("Aquecendo depois do deploy."));
}
