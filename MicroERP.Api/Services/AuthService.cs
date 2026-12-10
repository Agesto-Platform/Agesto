using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using MicroERP.Api.Authorization;
using MicroERP.Api.Data;
using MicroERP.Api.DTOs;
using MicroERP.Api.Models;
using MicroERP.Api.Services.Exceptions;
using MicroERP.Api.Services.Interfaces;
using MicroERP.Api.Enums;

namespace MicroERP.Api.Services;

public sealed class AuthService : IAuthService
{
    private readonly AppDbContext _dbContext;
    private readonly IConfiguration _configuration;
    private readonly PasswordHasher<Usuario> _passwordHasher = new();
    private readonly ITentativasDeLogin _tentativas;

    // Hash de uma senha qualquer, verificado quando o email não existe: o login
    // leva o mesmo tempo nos dois casos e não revela quais emails têm conta.
    private static readonly string HashFicticio = new PasswordHasher<Usuario>()
        .HashPassword(new Usuario(), Guid.NewGuid().ToString());

    // Bloqueio por conta (complementa o rate limit por IP): 5 senhas erradas seguidas, 15 minutos.
    public const int TentativasAteBloquear = 5;
    public static readonly TimeSpan TempoDeBloqueio = TimeSpan.FromMinutes(15);

    public AuthService(AppDbContext dbContext, IConfiguration configuration, ITentativasDeLogin? tentativas = null)
    {
        _dbContext = dbContext;
        _configuration = configuration;
        _tentativas = tentativas ?? TentativasDeLogin.Isolada();
    }

    public Task RegisterAsync(AuthRegisterRequest request, CancellationToken cancellationToken) =>
        CriarEmpresaComDonoAsync(request.NomeEmpresa, null, request.Nome, request.Email, request.Senha, cancellationToken);

    // Usado pelo cadastro com X-Registration-Key (com senha) e pela área de
    // superadmin (sem senha: o Dono nasce com convite pendente e cria a senha pelo
    // link do email, DEC-55).
    public async Task<Usuario> CriarEmpresaComDonoAsync(
        string nomeEmpresa, string? documento, string nomeDono, string emailDono, string? senha,
        CancellationToken cancellationToken)
    {

        // Normaliza o email para evitar duplicatas por diferenças de maiúsculas/minúsculas ou espaços

        var email = NormalizeEmail(emailDono);
        var emailExists = await _dbContext.Usuarios
            .AsNoTracking()
            .AnyAsync(u => u.Email == email, cancellationToken);

        if (emailExists)
        {
            throw new EmailAlreadyExistsException("Email já cadastrado.");
        }

        // Empresa, usuário e configuração nascem juntos ou nenhum deles.
        await using var tx = await _dbContext.Database.BeginTransactionAsync(cancellationToken);

        var empresa = new Empresa
        {
            Nome = nomeEmpresa.Trim(),
            Documento = string.IsNullOrWhiteSpace(documento) ? null : documento.Trim(),
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow,

        };
        _dbContext.Empresas.Add(empresa);
        await _dbContext.SaveChangesAsync(cancellationToken);

        var usuario = new Usuario
        {
            Nome = nomeDono.Trim(),
            Email = email,
            Senha = string.Empty, // A senha será definida após o hash
            EmpresaId = empresa.Id,
            Perfil = Enums.PerfilUsuario.Dono,
            EmailConfirmadoEm = senha is null ? null : DateTime.UtcNow,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        // Sem senha: um valor aleatório que ninguém conhece, até o link do convite.
        usuario.Senha = _passwordHasher.HashPassword(usuario, senha ?? SenhaDesconhecida());
        _dbContext.Usuarios.Add(usuario);

        var configuracao = new Configuracao
        {
            EmpresaId = empresa.Id,
            TipoOperacao = TipoOperacao.Servico, // DEC-15: foco no prestador de serviço
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        _dbContext.Configuracoes.Add(configuracao);

        await _dbContext.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);
        return usuario;
    }

    public async Task<AuthResponse?> LoginAsync(AuthLoginRequest request, CancellationToken cancellationToken)
    {
        var email = NormalizeEmail(request.Email);

        // Trava por e-mail e IP (SEG-05): igual para e-mail que existe ou não, e não
        // impede o dono da conta de entrar de outro aparelho.
        if (_tentativas.Bloqueio(Escopo, email) is { } restante)
            throw new ContaBloqueadaException(MensagemBloqueio(restante));

        var usuario = await _dbContext.Usuarios
            .FirstOrDefaultAsync(u => u.Email == email, cancellationToken);

        if (usuario is null)
        {
            _passwordHasher.VerifyHashedPassword(new Usuario(), HashFicticio, request.Senha);
            return FalhaDeSenha(email);
        }

        var agora = DateTime.UtcNow;

        var verification = _passwordHasher.VerifyHashedPassword(usuario, usuario.Senha, request.Senha);
        if (verification == PasswordVerificationResult.Failed)
            return FalhaDeSenha(email);

        _tentativas.Limpar(Escopo, email);

        // Só depois da senha correta: não revela a quem não sabe a senha que a conta existe.
        if (!usuario.Ativo)
        {
            throw new UsuarioInativoException("Acesso desativado. Fale com o responsável pela empresa.");
        }

        var empresaSuspensa = await _dbContext.Empresas
            .AsNoTracking()
            .AnyAsync(e => e.Id == usuario.EmpresaId && !e.Ativa, cancellationToken);
        if (empresaSuspensa)
        {
            throw new UsuarioInativoException("O acesso desta empresa está suspenso. Fale com o suporte do Agesto.");
        }

        usuario.TentativasLoginFalhas = 0;
        usuario.BloqueadoAte = null;
        usuario.UltimoAcessoEm = agora;
        await _dbContext.SaveChangesAsync(cancellationToken);

        return GenerateToken(usuario);
    }

    // Troca a senha e encerra as outras sessões (SEG-01): a versão de sessão sobe e
    // quem trocou recebe um token novo para continuar logado neste aparelho.
    public async Task<AuthResponse> TrocarSenhaAsync(long usuarioId, TrocarSenhaRequest request, CancellationToken cancellationToken)
    {
        var usuario = await _dbContext.Usuarios
            .FirstOrDefaultAsync(u => u.Id == usuarioId, cancellationToken)
            ?? throw new NotFoundException("Usuário não encontrado.");

        var verification = _passwordHasher.VerifyHashedPassword(usuario, usuario.Senha, request.SenhaAtual);
        if (verification == PasswordVerificationResult.Failed)
        {
            throw new SenhaAtualInvalidaException("Senha atual incorreta.");
        }

        if (request.NovaSenha == request.SenhaAtual)
        {
            throw new ArgumentException("A nova senha deve ser diferente da atual.");
        }

        usuario.Senha = _passwordHasher.HashPassword(usuario, request.NovaSenha);
        usuario.DeveTrocarSenha = false;
        usuario.VersaoSessao++;
        usuario.UpdatedAt = DateTime.UtcNow;
        await _dbContext.SaveChangesAsync(cancellationToken);
        return GenerateToken(usuario);
    }

    // Registra o aceite da versão vigente dos termos (B6). Só aceita a versão que
    // está configurada agora: quem leu uma versão antiga precisa ler a nova.
    public async Task AceitarTermosAsync(long usuarioId, AceitarTermosRequest request, CancellationToken cancellationToken)
    {
        var versaoAtual = VersaoDosTermos();
        if (versaoAtual is null || !string.Equals(request.Versao.Trim(), versaoAtual, StringComparison.Ordinal))
        {
            throw new ArgumentException("Os termos mudaram. Entre de novo para ler a versão atual.");
        }

        var usuario = await _dbContext.Usuarios
            .FirstOrDefaultAsync(u => u.Id == usuarioId, cancellationToken)
            ?? throw new NotFoundException("Usuário não encontrado.");

        usuario.TermosVersaoAceita = versaoAtual;
        usuario.TermosAceitosEm = DateTime.UtcNow;
        usuario.UpdatedAt = DateTime.UtcNow;
        await _dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task EncerrarSessoesAsync(long usuarioId, CancellationToken cancellationToken)
    {
        var usuario = await _dbContext.Usuarios.FirstOrDefaultAsync(u => u.Id == usuarioId, cancellationToken);
        if (usuario is null) return;
        usuario.VersaoSessao++;
        usuario.UpdatedAt = DateTime.UtcNow;
        await _dbContext.SaveChangesAsync(cancellationToken);
    }

    // Termos:Versao vazia = ainda não há termos publicados; ninguém precisa aceitar.
    private string? VersaoDosTermos() => TermosAceitos.VersaoVigente(_configuration);

    internal static string NormalizeEmail(string email)
        => email.Trim().ToLowerInvariant();

    // Senha de quem ainda está com o convite pendente (DEC-55): 32 bytes aleatórios,
    // descartados na hora. Ninguém consegue entrar até criar a senha pelo link.
    internal static string SenhaDesconhecida()
        => Convert.ToBase64String(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32));

    private const string Escopo = TentativasDeLogin.Painel;

    /// <summary>Senha errada (ou e-mail inexistente): conta a falha e trava no limite.</summary>
    private AuthResponse? FalhaDeSenha(string email)
    {
        if (_tentativas.RegistrarFalha(Escopo, email) is { } bloqueio)
            throw new ContaBloqueadaException(MensagemBloqueio(bloqueio));
        return null;
    }

    internal static string MensagemBloqueio(TimeSpan restante)
    {
        var minutos = Math.Max(1, (int)Math.Ceiling(restante.TotalMinutes));
        return $"Muitas tentativas de entrar daqui. Tente de novo em {minutos} min.";
    }

    private AuthResponse GenerateToken(Usuario usuario)
    {
        var jwtSection = _configuration.GetSection("Jwt");
        var jwtSecret = jwtSection["Secret"] ?? throw new InvalidOperationException("JWT secret not configured.");
        var jwtIssuer = jwtSection["Issuer"] ?? string.Empty;
        var jwtAudience = jwtSection["Audience"] ?? string.Empty;
        // 30 dias (DEC-50): o agente trabalha offline e não pode cair no meio do dia.
        // Desativar o usuário derruba a sessão antes disso (TokenRevalidator).
        var expiresMinutes = jwtSection.GetValue("ExpiresMinutes", 43200);

        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, usuario.Id.ToString()),
            new(JwtRegisteredClaimNames.Email, usuario.Email),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
            new("empresaId", usuario.EmpresaId.ToString()),
            new("perfil", usuario.Perfil.ToString()),
            new(TokenRevalidator.ClaimVersaoSessao, usuario.VersaoSessao.ToString())
        };

        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSecret));
        var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);
        var expiresAt = DateTime.UtcNow.AddMinutes(expiresMinutes);

        var token = new JwtSecurityToken(
            issuer: string.IsNullOrWhiteSpace(jwtIssuer) ? null : jwtIssuer,
            audience: string.IsNullOrWhiteSpace(jwtAudience) ? null : jwtAudience,
            claims: claims,
            expires: expiresAt,
            signingCredentials: credentials);

        var tokenValue = new JwtSecurityTokenHandler().WriteToken(token);

        var versaoTermos = VersaoDosTermos();
        var deveAceitarTermos = versaoTermos is not null && usuario.TermosVersaoAceita != versaoTermos;

        return new AuthResponse
        {
            Token = tokenValue,
            ExpiresAt = expiresAt,
            DeveTrocarSenha = usuario.DeveTrocarSenha,
            DeveAceitarTermos = deveAceitarTermos,
            Termos = deveAceitarTermos
                ? new TermosResponse
                {
                    Versao = versaoTermos!,
                    UrlTermos = _configuration["Termos:UrlTermos"],
                    UrlPrivacidade = _configuration["Termos:UrlPrivacidade"]
                }
                : null
        };
    }
}
