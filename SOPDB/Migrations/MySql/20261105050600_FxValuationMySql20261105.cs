using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SOPDB.Migrations.MySql
{
    /// <inheritdoc />
    public partial class FxValuationMySql20261105 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "BaseAmount",
                table: "OpenItemSettlementEvents",
                type: "decimal(19,4)",
                precision: 19,
                scale: 4,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "ForeignCurrencyOpenings",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    Number = table.Column<string>(type: "varchar(40)", maxLength: 40, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    BranchId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    BusinessPartnerId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    CurrencyId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    BaseCurrencyId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    Side = table.Column<string>(type: "varchar(10)", maxLength: 10, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    DocumentDate = table.Column<DateOnly>(type: "date", nullable: false),
                    DueDate = table.Column<DateOnly>(type: "date", nullable: false),
                    ForeignAmount = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: false),
                    ExchangeRateId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    ExchangeRateVersion = table.Column<long>(type: "bigint", nullable: false),
                    RateSnapshot = table.Column<decimal>(type: "decimal(19,8)", precision: 19, scale: 8, nullable: false),
                    OriginalBaseAmount = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: false),
                    ControlAccountId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    EquityAccountId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    JournalEntryId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    OpenItemId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    RequestId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    RequestHash = table.Column<string>(type: "varchar(64)", maxLength: 64, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Description = table.Column<string>(type: "varchar(500)", maxLength: 500, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    ReversalJournalEntryId = table.Column<Guid>(type: "char(36)", nullable: true, collation: "ascii_general_ci"),
                    ReversalDate = table.Column<DateOnly>(type: "date", nullable: true),
                    ReversalRequestId = table.Column<Guid>(type: "char(36)", nullable: true, collation: "ascii_general_ci"),
                    ReversalRequestHash = table.Column<string>(type: "varchar(64)", maxLength: 64, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    ReversalReason = table.Column<string>(type: "varchar(500)", maxLength: 500, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    CreatedBy = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    CreatedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    Version = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ForeignCurrencyOpenings", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ForeignCurrencyOpenings_Branches_BranchId",
                        column: x => x.BranchId,
                        principalTable: "Branches",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ForeignCurrencyOpenings_BusinessPartners_BusinessPartnerId",
                        column: x => x.BusinessPartnerId,
                        principalTable: "BusinessPartners",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ForeignCurrencyOpenings_Currencies_BaseCurrencyId",
                        column: x => x.BaseCurrencyId,
                        principalTable: "Currencies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ForeignCurrencyOpenings_Currencies_CurrencyId",
                        column: x => x.CurrencyId,
                        principalTable: "Currencies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ForeignCurrencyOpenings_ExchangeRates_ExchangeRateId",
                        column: x => x.ExchangeRateId,
                        principalTable: "ExchangeRates",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ForeignCurrencyOpenings_FinanceAccounts_ControlAccountId",
                        column: x => x.ControlAccountId,
                        principalTable: "FinanceAccounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ForeignCurrencyOpenings_FinanceAccounts_EquityAccountId",
                        column: x => x.EquityAccountId,
                        principalTable: "FinanceAccounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ForeignCurrencyOpenings_JournalEntries_JournalEntryId",
                        column: x => x.JournalEntryId,
                        principalTable: "JournalEntries",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ForeignCurrencyOpenings_JournalEntries_ReversalJournalEntryId",
                        column: x => x.ReversalJournalEntryId,
                        principalTable: "JournalEntries",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ForeignCurrencyOpenings_Users_CreatedBy",
                        column: x => x.CreatedBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "FxFinanceConfigurations",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    CompanyId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    BaseCurrencyId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    GainAccountId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    LossAccountId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    OpeningEquityAccountId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    LastRequestId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    LastRequestHash = table.Column<string>(type: "varchar(64)", maxLength: 64, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    UpdatedBy = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    UpdatedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    Version = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FxFinanceConfigurations", x => x.Id);
                    table.ForeignKey(
                        name: "FK_FxFinanceConfigurations_Companies_CompanyId",
                        column: x => x.CompanyId,
                        principalTable: "Companies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FxFinanceConfigurations_Currencies_BaseCurrencyId",
                        column: x => x.BaseCurrencyId,
                        principalTable: "Currencies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FxFinanceConfigurations_FinanceAccounts_GainAccountId",
                        column: x => x.GainAccountId,
                        principalTable: "FinanceAccounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FxFinanceConfigurations_FinanceAccounts_LossAccountId",
                        column: x => x.LossAccountId,
                        principalTable: "FinanceAccounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FxFinanceConfigurations_FinanceAccounts_OpeningEquityAccount~",
                        column: x => x.OpeningEquityAccountId,
                        principalTable: "FinanceAccounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FxFinanceConfigurations_Users_UpdatedBy",
                        column: x => x.UpdatedBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "FxValuationRuns",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    Number = table.Column<string>(type: "varchar(40)", maxLength: 40, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    BranchId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    CurrencyId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    BaseCurrencyId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    ValuationDate = table.Column<DateOnly>(type: "date", nullable: false),
                    ExchangeRateId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    ExchangeRateVersion = table.Column<long>(type: "bigint", nullable: false),
                    RateRevisionNo = table.Column<int>(type: "int", nullable: false),
                    ClosingRate = table.Column<decimal>(type: "decimal(19,8)", precision: 19, scale: 8, nullable: false),
                    GainAccountId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    LossAccountId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    PreviewRequestId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    PreviewRequestHash = table.Column<string>(type: "varchar(64)", maxLength: 64, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    SnapshotHash = table.Column<string>(type: "varchar(64)", maxLength: 64, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    JournalEntryId = table.Column<Guid>(type: "char(36)", nullable: true, collation: "ascii_general_ci"),
                    GenerateRequestId = table.Column<Guid>(type: "char(36)", nullable: true, collation: "ascii_general_ci"),
                    GenerateRequestHash = table.Column<string>(type: "varchar(64)", maxLength: 64, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    ReversalJournalEntryId = table.Column<Guid>(type: "char(36)", nullable: true, collation: "ascii_general_ci"),
                    ReversalDate = table.Column<DateOnly>(type: "date", nullable: true),
                    ReversalRequestId = table.Column<Guid>(type: "char(36)", nullable: true, collation: "ascii_general_ci"),
                    ReversalRequestHash = table.Column<string>(type: "varchar(64)", maxLength: 64, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    ReversalReason = table.Column<string>(type: "varchar(500)", maxLength: 500, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    CreatedBy = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    CreatedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    Version = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FxValuationRuns", x => x.Id);
                    table.ForeignKey(
                        name: "FK_FxValuationRuns_Branches_BranchId",
                        column: x => x.BranchId,
                        principalTable: "Branches",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FxValuationRuns_Currencies_BaseCurrencyId",
                        column: x => x.BaseCurrencyId,
                        principalTable: "Currencies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FxValuationRuns_Currencies_CurrencyId",
                        column: x => x.CurrencyId,
                        principalTable: "Currencies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FxValuationRuns_ExchangeRates_ExchangeRateId",
                        column: x => x.ExchangeRateId,
                        principalTable: "ExchangeRates",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FxValuationRuns_FinanceAccounts_GainAccountId",
                        column: x => x.GainAccountId,
                        principalTable: "FinanceAccounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FxValuationRuns_FinanceAccounts_LossAccountId",
                        column: x => x.LossAccountId,
                        principalTable: "FinanceAccounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FxValuationRuns_JournalEntries_JournalEntryId",
                        column: x => x.JournalEntryId,
                        principalTable: "JournalEntries",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FxValuationRuns_JournalEntries_ReversalJournalEntryId",
                        column: x => x.ReversalJournalEntryId,
                        principalTable: "JournalEntries",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FxValuationRuns_Users_CreatedBy",
                        column: x => x.CreatedBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "FxValuationLines",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    FxValuationRunId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    LineNumber = table.Column<int>(type: "int", nullable: false),
                    OpenItemId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    OpenItemVersion = table.Column<long>(type: "bigint", nullable: false),
                    BusinessPartnerId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    SourceJournalEntryId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    ControlAccountId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    Side = table.Column<string>(type: "varchar(10)", maxLength: 10, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    ControlSign = table.Column<int>(type: "int", nullable: false),
                    ForeignOutstanding = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: false),
                    BaseCarryingBefore = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: false),
                    TranslatedBase = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: false),
                    BaseDelta = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: false),
                    SettlementHistoryHash = table.Column<string>(type: "varchar(64)", maxLength: 64, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    CarryingHistoryHash = table.Column<string>(type: "varchar(64)", maxLength: 64, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FxValuationLines", x => x.Id);
                    table.ForeignKey(
                        name: "FK_FxValuationLines_BusinessPartners_BusinessPartnerId",
                        column: x => x.BusinessPartnerId,
                        principalTable: "BusinessPartners",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FxValuationLines_FinanceAccounts_ControlAccountId",
                        column: x => x.ControlAccountId,
                        principalTable: "FinanceAccounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FxValuationLines_FxValuationRuns_FxValuationRunId",
                        column: x => x.FxValuationRunId,
                        principalTable: "FxValuationRuns",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FxValuationLines_JournalEntries_SourceJournalEntryId",
                        column: x => x.SourceJournalEntryId,
                        principalTable: "JournalEntries",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FxValuationLines_OpenItems_OpenItemId",
                        column: x => x.OpenItemId,
                        principalTable: "OpenItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_ForeignCurrencyOpenings_BaseCurrencyId",
                table: "ForeignCurrencyOpenings",
                column: "BaseCurrencyId");

            migrationBuilder.CreateIndex(
                name: "IX_ForeignCurrencyOpenings_BranchId",
                table: "ForeignCurrencyOpenings",
                column: "BranchId");

            migrationBuilder.CreateIndex(
                name: "IX_ForeignCurrencyOpenings_BusinessPartnerId",
                table: "ForeignCurrencyOpenings",
                column: "BusinessPartnerId");

            migrationBuilder.CreateIndex(
                name: "IX_ForeignCurrencyOpenings_ControlAccountId",
                table: "ForeignCurrencyOpenings",
                column: "ControlAccountId");

            migrationBuilder.CreateIndex(
                name: "IX_ForeignCurrencyOpenings_CreatedBy",
                table: "ForeignCurrencyOpenings",
                column: "CreatedBy");

            migrationBuilder.CreateIndex(
                name: "IX_ForeignCurrencyOpenings_CurrencyId",
                table: "ForeignCurrencyOpenings",
                column: "CurrencyId");

            migrationBuilder.CreateIndex(
                name: "IX_ForeignCurrencyOpenings_EquityAccountId",
                table: "ForeignCurrencyOpenings",
                column: "EquityAccountId");

            migrationBuilder.CreateIndex(
                name: "IX_ForeignCurrencyOpenings_ExchangeRateId",
                table: "ForeignCurrencyOpenings",
                column: "ExchangeRateId");

            migrationBuilder.CreateIndex(
                name: "IX_ForeignCurrencyOpenings_JournalEntryId",
                table: "ForeignCurrencyOpenings",
                column: "JournalEntryId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ForeignCurrencyOpenings_Number",
                table: "ForeignCurrencyOpenings",
                column: "Number",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ForeignCurrencyOpenings_OpenItemId",
                table: "ForeignCurrencyOpenings",
                column: "OpenItemId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ForeignCurrencyOpenings_RequestId",
                table: "ForeignCurrencyOpenings",
                column: "RequestId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ForeignCurrencyOpenings_ReversalJournalEntryId",
                table: "ForeignCurrencyOpenings",
                column: "ReversalJournalEntryId");

            migrationBuilder.CreateIndex(
                name: "IX_ForeignCurrencyOpenings_ReversalRequestId",
                table: "ForeignCurrencyOpenings",
                column: "ReversalRequestId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_FxFinanceConfigurations_BaseCurrencyId",
                table: "FxFinanceConfigurations",
                column: "BaseCurrencyId");

            migrationBuilder.CreateIndex(
                name: "IX_FxFinanceConfigurations_CompanyId",
                table: "FxFinanceConfigurations",
                column: "CompanyId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_FxFinanceConfigurations_GainAccountId",
                table: "FxFinanceConfigurations",
                column: "GainAccountId");

            migrationBuilder.CreateIndex(
                name: "IX_FxFinanceConfigurations_LastRequestId",
                table: "FxFinanceConfigurations",
                column: "LastRequestId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_FxFinanceConfigurations_LossAccountId",
                table: "FxFinanceConfigurations",
                column: "LossAccountId");

            migrationBuilder.CreateIndex(
                name: "IX_FxFinanceConfigurations_OpeningEquityAccountId",
                table: "FxFinanceConfigurations",
                column: "OpeningEquityAccountId");

            migrationBuilder.CreateIndex(
                name: "IX_FxFinanceConfigurations_UpdatedBy",
                table: "FxFinanceConfigurations",
                column: "UpdatedBy");

            migrationBuilder.CreateIndex(
                name: "IX_FxValuationLines_BusinessPartnerId",
                table: "FxValuationLines",
                column: "BusinessPartnerId");

            migrationBuilder.CreateIndex(
                name: "IX_FxValuationLines_ControlAccountId",
                table: "FxValuationLines",
                column: "ControlAccountId");

            migrationBuilder.CreateIndex(
                name: "IX_FxValuationLines_FxValuationRunId_LineNumber",
                table: "FxValuationLines",
                columns: new[] { "FxValuationRunId", "LineNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_FxValuationLines_FxValuationRunId_OpenItemId",
                table: "FxValuationLines",
                columns: new[] { "FxValuationRunId", "OpenItemId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_FxValuationLines_OpenItemId",
                table: "FxValuationLines",
                column: "OpenItemId");

            migrationBuilder.CreateIndex(
                name: "IX_FxValuationLines_SourceJournalEntryId",
                table: "FxValuationLines",
                column: "SourceJournalEntryId");

            migrationBuilder.CreateIndex(
                name: "IX_FxValuationRuns_BaseCurrencyId",
                table: "FxValuationRuns",
                column: "BaseCurrencyId");

            migrationBuilder.CreateIndex(
                name: "IX_FxValuationRuns_BranchId_CurrencyId_ValuationDate",
                table: "FxValuationRuns",
                columns: new[] { "BranchId", "CurrencyId", "ValuationDate" });

            migrationBuilder.CreateIndex(
                name: "IX_FxValuationRuns_CreatedBy",
                table: "FxValuationRuns",
                column: "CreatedBy");

            migrationBuilder.CreateIndex(
                name: "IX_FxValuationRuns_CurrencyId",
                table: "FxValuationRuns",
                column: "CurrencyId");

            migrationBuilder.CreateIndex(
                name: "IX_FxValuationRuns_ExchangeRateId",
                table: "FxValuationRuns",
                column: "ExchangeRateId");

            migrationBuilder.CreateIndex(
                name: "IX_FxValuationRuns_GainAccountId",
                table: "FxValuationRuns",
                column: "GainAccountId");

            migrationBuilder.CreateIndex(
                name: "IX_FxValuationRuns_GenerateRequestId",
                table: "FxValuationRuns",
                column: "GenerateRequestId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_FxValuationRuns_JournalEntryId",
                table: "FxValuationRuns",
                column: "JournalEntryId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_FxValuationRuns_LossAccountId",
                table: "FxValuationRuns",
                column: "LossAccountId");

            migrationBuilder.CreateIndex(
                name: "IX_FxValuationRuns_Number",
                table: "FxValuationRuns",
                column: "Number",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_FxValuationRuns_PreviewRequestId",
                table: "FxValuationRuns",
                column: "PreviewRequestId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_FxValuationRuns_ReversalJournalEntryId",
                table: "FxValuationRuns",
                column: "ReversalJournalEntryId");

            migrationBuilder.CreateIndex(
                name: "IX_FxValuationRuns_ReversalRequestId",
                table: "FxValuationRuns",
                column: "ReversalRequestId",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ForeignCurrencyOpenings");

            migrationBuilder.DropTable(
                name: "FxFinanceConfigurations");

            migrationBuilder.DropTable(
                name: "FxValuationLines");

            migrationBuilder.DropTable(
                name: "FxValuationRuns");

            migrationBuilder.DropColumn(
                name: "BaseAmount",
                table: "OpenItemSettlementEvents");
        }
    }
}
