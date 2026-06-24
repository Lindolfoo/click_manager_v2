using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace ClickManagerApi.Migrations
{
    /// <inheritdoc />
    public partial class SoftDeleteERemoverSeed : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                table: "Contratos",
                keyColumn: "Id",
                keyValue: 1);

            migrationBuilder.DeleteData(
                table: "Contratos",
                keyColumn: "Id",
                keyValue: 2);

            migrationBuilder.DeleteData(
                table: "Pagamentos",
                keyColumn: "Id",
                keyValue: 1);

            migrationBuilder.DeleteData(
                table: "Pagamentos",
                keyColumn: "Id",
                keyValue: 2);

            migrationBuilder.DeleteData(
                table: "Ensaios",
                keyColumn: "Id",
                keyValue: 1);

            migrationBuilder.DeleteData(
                table: "Ensaios",
                keyColumn: "Id",
                keyValue: 2);

            migrationBuilder.DeleteData(
                table: "Clientes",
                keyColumn: "Id",
                keyValue: 1);

            migrationBuilder.DeleteData(
                table: "Clientes",
                keyColumn: "Id",
                keyValue: 2);

            migrationBuilder.DeleteData(
                table: "Fotografos",
                keyColumn: "Id",
                keyValue: 1);

            migrationBuilder.AddColumn<DateTime>(
                name: "ExcluidoEm",
                table: "Ensaios",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsDeleted",
                table: "Ensaios",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTime>(
                name: "ExcluidoEm",
                table: "Clientes",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsDeleted",
                table: "Clientes",
                type: "bit",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ExcluidoEm",
                table: "Ensaios");

            migrationBuilder.DropColumn(
                name: "IsDeleted",
                table: "Ensaios");

            migrationBuilder.DropColumn(
                name: "ExcluidoEm",
                table: "Clientes");

            migrationBuilder.DropColumn(
                name: "IsDeleted",
                table: "Clientes");

            migrationBuilder.InsertData(
                table: "Fotografos",
                columns: new[] { "Id", "AtualizadoEm", "Bio", "CriadoEm", "Email", "Instagram", "Nome", "PlanoAtivo", "SenhaHash", "Telefone" },
                values: new object[] { 1, new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), null, new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), "matheus@studio.com", null, "Matheus", "pro", "$2a$11$demo_hash_substituir_por_bcrypt", null });

            migrationBuilder.InsertData(
                table: "Clientes",
                columns: new[] { "Id", "CriadoEm", "Email", "FotografoId", "Nome", "Observacoes", "Status", "Telefone", "TipoEnsaio" },
                values: new object[,]
                {
                    { 1, new DateTime(2026, 1, 10, 0, 0, 0, 0, DateTimeKind.Unspecified), "marcela@cliente.local", 1, "MARCELA", null, "Pausado", null, "Casamento" },
                    { 2, new DateTime(2026, 1, 12, 0, 0, 0, 0, DateTimeKind.Unspecified), "virtor@cliente.local", 1, "Virtor", null, "Ativo", null, "Casamento" }
                });

            migrationBuilder.InsertData(
                table: "Ensaios",
                columns: new[] { "Id", "AtualizadoEm", "ClienteId", "CriadoEm", "DataHora", "FotografoId", "Local", "Observacoes", "Status", "Titulo", "TotalImagens", "Valor" },
                values: new object[,]
                {
                    { 1, new DateTime(2026, 1, 10, 0, 0, 0, 0, DateTimeKind.Unspecified), 1, new DateTime(2026, 1, 10, 0, 0, 0, 0, DateTimeKind.Unspecified), new DateTime(2026, 3, 25, 15, 0, 0, 0, DateTimeKind.Unspecified), 1, "Sorocaba", null, "Agendado", "Festa 15 Anos Marcela", 0, 700m },
                    { 2, new DateTime(2026, 1, 12, 0, 0, 0, 0, DateTimeKind.Unspecified), 2, new DateTime(2026, 1, 12, 0, 0, 0, 0, DateTimeKind.Unspecified), new DateTime(2026, 3, 24, 15, 0, 0, 0, DateTimeKind.Unspecified), 1, "Igreja", null, "Agendado", "casamento", 0, 200m }
                });

            migrationBuilder.InsertData(
                table: "Contratos",
                columns: new[] { "Id", "Conteudo", "CriadoEm", "DataAssinatura", "EnsaioId", "Numero", "Status" },
                values: new object[,]
                {
                    { 1, null, new DateTime(2026, 1, 10, 0, 0, 0, 0, DateTimeKind.Unspecified), null, 1, "CTR16778", "Assinado" },
                    { 2, null, new DateTime(2026, 1, 12, 0, 0, 0, 0, DateTimeKind.Unspecified), null, 2, "CTR13245673", "Assinado" }
                });

            migrationBuilder.InsertData(
                table: "Pagamentos",
                columns: new[] { "Id", "CriadoEm", "DataPagamento", "EnsaioId", "Metodo", "Observacoes", "Status", "Tipo", "Valor" },
                values: new object[,]
                {
                    { 1, new DateTime(2026, 1, 10, 0, 0, 0, 0, DateTimeKind.Unspecified), new DateTime(2026, 1, 15, 0, 0, 0, 0, DateTimeKind.Unspecified), 1, "Pix", null, "Pago", "Total", 700m },
                    { 2, new DateTime(2026, 1, 12, 0, 0, 0, 0, DateTimeKind.Unspecified), new DateTime(2026, 1, 16, 0, 0, 0, 0, DateTimeKind.Unspecified), 2, "Pix", null, "Pago", "Total", 200m }
                });
        }
    }
}
