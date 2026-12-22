namespace MicroERP.Api.DTOs;

// O que a Visão geral mostra do próximo atendimento pendente.
public sealed class ProximoAtendimentoResponse
{
    public long Id { get; set; }
    public DateTime DataAgendada { get; set; }
    public string ClienteNome { get; set; } = string.Empty;
}
