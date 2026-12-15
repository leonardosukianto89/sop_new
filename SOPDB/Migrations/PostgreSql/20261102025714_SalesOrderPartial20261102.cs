using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SOPDB.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class SalesOrderPartial20261102 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_SalesOrders_CreatedBy_IdempotencyKey",
                table: "SalesOrders");

            migrationBuilder.DropIndex(
                name: "IX_SalesOrderQuotations_QuotationId",
                table: "SalesOrderQuotations");

            migrationBuilder.AddColumn<string>(
                name: "CreateRequestHash",
                table: "SalesOrders",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_SalesOrders_CreatedBy_IdempotencyKey",
                table: "SalesOrders",
                columns: new[] { "CreatedBy", "IdempotencyKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SalesOrderQuotations_QuotationId",
                table: "SalesOrderQuotations",
                column: "QuotationId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_SalesOrders_CreatedBy_IdempotencyKey",
                table: "SalesOrders");

            migrationBuilder.DropIndex(
                name: "IX_SalesOrderQuotations_QuotationId",
                table: "SalesOrderQuotations");

            migrationBuilder.DropColumn(
                name: "CreateRequestHash",
                table: "SalesOrders");

            migrationBuilder.CreateIndex(
                name: "IX_SalesOrders_CreatedBy_IdempotencyKey",
                table: "SalesOrders",
                columns: new[] { "CreatedBy", "IdempotencyKey" });

            migrationBuilder.CreateIndex(
                name: "IX_SalesOrderQuotations_QuotationId",
                table: "SalesOrderQuotations",
                column: "QuotationId",
                unique: true);
        }
    }
}
