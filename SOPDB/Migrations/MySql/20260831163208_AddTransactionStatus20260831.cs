using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SOPDB.Migrations.MySql
{
    /// <inheritdoc />
    public partial class AddTransactionStatus20260831 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Status",
                table: "StockLedgerEntries",
                type: "varchar(30)",
                maxLength: 30,
                nullable: false,
                defaultValue: "Posted")
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_StockLedgerEntries_Status_PostedAt",
                table: "StockLedgerEntries",
                columns: new[] { "Status", "PostedAt" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_StockLedgerEntries_Status_PostedAt",
                table: "StockLedgerEntries");

            migrationBuilder.DropColumn(
                name: "Status",
                table: "StockLedgerEntries");
        }
    }
}
