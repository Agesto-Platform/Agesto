using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;

namespace MicroERP.Api.DTOs;

/// <summary>
/// Uma leva da Descarga. O app envia em lotes menores que estes limites (API-05).
/// Os registros não passam pela validação automática: um registro inválido é
/// recusado sozinho no SyncService, e os demais da leva entram (MOB-03).
/// </summary>
public sealed class SyncDescargaRequest : IValidatableObject
{
    public const int MaxClientes = 500;
    public const int MaxServicos = 100;
    public const int MaxAtendimentos = 500;
    public const int MaxConclusoes = 500;

    [ValidateNever]
    public IReadOnlyList<ClienteCreateRequest> Clientes { get; set; } = [];
    [ValidateNever]
    public IReadOnlyList<ServicoSyncRequest> Servicos { get; set; } = [];
    [ValidateNever]
    public IReadOnlyList<AtendimentoSyncRequest> Atendimentos { get; set; } = [];
    // Atendimentos do servidor concluidos no app (ex.: visita agendada pelo Dono).
    [ValidateNever]
    public IReadOnlyList<AtendimentoConclusaoSyncRequest> Conclusoes { get; set; } = [];

    // Limites por leva: payload maior que isto é abuso.
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (Clientes?.Count > MaxClientes)
            yield return new ValidationResult($"Máximo de {MaxClientes} clientes por sincronização.");
        if (Servicos?.Count > MaxServicos)
            yield return new ValidationResult($"Máximo de {MaxServicos} serviços por sincronização.");
        if (Atendimentos?.Count > MaxAtendimentos)
            yield return new ValidationResult($"Máximo de {MaxAtendimentos} atendimentos por sincronização.");
        if (Conclusoes?.Count > MaxConclusoes)
            yield return new ValidationResult($"Máximo de {MaxConclusoes} conclusões por sincronização.");
    }
}