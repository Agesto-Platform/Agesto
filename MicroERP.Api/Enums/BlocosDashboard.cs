namespace MicroERP.Api.Enums;

// Partes do dashboard que a tela pede (?blocos=estoque,vendas); cada uma é uma consulta.
[Flags]
public enum BlocosDashboard
{
    Rentabilidade = 1,
    Vendas = 2,
    Servicos = 4,
    Estoque = 8,
    Todos = Rentabilidade | Vendas | Servicos | Estoque
}
