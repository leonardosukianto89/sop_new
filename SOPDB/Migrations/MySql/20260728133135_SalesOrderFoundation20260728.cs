using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SOPDB.Migrations.MySql
{
    /// <inheritdoc />
    public partial class SalesOrderFoundation20260728 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Preserve existing foreign-key supporting indexes on MariaDB.

            migrationBuilder.AddColumn<string>(
                name: "ApprovalReason",
                table: "SalesOrders",
                type: "varchar(500)",
                maxLength: 500,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<DateTime>(
                name: "CancelledAt",
                table: "SalesOrders",
                type: "datetime(6)",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "CancelledBy",
                table: "SalesOrders",
                type: "char(36)",
                nullable: true,
                collation: "ascii_general_ci");

            migrationBuilder.AddColumn<DateTime>(
                name: "ClosedAt",
                table: "SalesOrders",
                type: "datetime(6)",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ClosedBy",
                table: "SalesOrders",
                type: "char(36)",
                nullable: true,
                collation: "ascii_general_ci");

            migrationBuilder.AddColumn<DateTime>(
                name: "ConfirmedAt",
                table: "SalesOrders",
                type: "datetime(6)",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ConfirmedBy",
                table: "SalesOrders",
                type: "char(36)",
                nullable: true,
                collation: "ascii_general_ci");

            migrationBuilder.AddColumn<decimal>(
                name: "ExchangeRate",
                table: "SalesOrders",
                type: "decimal(18,6)",
                precision: 18,
                scale: 6,
                nullable: false,
                defaultValue: 1m);

            migrationBuilder.AddColumn<decimal>(
                name: "HeaderDiscountAmount",
                table: "SalesOrders",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "IdempotencyKey",
                table: "SalesOrders",
                type: "varchar(100)",
                maxLength: 100,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<bool>(
                name: "IsDeleted",
                table: "SalesOrders",
                type: "tinyint(1)",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "Notes",
                table: "SalesOrders",
                type: "varchar(2000)",
                maxLength: 2000,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<Guid>(
                name: "PaymentTermId",
                table: "SalesOrders",
                type: "char(36)",
                nullable: true,
                collation: "ascii_general_ci");

            migrationBuilder.AddColumn<bool>(
                name: "RequiresApproval",
                table: "SalesOrders",
                type: "tinyint(1)",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<Guid>(
                name: "SalesPriceListId",
                table: "SalesOrders",
                type: "char(36)",
                nullable: true,
                collation: "ascii_general_ci");

            migrationBuilder.AddColumn<DateTime>(
                name: "SubmittedAt",
                table: "SalesOrders",
                type: "datetime(6)",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "SubmittedBy",
                table: "SalesOrders",
                type: "char(36)",
                nullable: true,
                collation: "ascii_general_ci");

            migrationBuilder.AddColumn<DateTime>(
                name: "UpdatedAt",
                table: "SalesOrders",
                type: "datetime(6)",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<Guid>(
                name: "UpdatedBy",
                table: "SalesOrders",
                type: "char(36)",
                nullable: true,
                collation: "ascii_general_ci");

            migrationBuilder.AddColumn<long>(
                name: "Version",
                table: "SalesOrders",
                type: "bigint",
                nullable: false,
                defaultValue: 1L);

            migrationBuilder.AddColumn<decimal>(
                name: "BaseUnitPrice",
                table: "SalesOrderLines",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "CancelledQuantity",
                table: "SalesOrderLines",
                type: "decimal(18,4)",
                precision: 18,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "DeliveredQuantity",
                table: "SalesOrderLines",
                type: "decimal(18,4)",
                precision: 18,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "DiscountPercent",
                table: "SalesOrderLines",
                type: "decimal(9,4)",
                precision: 9,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "InvoicedQuantity",
                table: "SalesOrderLines",
                type: "decimal(18,4)",
                precision: 18,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<Guid>(
                name: "QuotationLineId",
                table: "SalesOrderLines",
                type: "char(36)",
                nullable: true,
                collation: "ascii_general_ci");

            migrationBuilder.AddColumn<decimal>(
                name: "ReservedQuantity",
                table: "SalesOrderLines",
                type: "decimal(18,4)",
                precision: 18,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "TaxPercent",
                table: "SalesOrderLines",
                type: "decimal(9,4)",
                precision: 9,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<Guid>(
                name: "UnitOfMeasureId",
                table: "SalesOrderLines",
                type: "char(36)",
                nullable: true,
                collation: "ascii_general_ci");

            migrationBuilder.AddColumn<long>(
                name: "Version",
                table: "SalesOrderLines",
                type: "bigint",
                nullable: false,
                defaultValue: 1L);

            migrationBuilder.Sql("""
                UPDATE `SalesOrders`
                SET `ExchangeRate` = 1,
                    `Version` = 1,
                    `UpdatedAt` = `CreatedAt`,
                    `UpdatedBy` = `CreatedBy`;
                """);

            migrationBuilder.Sql("""
                UPDATE `SalesOrders`
                SET `Status` = 'PartiallyFulfilled'
                WHERE `Status` = 'Partially Fulfilled';
                """);

            migrationBuilder.Sql("""
                UPDATE `SalesOrders`
                SET `SubmittedAt` = COALESCE(`SubmittedAt`, `OrderDate`),
                    `SubmittedBy` = COALESCE(`SubmittedBy`, `CreatedBy`),
                    `ConfirmedAt` = COALESCE(`ConfirmedAt`, `OrderDate`),
                    `ConfirmedBy` = COALESCE(`ConfirmedBy`, `CreatedBy`)
                WHERE `Status` IN ('Confirmed', 'Processing', 'PartiallyFulfilled', 'Completed');
                """);

            migrationBuilder.Sql("""
                UPDATE `SalesOrderLines`
                SET `BaseUnitPrice` = `UnitPrice`,
                    `Version` = 1,
                    `DiscountPercent` = CASE
                        WHEN (`Quantity` * `UnitPrice`) > 0
                        THEN ROUND((`DiscountAmount` / (`Quantity` * `UnitPrice`)) * 100, 4)
                        ELSE 0
                    END,
                    `TaxPercent` = CASE
                        WHEN ((`Quantity` * `UnitPrice`) - `DiscountAmount`) > 0
                        THEN ROUND((`TaxAmount` / ((`Quantity` * `UnitPrice`) - `DiscountAmount`)) * 100, 4)
                        ELSE 0
                    END;
                """);

            migrationBuilder.CreateIndex(
                name: "IX_SalesOrders_CancelledBy",
                table: "SalesOrders",
                column: "CancelledBy");

            migrationBuilder.CreateIndex(
                name: "IX_SalesOrders_ClosedBy",
                table: "SalesOrders",
                column: "ClosedBy");

            migrationBuilder.CreateIndex(
                name: "IX_SalesOrders_ConfirmedBy",
                table: "SalesOrders",
                column: "ConfirmedBy");

            migrationBuilder.CreateIndex(
                name: "IX_SalesOrders_CreatedBy_IdempotencyKey",
                table: "SalesOrders",
                columns: new[] { "CreatedBy", "IdempotencyKey" });

            migrationBuilder.CreateIndex(
                name: "IX_SalesOrders_PaymentTermId",
                table: "SalesOrders",
                column: "PaymentTermId");

            migrationBuilder.CreateIndex(
                name: "IX_SalesOrders_QuotationId_Status",
                table: "SalesOrders",
                columns: new[] { "QuotationId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_SalesOrders_SalesPriceListId",
                table: "SalesOrders",
                column: "SalesPriceListId");

            migrationBuilder.CreateIndex(
                name: "IX_SalesOrders_SubmittedBy",
                table: "SalesOrders",
                column: "SubmittedBy");

            migrationBuilder.CreateIndex(
                name: "IX_SalesOrders_UpdatedBy",
                table: "SalesOrders",
                column: "UpdatedBy");

            migrationBuilder.CreateIndex(
                name: "IX_SalesOrderLines_QuotationLineId",
                table: "SalesOrderLines",
                column: "QuotationLineId");

            migrationBuilder.CreateIndex(
                name: "IX_SalesOrderLines_UnitOfMeasureId",
                table: "SalesOrderLines",
                column: "UnitOfMeasureId");

            migrationBuilder.AddForeignKey(
                name: "FK_SalesOrderLines_QuotationLines_QuotationLineId",
                table: "SalesOrderLines",
                column: "QuotationLineId",
                principalTable: "QuotationLines",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_SalesOrderLines_UnitsOfMeasure_UnitOfMeasureId",
                table: "SalesOrderLines",
                column: "UnitOfMeasureId",
                principalTable: "UnitsOfMeasure",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_SalesOrders_PaymentTerms_PaymentTermId",
                table: "SalesOrders",
                column: "PaymentTermId",
                principalTable: "PaymentTerms",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_SalesOrders_SalesPriceLists_SalesPriceListId",
                table: "SalesOrders",
                column: "SalesPriceListId",
                principalTable: "SalesPriceLists",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_SalesOrders_Users_CancelledBy",
                table: "SalesOrders",
                column: "CancelledBy",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_SalesOrders_Users_ClosedBy",
                table: "SalesOrders",
                column: "ClosedBy",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_SalesOrders_Users_ConfirmedBy",
                table: "SalesOrders",
                column: "ConfirmedBy",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_SalesOrders_Users_SubmittedBy",
                table: "SalesOrders",
                column: "SubmittedBy",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_SalesOrders_Users_UpdatedBy",
                table: "SalesOrders",
                column: "UpdatedBy",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_SalesOrderLines_QuotationLines_QuotationLineId",
                table: "SalesOrderLines");

            migrationBuilder.DropForeignKey(
                name: "FK_SalesOrderLines_UnitsOfMeasure_UnitOfMeasureId",
                table: "SalesOrderLines");

            migrationBuilder.DropForeignKey(
                name: "FK_SalesOrders_PaymentTerms_PaymentTermId",
                table: "SalesOrders");

            migrationBuilder.DropForeignKey(
                name: "FK_SalesOrders_SalesPriceLists_SalesPriceListId",
                table: "SalesOrders");

            migrationBuilder.DropForeignKey(
                name: "FK_SalesOrders_Users_CancelledBy",
                table: "SalesOrders");

            migrationBuilder.DropForeignKey(
                name: "FK_SalesOrders_Users_ClosedBy",
                table: "SalesOrders");

            migrationBuilder.DropForeignKey(
                name: "FK_SalesOrders_Users_ConfirmedBy",
                table: "SalesOrders");

            migrationBuilder.DropForeignKey(
                name: "FK_SalesOrders_Users_SubmittedBy",
                table: "SalesOrders");

            migrationBuilder.DropForeignKey(
                name: "FK_SalesOrders_Users_UpdatedBy",
                table: "SalesOrders");

            migrationBuilder.DropIndex(
                name: "IX_SalesOrders_CancelledBy",
                table: "SalesOrders");

            migrationBuilder.DropIndex(
                name: "IX_SalesOrders_ClosedBy",
                table: "SalesOrders");

            migrationBuilder.DropIndex(
                name: "IX_SalesOrders_ConfirmedBy",
                table: "SalesOrders");

            migrationBuilder.DropIndex(
                name: "IX_SalesOrders_CreatedBy_IdempotencyKey",
                table: "SalesOrders");

            migrationBuilder.DropIndex(
                name: "IX_SalesOrders_PaymentTermId",
                table: "SalesOrders");

            migrationBuilder.DropIndex(
                name: "IX_SalesOrders_QuotationId_Status",
                table: "SalesOrders");

            migrationBuilder.DropIndex(
                name: "IX_SalesOrders_SalesPriceListId",
                table: "SalesOrders");

            migrationBuilder.DropIndex(
                name: "IX_SalesOrders_SubmittedBy",
                table: "SalesOrders");

            migrationBuilder.DropIndex(
                name: "IX_SalesOrders_UpdatedBy",
                table: "SalesOrders");

            migrationBuilder.DropIndex(
                name: "IX_SalesOrderLines_QuotationLineId",
                table: "SalesOrderLines");

            migrationBuilder.DropIndex(
                name: "IX_SalesOrderLines_UnitOfMeasureId",
                table: "SalesOrderLines");

            migrationBuilder.DropColumn(
                name: "ApprovalReason",
                table: "SalesOrders");

            migrationBuilder.DropColumn(
                name: "CancelledAt",
                table: "SalesOrders");

            migrationBuilder.DropColumn(
                name: "CancelledBy",
                table: "SalesOrders");

            migrationBuilder.DropColumn(
                name: "ClosedAt",
                table: "SalesOrders");

            migrationBuilder.DropColumn(
                name: "ClosedBy",
                table: "SalesOrders");

            migrationBuilder.DropColumn(
                name: "ConfirmedAt",
                table: "SalesOrders");

            migrationBuilder.DropColumn(
                name: "ConfirmedBy",
                table: "SalesOrders");

            migrationBuilder.DropColumn(
                name: "ExchangeRate",
                table: "SalesOrders");

            migrationBuilder.DropColumn(
                name: "HeaderDiscountAmount",
                table: "SalesOrders");

            migrationBuilder.DropColumn(
                name: "IdempotencyKey",
                table: "SalesOrders");

            migrationBuilder.DropColumn(
                name: "IsDeleted",
                table: "SalesOrders");

            migrationBuilder.DropColumn(
                name: "Notes",
                table: "SalesOrders");

            migrationBuilder.DropColumn(
                name: "PaymentTermId",
                table: "SalesOrders");

            migrationBuilder.DropColumn(
                name: "RequiresApproval",
                table: "SalesOrders");

            migrationBuilder.DropColumn(
                name: "SalesPriceListId",
                table: "SalesOrders");

            migrationBuilder.DropColumn(
                name: "SubmittedAt",
                table: "SalesOrders");

            migrationBuilder.DropColumn(
                name: "SubmittedBy",
                table: "SalesOrders");

            migrationBuilder.DropColumn(
                name: "UpdatedAt",
                table: "SalesOrders");

            migrationBuilder.DropColumn(
                name: "UpdatedBy",
                table: "SalesOrders");

            migrationBuilder.DropColumn(
                name: "Version",
                table: "SalesOrders");

            migrationBuilder.DropColumn(
                name: "BaseUnitPrice",
                table: "SalesOrderLines");

            migrationBuilder.DropColumn(
                name: "CancelledQuantity",
                table: "SalesOrderLines");

            migrationBuilder.DropColumn(
                name: "DeliveredQuantity",
                table: "SalesOrderLines");

            migrationBuilder.DropColumn(
                name: "DiscountPercent",
                table: "SalesOrderLines");

            migrationBuilder.DropColumn(
                name: "InvoicedQuantity",
                table: "SalesOrderLines");

            migrationBuilder.DropColumn(
                name: "QuotationLineId",
                table: "SalesOrderLines");

            migrationBuilder.DropColumn(
                name: "ReservedQuantity",
                table: "SalesOrderLines");

            migrationBuilder.DropColumn(
                name: "TaxPercent",
                table: "SalesOrderLines");

            migrationBuilder.DropColumn(
                name: "UnitOfMeasureId",
                table: "SalesOrderLines");

            migrationBuilder.DropColumn(
                name: "Version",
                table: "SalesOrderLines");

            migrationBuilder.CreateIndex(
                name: "IX_SalesOrders_CreatedBy",
                table: "SalesOrders",
                column: "CreatedBy");

            migrationBuilder.CreateIndex(
                name: "IX_SalesOrders_QuotationId",
                table: "SalesOrders",
                column: "QuotationId");
        }
    }
}
