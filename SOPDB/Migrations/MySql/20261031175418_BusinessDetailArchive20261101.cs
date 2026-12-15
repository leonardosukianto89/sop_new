using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SOPDB.Migrations.MySql
{
    /// <inheritdoc />
    public partial class BusinessDetailArchive20261101 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_PaymentAllocations_Payments_PaymentId",
                table: "PaymentAllocations");

            migrationBuilder.DropIndex(
                name: "IX_PaymentAllocations_PaymentId_OpenItemId",
                table: "PaymentAllocations");

            migrationBuilder.AddColumn<Guid>(
                name: "ArchiveKey",
                table: "SalesPriceListItems",
                type: "char(36)",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"),
                collation: "ascii_general_ci");

            migrationBuilder.AddColumn<DateTime>(
                name: "DeletedAt",
                table: "SalesPriceListItems",
                type: "datetime(6)",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "DeletedBy",
                table: "SalesPriceListItems",
                type: "char(36)",
                nullable: true,
                collation: "ascii_general_ci");

            migrationBuilder.AddColumn<bool>(
                name: "IsDeleted",
                table: "SalesPriceListItems",
                type: "tinyint(1)",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<Guid>(
                name: "ArchiveKey",
                table: "PurchasePriceListItems",
                type: "char(36)",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"),
                collation: "ascii_general_ci");

            migrationBuilder.AddColumn<DateTime>(
                name: "DeletedAt",
                table: "PurchasePriceListItems",
                type: "datetime(6)",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "DeletedBy",
                table: "PurchasePriceListItems",
                type: "char(36)",
                nullable: true,
                collation: "ascii_general_ci");

            migrationBuilder.AddColumn<bool>(
                name: "IsDeleted",
                table: "PurchasePriceListItems",
                type: "tinyint(1)",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<Guid>(
                name: "ArchiveKey",
                table: "PaymentAllocations",
                type: "char(36)",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"),
                collation: "ascii_general_ci");

            migrationBuilder.AddColumn<DateTime>(
                name: "DeletedAt",
                table: "PaymentAllocations",
                type: "datetime(6)",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "DeletedBy",
                table: "PaymentAllocations",
                type: "char(36)",
                nullable: true,
                collation: "ascii_general_ci");

            migrationBuilder.AddColumn<bool>(
                name: "IsDeleted",
                table: "PaymentAllocations",
                type: "tinyint(1)",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateIndex(
                name: "IX_SalesPriceListItems_DeletedBy",
                table: "SalesPriceListItems",
                column: "DeletedBy");

            migrationBuilder.CreateIndex(
                name: "UX_SalesPriceListItems_TierArchive",
                table: "SalesPriceListItems",
                columns: new[] { "SalesPriceListVersionId", "ProductId", "UnitOfMeasureId", "MinimumQuantity", "ArchiveKey" },
                unique: true);

            // Keep a leading version-id index available to its InnoDB FK.
            migrationBuilder.DropIndex(
                name: "IX_SalesPriceListItems_SalesPriceListVersionId_ProductId_UnitOf~",
                table: "SalesPriceListItems");

            migrationBuilder.CreateIndex(
                name: "IX_PurchasePriceListItems_DeletedBy",
                table: "PurchasePriceListItems",
                column: "DeletedBy");

            migrationBuilder.CreateIndex(
                name: "UX_PurchasePriceListItems_TierArchive",
                table: "PurchasePriceListItems",
                columns: new[] { "PurchasePriceListVersionId", "ProductSupplierId", "UnitOfMeasureId", "MinimumQuantity", "ArchiveKey" },
                unique: true);

            migrationBuilder.DropIndex(
                name: "IX_PurchasePriceListItems_PurchasePriceListVersionId_ProductSup~",
                table: "PurchasePriceListItems");

            migrationBuilder.CreateIndex(
                name: "IX_PaymentAllocations_DeletedBy",
                table: "PaymentAllocations",
                column: "DeletedBy");

            migrationBuilder.CreateIndex(
                name: "IX_PaymentAllocations_PaymentId_OpenItemId_ArchiveKey",
                table: "PaymentAllocations",
                columns: new[] { "PaymentId", "OpenItemId", "ArchiveKey" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_PaymentAllocations_Payments_PaymentId",
                table: "PaymentAllocations",
                column: "PaymentId",
                principalTable: "Payments",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_PaymentAllocations_Users_DeletedBy",
                table: "PaymentAllocations",
                column: "DeletedBy",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_PurchasePriceListItems_Users_DeletedBy",
                table: "PurchasePriceListItems",
                column: "DeletedBy",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_SalesPriceListItems_Users_DeletedBy",
                table: "SalesPriceListItems",
                column: "DeletedBy",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "IX_SalesPriceListItems_SalesPriceListVersionId_ProductId_UnitOf~",
                table: "SalesPriceListItems",
                columns: new[] { "SalesPriceListVersionId", "ProductId", "UnitOfMeasureId", "MinimumQuantity" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PurchasePriceListItems_PurchasePriceListVersionId_ProductSup~",
                table: "PurchasePriceListItems",
                columns: new[] { "PurchasePriceListVersionId", "ProductSupplierId", "UnitOfMeasureId", "MinimumQuantity" },
                unique: true);

            migrationBuilder.DropForeignKey(
                name: "FK_PaymentAllocations_Payments_PaymentId",
                table: "PaymentAllocations");

            migrationBuilder.DropForeignKey(
                name: "FK_PaymentAllocations_Users_DeletedBy",
                table: "PaymentAllocations");

            migrationBuilder.DropForeignKey(
                name: "FK_PurchasePriceListItems_Users_DeletedBy",
                table: "PurchasePriceListItems");

            migrationBuilder.DropForeignKey(
                name: "FK_SalesPriceListItems_Users_DeletedBy",
                table: "SalesPriceListItems");

            migrationBuilder.DropIndex(
                name: "IX_SalesPriceListItems_DeletedBy",
                table: "SalesPriceListItems");

            migrationBuilder.DropIndex(
                name: "UX_SalesPriceListItems_TierArchive",
                table: "SalesPriceListItems");

            migrationBuilder.DropIndex(
                name: "IX_PurchasePriceListItems_DeletedBy",
                table: "PurchasePriceListItems");

            migrationBuilder.DropIndex(
                name: "UX_PurchasePriceListItems_TierArchive",
                table: "PurchasePriceListItems");

            migrationBuilder.DropIndex(
                name: "IX_PaymentAllocations_DeletedBy",
                table: "PaymentAllocations");

            migrationBuilder.DropIndex(
                name: "IX_PaymentAllocations_PaymentId_OpenItemId_ArchiveKey",
                table: "PaymentAllocations");

            migrationBuilder.DropColumn(
                name: "ArchiveKey",
                table: "SalesPriceListItems");

            migrationBuilder.DropColumn(
                name: "DeletedAt",
                table: "SalesPriceListItems");

            migrationBuilder.DropColumn(
                name: "DeletedBy",
                table: "SalesPriceListItems");

            migrationBuilder.DropColumn(
                name: "IsDeleted",
                table: "SalesPriceListItems");

            migrationBuilder.DropColumn(
                name: "ArchiveKey",
                table: "PurchasePriceListItems");

            migrationBuilder.DropColumn(
                name: "DeletedAt",
                table: "PurchasePriceListItems");

            migrationBuilder.DropColumn(
                name: "DeletedBy",
                table: "PurchasePriceListItems");

            migrationBuilder.DropColumn(
                name: "IsDeleted",
                table: "PurchasePriceListItems");

            migrationBuilder.DropColumn(
                name: "ArchiveKey",
                table: "PaymentAllocations");

            migrationBuilder.DropColumn(
                name: "DeletedAt",
                table: "PaymentAllocations");

            migrationBuilder.DropColumn(
                name: "DeletedBy",
                table: "PaymentAllocations");

            migrationBuilder.DropColumn(
                name: "IsDeleted",
                table: "PaymentAllocations");


            migrationBuilder.CreateIndex(
                name: "IX_PaymentAllocations_PaymentId_OpenItemId",
                table: "PaymentAllocations",
                columns: new[] { "PaymentId", "OpenItemId" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_PaymentAllocations_Payments_PaymentId",
                table: "PaymentAllocations",
                column: "PaymentId",
                principalTable: "Payments",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }
    }
}
