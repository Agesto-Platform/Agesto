using MicroERP.Api.Enums;

namespace MicroERP.Api.Models;

public class ItemServico
{
    public long Id { get; set; }
    public Guid Uuid { get; set; }
    public int Quantidade { get; set; }
    public decimal PrecoUnitario { get; set; }
    public decimal Subtotal { get; set; }
    // Tipo de cobrança do serviço no dia do lançamento (E2E-12): trocar o tipo no
    // catálogo não reescreve horas, R$/h nem o subtotal do que já foi feito.
    public TipoCobranca TipoCobranca { get; set; } = TipoCobranca.PorHora;
    public long AtendimentoId { get; set; }
    public long ServicoId { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? SyncedAt { get; set; }
    public DateTime? DeletedAt { get; set; }

    public Atendimento? Atendimento { get; set; }
    public Servico? Servico { get; set; }
}
