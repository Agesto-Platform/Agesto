using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MicroERP.Api.Migrations
{
    /// <inheritdoc />
    public partial class ValorRecebidoETipoNoItemServico : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "TipoCobranca",
                table: "ItemServicos",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "PorHora");

            migrationBuilder.AddColumn<decimal>(
                name: "ValorRecebido",
                table: "Atendimentos",
                type: "numeric(12,2)",
                nullable: true);

            // E2E-12: itens já lançados ficam com o tipo que o serviço tem hoje (o melhor
            // palpite para o passado); daqui em diante o tipo é gravado no lançamento.
            migrationBuilder.Sql("""
                UPDATE "ItemServicos" i
                SET "TipoCobranca" = s."TipoCobranca"
                FROM "Servicos" s
                WHERE s."Id" = i."ServicoId";
                """);

            // E2E-11: quem já está pago fica com o total de hoje como valor recebido, e
            // cancelado deixa de aparecer como pago (a regra nova vale para o que já existe).
            migrationBuilder.Sql("""
                UPDATE "Atendimentos"
                SET "ValorRecebido" = "ValorTotal"
                WHERE "PagoEm" IS NOT NULL AND "Status" <> 'Cancelado';

                UPDATE "Atendimentos"
                SET "PagoEm" = NULL, "FormaPagamento" = NULL
                WHERE "Status" = 'Cancelado' AND "PagoEm" IS NOT NULL;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "TipoCobranca",
                table: "ItemServicos");

            migrationBuilder.DropColumn(
                name: "ValorRecebido",
                table: "Atendimentos");
        }
    }
}
