using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using MicroERP.Api.Data;
using MicroERP.Api.Models;

namespace MicroERP.Api.Services;

// "Lembrar deste dispositivo" no login da equipe do Agesto (DEC-52): token
// aleatório de 32 bytes que fica no navegador, só o hash SHA-256 no banco,
// validade fixa de 30 dias. O token nunca substitui a senha: ele só dispensa o
// código do email. Quem chama salva o contexto.
public static class DispositivosConfiaveis
{
    public static readonly TimeSpan Validade = TimeSpan.FromDays(30);
    // Acima disso, lembrar um dispositivo novo faz o mais antigo deixar de valer.
    public const int MaximoPorAdmin = 10;

    // Devolve o token em claro, que só vai na resposta do login.
    public static async Task<(string Token, DateTime ExpiraEm)> EmitirAsync(
        AppDbContext db, long adminId, DateTime agora, CancellationToken cancellationToken)
    {
        var validos = await Validos(db, adminId, agora).OrderBy(d => d.CreatedAt).ToListAsync(cancellationToken);
        foreach (var antigo in validos.Take(Math.Max(0, validos.Count - MaximoPorAdmin + 1)))
            antigo.RevogadoEm = agora;

        var token = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        var expiraEm = agora + Validade;
        db.DispositivosConfiaveisAdmin.Add(new DispositivoConfiavelAdmin
        {
            AdminId = adminId,
            TokenHash = LinksDeSenha.Hash(token),
            ExpiraEm = expiraEm,
            CreatedAt = agora,
        });
        return (token, expiraEm);
    }

    // O dispositivo deste admin, se o token ainda vale. Token de outro admin não serve.
    public static async Task<DispositivoConfiavelAdmin?> ObterValidoAsync(
        AppDbContext db, long adminId, string? token, DateTime agora, CancellationToken cancellationToken)
    {
        token = token?.Trim();
        if (string.IsNullOrEmpty(token)) return null;
        var hash = LinksDeSenha.Hash(token);
        return await Validos(db, adminId, agora).FirstOrDefaultAsync(d => d.TokenHash == hash, cancellationToken);
    }

    // Todos os dispositivos do admin deixam de valer. Devolve quantos eram.
    public static async Task<int> RevogarTodosAsync(AppDbContext db, long adminId, DateTime agora, CancellationToken cancellationToken)
    {
        var validos = await Validos(db, adminId, agora).ToListAsync(cancellationToken);
        foreach (var d in validos) d.RevogadoEm = agora;
        return validos.Count;
    }

    private static IQueryable<DispositivoConfiavelAdmin> Validos(AppDbContext db, long adminId, DateTime agora) =>
        db.DispositivosConfiaveisAdmin.Where(d => d.AdminId == adminId && d.RevogadoEm == null && d.ExpiraEm > agora);
}
