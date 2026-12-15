using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SOPDB.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class PaymentWithholding20261104 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "WithholdingAmount",
                table: "Payments",
                type: "numeric(19,4)",
                precision: 19,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "WithholdingAmount",
                table: "PaymentAllocations",
                type: "numeric(19,4)",
                precision: 19,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.CreateTable(
                name: "PaymentWithholdings",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Number = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    PaymentId = table.Column<Guid>(type: "uuid", nullable: false),
                    PaymentAllocationId = table.Column<Guid>(type: "uuid", nullable: false),
                    OpenItemId = table.Column<Guid>(type: "uuid", nullable: false),
                    TaxCodeId = table.Column<Guid>(type: "uuid", nullable: false),
                    TaxRateVersionId = table.Column<Guid>(type: "uuid", nullable: false),
                    CurrencyId = table.Column<Guid>(type: "uuid", nullable: false),
                    FinanceAccountId = table.Column<Guid>(type: "uuid", nullable: false),
                    TaxDate = table.Column<DateOnly>(type: "date", nullable: false),
                    GrossAllocationAmount = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                    ConsiderationAmount = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                    TaxableBase = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                    Amount = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                    ExchangeRateSnapshot = table.Column<decimal>(type: "numeric(19,8)", precision: 19, scale: 8, nullable: false),
                    TaxSnapshotJson = table.Column<string>(type: "text", nullable: false),
                    TaxCode = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    TaxName = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    GovernmentCode = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    SourceNumber = table.Column<string>(type: "character varying(70)", maxLength: 70, nullable: false),
                    IssuerName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    IssuerTaxId = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    RecipientName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    RecipientTaxId = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    IssuerNitku = table.Column<string>(type: "character varying(22)", maxLength: 22, nullable: true),
                    RecipientNitku = table.Column<string>(type: "character varying(22)", maxLength: 22, nullable: true),
                    BasisReason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    UseDemoCertificate = table.Column<bool>(type: "boolean", nullable: false),
                    Status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    RequestId = table.Column<Guid>(type: "uuid", nullable: false),
                    RequestHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    ArchiveKey = table.Column<Guid>(type: "uuid", nullable: false),
                    PostingJournalEntryId = table.Column<Guid>(type: "uuid", nullable: true),
                    ReversalJournalEntryId = table.Column<Guid>(type: "uuid", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uuid", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedBy = table.Column<Guid>(type: "uuid", nullable: false),
                    PostedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    PostedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    ReversalDate = table.Column<DateOnly>(type: "date", nullable: true),
                    CorrectionReason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    Version = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PaymentWithholdings", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PaymentWithholdings_Currencies_CurrencyId",
                        column: x => x.CurrencyId,
                        principalTable: "Currencies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PaymentWithholdings_FinanceAccounts_FinanceAccountId",
                        column: x => x.FinanceAccountId,
                        principalTable: "FinanceAccounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PaymentWithholdings_JournalEntries_PostingJournalEntryId",
                        column: x => x.PostingJournalEntryId,
                        principalTable: "JournalEntries",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PaymentWithholdings_JournalEntries_ReversalJournalEntryId",
                        column: x => x.ReversalJournalEntryId,
                        principalTable: "JournalEntries",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PaymentWithholdings_OpenItems_OpenItemId",
                        column: x => x.OpenItemId,
                        principalTable: "OpenItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PaymentWithholdings_PaymentAllocations_PaymentAllocationId",
                        column: x => x.PaymentAllocationId,
                        principalTable: "PaymentAllocations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PaymentWithholdings_Payments_PaymentId",
                        column: x => x.PaymentId,
                        principalTable: "Payments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PaymentWithholdings_TaxCodes_TaxCodeId",
                        column: x => x.TaxCodeId,
                        principalTable: "TaxCodes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PaymentWithholdings_TaxRateVersions_TaxRateVersionId",
                        column: x => x.TaxRateVersionId,
                        principalTable: "TaxRateVersions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PaymentWithholdings_Users_CreatedBy",
                        column: x => x.CreatedBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PaymentWithholdings_Users_PostedBy",
                        column: x => x.PostedBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PaymentWithholdings_Users_UpdatedBy",
                        column: x => x.UpdatedBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "WithholdingCertificateEvents",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    PaymentWithholdingId = table.Column<Guid>(type: "uuid", nullable: false),
                    Sequence = table.Column<int>(type: "integer", nullable: false),
                    RequestId = table.Column<Guid>(type: "uuid", nullable: false),
                    RequestHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    Action = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    Reference = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    EffectiveDate = table.Column<DateOnly>(type: "date", nullable: false),
                    IsDemo = table.Column<bool>(type: "boolean", nullable: false),
                    Reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WithholdingCertificateEvents", x => x.Id);
                    table.ForeignKey(
                        name: "FK_WithholdingCertificateEvents_PaymentWithholdings_PaymentWit~",
                        column: x => x.PaymentWithholdingId,
                        principalTable: "PaymentWithholdings",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WithholdingCertificateEvents_Users_CreatedBy",
                        column: x => x.CreatedBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_PaymentWithholdings_CreatedBy",
                table: "PaymentWithholdings",
                column: "CreatedBy");

            migrationBuilder.CreateIndex(
                name: "IX_PaymentWithholdings_CurrencyId",
                table: "PaymentWithholdings",
                column: "CurrencyId");

            migrationBuilder.CreateIndex(
                name: "IX_PaymentWithholdings_FinanceAccountId",
                table: "PaymentWithholdings",
                column: "FinanceAccountId");

            migrationBuilder.CreateIndex(
                name: "IX_PaymentWithholdings_Number",
                table: "PaymentWithholdings",
                column: "Number",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PaymentWithholdings_OpenItemId",
                table: "PaymentWithholdings",
                column: "OpenItemId");

            migrationBuilder.CreateIndex(
                name: "IX_PaymentWithholdings_PaymentAllocationId_TaxCodeId_ArchiveKey",
                table: "PaymentWithholdings",
                columns: new[] { "PaymentAllocationId", "TaxCodeId", "ArchiveKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PaymentWithholdings_PaymentId",
                table: "PaymentWithholdings",
                column: "PaymentId");

            migrationBuilder.CreateIndex(
                name: "IX_PaymentWithholdings_PostedBy",
                table: "PaymentWithholdings",
                column: "PostedBy");

            migrationBuilder.CreateIndex(
                name: "IX_PaymentWithholdings_PostingJournalEntryId",
                table: "PaymentWithholdings",
                column: "PostingJournalEntryId");

            migrationBuilder.CreateIndex(
                name: "IX_PaymentWithholdings_RequestId",
                table: "PaymentWithholdings",
                column: "RequestId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PaymentWithholdings_ReversalJournalEntryId",
                table: "PaymentWithholdings",
                column: "ReversalJournalEntryId");

            migrationBuilder.CreateIndex(
                name: "IX_PaymentWithholdings_TaxCodeId",
                table: "PaymentWithholdings",
                column: "TaxCodeId");

            migrationBuilder.CreateIndex(
                name: "IX_PaymentWithholdings_TaxDate_Status",
                table: "PaymentWithholdings",
                columns: new[] { "TaxDate", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_PaymentWithholdings_TaxRateVersionId",
                table: "PaymentWithholdings",
                column: "TaxRateVersionId");

            migrationBuilder.CreateIndex(
                name: "IX_PaymentWithholdings_UpdatedBy",
                table: "PaymentWithholdings",
                column: "UpdatedBy");

            migrationBuilder.CreateIndex(
                name: "IX_WithholdingCertificateEvents_CreatedBy",
                table: "WithholdingCertificateEvents",
                column: "CreatedBy");

            migrationBuilder.CreateIndex(
                name: "IX_WithholdingCertificateEvents_PaymentWithholdingId_CreatedAt",
                table: "WithholdingCertificateEvents",
                columns: new[] { "PaymentWithholdingId", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_WithholdingCertificateEvents_PaymentWithholdingId_Sequence",
                table: "WithholdingCertificateEvents",
                columns: new[] { "PaymentWithholdingId", "Sequence" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_WithholdingCertificateEvents_RequestId",
                table: "WithholdingCertificateEvents",
                column: "RequestId",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "WithholdingCertificateEvents");

            migrationBuilder.DropTable(
                name: "PaymentWithholdings");

            migrationBuilder.DropColumn(
                name: "WithholdingAmount",
                table: "Payments");

            migrationBuilder.DropColumn(
                name: "WithholdingAmount",
                table: "PaymentAllocations");
        }
    }
}
