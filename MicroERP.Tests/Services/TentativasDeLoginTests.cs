using Microsoft.Extensions.Caching.Memory;
using MicroERP.Api.Services;

namespace MicroERP.Tests.Services;

// SEG-05: a trava é por e-mail e IP; uma senha nova libera o e-mail em todos os IPs (DEC-43).
public sealed class TentativasDeLoginTests
{
    private static TentativasDeLogin Nova(MemoryCache cache) => new(cache);

    [Fact]
    public void QuintaFalha_Trava_ESenhaNovaLibera()
    {
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var tentativas = Nova(cache);
        for (var i = 1; i < AuthService.TentativasAteBloquear; i++)
            Assert.Null(tentativas.RegistrarFalha(TentativasDeLogin.Painel, "a@b.com"));
        Assert.Equal(AuthService.TempoDeBloqueio, tentativas.RegistrarFalha(TentativasDeLogin.Painel, "a@b.com"));
        Assert.NotNull(tentativas.Bloqueio(TentativasDeLogin.Painel, "a@b.com"));

        tentativas.Liberar(TentativasDeLogin.Painel, "a@b.com");

        Assert.Null(tentativas.Bloqueio(TentativasDeLogin.Painel, "a@b.com"));
        // A contagem recomeça do zero depois da senha nova.
        Assert.Null(tentativas.RegistrarFalha(TentativasDeLogin.Painel, "a@b.com"));
    }

    [Fact]
    public void Escopos_NaoSeMisturam()
    {
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var tentativas = Nova(cache);
        for (var i = 0; i < AuthService.TentativasAteBloquear; i++)
            tentativas.RegistrarFalha(TentativasDeLogin.Admin, "a@b.com");

        Assert.NotNull(tentativas.Bloqueio(TentativasDeLogin.Admin, "a@b.com"));
        Assert.Null(tentativas.Bloqueio(TentativasDeLogin.Painel, "a@b.com"));
    }
}
