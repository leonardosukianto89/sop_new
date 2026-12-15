using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SOPDB.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class TaxCode20260727 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "TaxCodes",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    ReferenceCode = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    GovernmentCode = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    Name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    TaxType = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    AppliesTo = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    CalculationMethod = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    RoundingLevel = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    CalculationSequence = table.Column<int>(type: "integer", nullable: false),
                    IsWithholding = table.Column<bool>(type: "boolean", nullable: false),
                    IsRecoverable = table.Column<bool>(type: "boolean", nullable: false),
                    InputTaxAccountId = table.Column<Guid>(type: "uuid", nullable: true),
                    OutputTaxAccountId = table.Column<Guid>(type: "uuid", nullable: true),
                    PayableAccountId = table.Column<Guid>(type: "uuid", nullable: true),
                    ReceivableAccountId = table.Column<Guid>(type: "uuid", nullable: true),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
                    InternalNote = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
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
                    table.PrimaryKey("PK_TaxCodes", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TaxCodes_FinanceAccounts_InputTaxAccountId",
                        column: x => x.InputTaxAccountId,
                        principalTable: "FinanceAccounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TaxCodes_FinanceAccounts_OutputTaxAccountId",
                        column: x => x.OutputTaxAccountId,
                        principalTable: "FinanceAccounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TaxCodes_FinanceAccounts_PayableAccountId",
                        column: x => x.PayableAccountId,
                        principalTable: "FinanceAccounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TaxCodes_FinanceAccounts_ReceivableAccountId",
                        column: x => x.ReceivableAccountId,
                        principalTable: "FinanceAccounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TaxCodes_Users_CreatedBy",
                        column: x => x.CreatedBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TaxCodes_Users_DeletedBy",
                        column: x => x.DeletedBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TaxCodes_Users_UpdatedBy",
                        column: x => x.UpdatedBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "TaxRateVersions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TaxCodeId = table.Column<Guid>(type: "uuid", nullable: false),
                    VersionNo = table.Column<int>(type: "integer", nullable: false),
                    RatePercentage = table.Column<decimal>(type: "numeric(9,6)", precision: 9, scale: 6, nullable: true),
                    FixedAmount = table.Column<decimal>(type: "numeric(19,6)", precision: 19, scale: 6, nullable: true),
                    ValidFrom = table.Column<DateOnly>(type: "date", nullable: false),
                    ValidTo = table.Column<DateOnly>(type: "date", nullable: false),
                    Status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    SubmittedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    SubmittedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    PublishedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    PublishedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    RejectedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    RejectedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    RejectionReason = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uuid", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedBy = table.Column<Guid>(type: "uuid", nullable: false),
                    Version = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TaxRateVersions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TaxRateVersions_TaxCodes_TaxCodeId",
                        column: x => x.TaxCodeId,
                        principalTable: "TaxCodes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TaxRateVersions_Users_CreatedBy",
                        column: x => x.CreatedBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TaxRateVersions_Users_PublishedBy",
                        column: x => x.PublishedBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TaxRateVersions_Users_RejectedBy",
                        column: x => x.RejectedBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TaxRateVersions_Users_SubmittedBy",
                        column: x => x.SubmittedBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TaxRateVersions_Users_UpdatedBy",
                        column: x => x.UpdatedBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_TaxCodes_Code",
                table: "TaxCodes",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TaxCodes_CreatedBy",
                table: "TaxCodes",
                column: "CreatedBy");

            migrationBuilder.CreateIndex(
                name: "IX_TaxCodes_DeletedBy",
                table: "TaxCodes",
                column: "DeletedBy");

            migrationBuilder.CreateIndex(
                name: "IX_TaxCodes_GovernmentCode",
                table: "TaxCodes",
                column: "GovernmentCode");

            migrationBuilder.CreateIndex(
                name: "IX_TaxCodes_InputTaxAccountId",
                table: "TaxCodes",
                column: "InputTaxAccountId");

            migrationBuilder.CreateIndex(
                name: "IX_TaxCodes_OutputTaxAccountId",
                table: "TaxCodes",
                column: "OutputTaxAccountId");

            migrationBuilder.CreateIndex(
                name: "IX_TaxCodes_PayableAccountId",
                table: "TaxCodes",
                column: "PayableAccountId");

            migrationBuilder.CreateIndex(
                name: "IX_TaxCodes_ReceivableAccountId",
                table: "TaxCodes",
                column: "ReceivableAccountId");

            migrationBuilder.CreateIndex(
                name: "IX_TaxCodes_ReferenceCode",
                table: "TaxCodes",
                column: "ReferenceCode",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TaxCodes_UpdatedBy",
                table: "TaxCodes",
                column: "UpdatedBy");

            migrationBuilder.CreateIndex(
                name: "IX_TaxRateVersions_CreatedBy",
                table: "TaxRateVersions",
                column: "CreatedBy");

            migrationBuilder.CreateIndex(
                name: "IX_TaxRateVersions_PublishedBy",
                table: "TaxRateVersions",
                column: "PublishedBy");

            migrationBuilder.CreateIndex(
                name: "IX_TaxRateVersions_RejectedBy",
                table: "TaxRateVersions",
                column: "RejectedBy");

            migrationBuilder.CreateIndex(
                name: "IX_TaxRateVersions_SubmittedBy",
                table: "TaxRateVersions",
                column: "SubmittedBy");

            migrationBuilder.CreateIndex(
                name: "IX_TaxRateVersions_TaxCodeId_Status_ValidFrom_ValidTo",
                table: "TaxRateVersions",
                columns: new[] { "TaxCodeId", "Status", "ValidFrom", "ValidTo" });

            migrationBuilder.CreateIndex(
                name: "IX_TaxRateVersions_TaxCodeId_VersionNo",
                table: "TaxRateVersions",
                columns: new[] { "TaxCodeId", "VersionNo" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TaxRateVersions_UpdatedBy",
                table: "TaxRateVersions",
                column: "UpdatedBy");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "TaxRateVersions");

            migrationBuilder.DropTable(
                name: "TaxCodes");
        }
    }
}
