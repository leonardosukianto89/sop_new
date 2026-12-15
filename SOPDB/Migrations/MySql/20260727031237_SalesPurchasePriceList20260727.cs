using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SOPDB.Migrations.MySql
{
    /// <inheritdoc />
    public partial class SalesPurchasePriceList20260727 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "PriceListImportBatches",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    Kind = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    PriceListVersionId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    FileName = table.Column<string>(type: "varchar(255)", maxLength: 255, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    ContentHash = table.Column<string>(type: "varchar(64)", maxLength: 64, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    RowsJson = table.Column<string>(type: "longtext", nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    RowCount = table.Column<int>(type: "int", nullable: false),
                    ErrorCount = table.Column<int>(type: "int", nullable: false),
                    WarningCount = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    CreatedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    ExpiresAt = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    CommittedAt = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    CommittedBy = table.Column<Guid>(type: "char(36)", nullable: true, collation: "ascii_general_ci"),
                    Version = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PriceListImportBatches", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PriceListImportBatches_Users_CommittedBy",
                        column: x => x.CommittedBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PriceListImportBatches_Users_CreatedBy",
                        column: x => x.CreatedBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "PurchasePriceLists",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    Code = table.Column<string>(type: "varchar(50)", maxLength: 50, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    ReferenceCode = table.Column<string>(type: "varchar(100)", maxLength: 100, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Name = table.Column<string>(type: "varchar(150)", maxLength: 150, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    CurrencyId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    BranchId = table.Column<Guid>(type: "char(36)", nullable: true, collation: "ascii_general_ci"),
                    TaxInclusive = table.Column<bool>(type: "tinyint(1)", nullable: false),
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
                    table.PrimaryKey("PK_PurchasePriceLists", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PurchasePriceLists_Branches_BranchId",
                        column: x => x.BranchId,
                        principalTable: "Branches",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PurchasePriceLists_Currencies_CurrencyId",
                        column: x => x.CurrencyId,
                        principalTable: "Currencies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PurchasePriceLists_Users_CreatedBy",
                        column: x => x.CreatedBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PurchasePriceLists_Users_DeletedBy",
                        column: x => x.DeletedBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PurchasePriceLists_Users_UpdatedBy",
                        column: x => x.UpdatedBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "SalesPriceLists",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    Code = table.Column<string>(type: "varchar(50)", maxLength: 50, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    ReferenceCode = table.Column<string>(type: "varchar(100)", maxLength: 100, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Name = table.Column<string>(type: "varchar(150)", maxLength: 150, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    CurrencyId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    BranchId = table.Column<Guid>(type: "char(36)", nullable: true, collation: "ascii_general_ci"),
                    TaxInclusive = table.Column<bool>(type: "tinyint(1)", nullable: false),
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
                    table.PrimaryKey("PK_SalesPriceLists", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SalesPriceLists_Branches_BranchId",
                        column: x => x.BranchId,
                        principalTable: "Branches",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SalesPriceLists_Currencies_CurrencyId",
                        column: x => x.CurrencyId,
                        principalTable: "Currencies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SalesPriceLists_Users_CreatedBy",
                        column: x => x.CreatedBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SalesPriceLists_Users_DeletedBy",
                        column: x => x.DeletedBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SalesPriceLists_Users_UpdatedBy",
                        column: x => x.UpdatedBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "PurchasePriceListVersions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    PurchasePriceListId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    VersionNo = table.Column<int>(type: "int", nullable: false),
                    ValidFrom = table.Column<DateOnly>(type: "date", nullable: false),
                    ValidTo = table.Column<DateOnly>(type: "date", nullable: false),
                    Status = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    SupersedesVersionId = table.Column<Guid>(type: "char(36)", nullable: true, collation: "ascii_general_ci"),
                    PublishedAt = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    PublishedBy = table.Column<Guid>(type: "char(36)", nullable: true, collation: "ascii_general_ci"),
                    CreatedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    Version = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PurchasePriceListVersions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PurchasePriceListVersions_PurchasePriceListVersions_Supersed~",
                        column: x => x.SupersedesVersionId,
                        principalTable: "PurchasePriceListVersions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PurchasePriceListVersions_PurchasePriceLists_PurchasePriceLi~",
                        column: x => x.PurchasePriceListId,
                        principalTable: "PurchasePriceLists",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PurchasePriceListVersions_Users_CreatedBy",
                        column: x => x.CreatedBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PurchasePriceListVersions_Users_PublishedBy",
                        column: x => x.PublishedBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "SalesPriceListVersions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    SalesPriceListId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    VersionNo = table.Column<int>(type: "int", nullable: false),
                    ValidFrom = table.Column<DateOnly>(type: "date", nullable: false),
                    ValidTo = table.Column<DateOnly>(type: "date", nullable: false),
                    Status = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    SupersedesVersionId = table.Column<Guid>(type: "char(36)", nullable: true, collation: "ascii_general_ci"),
                    PublishedAt = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    PublishedBy = table.Column<Guid>(type: "char(36)", nullable: true, collation: "ascii_general_ci"),
                    CreatedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    Version = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SalesPriceListVersions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SalesPriceListVersions_SalesPriceListVersions_SupersedesVers~",
                        column: x => x.SupersedesVersionId,
                        principalTable: "SalesPriceListVersions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SalesPriceListVersions_SalesPriceLists_SalesPriceListId",
                        column: x => x.SalesPriceListId,
                        principalTable: "SalesPriceLists",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SalesPriceListVersions_Users_CreatedBy",
                        column: x => x.CreatedBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SalesPriceListVersions_Users_PublishedBy",
                        column: x => x.PublishedBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "PurchasePriceListItems",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    PurchasePriceListVersionId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    ProductSupplierId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    UnitOfMeasureId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    MinimumQuantity = table.Column<decimal>(type: "decimal(19,6)", precision: 19, scale: 6, nullable: false),
                    UnitPrice = table.Column<decimal>(type: "decimal(19,6)", precision: 19, scale: 6, nullable: false),
                    InternalNote = table.Column<string>(type: "varchar(1000)", maxLength: 1000, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    CreatedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    UpdatedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    UpdatedBy = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    Version = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PurchasePriceListItems", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PurchasePriceListItems_ProductSuppliers_ProductSupplierId",
                        column: x => x.ProductSupplierId,
                        principalTable: "ProductSuppliers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PurchasePriceListItems_PurchasePriceListVersions_PurchasePri~",
                        column: x => x.PurchasePriceListVersionId,
                        principalTable: "PurchasePriceListVersions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PurchasePriceListItems_UnitsOfMeasure_UnitOfMeasureId",
                        column: x => x.UnitOfMeasureId,
                        principalTable: "UnitsOfMeasure",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PurchasePriceListItems_Users_CreatedBy",
                        column: x => x.CreatedBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PurchasePriceListItems_Users_UpdatedBy",
                        column: x => x.UpdatedBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "SalesPriceListItems",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    SalesPriceListVersionId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    ProductId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    UnitOfMeasureId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    MinimumQuantity = table.Column<decimal>(type: "decimal(19,6)", precision: 19, scale: 6, nullable: false),
                    UnitPrice = table.Column<decimal>(type: "decimal(19,6)", precision: 19, scale: 6, nullable: false),
                    InternalNote = table.Column<string>(type: "varchar(1000)", maxLength: 1000, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    CreatedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    UpdatedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    UpdatedBy = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    Version = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SalesPriceListItems", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SalesPriceListItems_Products_ProductId",
                        column: x => x.ProductId,
                        principalTable: "Products",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SalesPriceListItems_SalesPriceListVersions_SalesPriceListVer~",
                        column: x => x.SalesPriceListVersionId,
                        principalTable: "SalesPriceListVersions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SalesPriceListItems_UnitsOfMeasure_UnitOfMeasureId",
                        column: x => x.UnitOfMeasureId,
                        principalTable: "UnitsOfMeasure",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SalesPriceListItems_Users_CreatedBy",
                        column: x => x.CreatedBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SalesPriceListItems_Users_UpdatedBy",
                        column: x => x.UpdatedBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_PriceListImportBatches_CommittedBy",
                table: "PriceListImportBatches",
                column: "CommittedBy");

            migrationBuilder.CreateIndex(
                name: "IX_PriceListImportBatches_CreatedBy",
                table: "PriceListImportBatches",
                column: "CreatedBy");

            migrationBuilder.CreateIndex(
                name: "IX_PriceListImportBatches_Kind_PriceListVersionId_CreatedAt",
                table: "PriceListImportBatches",
                columns: new[] { "Kind", "PriceListVersionId", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_PriceListImportBatches_Status_ExpiresAt",
                table: "PriceListImportBatches",
                columns: new[] { "Status", "ExpiresAt" });

            migrationBuilder.CreateIndex(
                name: "IX_PurchasePriceListItems_CreatedBy",
                table: "PurchasePriceListItems",
                column: "CreatedBy");

            migrationBuilder.CreateIndex(
                name: "IX_PurchasePriceListItems_ProductSupplierId",
                table: "PurchasePriceListItems",
                column: "ProductSupplierId");

            migrationBuilder.CreateIndex(
                name: "IX_PurchasePriceListItems_PurchasePriceListVersionId_ProductSup~",
                table: "PurchasePriceListItems",
                columns: new[] { "PurchasePriceListVersionId", "ProductSupplierId", "UnitOfMeasureId", "MinimumQuantity" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PurchasePriceListItems_UnitOfMeasureId",
                table: "PurchasePriceListItems",
                column: "UnitOfMeasureId");

            migrationBuilder.CreateIndex(
                name: "IX_PurchasePriceListItems_UpdatedBy",
                table: "PurchasePriceListItems",
                column: "UpdatedBy");

            migrationBuilder.CreateIndex(
                name: "IX_PurchasePriceLists_BranchId",
                table: "PurchasePriceLists",
                column: "BranchId");

            migrationBuilder.CreateIndex(
                name: "IX_PurchasePriceLists_Code",
                table: "PurchasePriceLists",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PurchasePriceLists_CreatedBy",
                table: "PurchasePriceLists",
                column: "CreatedBy");

            migrationBuilder.CreateIndex(
                name: "IX_PurchasePriceLists_CurrencyId_BranchId_IsActive",
                table: "PurchasePriceLists",
                columns: new[] { "CurrencyId", "BranchId", "IsActive" });

            migrationBuilder.CreateIndex(
                name: "IX_PurchasePriceLists_DeletedBy",
                table: "PurchasePriceLists",
                column: "DeletedBy");

            migrationBuilder.CreateIndex(
                name: "IX_PurchasePriceLists_IsDeleted",
                table: "PurchasePriceLists",
                column: "IsDeleted");

            migrationBuilder.CreateIndex(
                name: "IX_PurchasePriceLists_ReferenceCode",
                table: "PurchasePriceLists",
                column: "ReferenceCode",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PurchasePriceLists_UpdatedBy",
                table: "PurchasePriceLists",
                column: "UpdatedBy");

            migrationBuilder.CreateIndex(
                name: "IX_PurchasePriceListVersions_CreatedBy",
                table: "PurchasePriceListVersions",
                column: "CreatedBy");

            migrationBuilder.CreateIndex(
                name: "IX_PurchasePriceListVersions_PublishedBy",
                table: "PurchasePriceListVersions",
                column: "PublishedBy");

            migrationBuilder.CreateIndex(
                name: "IX_PurchasePriceListVersions_PurchasePriceListId_Status_ValidFr~",
                table: "PurchasePriceListVersions",
                columns: new[] { "PurchasePriceListId", "Status", "ValidFrom", "ValidTo" });

            migrationBuilder.CreateIndex(
                name: "IX_PurchasePriceListVersions_PurchasePriceListId_VersionNo",
                table: "PurchasePriceListVersions",
                columns: new[] { "PurchasePriceListId", "VersionNo" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PurchasePriceListVersions_SupersedesVersionId",
                table: "PurchasePriceListVersions",
                column: "SupersedesVersionId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SalesPriceListItems_CreatedBy",
                table: "SalesPriceListItems",
                column: "CreatedBy");

            migrationBuilder.CreateIndex(
                name: "IX_SalesPriceListItems_ProductId",
                table: "SalesPriceListItems",
                column: "ProductId");

            migrationBuilder.CreateIndex(
                name: "IX_SalesPriceListItems_SalesPriceListVersionId_ProductId_UnitOf~",
                table: "SalesPriceListItems",
                columns: new[] { "SalesPriceListVersionId", "ProductId", "UnitOfMeasureId", "MinimumQuantity" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SalesPriceListItems_UnitOfMeasureId",
                table: "SalesPriceListItems",
                column: "UnitOfMeasureId");

            migrationBuilder.CreateIndex(
                name: "IX_SalesPriceListItems_UpdatedBy",
                table: "SalesPriceListItems",
                column: "UpdatedBy");

            migrationBuilder.CreateIndex(
                name: "IX_SalesPriceLists_BranchId",
                table: "SalesPriceLists",
                column: "BranchId");

            migrationBuilder.CreateIndex(
                name: "IX_SalesPriceLists_Code",
                table: "SalesPriceLists",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SalesPriceLists_CreatedBy",
                table: "SalesPriceLists",
                column: "CreatedBy");

            migrationBuilder.CreateIndex(
                name: "IX_SalesPriceLists_CurrencyId_BranchId_IsActive",
                table: "SalesPriceLists",
                columns: new[] { "CurrencyId", "BranchId", "IsActive" });

            migrationBuilder.CreateIndex(
                name: "IX_SalesPriceLists_DeletedBy",
                table: "SalesPriceLists",
                column: "DeletedBy");

            migrationBuilder.CreateIndex(
                name: "IX_SalesPriceLists_IsDeleted",
                table: "SalesPriceLists",
                column: "IsDeleted");

            migrationBuilder.CreateIndex(
                name: "IX_SalesPriceLists_ReferenceCode",
                table: "SalesPriceLists",
                column: "ReferenceCode",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SalesPriceLists_UpdatedBy",
                table: "SalesPriceLists",
                column: "UpdatedBy");

            migrationBuilder.CreateIndex(
                name: "IX_SalesPriceListVersions_CreatedBy",
                table: "SalesPriceListVersions",
                column: "CreatedBy");

            migrationBuilder.CreateIndex(
                name: "IX_SalesPriceListVersions_PublishedBy",
                table: "SalesPriceListVersions",
                column: "PublishedBy");

            migrationBuilder.CreateIndex(
                name: "IX_SalesPriceListVersions_SalesPriceListId_Status_ValidFrom_Val~",
                table: "SalesPriceListVersions",
                columns: new[] { "SalesPriceListId", "Status", "ValidFrom", "ValidTo" });

            migrationBuilder.CreateIndex(
                name: "IX_SalesPriceListVersions_SalesPriceListId_VersionNo",
                table: "SalesPriceListVersions",
                columns: new[] { "SalesPriceListId", "VersionNo" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SalesPriceListVersions_SupersedesVersionId",
                table: "SalesPriceListVersions",
                column: "SupersedesVersionId",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PriceListImportBatches");

            migrationBuilder.DropTable(
                name: "PurchasePriceListItems");

            migrationBuilder.DropTable(
                name: "SalesPriceListItems");

            migrationBuilder.DropTable(
                name: "PurchasePriceListVersions");

            migrationBuilder.DropTable(
                name: "SalesPriceListVersions");

            migrationBuilder.DropTable(
                name: "PurchasePriceLists");

            migrationBuilder.DropTable(
                name: "SalesPriceLists");
        }
    }
}
