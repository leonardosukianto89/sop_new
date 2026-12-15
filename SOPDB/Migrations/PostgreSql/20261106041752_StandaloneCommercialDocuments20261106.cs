using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SOPDB.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class StandaloneCommercialDocuments20261106 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<Guid>(
                name: "SalesOrderLineId",
                table: "StockUnitSales",
                type: "uuid",
                nullable: true,
                oldClrType: typeof(Guid),
                oldType: "uuid");

            migrationBuilder.AlterColumn<Guid>(
                name: "SalesGoodsIssueLineId",
                table: "StockUnitSales",
                type: "uuid",
                nullable: true,
                oldClrType: typeof(Guid),
                oldType: "uuid");

            migrationBuilder.AlterColumn<Guid>(
                name: "QuotationId",
                table: "SalesOrders",
                type: "uuid",
                nullable: true,
                oldClrType: typeof(Guid),
                oldType: "uuid");

            migrationBuilder.AddColumn<string>(
                name: "CreateRequestHash",
                table: "SalesInvoices",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsDirectSale",
                table: "SalesInvoices",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<Guid>(
                name: "SalesPriceListId",
                table: "SalesInvoices",
                type: "uuid",
                nullable: true);

            migrationBuilder.AlterColumn<Guid>(
                name: "SalesOrderLineId",
                table: "SalesInvoiceLines",
                type: "uuid",
                nullable: true,
                oldClrType: typeof(Guid),
                oldType: "uuid");

            migrationBuilder.AlterColumn<Guid>(
                name: "SalesOrderId",
                table: "SalesInvoiceLines",
                type: "uuid",
                nullable: true,
                oldClrType: typeof(Guid),
                oldType: "uuid");

            migrationBuilder.AddColumn<string>(
                name: "SerialUnitIdsJson",
                table: "SalesInvoiceLines",
                type: "text",
                nullable: false,
                defaultValue: "[]");

            migrationBuilder.AddColumn<Guid>(
                name: "StockLotSerialId",
                table: "SalesInvoiceLines",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_SalesInvoices_SalesPriceListId",
                table: "SalesInvoices",
                column: "SalesPriceListId");

            migrationBuilder.CreateIndex(
                name: "IX_SalesInvoiceLines_StockLotSerialId",
                table: "SalesInvoiceLines",
                column: "StockLotSerialId");

            migrationBuilder.AddForeignKey(
                name: "FK_SalesInvoiceLines_StockLotSerials_StockLotSerialId",
                table: "SalesInvoiceLines",
                column: "StockLotSerialId",
                principalTable: "StockLotSerials",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_SalesInvoices_SalesPriceLists_SalesPriceListId",
                table: "SalesInvoices",
                column: "SalesPriceListId",
                principalTable: "SalesPriceLists",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_SalesInvoiceLines_StockLotSerials_StockLotSerialId",
                table: "SalesInvoiceLines");

            migrationBuilder.DropForeignKey(
                name: "FK_SalesInvoices_SalesPriceLists_SalesPriceListId",
                table: "SalesInvoices");

            migrationBuilder.DropIndex(
                name: "IX_SalesInvoices_SalesPriceListId",
                table: "SalesInvoices");

            migrationBuilder.DropIndex(
                name: "IX_SalesInvoiceLines_StockLotSerialId",
                table: "SalesInvoiceLines");

            migrationBuilder.DropColumn(
                name: "CreateRequestHash",
                table: "SalesInvoices");

            migrationBuilder.DropColumn(
                name: "IsDirectSale",
                table: "SalesInvoices");

            migrationBuilder.DropColumn(
                name: "SalesPriceListId",
                table: "SalesInvoices");

            migrationBuilder.DropColumn(
                name: "SerialUnitIdsJson",
                table: "SalesInvoiceLines");

            migrationBuilder.DropColumn(
                name: "StockLotSerialId",
                table: "SalesInvoiceLines");

            migrationBuilder.AlterColumn<Guid>(
                name: "SalesOrderLineId",
                table: "StockUnitSales",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"),
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldNullable: true);

            migrationBuilder.AlterColumn<Guid>(
                name: "SalesGoodsIssueLineId",
                table: "StockUnitSales",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"),
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldNullable: true);

            migrationBuilder.AlterColumn<Guid>(
                name: "QuotationId",
                table: "SalesOrders",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"),
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldNullable: true);

            migrationBuilder.AlterColumn<Guid>(
                name: "SalesOrderLineId",
                table: "SalesInvoiceLines",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"),
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldNullable: true);

            migrationBuilder.AlterColumn<Guid>(
                name: "SalesOrderId",
                table: "SalesInvoiceLines",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"),
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldNullable: true);
        }
    }
}
