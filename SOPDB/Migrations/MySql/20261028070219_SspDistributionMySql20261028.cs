using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SOPDB.Migrations.MySql
{
    /// <inheritdoc />
    public partial class SspDistributionMySql20261028 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Condition",
                table: "StockLotSerials",
                type: "varchar(30)",
                maxLength: 30,
                nullable: false,
                defaultValue: "")
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<Guid>(
                name: "ConditionId",
                table: "StockLotSerials",
                type: "char(36)",
                nullable: true,
                collation: "ascii_general_ci");

            migrationBuilder.AddColumn<string>(
                name: "EngineNumber",
                table: "StockLotSerials",
                type: "varchar(100)",
                maxLength: 100,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<string>(
                name: "Note",
                table: "StockLotSerials",
                type: "varchar(500)",
                maxLength: 500,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<Guid>(
                name: "PurchaseReceiptLineId",
                table: "StockLotSerials",
                type: "char(36)",
                nullable: true,
                collation: "ascii_general_ci");

            migrationBuilder.AddColumn<DateTime>(
                name: "ReceivedAt",
                table: "StockLotSerials",
                type: "datetime(6)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Shelf",
                table: "StockLotSerials",
                type: "varchar(100)",
                maxLength: 100,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<Guid>(
                name: "SupplierId",
                table: "StockLotSerials",
                type: "char(36)",
                nullable: true,
                collation: "ascii_general_ci");

            migrationBuilder.AddColumn<decimal>(
                name: "UnitCost",
                table: "StockLotSerials",
                type: "decimal(19,6)",
                precision: 19,
                scale: 6,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<long>(
                name: "Version",
                table: "StockLotSerials",
                type: "bigint",
                nullable: false,
                defaultValue: 0L);

            migrationBuilder.AddColumn<decimal>(
                name: "CreditExposureAfterSnapshot",
                table: "SalesInvoices",
                type: "decimal(19,6)",
                precision: 19,
                scale: 6,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "CreditExposureBeforeSnapshot",
                table: "SalesInvoices",
                type: "decimal(19,6)",
                precision: 19,
                scale: 6,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "CreditLimitSnapshot",
                table: "SalesInvoices",
                type: "decimal(19,6)",
                precision: 19,
                scale: 6,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "DeliveryNoteNumber",
                table: "SalesInvoices",
                type: "varchar(100)",
                maxLength: 100,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<DateOnly>(
                name: "ReferenceDate",
                table: "SalesInvoices",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ReferenceNumber",
                table: "SalesInvoices",
                type: "varchar(100)",
                maxLength: 100,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<Guid>(
                name: "SalespersonId",
                table: "SalesInvoices",
                type: "char(36)",
                nullable: true,
                collation: "ascii_general_ci");

            migrationBuilder.AddColumn<string>(
                name: "TaxInvoiceNumber",
                table: "SalesInvoices",
                type: "varchar(100)",
                maxLength: 100,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<string>(
                name: "ResultJson",
                table: "ReportExecutions",
                type: "longtext",
                nullable: false)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<Guid>(
                name: "ColorId",
                table: "Products",
                type: "char(36)",
                nullable: true,
                collation: "ascii_general_ci");

            migrationBuilder.AddColumn<Guid>(
                name: "ConditionId",
                table: "Products",
                type: "char(36)",
                nullable: true,
                collation: "ascii_general_ci");

            migrationBuilder.AddColumn<Guid>(
                name: "DistributionGroupId",
                table: "Products",
                type: "char(36)",
                nullable: true,
                collation: "ascii_general_ci");

            migrationBuilder.AddColumn<string>(
                name: "LegacyCode",
                table: "Products",
                type: "varchar(50)",
                maxLength: 50,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<decimal>(
                name: "MinimumSellingPrice",
                table: "Products",
                type: "decimal(19,6)",
                precision: 19,
                scale: 6,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<Guid>(
                name: "ModelId",
                table: "Products",
                type: "char(36)",
                nullable: true,
                collation: "ascii_general_ci");

            migrationBuilder.AddColumn<string>(
                name: "Variant",
                table: "Products",
                type: "varchar(100)",
                maxLength: 100,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<decimal>(
                name: "FeeAmount",
                table: "Payments",
                type: "decimal(19,4)",
                precision: 19,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "SequenceReference",
                table: "Payments",
                type: "varchar(80)",
                maxLength: 80,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<DateOnly>(
                name: "BouncedDate",
                table: "PaymentInstruments",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "ClearedDate",
                table: "PaymentInstruments",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "DepositedDate",
                table: "PaymentInstruments",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "FeeAmount",
                table: "PaymentAllocations",
                type: "decimal(19,4)",
                precision: 19,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "MethodReference",
                table: "PaymentAllocations",
                type: "varchar(80)",
                maxLength: 80,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<string>(
                name: "ReferenceNumber",
                table: "PaymentAllocations",
                type: "varchar(100)",
                maxLength: 100,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<string>(
                name: "SequenceReference",
                table: "PaymentAllocations",
                type: "varchar(80)",
                maxLength: 80,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<decimal>(
                name: "NonCashSettledAmount",
                table: "OpenItems",
                type: "decimal(19,4)",
                precision: 19,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<Guid>(
                name: "AreaId",
                table: "BusinessPartners",
                type: "char(36)",
                nullable: true,
                collation: "ascii_general_ci");

            migrationBuilder.AddColumn<DateOnly>(
                name: "BirthDate",
                table: "BusinessPartners",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "BlacklistReason",
                table: "BusinessPartners",
                type: "varchar(500)",
                maxLength: 500,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<bool>(
                name: "BlockOverdue",
                table: "BusinessPartners",
                type: "tinyint(1)",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<Guid>(
                name: "BranchId",
                table: "BusinessPartners",
                type: "char(36)",
                nullable: true,
                collation: "ascii_general_ci");

            migrationBuilder.AddColumn<Guid>(
                name: "CityId",
                table: "BusinessPartners",
                type: "char(36)",
                nullable: true,
                collation: "ascii_general_ci");

            migrationBuilder.AddColumn<decimal>(
                name: "CreditLimit",
                table: "BusinessPartners",
                type: "decimal(19,6)",
                precision: 19,
                scale: 6,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<Guid>(
                name: "CreditLimitCurrencyId",
                table: "BusinessPartners",
                type: "char(36)",
                nullable: true,
                collation: "ascii_general_ci");

            migrationBuilder.AddColumn<Guid>(
                name: "CustomerClassId",
                table: "BusinessPartners",
                type: "char(36)",
                nullable: true,
                collation: "ascii_general_ci");

            migrationBuilder.AddColumn<Guid>(
                name: "CustomerTypeId",
                table: "BusinessPartners",
                type: "char(36)",
                nullable: true,
                collation: "ascii_general_ci");

            migrationBuilder.AddColumn<decimal>(
                name: "DefaultDiscountPercent",
                table: "BusinessPartners",
                type: "decimal(9,6)",
                precision: 9,
                scale: 6,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<Guid>(
                name: "DefaultPaymentTermId",
                table: "BusinessPartners",
                type: "char(36)",
                nullable: true,
                collation: "ascii_general_ci");

            migrationBuilder.AddColumn<bool>(
                name: "EnforceCreditLimit",
                table: "BusinessPartners",
                type: "tinyint(1)",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "Fax",
                table: "BusinessPartners",
                type: "varchar(50)",
                maxLength: 50,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<string>(
                name: "InternalNote",
                table: "BusinessPartners",
                type: "varchar(2000)",
                maxLength: 2000,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<bool>(
                name: "IsBlacklisted",
                table: "BusinessPartners",
                type: "tinyint(1)",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "LegacyCode",
                table: "BusinessPartners",
                type: "varchar(50)",
                maxLength: 50,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<string>(
                name: "MemberNumber",
                table: "BusinessPartners",
                type: "varchar(50)",
                maxLength: 50,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<string>(
                name: "Mobile",
                table: "BusinessPartners",
                type: "varchar(50)",
                maxLength: 50,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<string>(
                name: "NationalId",
                table: "BusinessPartners",
                type: "varchar(30)",
                maxLength: 30,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<string>(
                name: "OwnerName",
                table: "BusinessPartners",
                type: "varchar(200)",
                maxLength: 200,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<string>(
                name: "Phone2",
                table: "BusinessPartners",
                type: "varchar(50)",
                maxLength: 50,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<string>(
                name: "PostalCode",
                table: "BusinessPartners",
                type: "varchar(20)",
                maxLength: 20,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<Guid>(
                name: "ProvinceId",
                table: "BusinessPartners",
                type: "char(36)",
                nullable: true,
                collation: "ascii_general_ci");

            migrationBuilder.AddColumn<Guid>(
                name: "SalespersonId",
                table: "BusinessPartners",
                type: "char(36)",
                nullable: true,
                collation: "ascii_general_ci");

            migrationBuilder.AddColumn<string>(
                name: "TaxAddress",
                table: "BusinessPartners",
                type: "varchar(1000)",
                maxLength: 1000,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<string>(
                name: "TaxName",
                table: "BusinessPartners",
                type: "varchar(200)",
                maxLength: 200,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<string>(
                name: "Website",
                table: "BusinessPartners",
                type: "varchar(300)",
                maxLength: 300,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "DistributionReferences",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    Kind = table.Column<string>(type: "varchar(30)", maxLength: 30, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Code = table.Column<string>(type: "varchar(50)", maxLength: 50, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Name = table.Column<string>(type: "varchar(200)", maxLength: 200, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    ParentId = table.Column<Guid>(type: "char(36)", nullable: true, collation: "ascii_general_ci"),
                    BranchId = table.Column<Guid>(type: "char(36)", nullable: true, collation: "ascii_general_ci"),
                    UserId = table.Column<Guid>(type: "char(36)", nullable: true, collation: "ascii_general_ci"),
                    BrandId = table.Column<Guid>(type: "char(36)", nullable: true, collation: "ascii_general_ci"),
                    CanSell = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    CanTransfer = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    IsActive = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    Note = table.Column<string>(type: "varchar(1000)", maxLength: 1000, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Version = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DistributionReferences", x => x.Id);
                    table.ForeignKey(
                        name: "FK_DistributionReferences_Branches_BranchId",
                        column: x => x.BranchId,
                        principalTable: "Branches",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DistributionReferences_DistributionReferences_ParentId",
                        column: x => x.ParentId,
                        principalTable: "DistributionReferences",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DistributionReferences_ProductBrands_BrandId",
                        column: x => x.BrandId,
                        principalTable: "ProductBrands",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DistributionReferences_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "InventoryCostLayers",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    ProductId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    WarehouseId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    StockLotSerialId = table.Column<Guid>(type: "char(36)", nullable: true, collation: "ascii_general_ci"),
                    SourceLedgerId = table.Column<Guid>(type: "char(36)", nullable: true, collation: "ascii_general_ci"),
                    SourceKey = table.Column<string>(type: "varchar(120)", maxLength: 120, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    ReceivedQuantity = table.Column<decimal>(type: "decimal(24,8)", precision: 24, scale: 8, nullable: false),
                    RemainingQuantity = table.Column<decimal>(type: "decimal(24,8)", precision: 24, scale: 8, nullable: false),
                    UnitCost = table.Column<decimal>(type: "decimal(24,8)", precision: 24, scale: 8, nullable: false),
                    ReceivedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    Version = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InventoryCostLayers", x => x.Id);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "OpenItemSettlementEvents",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    OpenItemId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    SourceType = table.Column<string>(type: "varchar(30)", maxLength: 30, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    SourceId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    SourceNumber = table.Column<string>(type: "varchar(50)", maxLength: 50, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    EffectiveDate = table.Column<DateOnly>(type: "date", nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "char(36)", nullable: true, collation: "ascii_general_ci")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OpenItemSettlementEvents", x => x.Id);
                    table.ForeignKey(
                        name: "FK_OpenItemSettlementEvents_OpenItems_OpenItemId",
                        column: x => x.OpenItemId,
                        principalTable: "OpenItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "OperationalAccountMappings",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    Role = table.Column<string>(type: "varchar(40)", maxLength: 40, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    FinanceAccountId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    Version = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OperationalAccountMappings", x => x.Id);
                    table.ForeignKey(
                        name: "FK_OperationalAccountMappings_FinanceAccounts_FinanceAccountId",
                        column: x => x.FinanceAccountId,
                        principalTable: "FinanceAccounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "ReportArtifacts",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    ReportExportId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    Status = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Error = table.Column<string>(type: "varchar(1000)", maxLength: 1000, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Sha256 = table.Column<string>(type: "varchar(64)", maxLength: 64, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    SizeBytes = table.Column<long>(type: "bigint", nullable: false),
                    CompletedAt = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    Version = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReportArtifacts", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ReportArtifacts_ReportExports_ReportExportId",
                        column: x => x.ReportExportId,
                        principalTable: "ReportExports",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "StockUnitEvents",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    StockLotSerialId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    ProductId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    BranchId = table.Column<Guid>(type: "char(36)", nullable: true, collation: "ascii_general_ci"),
                    FromWarehouseId = table.Column<Guid>(type: "char(36)", nullable: true, collation: "ascii_general_ci"),
                    ToWarehouseId = table.Column<Guid>(type: "char(36)", nullable: true, collation: "ascii_general_ci"),
                    EventType = table.Column<string>(type: "varchar(30)", maxLength: 30, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    SourceType = table.Column<string>(type: "varchar(30)", maxLength: 30, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    SourceId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    SourceLineId = table.Column<Guid>(type: "char(36)", nullable: true, collation: "ascii_general_ci"),
                    SourceNumber = table.Column<string>(type: "varchar(50)", maxLength: 50, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    BusinessPartnerId = table.Column<Guid>(type: "char(36)", nullable: true, collation: "ascii_general_ci"),
                    PreviousCondition = table.Column<string>(type: "varchar(30)", maxLength: 30, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Condition = table.Column<string>(type: "varchar(30)", maxLength: 30, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Note = table.Column<string>(type: "varchar(500)", maxLength: 500, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    EffectiveAt = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "char(36)", nullable: true, collation: "ascii_general_ci")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StockUnitEvents", x => x.Id);
                    table.ForeignKey(
                        name: "FK_StockUnitEvents_Products_ProductId",
                        column: x => x.ProductId,
                        principalTable: "Products",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_StockUnitEvents_StockLotSerials_StockLotSerialId",
                        column: x => x.StockLotSerialId,
                        principalTable: "StockLotSerials",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "StockUnitSales",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    StockLotSerialId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    SalesGoodsIssueLineId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    SalesOrderLineId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    SalesInvoiceLineId = table.Column<Guid>(type: "char(36)", nullable: true, collation: "ascii_general_ci"),
                    Number = table.Column<string>(type: "varchar(100)", maxLength: 100, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Imei1 = table.Column<string>(type: "varchar(100)", maxLength: 100, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Imei2 = table.Column<string>(type: "varchar(100)", maxLength: 100, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    EngineNumber = table.Column<string>(type: "varchar(100)", maxLength: 100, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Condition = table.Column<string>(type: "varchar(30)", maxLength: 30, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Note = table.Column<string>(type: "varchar(500)", maxLength: 500, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    IsReturned = table.Column<bool>(type: "tinyint(1)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StockUnitSales", x => x.Id);
                    table.ForeignKey(
                        name: "FK_StockUnitSales_SalesGoodsIssueLines_SalesGoodsIssueLineId",
                        column: x => x.SalesGoodsIssueLineId,
                        principalTable: "SalesGoodsIssueLines",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_StockUnitSales_SalesInvoiceLines_SalesInvoiceLineId",
                        column: x => x.SalesInvoiceLineId,
                        principalTable: "SalesInvoiceLines",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_StockUnitSales_SalesOrderLines_SalesOrderLineId",
                        column: x => x.SalesOrderLineId,
                        principalTable: "SalesOrderLines",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_StockUnitSales_StockLotSerials_StockLotSerialId",
                        column: x => x.StockLotSerialId,
                        principalTable: "StockLotSerials",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "TradeReturns",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    Number = table.Column<string>(type: "varchar(40)", maxLength: 40, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Direction = table.Column<string>(type: "varchar(10)", maxLength: 10, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    SourceInvoiceId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    BranchId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    WarehouseId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    BusinessPartnerId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    CurrencyId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    ReturnDate = table.Column<DateOnly>(type: "date", nullable: false),
                    Status = table.Column<string>(type: "varchar(30)", maxLength: 30, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    ReferenceNumber = table.Column<string>(type: "varchar(100)", maxLength: 100, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    DeliveryNoteNumber = table.Column<string>(type: "varchar(100)", maxLength: 100, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Note = table.Column<string>(type: "varchar(1000)", maxLength: 1000, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Reason = table.Column<string>(type: "varchar(500)", maxLength: 500, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    SubtotalAmount = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: false),
                    TaxAmount = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: false),
                    TotalAmount = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: false),
                    ExchangeRateSnapshot = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: false),
                    CreditOpenItemId = table.Column<Guid>(type: "char(36)", nullable: true, collation: "ascii_general_ci"),
                    CreatedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "char(36)", nullable: true, collation: "ascii_general_ci"),
                    PostedAt = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    PostedBy = table.Column<Guid>(type: "char(36)", nullable: true, collation: "ascii_general_ci"),
                    Version = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TradeReturns", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TradeReturns_Branches_BranchId",
                        column: x => x.BranchId,
                        principalTable: "Branches",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TradeReturns_BusinessPartners_BusinessPartnerId",
                        column: x => x.BusinessPartnerId,
                        principalTable: "BusinessPartners",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TradeReturns_Currencies_CurrencyId",
                        column: x => x.CurrencyId,
                        principalTable: "Currencies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TradeReturns_OpenItems_CreditOpenItemId",
                        column: x => x.CreditOpenItemId,
                        principalTable: "OpenItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TradeReturns_Warehouses_WarehouseId",
                        column: x => x.WarehouseId,
                        principalTable: "Warehouses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "InventoryCostAllocations",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    IssueLedgerId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    CostLayerId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    Quantity = table.Column<decimal>(type: "decimal(24,8)", precision: 24, scale: 8, nullable: false),
                    UnitCost = table.Column<decimal>(type: "decimal(24,8)", precision: 24, scale: 8, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InventoryCostAllocations", x => x.Id);
                    table.ForeignKey(
                        name: "FK_InventoryCostAllocations_InventoryCostLayers_CostLayerId",
                        column: x => x.CostLayerId,
                        principalTable: "InventoryCostLayers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "ReturnOffsets",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    Number = table.Column<string>(type: "varchar(40)", maxLength: 40, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    TradeReturnId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    TargetOpenItemId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    OffsetDate = table.Column<DateOnly>(type: "date", nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: false),
                    Status = table.Column<string>(type: "varchar(30)", maxLength: 30, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Note = table.Column<string>(type: "varchar(500)", maxLength: 500, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    CreatedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "char(36)", nullable: true, collation: "ascii_general_ci"),
                    CancelledAt = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    CancelledBy = table.Column<Guid>(type: "char(36)", nullable: true, collation: "ascii_general_ci"),
                    Version = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReturnOffsets", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ReturnOffsets_OpenItems_TargetOpenItemId",
                        column: x => x.TargetOpenItemId,
                        principalTable: "OpenItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ReturnOffsets_TradeReturns_TradeReturnId",
                        column: x => x.TradeReturnId,
                        principalTable: "TradeReturns",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "TradeReturnLines",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    TradeReturnId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    SourceInvoiceLineId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    ProductId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    Quantity = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: false),
                    UnitPrice = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: false),
                    TaxAmount = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: false),
                    TotalAmount = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: false),
                    ConditionId = table.Column<Guid>(type: "char(36)", nullable: true, collation: "ascii_general_ci"),
                    Note = table.Column<string>(type: "varchar(500)", maxLength: 500, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TradeReturnLines", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TradeReturnLines_DistributionReferences_ConditionId",
                        column: x => x.ConditionId,
                        principalTable: "DistributionReferences",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TradeReturnLines_Products_ProductId",
                        column: x => x.ProductId,
                        principalTable: "Products",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TradeReturnLines_TradeReturns_TradeReturnId",
                        column: x => x.TradeReturnId,
                        principalTable: "TradeReturns",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "TradeReturnUnits",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    TradeReturnLineId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    StockLotSerialId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TradeReturnUnits", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TradeReturnUnits_StockLotSerials_StockLotSerialId",
                        column: x => x.StockLotSerialId,
                        principalTable: "StockLotSerials",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TradeReturnUnits_TradeReturnLines_TradeReturnLineId",
                        column: x => x.TradeReturnLineId,
                        principalTable: "TradeReturnLines",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_StockLotSerials_ConditionId",
                table: "StockLotSerials",
                column: "ConditionId");

            migrationBuilder.CreateIndex(
                name: "IX_StockLotSerials_PurchaseReceiptLineId",
                table: "StockLotSerials",
                column: "PurchaseReceiptLineId");

            migrationBuilder.CreateIndex(
                name: "IX_StockLotSerials_SupplierId",
                table: "StockLotSerials",
                column: "SupplierId");

            migrationBuilder.CreateIndex(
                name: "IX_SalesInvoices_SalespersonId",
                table: "SalesInvoices",
                column: "SalespersonId");

            migrationBuilder.CreateIndex(
                name: "IX_Products_ColorId",
                table: "Products",
                column: "ColorId");

            migrationBuilder.CreateIndex(
                name: "IX_Products_ConditionId",
                table: "Products",
                column: "ConditionId");

            migrationBuilder.CreateIndex(
                name: "IX_Products_DistributionGroupId",
                table: "Products",
                column: "DistributionGroupId");

            migrationBuilder.CreateIndex(
                name: "IX_Products_ModelId",
                table: "Products",
                column: "ModelId");

            migrationBuilder.CreateIndex(
                name: "IX_BusinessPartners_AreaId",
                table: "BusinessPartners",
                column: "AreaId");

            migrationBuilder.CreateIndex(
                name: "IX_BusinessPartners_BranchId",
                table: "BusinessPartners",
                column: "BranchId");

            migrationBuilder.CreateIndex(
                name: "IX_BusinessPartners_CityId",
                table: "BusinessPartners",
                column: "CityId");

            migrationBuilder.CreateIndex(
                name: "IX_BusinessPartners_CreditLimitCurrencyId",
                table: "BusinessPartners",
                column: "CreditLimitCurrencyId");

            migrationBuilder.CreateIndex(
                name: "IX_BusinessPartners_CustomerClassId",
                table: "BusinessPartners",
                column: "CustomerClassId");

            migrationBuilder.CreateIndex(
                name: "IX_BusinessPartners_CustomerTypeId",
                table: "BusinessPartners",
                column: "CustomerTypeId");

            migrationBuilder.CreateIndex(
                name: "IX_BusinessPartners_DefaultPaymentTermId",
                table: "BusinessPartners",
                column: "DefaultPaymentTermId");

            migrationBuilder.CreateIndex(
                name: "IX_BusinessPartners_ProvinceId",
                table: "BusinessPartners",
                column: "ProvinceId");

            migrationBuilder.CreateIndex(
                name: "IX_BusinessPartners_SalespersonId",
                table: "BusinessPartners",
                column: "SalespersonId");

            migrationBuilder.CreateIndex(
                name: "IX_DistributionReferences_BranchId",
                table: "DistributionReferences",
                column: "BranchId");

            migrationBuilder.CreateIndex(
                name: "IX_DistributionReferences_BrandId",
                table: "DistributionReferences",
                column: "BrandId");

            migrationBuilder.CreateIndex(
                name: "IX_DistributionReferences_Kind_Code",
                table: "DistributionReferences",
                columns: new[] { "Kind", "Code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DistributionReferences_ParentId",
                table: "DistributionReferences",
                column: "ParentId");

            migrationBuilder.CreateIndex(
                name: "IX_DistributionReferences_UserId",
                table: "DistributionReferences",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_InventoryCostAllocations_CostLayerId",
                table: "InventoryCostAllocations",
                column: "CostLayerId");

            migrationBuilder.CreateIndex(
                name: "IX_InventoryCostAllocations_IssueLedgerId_CostLayerId",
                table: "InventoryCostAllocations",
                columns: new[] { "IssueLedgerId", "CostLayerId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_InventoryCostLayers_ProductId_WarehouseId_ReceivedAt",
                table: "InventoryCostLayers",
                columns: new[] { "ProductId", "WarehouseId", "ReceivedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_InventoryCostLayers_SourceKey",
                table: "InventoryCostLayers",
                column: "SourceKey",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_OpenItemSettlementEvents_OpenItemId_EffectiveDate",
                table: "OpenItemSettlementEvents",
                columns: new[] { "OpenItemId", "EffectiveDate" });

            migrationBuilder.CreateIndex(
                name: "IX_OperationalAccountMappings_FinanceAccountId",
                table: "OperationalAccountMappings",
                column: "FinanceAccountId");

            migrationBuilder.CreateIndex(
                name: "IX_OperationalAccountMappings_Role",
                table: "OperationalAccountMappings",
                column: "Role",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ReportArtifacts_ReportExportId",
                table: "ReportArtifacts",
                column: "ReportExportId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ReturnOffsets_Number",
                table: "ReturnOffsets",
                column: "Number",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ReturnOffsets_TargetOpenItemId",
                table: "ReturnOffsets",
                column: "TargetOpenItemId");

            migrationBuilder.CreateIndex(
                name: "IX_ReturnOffsets_TradeReturnId",
                table: "ReturnOffsets",
                column: "TradeReturnId");

            migrationBuilder.CreateIndex(
                name: "IX_StockUnitEvents_ProductId",
                table: "StockUnitEvents",
                column: "ProductId");

            migrationBuilder.CreateIndex(
                name: "IX_StockUnitEvents_StockLotSerialId_EffectiveAt",
                table: "StockUnitEvents",
                columns: new[] { "StockLotSerialId", "EffectiveAt" });

            migrationBuilder.CreateIndex(
                name: "IX_StockUnitSales_SalesGoodsIssueLineId_StockLotSerialId",
                table: "StockUnitSales",
                columns: new[] { "SalesGoodsIssueLineId", "StockLotSerialId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_StockUnitSales_SalesInvoiceLineId",
                table: "StockUnitSales",
                column: "SalesInvoiceLineId");

            migrationBuilder.CreateIndex(
                name: "IX_StockUnitSales_SalesOrderLineId",
                table: "StockUnitSales",
                column: "SalesOrderLineId");

            migrationBuilder.CreateIndex(
                name: "IX_StockUnitSales_StockLotSerialId",
                table: "StockUnitSales",
                column: "StockLotSerialId");

            migrationBuilder.CreateIndex(
                name: "IX_TradeReturnLines_ConditionId",
                table: "TradeReturnLines",
                column: "ConditionId");

            migrationBuilder.CreateIndex(
                name: "IX_TradeReturnLines_ProductId",
                table: "TradeReturnLines",
                column: "ProductId");

            migrationBuilder.CreateIndex(
                name: "IX_TradeReturnLines_TradeReturnId",
                table: "TradeReturnLines",
                column: "TradeReturnId");

            migrationBuilder.CreateIndex(
                name: "IX_TradeReturns_BranchId",
                table: "TradeReturns",
                column: "BranchId");

            migrationBuilder.CreateIndex(
                name: "IX_TradeReturns_BusinessPartnerId",
                table: "TradeReturns",
                column: "BusinessPartnerId");

            migrationBuilder.CreateIndex(
                name: "IX_TradeReturns_CreditOpenItemId",
                table: "TradeReturns",
                column: "CreditOpenItemId");

            migrationBuilder.CreateIndex(
                name: "IX_TradeReturns_CurrencyId",
                table: "TradeReturns",
                column: "CurrencyId");

            migrationBuilder.CreateIndex(
                name: "IX_TradeReturns_Number",
                table: "TradeReturns",
                column: "Number",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TradeReturns_WarehouseId",
                table: "TradeReturns",
                column: "WarehouseId");

            migrationBuilder.CreateIndex(
                name: "IX_TradeReturnUnits_StockLotSerialId",
                table: "TradeReturnUnits",
                column: "StockLotSerialId");

            migrationBuilder.CreateIndex(
                name: "IX_TradeReturnUnits_TradeReturnLineId_StockLotSerialId",
                table: "TradeReturnUnits",
                columns: new[] { "TradeReturnLineId", "StockLotSerialId" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_BusinessPartners_Branches_BranchId",
                table: "BusinessPartners",
                column: "BranchId",
                principalTable: "Branches",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_BusinessPartners_Currencies_CreditLimitCurrencyId",
                table: "BusinessPartners",
                column: "CreditLimitCurrencyId",
                principalTable: "Currencies",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_BusinessPartners_DistributionReferences_AreaId",
                table: "BusinessPartners",
                column: "AreaId",
                principalTable: "DistributionReferences",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_BusinessPartners_DistributionReferences_CityId",
                table: "BusinessPartners",
                column: "CityId",
                principalTable: "DistributionReferences",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_BusinessPartners_DistributionReferences_CustomerClassId",
                table: "BusinessPartners",
                column: "CustomerClassId",
                principalTable: "DistributionReferences",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_BusinessPartners_DistributionReferences_CustomerTypeId",
                table: "BusinessPartners",
                column: "CustomerTypeId",
                principalTable: "DistributionReferences",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_BusinessPartners_DistributionReferences_ProvinceId",
                table: "BusinessPartners",
                column: "ProvinceId",
                principalTable: "DistributionReferences",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_BusinessPartners_DistributionReferences_SalespersonId",
                table: "BusinessPartners",
                column: "SalespersonId",
                principalTable: "DistributionReferences",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_BusinessPartners_PaymentTerms_DefaultPaymentTermId",
                table: "BusinessPartners",
                column: "DefaultPaymentTermId",
                principalTable: "PaymentTerms",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Products_DistributionReferences_ColorId",
                table: "Products",
                column: "ColorId",
                principalTable: "DistributionReferences",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Products_DistributionReferences_ConditionId",
                table: "Products",
                column: "ConditionId",
                principalTable: "DistributionReferences",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Products_DistributionReferences_DistributionGroupId",
                table: "Products",
                column: "DistributionGroupId",
                principalTable: "DistributionReferences",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Products_DistributionReferences_ModelId",
                table: "Products",
                column: "ModelId",
                principalTable: "DistributionReferences",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_SalesInvoices_DistributionReferences_SalespersonId",
                table: "SalesInvoices",
                column: "SalespersonId",
                principalTable: "DistributionReferences",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_StockLotSerials_BusinessPartners_SupplierId",
                table: "StockLotSerials",
                column: "SupplierId",
                principalTable: "BusinessPartners",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_StockLotSerials_DistributionReferences_ConditionId",
                table: "StockLotSerials",
                column: "ConditionId",
                principalTable: "DistributionReferences",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_StockLotSerials_PurchaseReceiptLines_PurchaseReceiptLineId",
                table: "StockLotSerials",
                column: "PurchaseReceiptLineId",
                principalTable: "PurchaseReceiptLines",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_BusinessPartners_Branches_BranchId",
                table: "BusinessPartners");

            migrationBuilder.DropForeignKey(
                name: "FK_BusinessPartners_Currencies_CreditLimitCurrencyId",
                table: "BusinessPartners");

            migrationBuilder.DropForeignKey(
                name: "FK_BusinessPartners_DistributionReferences_AreaId",
                table: "BusinessPartners");

            migrationBuilder.DropForeignKey(
                name: "FK_BusinessPartners_DistributionReferences_CityId",
                table: "BusinessPartners");

            migrationBuilder.DropForeignKey(
                name: "FK_BusinessPartners_DistributionReferences_CustomerClassId",
                table: "BusinessPartners");

            migrationBuilder.DropForeignKey(
                name: "FK_BusinessPartners_DistributionReferences_CustomerTypeId",
                table: "BusinessPartners");

            migrationBuilder.DropForeignKey(
                name: "FK_BusinessPartners_DistributionReferences_ProvinceId",
                table: "BusinessPartners");

            migrationBuilder.DropForeignKey(
                name: "FK_BusinessPartners_DistributionReferences_SalespersonId",
                table: "BusinessPartners");

            migrationBuilder.DropForeignKey(
                name: "FK_BusinessPartners_PaymentTerms_DefaultPaymentTermId",
                table: "BusinessPartners");

            migrationBuilder.DropForeignKey(
                name: "FK_Products_DistributionReferences_ColorId",
                table: "Products");

            migrationBuilder.DropForeignKey(
                name: "FK_Products_DistributionReferences_ConditionId",
                table: "Products");

            migrationBuilder.DropForeignKey(
                name: "FK_Products_DistributionReferences_DistributionGroupId",
                table: "Products");

            migrationBuilder.DropForeignKey(
                name: "FK_Products_DistributionReferences_ModelId",
                table: "Products");

            migrationBuilder.DropForeignKey(
                name: "FK_SalesInvoices_DistributionReferences_SalespersonId",
                table: "SalesInvoices");

            migrationBuilder.DropForeignKey(
                name: "FK_StockLotSerials_BusinessPartners_SupplierId",
                table: "StockLotSerials");

            migrationBuilder.DropForeignKey(
                name: "FK_StockLotSerials_DistributionReferences_ConditionId",
                table: "StockLotSerials");

            migrationBuilder.DropForeignKey(
                name: "FK_StockLotSerials_PurchaseReceiptLines_PurchaseReceiptLineId",
                table: "StockLotSerials");

            migrationBuilder.DropTable(
                name: "InventoryCostAllocations");

            migrationBuilder.DropTable(
                name: "OpenItemSettlementEvents");

            migrationBuilder.DropTable(
                name: "OperationalAccountMappings");

            migrationBuilder.DropTable(
                name: "ReportArtifacts");

            migrationBuilder.DropTable(
                name: "ReturnOffsets");

            migrationBuilder.DropTable(
                name: "StockUnitEvents");

            migrationBuilder.DropTable(
                name: "StockUnitSales");

            migrationBuilder.DropTable(
                name: "TradeReturnUnits");

            migrationBuilder.DropTable(
                name: "InventoryCostLayers");

            migrationBuilder.DropTable(
                name: "TradeReturnLines");

            migrationBuilder.DropTable(
                name: "DistributionReferences");

            migrationBuilder.DropTable(
                name: "TradeReturns");

            migrationBuilder.DropIndex(
                name: "IX_StockLotSerials_ConditionId",
                table: "StockLotSerials");

            migrationBuilder.DropIndex(
                name: "IX_StockLotSerials_PurchaseReceiptLineId",
                table: "StockLotSerials");

            migrationBuilder.DropIndex(
                name: "IX_StockLotSerials_SupplierId",
                table: "StockLotSerials");

            migrationBuilder.DropIndex(
                name: "IX_SalesInvoices_SalespersonId",
                table: "SalesInvoices");

            migrationBuilder.DropIndex(
                name: "IX_Products_ColorId",
                table: "Products");

            migrationBuilder.DropIndex(
                name: "IX_Products_ConditionId",
                table: "Products");

            migrationBuilder.DropIndex(
                name: "IX_Products_DistributionGroupId",
                table: "Products");

            migrationBuilder.DropIndex(
                name: "IX_Products_ModelId",
                table: "Products");

            migrationBuilder.DropIndex(
                name: "IX_BusinessPartners_AreaId",
                table: "BusinessPartners");

            migrationBuilder.DropIndex(
                name: "IX_BusinessPartners_BranchId",
                table: "BusinessPartners");

            migrationBuilder.DropIndex(
                name: "IX_BusinessPartners_CityId",
                table: "BusinessPartners");

            migrationBuilder.DropIndex(
                name: "IX_BusinessPartners_CreditLimitCurrencyId",
                table: "BusinessPartners");

            migrationBuilder.DropIndex(
                name: "IX_BusinessPartners_CustomerClassId",
                table: "BusinessPartners");

            migrationBuilder.DropIndex(
                name: "IX_BusinessPartners_CustomerTypeId",
                table: "BusinessPartners");

            migrationBuilder.DropIndex(
                name: "IX_BusinessPartners_DefaultPaymentTermId",
                table: "BusinessPartners");

            migrationBuilder.DropIndex(
                name: "IX_BusinessPartners_ProvinceId",
                table: "BusinessPartners");

            migrationBuilder.DropIndex(
                name: "IX_BusinessPartners_SalespersonId",
                table: "BusinessPartners");

            migrationBuilder.DropColumn(
                name: "Condition",
                table: "StockLotSerials");

            migrationBuilder.DropColumn(
                name: "ConditionId",
                table: "StockLotSerials");

            migrationBuilder.DropColumn(
                name: "EngineNumber",
                table: "StockLotSerials");

            migrationBuilder.DropColumn(
                name: "Note",
                table: "StockLotSerials");

            migrationBuilder.DropColumn(
                name: "PurchaseReceiptLineId",
                table: "StockLotSerials");

            migrationBuilder.DropColumn(
                name: "ReceivedAt",
                table: "StockLotSerials");

            migrationBuilder.DropColumn(
                name: "Shelf",
                table: "StockLotSerials");

            migrationBuilder.DropColumn(
                name: "SupplierId",
                table: "StockLotSerials");

            migrationBuilder.DropColumn(
                name: "UnitCost",
                table: "StockLotSerials");

            migrationBuilder.DropColumn(
                name: "Version",
                table: "StockLotSerials");

            migrationBuilder.DropColumn(
                name: "CreditExposureAfterSnapshot",
                table: "SalesInvoices");

            migrationBuilder.DropColumn(
                name: "CreditExposureBeforeSnapshot",
                table: "SalesInvoices");

            migrationBuilder.DropColumn(
                name: "CreditLimitSnapshot",
                table: "SalesInvoices");

            migrationBuilder.DropColumn(
                name: "DeliveryNoteNumber",
                table: "SalesInvoices");

            migrationBuilder.DropColumn(
                name: "ReferenceDate",
                table: "SalesInvoices");

            migrationBuilder.DropColumn(
                name: "ReferenceNumber",
                table: "SalesInvoices");

            migrationBuilder.DropColumn(
                name: "SalespersonId",
                table: "SalesInvoices");

            migrationBuilder.DropColumn(
                name: "TaxInvoiceNumber",
                table: "SalesInvoices");

            migrationBuilder.DropColumn(
                name: "ResultJson",
                table: "ReportExecutions");

            migrationBuilder.DropColumn(
                name: "ColorId",
                table: "Products");

            migrationBuilder.DropColumn(
                name: "ConditionId",
                table: "Products");

            migrationBuilder.DropColumn(
                name: "DistributionGroupId",
                table: "Products");

            migrationBuilder.DropColumn(
                name: "LegacyCode",
                table: "Products");

            migrationBuilder.DropColumn(
                name: "MinimumSellingPrice",
                table: "Products");

            migrationBuilder.DropColumn(
                name: "ModelId",
                table: "Products");

            migrationBuilder.DropColumn(
                name: "Variant",
                table: "Products");

            migrationBuilder.DropColumn(
                name: "FeeAmount",
                table: "Payments");

            migrationBuilder.DropColumn(
                name: "SequenceReference",
                table: "Payments");

            migrationBuilder.DropColumn(
                name: "BouncedDate",
                table: "PaymentInstruments");

            migrationBuilder.DropColumn(
                name: "ClearedDate",
                table: "PaymentInstruments");

            migrationBuilder.DropColumn(
                name: "DepositedDate",
                table: "PaymentInstruments");

            migrationBuilder.DropColumn(
                name: "FeeAmount",
                table: "PaymentAllocations");

            migrationBuilder.DropColumn(
                name: "MethodReference",
                table: "PaymentAllocations");

            migrationBuilder.DropColumn(
                name: "ReferenceNumber",
                table: "PaymentAllocations");

            migrationBuilder.DropColumn(
                name: "SequenceReference",
                table: "PaymentAllocations");

            migrationBuilder.DropColumn(
                name: "NonCashSettledAmount",
                table: "OpenItems");

            migrationBuilder.DropColumn(
                name: "AreaId",
                table: "BusinessPartners");

            migrationBuilder.DropColumn(
                name: "BirthDate",
                table: "BusinessPartners");

            migrationBuilder.DropColumn(
                name: "BlacklistReason",
                table: "BusinessPartners");

            migrationBuilder.DropColumn(
                name: "BlockOverdue",
                table: "BusinessPartners");

            migrationBuilder.DropColumn(
                name: "BranchId",
                table: "BusinessPartners");

            migrationBuilder.DropColumn(
                name: "CityId",
                table: "BusinessPartners");

            migrationBuilder.DropColumn(
                name: "CreditLimit",
                table: "BusinessPartners");

            migrationBuilder.DropColumn(
                name: "CreditLimitCurrencyId",
                table: "BusinessPartners");

            migrationBuilder.DropColumn(
                name: "CustomerClassId",
                table: "BusinessPartners");

            migrationBuilder.DropColumn(
                name: "CustomerTypeId",
                table: "BusinessPartners");

            migrationBuilder.DropColumn(
                name: "DefaultDiscountPercent",
                table: "BusinessPartners");

            migrationBuilder.DropColumn(
                name: "DefaultPaymentTermId",
                table: "BusinessPartners");

            migrationBuilder.DropColumn(
                name: "EnforceCreditLimit",
                table: "BusinessPartners");

            migrationBuilder.DropColumn(
                name: "Fax",
                table: "BusinessPartners");

            migrationBuilder.DropColumn(
                name: "InternalNote",
                table: "BusinessPartners");

            migrationBuilder.DropColumn(
                name: "IsBlacklisted",
                table: "BusinessPartners");

            migrationBuilder.DropColumn(
                name: "LegacyCode",
                table: "BusinessPartners");

            migrationBuilder.DropColumn(
                name: "MemberNumber",
                table: "BusinessPartners");

            migrationBuilder.DropColumn(
                name: "Mobile",
                table: "BusinessPartners");

            migrationBuilder.DropColumn(
                name: "NationalId",
                table: "BusinessPartners");

            migrationBuilder.DropColumn(
                name: "OwnerName",
                table: "BusinessPartners");

            migrationBuilder.DropColumn(
                name: "Phone2",
                table: "BusinessPartners");

            migrationBuilder.DropColumn(
                name: "PostalCode",
                table: "BusinessPartners");

            migrationBuilder.DropColumn(
                name: "ProvinceId",
                table: "BusinessPartners");

            migrationBuilder.DropColumn(
                name: "SalespersonId",
                table: "BusinessPartners");

            migrationBuilder.DropColumn(
                name: "TaxAddress",
                table: "BusinessPartners");

            migrationBuilder.DropColumn(
                name: "TaxName",
                table: "BusinessPartners");

            migrationBuilder.DropColumn(
                name: "Website",
                table: "BusinessPartners");
        }
    }
}
