using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SOPDB.Migrations.MySql
{
    /// <inheritdoc />
    public partial class BusinessPartnerGroup20260727 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "CustomerGroupId",
                table: "BusinessPartners",
                type: "char(36)",
                nullable: true,
                collation: "ascii_general_ci");

            migrationBuilder.AddColumn<Guid>(
                name: "SupplierGroupId",
                table: "BusinessPartners",
                type: "char(36)",
                nullable: true,
                collation: "ascii_general_ci");

            migrationBuilder.AddColumn<DateTime>(
                name: "UpdatedAt",
                table: "BusinessPartners",
                type: "datetime(6)",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<Guid>(
                name: "UpdatedBy",
                table: "BusinessPartners",
                type: "char(36)",
                nullable: true,
                collation: "ascii_general_ci");

            migrationBuilder.AddColumn<long>(
                name: "Version",
                table: "BusinessPartners",
                type: "bigint",
                nullable: false,
                defaultValue: 0L);

            migrationBuilder.CreateTable(
                name: "BusinessPartnerGroups",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    Code = table.Column<string>(type: "varchar(50)", maxLength: 50, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    ReferenceCode = table.Column<string>(type: "varchar(100)", maxLength: 100, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Name = table.Column<string>(type: "varchar(150)", maxLength: 150, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    GroupKind = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    SalesPriceListId = table.Column<Guid>(type: "char(36)", nullable: true, collation: "ascii_general_ci"),
                    PurchasePriceListId = table.Column<Guid>(type: "char(36)", nullable: true, collation: "ascii_general_ci"),
                    PaymentTermId = table.Column<Guid>(type: "char(36)", nullable: true, collation: "ascii_general_ci"),
                    IsActive = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    InternalNote = table.Column<string>(type: "varchar(1000)", maxLength: 1000, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    CustomData = table.Column<string>(type: "longtext", nullable: false, defaultValue: "{}")
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    IsDeleted = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    DeletedBy = table.Column<Guid>(type: "char(36)", nullable: true, collation: "ascii_general_ci"),
                    CreatedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    UpdatedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    UpdatedBy = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    Version = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BusinessPartnerGroups", x => x.Id);
                    table.ForeignKey(
                        name: "FK_BusinessPartnerGroups_PaymentTerms_PaymentTermId",
                        column: x => x.PaymentTermId,
                        principalTable: "PaymentTerms",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BusinessPartnerGroups_PurchasePriceLists_PurchasePriceListId",
                        column: x => x.PurchasePriceListId,
                        principalTable: "PurchasePriceLists",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BusinessPartnerGroups_SalesPriceLists_SalesPriceListId",
                        column: x => x.SalesPriceListId,
                        principalTable: "SalesPriceLists",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BusinessPartnerGroups_Users_CreatedBy",
                        column: x => x.CreatedBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BusinessPartnerGroups_Users_DeletedBy",
                        column: x => x.DeletedBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BusinessPartnerGroups_Users_UpdatedBy",
                        column: x => x.UpdatedBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_BusinessPartners_CustomerGroupId",
                table: "BusinessPartners",
                column: "CustomerGroupId");

            migrationBuilder.CreateIndex(
                name: "IX_BusinessPartners_SupplierGroupId",
                table: "BusinessPartners",
                column: "SupplierGroupId");

            migrationBuilder.CreateIndex(
                name: "IX_BusinessPartners_UpdatedBy",
                table: "BusinessPartners",
                column: "UpdatedBy");

            migrationBuilder.CreateIndex(
                name: "IX_BusinessPartnerGroups_Code",
                table: "BusinessPartnerGroups",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_BusinessPartnerGroups_CreatedBy",
                table: "BusinessPartnerGroups",
                column: "CreatedBy");

            migrationBuilder.CreateIndex(
                name: "IX_BusinessPartnerGroups_DeletedBy",
                table: "BusinessPartnerGroups",
                column: "DeletedBy");

            migrationBuilder.CreateIndex(
                name: "IX_BusinessPartnerGroups_GroupKind_IsActive_IsDeleted",
                table: "BusinessPartnerGroups",
                columns: new[] { "GroupKind", "IsActive", "IsDeleted" });

            migrationBuilder.CreateIndex(
                name: "IX_BusinessPartnerGroups_PaymentTermId",
                table: "BusinessPartnerGroups",
                column: "PaymentTermId");

            migrationBuilder.CreateIndex(
                name: "IX_BusinessPartnerGroups_PurchasePriceListId",
                table: "BusinessPartnerGroups",
                column: "PurchasePriceListId");

            migrationBuilder.CreateIndex(
                name: "IX_BusinessPartnerGroups_ReferenceCode",
                table: "BusinessPartnerGroups",
                column: "ReferenceCode",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_BusinessPartnerGroups_SalesPriceListId",
                table: "BusinessPartnerGroups",
                column: "SalesPriceListId");

            migrationBuilder.CreateIndex(
                name: "IX_BusinessPartnerGroups_UpdatedBy",
                table: "BusinessPartnerGroups",
                column: "UpdatedBy");

            migrationBuilder.AddForeignKey(
                name: "FK_BusinessPartners_BusinessPartnerGroups_CustomerGroupId",
                table: "BusinessPartners",
                column: "CustomerGroupId",
                principalTable: "BusinessPartnerGroups",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_BusinessPartners_BusinessPartnerGroups_SupplierGroupId",
                table: "BusinessPartners",
                column: "SupplierGroupId",
                principalTable: "BusinessPartnerGroups",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_BusinessPartners_Users_UpdatedBy",
                table: "BusinessPartners",
                column: "UpdatedBy",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_BusinessPartners_BusinessPartnerGroups_CustomerGroupId",
                table: "BusinessPartners");

            migrationBuilder.DropForeignKey(
                name: "FK_BusinessPartners_BusinessPartnerGroups_SupplierGroupId",
                table: "BusinessPartners");

            migrationBuilder.DropForeignKey(
                name: "FK_BusinessPartners_Users_UpdatedBy",
                table: "BusinessPartners");

            migrationBuilder.DropTable(
                name: "BusinessPartnerGroups");

            migrationBuilder.DropIndex(
                name: "IX_BusinessPartners_CustomerGroupId",
                table: "BusinessPartners");

            migrationBuilder.DropIndex(
                name: "IX_BusinessPartners_SupplierGroupId",
                table: "BusinessPartners");

            migrationBuilder.DropIndex(
                name: "IX_BusinessPartners_UpdatedBy",
                table: "BusinessPartners");

            migrationBuilder.DropColumn(
                name: "CustomerGroupId",
                table: "BusinessPartners");

            migrationBuilder.DropColumn(
                name: "SupplierGroupId",
                table: "BusinessPartners");

            migrationBuilder.DropColumn(
                name: "UpdatedAt",
                table: "BusinessPartners");

            migrationBuilder.DropColumn(
                name: "UpdatedBy",
                table: "BusinessPartners");

            migrationBuilder.DropColumn(
                name: "Version",
                table: "BusinessPartners");
        }
    }
}
