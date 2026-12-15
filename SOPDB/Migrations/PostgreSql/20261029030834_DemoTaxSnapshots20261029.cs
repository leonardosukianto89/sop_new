using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SOPDB.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class DemoTaxSnapshots20261029 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "CompoundOnPrevious",
                table: "TaxRateVersions",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<decimal>(
                name: "TaxableBaseDenominator",
                table: "TaxRateVersions",
                type: "numeric(18,8)",
                precision: 18,
                scale: 8,
                nullable: false,
                defaultValue: 1m);

            migrationBuilder.AddColumn<decimal>(
                name: "TaxableBaseNumerator",
                table: "TaxRateVersions",
                type: "numeric(18,8)",
                precision: 18,
                scale: 8,
                nullable: false,
                defaultValue: 1m);

            migrationBuilder.AddColumn<string>(
                name: "TaxCalculationSnapshotJson",
                table: "SupplierInvoices",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TaxCalculationSnapshotJson",
                table: "SalesInvoices",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "BalanceSide",
                table: "Payments",
                type: "character varying(10)",
                maxLength: 10,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "AdvanceApplications",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Number = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    CreditOpenItemId = table.Column<Guid>(type: "uuid", nullable: false),
                    TargetOpenItemId = table.Column<Guid>(type: "uuid", nullable: false),
                    ApplicationDate = table.Column<DateOnly>(type: "date", nullable: false),
                    Amount = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                    Status = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    Note = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uuid", nullable: false),
                    CancelledAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    CancellationDate = table.Column<DateOnly>(type: "date", nullable: true),
                    CancelledBy = table.Column<Guid>(type: "uuid", nullable: true),
                    CancellationReason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    Version = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AdvanceApplications", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AdvanceApplications_OpenItems_CreditOpenItemId",
                        column: x => x.CreditOpenItemId,
                        principalTable: "OpenItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AdvanceApplications_OpenItems_TargetOpenItemId",
                        column: x => x.TargetOpenItemId,
                        principalTable: "OpenItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AdvanceApplications_CreditOpenItemId",
                table: "AdvanceApplications",
                column: "CreditOpenItemId");

            migrationBuilder.CreateIndex(
                name: "IX_AdvanceApplications_Number",
                table: "AdvanceApplications",
                column: "Number",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AdvanceApplications_TargetOpenItemId",
                table: "AdvanceApplications",
                column: "TargetOpenItemId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AdvanceApplications");

            migrationBuilder.DropColumn(
                name: "CompoundOnPrevious",
                table: "TaxRateVersions");

            migrationBuilder.DropColumn(
                name: "TaxableBaseDenominator",
                table: "TaxRateVersions");

            migrationBuilder.DropColumn(
                name: "TaxableBaseNumerator",
                table: "TaxRateVersions");

            migrationBuilder.DropColumn(
                name: "TaxCalculationSnapshotJson",
                table: "SupplierInvoices");

            migrationBuilder.DropColumn(
                name: "TaxCalculationSnapshotJson",
                table: "SalesInvoices");

            migrationBuilder.DropColumn(
                name: "BalanceSide",
                table: "Payments");
        }
    }
}
