namespace MicroERP.Api.Services.Interfaces;

/// <summary>Senhas erradas por e-mail e IP de quem tenta entrar (SEG-05).</summary>
public interface ITentativasDeLogin
{
    /// <summary>Tempo que falta, se este IP está travado para este e-mail.</summary>
    TimeSpan? Bloqueio(string escopo, string email);

    /// <summary>Conta uma senha errada; devolve a duração do bloqueio se travou agora.</summary>
    TimeSpan? RegistrarFalha(string escopo, string email);

    /// <summary>Zera a contagem deste IP para este e-mail (login certo).</summary>
    void Limpar(string escopo, string email);

    /// <summary>
    /// Senha nova (link do email ou definida por quem gerencia): tira a trava deste
    /// e-mail em todos os IPs, como a DEC-43 já fazia com a conta.
    /// </summary>
    void Liberar(string escopo, string email);
}
