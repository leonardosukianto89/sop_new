using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SOPDB.Migrations.MySql
{
    /// <inheritdoc />
    public partial class QuotationManagementFoundation20260728 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Preserve existing foreign-key supporting indexes on MariaDB.

            migrationBuilder.AddColumn<DateTime>(
                name: "AcceptedAt",
                table: "Quotations",
                type: "datetime(6)",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "AcceptedBy",
                table: "Quotations",
                type: "char(36)",
                nullable: true,
                collation: "ascii_general_ci");

            migrationBuilder.AddColumn<string>(
                name: "ApprovalReason",
                table: "Quotations",
                type: "varchar(500)",
                maxLength: 500,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<DateTime>(
                name: "ApprovedAt",
                table: "Quotations",
                type: "datetime(6)",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ApprovedBy",
                table: "Quotations",
                type: "char(36)",
                nullable: true,
                collation: "ascii_general_ci");

            migrationBuilder.AddColumn<DateTime>(
                name: "CancelledAt",
                table: "Quotations",
                type: "datetime(6)",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "CancelledBy",
                table: "Quotations",
                type: "char(36)",
                nullable: true,
                collation: "ascii_general_ci");

            migrationBuilder.AddColumn<decimal>(
                name: "ExchangeRate",
                table: "Quotations",
                type: "decimal(18,6)",
                precision: 18,
                scale: 6,
                nullable: false,
                defaultValue: 1m);

            migrationBuilder.AddColumn<decimal>(
                name: "HeaderDiscountAmount",
                table: "Quotations",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "IdempotencyKey",
                table: "Quotations",
                type: "varchar(100)",
                maxLength: 100,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<bool>(
                name: "IsDeleted",
                table: "Quotations",
                type: "tinyint(1)",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "Notes",
                table: "Quotations",
                type: "varchar(2000)",
                maxLength: 2000,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<Guid>(
                name: "PaymentTermId",
                table: "Quotations",
                type: "char(36)",
                nullable: true,
                collation: "ascii_general_ci");

            migrationBuilder.AddColumn<DateTime>(
                name: "RejectedAt",
                table: "Quotations",
                type: "datetime(6)",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "RejectedBy",
                table: "Quotations",
                type: "char(36)",
                nullable: true,
                collation: "ascii_general_ci");

            migrationBuilder.AddColumn<bool>(
                name: "RequiresApproval",
                table: "Quotations",
                type: "tinyint(1)",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "RevisionNumber",
                table: "Quotations",
                type: "int",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.AddColumn<Guid>(
                name: "SalesPriceListId",
                table: "Quotations",
                type: "char(36)",
                nullable: true,
                collation: "ascii_general_ci");

            migrationBuilder.AddColumn<DateTime>(
                name: "SubmittedAt",
                table: "Quotations",
                type: "datetime(6)",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "SubmittedBy",
                table: "Quotations",
                type: "char(36)",
                nullable: true,
                collation: "ascii_general_ci");

            migrationBuilder.AddColumn<string>(
                name: "TermsAndConditions",
                table: "Quotations",
                type: "varchar(4000)",
                maxLength: 4000,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<DateTime>(
                name: "UpdatedAt",
                table: "Quotations",
                type: "datetime(6)",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<Guid>(
                name: "UpdatedBy",
                table: "Quotations",
                type: "char(36)",
                nullable: true,
                collation: "ascii_general_ci");

            migrationBuilder.AddColumn<long>(
                name: "Version",
                table: "Quotations",
                type: "bigint",
                nullable: false,
                defaultValue: 1L);

            migrationBuilder.AddColumn<decimal>(
                name: "AcceptedQuantity",
                table: "QuotationLines",
                type: "decimal(18,4)",
                precision: 18,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "AlternativeGroupKey",
                table: "QuotationLines",
                type: "varchar(50)",
                maxLength: 50,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<decimal>(
                name: "BaseUnitPrice",
                table: "QuotationLines",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "DiscountPercent",
                table: "QuotationLines",
                type: "decimal(9,4)",
                precision: 9,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<bool>(
                name: "DiscountRequiresApproval",
                table: "QuotationLines",
                type: "tinyint(1)",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "IsAlternative",
                table: "QuotationLines",
                type: "tinyint(1)",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<decimal>(
                name: "TaxPercent",
                table: "QuotationLines",
                type: "decimal(9,4)",
                precision: 9,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<Guid>(
                name: "UnitOfMeasureId",
                table: "QuotationLines",
                type: "char(36)",
                nullable: true,
                collation: "ascii_general_ci");

            migrationBuilder.AddColumn<long>(
                name: "Version",
                table: "QuotationLines",
                type: "bigint",
                nullable: false,
                defaultValue: 1L);

            migrationBuilder.Sql("""
                UPDATE `Quotations`
                SET
                    `ExchangeRate` = 1,
                    `RevisionNumber` = 1,
                    `UpdatedAt` = COALESCE(`CreatedAt`, UTC_TIMESTAMP()),
                    `UpdatedBy` = `CreatedBy`,
                    `Version` = 1,
                    `SubmittedAt` = CASE
                        WHEN `Status` IN ('Submitted', 'PendingApproval', 'Approved', 'Sent', 'Accepted')
                        THEN COALESCE(`SubmittedAt`, `CreatedAt`, UTC_TIMESTAMP())
                        ELSE `SubmittedAt`
                    END,
                    `SubmittedBy` = CASE
                        WHEN `Status` IN ('Submitted', 'PendingApproval', 'Approved', 'Sent', 'Accepted')
                        THEN COALESCE(`SubmittedBy`, `CreatedBy`)
                        ELSE `SubmittedBy`
                    END,
                    `ApprovedAt` = CASE
                        WHEN `Status` IN ('Approved', 'Sent', 'Accepted')
                        THEN COALESCE(`ApprovedAt`, `CreatedAt`, UTC_TIMESTAMP())
                        ELSE `ApprovedAt`
                    END,
                    `ApprovedBy` = CASE
                        WHEN `Status` IN ('Approved', 'Sent', 'Accepted')
                        THEN COALESCE(`ApprovedBy`, `CreatedBy`)
                        ELSE `ApprovedBy`
                    END,
                    `AcceptedAt` = CASE
                        WHEN `Status` = 'Accepted'
                        THEN COALESCE(`AcceptedAt`, `CreatedAt`, UTC_TIMESTAMP())
                        ELSE `AcceptedAt`
                    END,
                    `AcceptedBy` = CASE
                        WHEN `Status` = 'Accepted'
                        THEN COALESCE(`AcceptedBy`, `CreatedBy`)
                        ELSE `AcceptedBy`
                    END,
                    `RejectedAt` = CASE
                        WHEN `Status` = 'Rejected'
                        THEN COALESCE(`RejectedAt`, `CreatedAt`, UTC_TIMESTAMP())
                        ELSE `RejectedAt`
                    END,
                    `RejectedBy` = CASE
                        WHEN `Status` = 'Rejected'
                        THEN COALESCE(`RejectedBy`, `CreatedBy`)
                        ELSE `RejectedBy`
                    END,
                    `CancelledAt` = CASE
                        WHEN `Status` = 'Cancelled'
                        THEN COALESCE(`CancelledAt`, `CreatedAt`, UTC_TIMESTAMP())
                        ELSE `CancelledAt`
                    END,
                    `CancelledBy` = CASE
                        WHEN `Status` = 'Cancelled'
                        THEN COALESCE(`CancelledBy`, `CreatedBy`)
                        ELSE `CancelledBy`
                    END,
                    `ApprovalReason` = CASE
                        WHEN `Status` IN ('Rejected', 'Cancelled') AND (`ApprovalReason` IS NULL OR `ApprovalReason` = '')
                        THEN 'Backfill reason from Quotation migration.'
                        ELSE `ApprovalReason`
                    END;

                UPDATE `QuotationLines` AS line
                INNER JOIN `Quotations` AS quotation ON quotation.`Id` = line.`QuotationId`
                SET
                    line.`BaseUnitPrice` = line.`UnitPrice`,
                    line.`Version` = 1,
                    line.`DiscountPercent` = CASE
                        WHEN line.`Quantity` * line.`UnitPrice` = 0 THEN 0
                        ELSE ROUND((line.`DiscountAmount` / (line.`Quantity` * line.`UnitPrice`)) * 100, 4)
                    END,
                    line.`TaxPercent` = CASE
                        WHEN line.`Quantity` * line.`UnitPrice` - line.`DiscountAmount` = 0 THEN 0
                        ELSE ROUND((line.`TaxAmount` / (line.`Quantity` * line.`UnitPrice` - line.`DiscountAmount`)) * 100, 4)
                    END,
                    line.`AcceptedQuantity` = CASE
                        WHEN quotation.`Status` = 'Accepted' THEN line.`Quantity`
                        ELSE 0
                    END,
                    line.`DiscountRequiresApproval` = CASE
                        WHEN line.`Quantity` * line.`UnitPrice` = 0 THEN FALSE
                        ELSE ((line.`DiscountAmount` / (line.`Quantity` * line.`UnitPrice`)) * 100) > 10
                    END;

                UPDATE `Quotations` AS quotation
                SET quotation.`RequiresApproval` = EXISTS (
                    SELECT 1
                    FROM `QuotationLines` AS line
                    WHERE line.`QuotationId` = quotation.`Id`
                      AND line.`DiscountRequiresApproval` = TRUE
                ),
                quotation.`ApprovalReason` = CASE
                    WHEN EXISTS (
                        SELECT 1
                        FROM `QuotationLines` AS line
                        WHERE line.`QuotationId` = quotation.`Id`
                          AND line.`DiscountRequiresApproval` = TRUE
                    ) AND (quotation.`ApprovalReason` IS NULL OR quotation.`ApprovalReason` = '')
                    THEN 'Backfill approval reason from discount threshold.'
                    ELSE quotation.`ApprovalReason`
                END;
                """);

            migrationBuilder.CreateIndex(
                name: "IX_Quotations_AcceptedBy",
                table: "Quotations",
                column: "AcceptedBy");

            migrationBuilder.CreateIndex(
                name: "IX_Quotations_ApprovedBy",
                table: "Quotations",
                column: "ApprovedBy");

            migrationBuilder.CreateIndex(
                name: "IX_Quotations_CancelledBy",
                table: "Quotations",
                column: "CancelledBy");

            migrationBuilder.CreateIndex(
                name: "IX_Quotations_CreatedBy_IdempotencyKey",
                table: "Quotations",
                columns: new[] { "CreatedBy", "IdempotencyKey" });

            migrationBuilder.CreateIndex(
                name: "IX_Quotations_OpportunityId_Status",
                table: "Quotations",
                columns: new[] { "OpportunityId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_Quotations_PaymentTermId",
                table: "Quotations",
                column: "PaymentTermId");

            migrationBuilder.CreateIndex(
                name: "IX_Quotations_RejectedBy",
                table: "Quotations",
                column: "RejectedBy");

            migrationBuilder.CreateIndex(
                name: "IX_Quotations_SalesPriceListId",
                table: "Quotations",
                column: "SalesPriceListId");

            migrationBuilder.CreateIndex(
                name: "IX_Quotations_SubmittedBy",
                table: "Quotations",
                column: "SubmittedBy");

            migrationBuilder.CreateIndex(
                name: "IX_Quotations_UpdatedBy",
                table: "Quotations",
                column: "UpdatedBy");

            migrationBuilder.CreateIndex(
                name: "IX_QuotationLines_UnitOfMeasureId",
                table: "QuotationLines",
                column: "UnitOfMeasureId");

            migrationBuilder.AddForeignKey(
                name: "FK_QuotationLines_UnitsOfMeasure_UnitOfMeasureId",
                table: "QuotationLines",
                column: "UnitOfMeasureId",
                principalTable: "UnitsOfMeasure",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Quotations_PaymentTerms_PaymentTermId",
                table: "Quotations",
                column: "PaymentTermId",
                principalTable: "PaymentTerms",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Quotations_SalesPriceLists_SalesPriceListId",
                table: "Quotations",
                column: "SalesPriceListId",
                principalTable: "SalesPriceLists",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Quotations_Users_AcceptedBy",
                table: "Quotations",
                column: "AcceptedBy",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Quotations_Users_ApprovedBy",
                table: "Quotations",
                column: "ApprovedBy",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Quotations_Users_CancelledBy",
                table: "Quotations",
                column: "CancelledBy",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Quotations_Users_RejectedBy",
                table: "Quotations",
                column: "RejectedBy",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Quotations_Users_SubmittedBy",
                table: "Quotations",
                column: "SubmittedBy",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Quotations_Users_UpdatedBy",
                table: "Quotations",
                column: "UpdatedBy",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_QuotationLines_UnitsOfMeasure_UnitOfMeasureId",
                table: "QuotationLines");

            migrationBuilder.DropForeignKey(
                name: "FK_Quotations_PaymentTerms_PaymentTermId",
                table: "Quotations");

            migrationBuilder.DropForeignKey(
                name: "FK_Quotations_SalesPriceLists_SalesPriceListId",
                table: "Quotations");

            migrationBuilder.DropForeignKey(
                name: "FK_Quotations_Users_AcceptedBy",
                table: "Quotations");

            migrationBuilder.DropForeignKey(
                name: "FK_Quotations_Users_ApprovedBy",
                table: "Quotations");

            migrationBuilder.DropForeignKey(
                name: "FK_Quotations_Users_CancelledBy",
                table: "Quotations");

            migrationBuilder.DropForeignKey(
                name: "FK_Quotations_Users_RejectedBy",
                table: "Quotations");

            migrationBuilder.DropForeignKey(
                name: "FK_Quotations_Users_SubmittedBy",
                table: "Quotations");

            migrationBuilder.DropForeignKey(
                name: "FK_Quotations_Users_UpdatedBy",
                table: "Quotations");

            migrationBuilder.DropIndex(
                name: "IX_Quotations_AcceptedBy",
                table: "Quotations");

            migrationBuilder.DropIndex(
                name: "IX_Quotations_ApprovedBy",
                table: "Quotations");

            migrationBuilder.DropIndex(
                name: "IX_Quotations_CancelledBy",
                table: "Quotations");

            migrationBuilder.DropIndex(
                name: "IX_Quotations_CreatedBy_IdempotencyKey",
                table: "Quotations");

            migrationBuilder.DropIndex(
                name: "IX_Quotations_OpportunityId_Status",
                table: "Quotations");

            migrationBuilder.DropIndex(
                name: "IX_Quotations_PaymentTermId",
                table: "Quotations");

            migrationBuilder.DropIndex(
                name: "IX_Quotations_RejectedBy",
                table: "Quotations");

            migrationBuilder.DropIndex(
                name: "IX_Quotations_SalesPriceListId",
                table: "Quotations");

            migrationBuilder.DropIndex(
                name: "IX_Quotations_SubmittedBy",
                table: "Quotations");

            migrationBuilder.DropIndex(
                name: "IX_Quotations_UpdatedBy",
                table: "Quotations");

            migrationBuilder.DropIndex(
                name: "IX_QuotationLines_UnitOfMeasureId",
                table: "QuotationLines");

            migrationBuilder.DropColumn(
                name: "AcceptedAt",
                table: "Quotations");

            migrationBuilder.DropColumn(
                name: "AcceptedBy",
                table: "Quotations");

            migrationBuilder.DropColumn(
                name: "ApprovalReason",
                table: "Quotations");

            migrationBuilder.DropColumn(
                name: "ApprovedAt",
                table: "Quotations");

            migrationBuilder.DropColumn(
                name: "ApprovedBy",
                table: "Quotations");

            migrationBuilder.DropColumn(
                name: "CancelledAt",
                table: "Quotations");

            migrationBuilder.DropColumn(
                name: "CancelledBy",
                table: "Quotations");

            migrationBuilder.DropColumn(
                name: "ExchangeRate",
                table: "Quotations");

            migrationBuilder.DropColumn(
                name: "HeaderDiscountAmount",
                table: "Quotations");

            migrationBuilder.DropColumn(
                name: "IdempotencyKey",
                table: "Quotations");

            migrationBuilder.DropColumn(
                name: "IsDeleted",
                table: "Quotations");

            migrationBuilder.DropColumn(
                name: "Notes",
                table: "Quotations");

            migrationBuilder.DropColumn(
                name: "PaymentTermId",
                table: "Quotations");

            migrationBuilder.DropColumn(
                name: "RejectedAt",
                table: "Quotations");

            migrationBuilder.DropColumn(
                name: "RejectedBy",
                table: "Quotations");

            migrationBuilder.DropColumn(
                name: "RequiresApproval",
                table: "Quotations");

            migrationBuilder.DropColumn(
                name: "RevisionNumber",
                table: "Quotations");

            migrationBuilder.DropColumn(
                name: "SalesPriceListId",
                table: "Quotations");

            migrationBuilder.DropColumn(
                name: "SubmittedAt",
                table: "Quotations");

            migrationBuilder.DropColumn(
                name: "SubmittedBy",
                table: "Quotations");

            migrationBuilder.DropColumn(
                name: "TermsAndConditions",
                table: "Quotations");

            migrationBuilder.DropColumn(
                name: "UpdatedAt",
                table: "Quotations");

            migrationBuilder.DropColumn(
                name: "UpdatedBy",
                table: "Quotations");

            migrationBuilder.DropColumn(
                name: "Version",
                table: "Quotations");

            migrationBuilder.DropColumn(
                name: "AcceptedQuantity",
                table: "QuotationLines");

            migrationBuilder.DropColumn(
                name: "AlternativeGroupKey",
                table: "QuotationLines");

            migrationBuilder.DropColumn(
                name: "BaseUnitPrice",
                table: "QuotationLines");

            migrationBuilder.DropColumn(
                name: "DiscountPercent",
                table: "QuotationLines");

            migrationBuilder.DropColumn(
                name: "DiscountRequiresApproval",
                table: "QuotationLines");

            migrationBuilder.DropColumn(
                name: "IsAlternative",
                table: "QuotationLines");

            migrationBuilder.DropColumn(
                name: "TaxPercent",
                table: "QuotationLines");

            migrationBuilder.DropColumn(
                name: "UnitOfMeasureId",
                table: "QuotationLines");

            migrationBuilder.DropColumn(
                name: "Version",
                table: "QuotationLines");

            migrationBuilder.CreateIndex(
                name: "IX_Quotations_CreatedBy",
                table: "Quotations",
                column: "CreatedBy");

            migrationBuilder.CreateIndex(
                name: "IX_Quotations_OpportunityId",
                table: "Quotations",
                column: "OpportunityId");
        }
    }
}
