using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SOPDB.Migrations.MySql
{
    /// <inheritdoc />
    public partial class SalesOrderPartial20261102 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            AddSupportingIndexes(migrationBuilder);
            migrationBuilder.DropIndex(
                name: "IX_SalesOrders_CreatedBy_IdempotencyKey",
                table: "SalesOrders");

            migrationBuilder.DropIndex(
                name: "IX_SalesOrderQuotations_QuotationId",
                table: "SalesOrderQuotations");

            migrationBuilder.AddColumn<string>(
                name: "CreateRequestHash",
                table: "SalesOrders",
                type: "varchar(64)",
                maxLength: 64,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_SalesOrders_CreatedBy_IdempotencyKey",
                table: "SalesOrders",
                columns: new[] { "CreatedBy", "IdempotencyKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SalesOrderQuotations_QuotationId",
                table: "SalesOrderQuotations",
                column: "QuotationId");
            DropSupportingIndexes(migrationBuilder);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            AddSupportingIndexes(migrationBuilder);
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
            DropSupportingIndexes(migrationBuilder);
        }

        // Keep child foreign keys indexed while replacing their current indexes (MySQL error 1553).
        private static void AddSupportingIndexes(MigrationBuilder builder)
        {
            builder.CreateIndex("IX_SalesOrders_CreatedBy_PartialMigration", "SalesOrders", "CreatedBy");
            builder.CreateIndex("IX_SalesOrderQuotations_QuotationId_PartialMigration", "SalesOrderQuotations", "QuotationId");
        }

        private static void DropSupportingIndexes(MigrationBuilder builder)
        {
            builder.DropIndex("IX_SalesOrders_CreatedBy_PartialMigration", "SalesOrders");
            builder.DropIndex("IX_SalesOrderQuotations_QuotationId_PartialMigration", "SalesOrderQuotations");
        }
    }
}
