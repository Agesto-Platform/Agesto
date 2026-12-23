using System.ComponentModel.DataAnnotations;
using MicroERP.Api.Enums;

namespace MicroERP.Api.DTOs;

// ---------- autenticação da equipe do Agesto ----------

public sealed class AdminLoginRequest
{
    [Required(ErrorMessage = "Email obrigatório.")]
    [EmailAddress(ErrorMessage = "Email inválido.")]
    [MaxLength(150, ErrorMessage = "Email deve ter no máximo 150 caracteres.")]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Senha obrigatória.")]
    [MaxLength(128, ErrorMessage = "Senha deve ter no máximo 128 caracteres.")]
    public string Senha { get; set; } = string.Empty;

    // Token de "Lembrar deste dispositivo" guardado no navegador (DEC-52). Com a
    // senha certa e o token ainda válido, o login não pede o código do email.
    [MaxLength(100, ErrorMessage = "Dispositivo inválido.")]
    public string? Dispositivo { get; set; }
}

// Convite de alguém para a equipe do Agesto (DEC-55): a pessoa cria a senha pelo link.
public sealed class AdminConvidarRequest
{
    [Required(ErrorMessage = "Nome obrigatório.")]
    [MinLength(2, ErrorMessage = "Nome deve ter no mínimo 2 caracteres.")]
    [MaxLength(120, ErrorMessage = "Nome deve ter no máximo 120 caracteres.")]
    public string Nome { get; set; } = string.Empty;

    [Required(ErrorMessage = "Email obrigatório.")]
    [EmailAddress(ErrorMessage = "Email inválido.")]
    [MaxLength(150, ErrorMessage = "Email deve ter no máximo 150 caracteres.")]
    public string Email { get; set; } = string.Empty;
}

// Só o primeiro admin (setup), que ainda não tem quem o convide.
public sealed class AdminCriarRequest
{
    [Required(ErrorMessage = "Nome obrigatório.")]
    [MinLength(2, ErrorMessage = "Nome deve ter no mínimo 2 caracteres.")]
    [MaxLength(120, ErrorMessage = "Nome deve ter no máximo 120 caracteres.")]
    public string Nome { get; set; } = string.Empty;

    [Required(ErrorMessage = "Email obrigatório.")]
    [EmailAddress(ErrorMessage = "Email inválido.")]
    [MaxLength(150, ErrorMessage = "Email deve ter no máximo 150 caracteres.")]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Senha obrigatória.")]
    [MinLength(12, ErrorMessage = "Senha deve ter no mínimo 12 caracteres.")]
    [MaxLength(128, ErrorMessage = "Senha deve ter no máximo 128 caracteres.")]
    public string Senha { get; set; } = string.Empty;
}

public sealed class AdminAuthResponse
{
    public string Token { get; set; } = string.Empty;
    public DateTime ExpiresAt { get; set; }
    public AdminResponse Admin { get; set; } = new();

    // Verificação em duas etapas (DEC-52): a senha confere, mas falta o código
    // enviado por email. Sem token; o web pede o código e manda junto o desafio.
    public bool ExigeCodigo { get; set; }
    public string? Desafio { get; set; }
    public string? EmailMascarado { get; set; }

    // Só quando o admin pediu para lembrar o dispositivo ao confirmar o código:
    // o token que o navegador guarda e manda nos próximos logins, e até quando vale.
    public string? Dispositivo { get; set; }
    public DateTime? DispositivoExpiraEm { get; set; }
}

public sealed class AdminCodigoRequest
{
    [Required(ErrorMessage = "Desafio obrigatório.")]
    [MaxLength(100, ErrorMessage = "Desafio inválido.")]
    public string Desafio { get; set; } = string.Empty;

    [Required(ErrorMessage = "Código obrigatório.")]
    [MaxLength(12, ErrorMessage = "Código inválido.")]
    public string Codigo { get; set; } = string.Empty;

    // "Lembrar deste dispositivo por 30 dias": dispensa o código neste navegador.
    public bool LembrarDispositivo { get; set; }
}

public sealed class AdminResponse
{
    public long Id { get; set; }
    public string Nome { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public bool Ativo { get; set; }
    // Ainda não criou a senha pelo link do convite (DEC-55).
    public bool ConvitePendente { get; set; }
    public DateTime? UltimoAcessoEm { get; set; }
    public DateTime CreatedAt { get; set; }
}

// Resposta de quem recebeu um convite ou link de senha. EnvioHabilitado = false
// quando o Brevo não está configurado: o link foi criado, mas o email não sai.
public sealed class ConviteEnviadoResponse
{
    public string Email { get; set; } = string.Empty;
    public bool EnvioHabilitado { get; set; }
    // Falso quando o acesso é de Agente: a equipe define a senha e não há convite (DEC-59).
    public bool ConviteEnviado { get; set; } = true;
}

// ---------- empresas clientes ----------

public sealed class EmpresaAdminResumo
{
    public long Id { get; set; }
    public string Nome { get; set; } = string.Empty;
    public string? Documento { get; set; }
    public bool Ativa { get; set; }
    public DateTime CreatedAt { get; set; }
    public int TotalUsuarios { get; set; }
    public int UsuariosAtivos { get; set; }
    public string? DonoNome { get; set; }
    public string? DonoEmail { get; set; }
    public DateTime? UltimoAcessoEm { get; set; }
    // Assinatura (DEC-58).
    public DateOnly? PagoAte { get; set; }
    public int LicencasFuncionarios { get; set; }
    public SituacaoAssinatura SituacaoAssinatura { get; set; }
    public int? DiasParaVencer { get; set; }
    public int? DiasDeAtraso { get; set; }
}

public sealed class EmpresaAdminDetalhe
{
    public long Id { get; set; }
    public string Nome { get; set; } = string.Empty;
    public string? Documento { get; set; }
    public bool Ativa { get; set; }
    public DateTime? BloqueadaEm { get; set; }
    public string? MotivoBloqueio { get; set; }
    public DateTime CreatedAt { get; set; }
    public int TotalClientes { get; set; }
    public int TotalAtendimentos { get; set; }
    public DateTime? UltimoAcessoEm { get; set; }
    public IReadOnlyList<UsuarioAdminItem> Usuarios { get; set; } = [];
    public AssinaturaResponse? Assinatura { get; set; }
}

public sealed class UsuarioAdminItem
{
    public long Id { get; set; }
    public string Nome { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public PerfilUsuario Perfil { get; set; }
    public bool Ativo { get; set; }
    public bool DeveTrocarSenha { get; set; }
    // Ainda não criou a senha pelo link do convite (DEC-55).
    public bool ConvitePendente { get; set; }
    // Bloqueio temporário por senhas erradas; criar a senha pelo link desbloqueia.
    public DateTime? BloqueadoAte { get; set; }
    public DateTime? UltimoAcessoEm { get; set; }
    public DateTime CreatedAt { get; set; }
}

public sealed class EmpresaAdminCriarRequest
{
    [Required(ErrorMessage = "Nome da empresa obrigatório.")]
    [MinLength(2, ErrorMessage = "Nome da empresa deve ter no mínimo 2 caracteres.")]
    [MaxLength(150, ErrorMessage = "Nome da empresa deve ter no máximo 150 caracteres.")]
    public string NomeEmpresa { get; set; } = string.Empty;

    [MaxLength(18, ErrorMessage = "Documento deve ter no máximo 18 caracteres.")]
    public string? Documento { get; set; }

    [Required(ErrorMessage = "Nome do dono obrigatório.")]
    [MinLength(2, ErrorMessage = "Nome do dono deve ter no mínimo 2 caracteres.")]
    [MaxLength(120, ErrorMessage = "Nome do dono deve ter no máximo 120 caracteres.")]
    public string NomeDono { get; set; } = string.Empty;

    [Required(ErrorMessage = "Email do dono obrigatório.")]
    [EmailAddress(ErrorMessage = "Email do dono inválido.")]
    [MaxLength(150, ErrorMessage = "Email do dono deve ter no máximo 150 caracteres.")]
    public string EmailDono { get; set; } = string.Empty;
}

// O Dono recebe o convite por email para criar a senha (DEC-55).
public sealed class EmpresaAdminCriadaResponse
{
    public long EmpresaId { get; set; }
    public string EmailDono { get; set; } = string.Empty;
    public bool EnvioHabilitado { get; set; }
}

public sealed class EmpresaBloquearRequest
{
    [Required(ErrorMessage = "Motivo obrigatório.")]
    [MinLength(3, ErrorMessage = "Motivo deve ter no mínimo 3 caracteres.")]
    [MaxLength(300, ErrorMessage = "Motivo deve ter no máximo 300 caracteres.")]
    public string Motivo { get; set; } = string.Empty;
}


// ---------- auditoria ----------

public sealed class AuditoriaAdminItem
{
    public long Id { get; set; }
    public string AdminNome { get; set; } = string.Empty;
    public string Acao { get; set; } = string.Empty;
    public long? EmpresaId { get; set; }
    public string? EmpresaNome { get; set; }
    public long? UsuarioId { get; set; }
    public string? Detalhes { get; set; }
    public DateTime CreatedAt { get; set; }
}
