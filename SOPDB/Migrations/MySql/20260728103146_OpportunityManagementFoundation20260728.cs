using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SOPDB.Migrations.MySql
{
    /// <inheritdoc />
    public partial class OpportunityManagementFoundation20260728 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Keep the single-column indexes: MariaDB requires them to support
            // the existing foreign keys while the new composite indexes are added.

            migrationBuilder.AddColumn<string>(
                name: "Note",
                table: "OpportunityActivities",
                type: "varchar(2000)",
                maxLength: 2000,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<DateTime>(
                name: "ClosedAt",
                table: "Opportunities",
                type: "datetime(6)",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ClosedBy",
                table: "Opportunities",
                type: "char(36)",
                nullable: true,
                collation: "ascii_general_ci");

            migrationBuilder.AddColumn<Guid>(
                name: "CreatedBy",
                table: "Opportunities",
                type: "char(36)",
                nullable: true,
                collation: "ascii_general_ci");

            migrationBuilder.AddColumn<bool>(
                name: "IsDeleted",
                table: "Opportunities",
                type: "tinyint(1)",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "LeadScore",
                table: "Opportunities",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "Source",
                table: "Opportunities",
                type: "varchar(100)",
                maxLength: 100,
                nullable: false,
                defaultValue: "Manual")
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<DateTime>(
                name: "UpdatedAt",
                table: "Opportunities",
                type: "datetime(6)",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<Guid>(
                name: "UpdatedBy",
                table: "Opportunities",
                type: "char(36)",
                nullable: true,
                collation: "ascii_general_ci");

            migrationBuilder.AddColumn<long>(
                name: "Version",
                table: "Opportunities",
                type: "bigint",
                nullable: false,
                defaultValue: 1L);

            migrationBuilder.AddColumn<string>(
                name: "WonLostReason",
                table: "Opportunities",
                type: "varchar(500)",
                maxLength: 500,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.Sql("""
                UPDATE `Opportunities`
                SET
                    `ClosedAt` = COALESCE(`ClosedAt`, `CreatedAt`),
                    `ClosedBy` = COALESCE(`ClosedBy`, `OwnerUserId`),
                    `WonLostReason` = COALESCE(`WonLostReason`, 'Backfilled during Opportunity migration.')
                WHERE `Status` IN ('Won', 'Lost');
                """);

            migrationBuilder.CreateIndex(
                name: "IX_OpportunityActivities_OpportunityId_Status_DueAt",
                table: "OpportunityActivities",
                columns: new[] { "OpportunityId", "Status", "DueAt" });

            migrationBuilder.CreateIndex(
                name: "IX_Opportunities_BusinessPartnerId_Status",
                table: "Opportunities",
                columns: new[] { "BusinessPartnerId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_Opportunities_ClosedBy",
                table: "Opportunities",
                column: "ClosedBy");

            migrationBuilder.CreateIndex(
                name: "IX_Opportunities_CreatedBy",
                table: "Opportunities",
                column: "CreatedBy");

            migrationBuilder.CreateIndex(
                name: "IX_Opportunities_OwnerUserId_Status_ExpectedCloseDate",
                table: "Opportunities",
                columns: new[] { "OwnerUserId", "Status", "ExpectedCloseDate" });

            migrationBuilder.CreateIndex(
                name: "IX_Opportunities_UpdatedBy",
                table: "Opportunities",
                column: "UpdatedBy");

            migrationBuilder.AddForeignKey(
                name: "FK_Opportunities_Users_ClosedBy",
                table: "Opportunities",
                column: "ClosedBy",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Opportunities_Users_CreatedBy",
                table: "Opportunities",
                column: "CreatedBy",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Opportunities_Users_UpdatedBy",
                table: "Opportunities",
                column: "UpdatedBy",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Opportunities_Users_ClosedBy",
                table: "Opportunities");

            migrationBuilder.DropForeignKey(
                name: "FK_Opportunities_Users_CreatedBy",
                table: "Opportunities");

            migrationBuilder.DropForeignKey(
                name: "FK_Opportunities_Users_UpdatedBy",
                table: "Opportunities");

            migrationBuilder.DropIndex(
                name: "IX_OpportunityActivities_OpportunityId_Status_DueAt",
                table: "OpportunityActivities");

            migrationBuilder.DropIndex(
                name: "IX_Opportunities_BusinessPartnerId_Status",
                table: "Opportunities");

            migrationBuilder.DropIndex(
                name: "IX_Opportunities_ClosedBy",
                table: "Opportunities");

            migrationBuilder.DropIndex(
                name: "IX_Opportunities_CreatedBy",
                table: "Opportunities");

            migrationBuilder.DropIndex(
                name: "IX_Opportunities_OwnerUserId_Status_ExpectedCloseDate",
                table: "Opportunities");

            migrationBuilder.DropIndex(
                name: "IX_Opportunities_UpdatedBy",
                table: "Opportunities");

            migrationBuilder.DropColumn(
                name: "Note",
                table: "OpportunityActivities");

            migrationBuilder.DropColumn(
                name: "ClosedAt",
                table: "Opportunities");

            migrationBuilder.DropColumn(
                name: "ClosedBy",
                table: "Opportunities");

            migrationBuilder.DropColumn(
                name: "CreatedBy",
                table: "Opportunities");

            migrationBuilder.DropColumn(
                name: "IsDeleted",
                table: "Opportunities");

            migrationBuilder.DropColumn(
                name: "LeadScore",
                table: "Opportunities");

            migrationBuilder.DropColumn(
                name: "Source",
                table: "Opportunities");

            migrationBuilder.DropColumn(
                name: "UpdatedAt",
                table: "Opportunities");

            migrationBuilder.DropColumn(
                name: "UpdatedBy",
                table: "Opportunities");

            migrationBuilder.DropColumn(
                name: "Version",
                table: "Opportunities");

            migrationBuilder.DropColumn(
                name: "WonLostReason",
                table: "Opportunities");

            migrationBuilder.CreateIndex(
                name: "IX_Opportunities_BusinessPartnerId",
                table: "Opportunities",
                column: "BusinessPartnerId");

            migrationBuilder.CreateIndex(
                name: "IX_Opportunities_OwnerUserId",
                table: "Opportunities",
                column: "OwnerUserId");
        }
    }
}
