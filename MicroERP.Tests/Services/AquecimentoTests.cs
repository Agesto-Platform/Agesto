using MicroERP.Api.Services;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace MicroERP.Tests.Services;

/// <summary>O /health segura a instância nova até ela aquecer (KAN-116), com teto de espera.</summary>
public sealed class AquecimentoTests
{
    private sealed class Relogio : TimeProvider
    {
        public DateTimeOffset Agora { get; set; } = new(2026, 12, 10, 12, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => Agora;
    }

    private static async Task<HealthStatus> Health(EstadoDoAquecimento estado)
        => (await new AquecimentoHealthCheck(estado).CheckHealthAsync(new HealthCheckContext())).Status;

    [Fact]
    public async Task AntesDeAquecer_HealthResponde503()
    {
        var estado = new EstadoDoAquecimento(new Relogio(), new AquecimentoOptions());

        Assert.False(estado.Pronto);
        Assert.Equal(HealthStatus.Unhealthy, await Health(estado));
    }

    [Fact]
    public async Task DepoisDeAquecer_HealthLibera()
    {
        var estado = new EstadoDoAquecimento(new Relogio(), new AquecimentoOptions());

        estado.MarcarConcluido();

        Assert.Equal(HealthStatus.Healthy, await Health(estado));
    }

    [Fact]
    public async Task PassadoOTeto_LiberaMesmoSemTerminar()
    {
        var relogio = new Relogio();
        var estado = new EstadoDoAquecimento(relogio, new AquecimentoOptions { EsperaMaximaSegundos = 120 });

        relogio.Agora = relogio.Agora.AddSeconds(119);
        Assert.Equal(HealthStatus.Unhealthy, await Health(estado));

        relogio.Agora = relogio.Agora.AddSeconds(1);
        Assert.Equal(HealthStatus.Healthy, await Health(estado));
    }

    [Fact]
    public async Task Desligado_NaoSeguraOHealth()
    {
        var estado = new EstadoDoAquecimento(new Relogio(), new AquecimentoOptions { Ativo = false });

        Assert.Equal(HealthStatus.Healthy, await Health(estado));
    }
}
