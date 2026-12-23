using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace MicroERP.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddDispositivosConfiaveisAdmin : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "DispositivosConfiaveisAdmin",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    AdminId = table.Column<long>(type: "bigint", nullable: false),
                    TokenHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    ExpiraEm = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    RevogadoEm = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    UltimoUsoEm = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DispositivosConfiaveisAdmin", x => x.Id);
                    table.ForeignKey(
                        name: "FK_DispositivosConfiaveisAdmin_AdminsPlataforma_AdminId",
                        column: x => x.AdminId,
                        principalTable: "AdminsPlataforma",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_DispositivosConfiaveisAdmin_AdminId",
                table: "DispositivosConfiaveisAdmin",
                column: "AdminId");

            migrationBuilder.CreateIndex(
                name: "IX_DispositivosConfiaveisAdmin_TokenHash",
                table: "DispositivosConfiaveisAdmin",
                column: "TokenHash",
                unique: true);

            // Mesmo padrão das outras tabelas (DEC-34): RLS e acesso só da API.
            migrationBuilder.Sql("""
                ALTER TABLE public."DispositivosConfiaveisAdmin" ENABLE ROW LEVEL SECURITY;
                DO $$
                BEGIN
                  IF EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'agesto_api') THEN
                    CREATE POLICY agesto_api_all ON public."DispositivosConfiaveisAdmin"
                      FOR ALL TO agesto_api USING (true) WITH CHECK (true);
                  END IF;
                END $$;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "DispositivosConfiaveisAdmin");
        }
    }
}
