using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SOPDB.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class SspUnitSwapTracking20261028 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_StockUnitSales_SalesGoodsIssueLineId_StockLotSerialId",
                table: "StockUnitSales");

            migrationBuilder.CreateIndex(
                name: "IX_StockUnitSales_SalesGoodsIssueLineId_StockLotSerialId",
                table: "StockUnitSales",
                columns: new[] { "SalesGoodsIssueLineId", "StockLotSerialId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_StockUnitSales_SalesGoodsIssueLineId_StockLotSerialId",
                table: "StockUnitSales");

            migrationBuilder.CreateIndex(
                name: "IX_StockUnitSales_SalesGoodsIssueLineId_StockLotSerialId",
                table: "StockUnitSales",
                columns: new[] { "SalesGoodsIssueLineId", "StockLotSerialId" },
                unique: true);
        }
    }
}
