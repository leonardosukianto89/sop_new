using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SOPDB.Migrations.MySql
{
    /// <inheritdoc />
    public partial class SspUnitSwapTrackingMySql20261028 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Keep a supporting index in place while replacing the index used by the FK.
            migrationBuilder.CreateIndex(name: "IX_StockUnitSales_SwapForeignKey", table: "StockUnitSales", column: "SalesGoodsIssueLineId");
            migrationBuilder.DropIndex(
                name: "IX_StockUnitSales_SalesGoodsIssueLineId_StockLotSerialId",
                table: "StockUnitSales");

            migrationBuilder.CreateIndex(
                name: "IX_StockUnitSales_SalesGoodsIssueLineId_StockLotSerialId",
                table: "StockUnitSales",
                columns: new[] { "SalesGoodsIssueLineId", "StockLotSerialId" });
            migrationBuilder.DropIndex(name: "IX_StockUnitSales_SwapForeignKey", table: "StockUnitSales");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(name: "IX_StockUnitSales_SwapForeignKey", table: "StockUnitSales", column: "SalesGoodsIssueLineId");
            migrationBuilder.DropIndex(
                name: "IX_StockUnitSales_SalesGoodsIssueLineId_StockLotSerialId",
                table: "StockUnitSales");

            migrationBuilder.CreateIndex(
                name: "IX_StockUnitSales_SalesGoodsIssueLineId_StockLotSerialId",
                table: "StockUnitSales",
                columns: new[] { "SalesGoodsIssueLineId", "StockLotSerialId" },
                unique: true);
            migrationBuilder.DropIndex(name: "IX_StockUnitSales_SwapForeignKey", table: "StockUnitSales");
        }
    }
}
