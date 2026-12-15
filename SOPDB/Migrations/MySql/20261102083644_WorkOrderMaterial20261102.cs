using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SOPDB.Migrations.MySql
{
    /// <inheritdoc />
    public partial class WorkOrderMaterial20261102 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "MaterialActualUnitCost",
                table: "WorkOrderLineItems",
                type: "decimal(19,6)",
                precision: 19,
                scale: 6,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "MaterialLedgerId",
                table: "WorkOrderLineItems",
                type: "char(36)",
                nullable: true,
                collation: "ascii_general_ci");

            migrationBuilder.AddColumn<DateOnly>(
                name: "MaterialPostingDate",
                table: "WorkOrderLineItems",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "MaterialShelf",
                table: "WorkOrderLineItems",
                type: "varchar(100)",
                maxLength: 100,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<Guid>(
                name: "MaterialStockLotSerialId",
                table: "WorkOrderLineItems",
                type: "char(36)",
                nullable: true,
                collation: "ascii_general_ci");

            migrationBuilder.AddColumn<Guid>(
                name: "MaterialWarehouseId",
                table: "WorkOrderLineItems",
                type: "char(36)",
                nullable: true,
                collation: "ascii_general_ci");

            migrationBuilder.CreateIndex(
                name: "IX_WorkOrderLineItems_MaterialLedgerId",
                table: "WorkOrderLineItems",
                column: "MaterialLedgerId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_WorkOrderLineItems_MaterialStockLotSerialId",
                table: "WorkOrderLineItems",
                column: "MaterialStockLotSerialId");

            migrationBuilder.CreateIndex(
                name: "IX_WorkOrderLineItems_MaterialWarehouseId",
                table: "WorkOrderLineItems",
                column: "MaterialWarehouseId");

            migrationBuilder.AddForeignKey(
                name: "FK_WorkOrderLineItems_StockLedgerEntries_MaterialLedgerId",
                table: "WorkOrderLineItems",
                column: "MaterialLedgerId",
                principalTable: "StockLedgerEntries",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_WorkOrderLineItems_StockLotSerials_MaterialStockLotSerialId",
                table: "WorkOrderLineItems",
                column: "MaterialStockLotSerialId",
                principalTable: "StockLotSerials",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_WorkOrderLineItems_Warehouses_MaterialWarehouseId",
                table: "WorkOrderLineItems",
                column: "MaterialWarehouseId",
                principalTable: "Warehouses",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_WorkOrderLineItems_StockLedgerEntries_MaterialLedgerId",
                table: "WorkOrderLineItems");

            migrationBuilder.DropForeignKey(
                name: "FK_WorkOrderLineItems_StockLotSerials_MaterialStockLotSerialId",
                table: "WorkOrderLineItems");

            migrationBuilder.DropForeignKey(
                name: "FK_WorkOrderLineItems_Warehouses_MaterialWarehouseId",
                table: "WorkOrderLineItems");

            migrationBuilder.DropIndex(
                name: "IX_WorkOrderLineItems_MaterialLedgerId",
                table: "WorkOrderLineItems");

            migrationBuilder.DropIndex(
                name: "IX_WorkOrderLineItems_MaterialStockLotSerialId",
                table: "WorkOrderLineItems");

            migrationBuilder.DropIndex(
                name: "IX_WorkOrderLineItems_MaterialWarehouseId",
                table: "WorkOrderLineItems");

            migrationBuilder.DropColumn(
                name: "MaterialActualUnitCost",
                table: "WorkOrderLineItems");

            migrationBuilder.DropColumn(
                name: "MaterialLedgerId",
                table: "WorkOrderLineItems");

            migrationBuilder.DropColumn(
                name: "MaterialPostingDate",
                table: "WorkOrderLineItems");

            migrationBuilder.DropColumn(
                name: "MaterialShelf",
                table: "WorkOrderLineItems");

            migrationBuilder.DropColumn(
                name: "MaterialStockLotSerialId",
                table: "WorkOrderLineItems");

            migrationBuilder.DropColumn(
                name: "MaterialWarehouseId",
                table: "WorkOrderLineItems");
        }
    }
}
