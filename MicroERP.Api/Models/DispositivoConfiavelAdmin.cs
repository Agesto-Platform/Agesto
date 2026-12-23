namespace MicroERP.Api.Models;

// Navegador em que alguém da equipe do Agesto marcou "Lembrar deste dispositivo"
// na segunda etapa do login (DEC-52). Por 30 dias, a senha certa vinda deste
// navegador entra sem o código do email. O token vai só para o navegador; aqui
// fica o hash SHA-256 dele. Nunca é apagado, só marcado como revogado.
public class DispositivoConfiavelAdmin
{
    public long Id { get; set; }
    public long AdminId { get; set; }
    public AdminPlataforma? Admin { get; set; }

    // SHA-256 em hexadecimal do token guardado no navegador.
    public string TokenHash { get; set; } = string.Empty;
    public DateTime ExpiraEm { get; set; }
    // Preenchido quando o admin esquece os dispositivos, cria outra senha ou é desativado.
    public DateTime? RevogadoEm { get; set; }
    public DateTime? UltimoUsoEm { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
