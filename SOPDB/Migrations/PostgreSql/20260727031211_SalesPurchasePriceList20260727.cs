using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SOPDB.Migrations.PostgreSql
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
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Kind = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    PriceListVersionId = table.Column<Guid>(type: "uuid", nullable: false),
                    FileName = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    ContentHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    RowsJson = table.Column<string>(type: "text", nullable: false),
                    RowCount = table.Column<int>(type: "integer", nullable: false),
                    ErrorCount = table.Column<int>(type: "integer", nullable: false),
                    WarningCount = table.Column<int>(type: "integer", nullable: false),
                    Status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uuid", nullable: false),
                    ExpiresAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CommittedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    CommittedBy = table.Column<Guid>(type: "uuid", nullable: true),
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
                });

            migrationBuilder.CreateTable(
                name: "PurchasePriceLists",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    ReferenceCode = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    Name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    CurrencyId = table.Column<Guid>(type: "uuid", nullable: false),
                    BranchId = table.Column<Guid>(type: "uuid", nullable: true),
                    TaxInclusive = table.Column<bool>(type: "boolean", nullable: false),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
                    InternalNote = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    CustomData = table.Column<string>(type: "text", nullable: false, defaultValue: "{}"),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    DeletedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uuid", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedBy = table.Column<Guid>(type: "uuid", nullable: false),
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
                });

            migrationBuilder.CreateTable(
                name: "SalesPriceLists",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    ReferenceCode = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    Name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    CurrencyId = table.Column<Guid>(type: "uuid", nullable: false),
                    BranchId = table.Column<Guid>(type: "uuid", nullable: true),
                    TaxInclusive = table.Column<bool>(type: "boolean", nullable: false),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
                    InternalNote = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    CustomData = table.Column<string>(type: "text", nullable: false, defaultValue: "{}"),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    DeletedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uuid", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedBy = table.Column<Guid>(type: "uuid", nullable: false),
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
                });

            migrationBuilder.CreateTable(
                name: "PurchasePriceListVersions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    PurchasePriceListId = table.Column<Guid>(type: "uuid", nullable: false),
                    VersionNo = table.Column<int>(type: "integer", nullable: false),
                    ValidFrom = table.Column<DateOnly>(type: "date", nullable: false),
                    ValidTo = table.Column<DateOnly>(type: "date", nullable: false),
                    Status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    SupersedesVersionId = table.Column<Guid>(type: "uuid", nullable: true),
                    PublishedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    PublishedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uuid", nullable: false),
                    Version = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PurchasePriceListVersions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PurchasePriceListVersions_PurchasePriceListVersions_Superse~",
                        column: x => x.SupersedesVersionId,
                        principalTable: "PurchasePriceListVersions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PurchasePriceListVersions_PurchasePriceLists_PurchasePriceL~",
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
                });

            migrationBuilder.CreateTable(
                name: "SalesPriceListVersions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    SalesPriceListId = table.Column<Guid>(type: "uuid", nullable: false),
                    VersionNo = table.Column<int>(type: "integer", nullable: false),
                    ValidFrom = table.Column<DateOnly>(type: "date", nullable: false),
                    ValidTo = table.Column<DateOnly>(type: "date", nullable: false),
                    Status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    SupersedesVersionId = table.Column<Guid>(type: "uuid", nullable: true),
                    PublishedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    PublishedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uuid", nullable: false),
                    Version = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SalesPriceListVersions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SalesPriceListVersions_SalesPriceListVersions_SupersedesVer~",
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
                });

            migrationBuilder.CreateTable(
                name: "PurchasePriceListItems",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    PurchasePriceListVersionId = table.Column<Guid>(type: "uuid", nullable: false),
                    ProductSupplierId = table.Column<Guid>(type: "uuid", nullable: false),
                    UnitOfMeasureId = table.Column<Guid>(type: "uuid", nullable: false),
                    MinimumQuantity = table.Column<decimal>(type: "numeric(19,6)", precision: 19, scale: 6, nullable: false),
                    UnitPrice = table.Column<decimal>(type: "numeric(19,6)", precision: 19, scale: 6, nullable: false),
                    InternalNote = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uuid", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedBy = table.Column<Guid>(type: "uuid", nullable: false),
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
                        name: "FK_PurchasePriceListItems_PurchasePriceListVersions_PurchasePr~",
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
                });

            migrationBuilder.CreateTable(
                name: "SalesPriceListItems",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    SalesPriceListVersionId = table.Column<Guid>(type: "uuid", nullable: false),
                    ProductId = table.Column<Guid>(type: "uuid", nullable: false),
                    UnitOfMeasureId = table.Column<Guid>(type: "uuid", nullable: false),
                    MinimumQuantity = table.Column<decimal>(type: "numeric(19,6)", precision: 19, scale: 6, nullable: false),
                    UnitPrice = table.Column<decimal>(type: "numeric(19,6)", precision: 19, scale: 6, nullable: false),
                    InternalNote = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uuid", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedBy = table.Column<Guid>(type: "uuid", nullable: false),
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
                        name: "FK_SalesPriceListItems_SalesPriceListVersions_SalesPriceListVe~",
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
                });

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
                name: "IX_PurchasePriceListItems_PurchasePriceListVersionId_ProductSu~",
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
                name: "IX_PurchasePriceListVersions_PurchasePriceListId_Status_ValidF~",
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
                name: "IX_SalesPriceListItems_SalesPriceListVersionId_ProductId_UnitO~",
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
                name: "IX_SalesPriceListVersions_SalesPriceListId_Status_ValidFrom_Va~",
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
