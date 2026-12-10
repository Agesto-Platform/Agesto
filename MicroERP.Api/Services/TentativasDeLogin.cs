using Microsoft.Extensions.Caching.Memory;
using MicroERP.Api.Services.Interfaces;

namespace MicroERP.Api.Services;

/// <summary>
/// Trava de senhas erradas por e-mail e IP (SEG-05). Antes a trava era da conta:
/// quem soubesse o e-mail do Dono o mantinha trancado de qualquer lugar, e só contas
/// reais recebiam o bloqueio, o que revelava quais e-mails existem. Agora cada IP
/// erra no máximo <see cref="AuthService.TentativasAteBloquear"/> vezes por e-mail
/// (existente ou não) e fica parado por <see cref="AuthService.TempoDeBloqueio"/>;
/// o Dono, de outro aparelho, segue entrando. Fica em memória: a API roda numa
/// instância só e, se reiniciar, a contagem recomeça (o rate limit continua valendo).
/// </summary>
public sealed class TentativasDeLogin : ITentativasDeLogin
{
    public const string Painel = "painel";
    public const string Admin = "admin";

    private readonly IMemoryCache _cache;
    private readonly IHttpContextAccessor? _http;
    private readonly TimeProvider _relogio;

    public TentativasDeLogin(IMemoryCache cache, IHttpContextAccessor? http = null, TimeProvider? relogio = null)
    {
        _cache = cache;
        _http = http;
        _relogio = relogio ?? TimeProvider.System;
    }

    /// <summary>Instância própria, para quem não recebe uma por injeção (testes).</summary>
    public static ITentativasDeLogin Isolada() => new TentativasDeLogin(new MemoryCache(new MemoryCacheOptions()));

    private sealed class Contagem
    {
        public int Falhas;
        public DateTimeOffset? BloqueadoAte;
        public DateTimeOffset UltimaFalha;
    }

    public TimeSpan? Bloqueio(string escopo, string email)
    {
        if (Atual(escopo, email) is not { BloqueadoAte: { } ate })
            return null;
        var restante = ate - _relogio.GetUtcNow();
        return restante > TimeSpan.Zero ? restante : null;
    }

    public TimeSpan? RegistrarFalha(string escopo, string email)
    {
        var chave = Chave(escopo, email);
        var agora = _relogio.GetUtcNow();
        var contagem = Atual(escopo, email) ?? new Contagem();
        contagem.Falhas++;
        contagem.UltimaFalha = agora;
        TimeSpan? bloqueio = null;
        if (contagem.Falhas >= AuthService.TentativasAteBloquear)
        {
            contagem.Falhas = 0;
            contagem.BloqueadoAte = agora + AuthService.TempoDeBloqueio;
            bloqueio = AuthService.TempoDeBloqueio;
        }
        // A janela recomeça a cada erro: 5 erros espaçados em menos de 15 min já travam.
        _cache.Set(chave, contagem, agora + AuthService.TempoDeBloqueio);
        return bloqueio;
    }

    public void Limpar(string escopo, string email) => _cache.Remove(Chave(escopo, email));

    public void Liberar(string escopo, string email) =>
        _cache.Set(ChaveLiberado(escopo, email), _relogio.GetUtcNow(), AuthService.TempoDeBloqueio);

    // A contagem deste IP, a menos que uma senha nova tenha liberado o e-mail depois dela.
    private Contagem? Atual(string escopo, string email)
    {
        if (!_cache.TryGetValue(Chave(escopo, email), out Contagem? contagem) || contagem is null)
            return null;
        if (_cache.TryGetValue(ChaveLiberado(escopo, email), out DateTimeOffset liberadoEm) && contagem.UltimaFalha <= liberadoEm)
            return null;
        return contagem;
    }

    private static string ChaveLiberado(string escopo, string email) => $"login:{escopo}:{email}:liberado";

    private string Chave(string escopo, string email)
    {
        var ip = _http?.HttpContext?.Connection.RemoteIpAddress?.ToString() ?? "sem-ip";
        return $"login:{escopo}:{email}:{ip}";
    }
}
