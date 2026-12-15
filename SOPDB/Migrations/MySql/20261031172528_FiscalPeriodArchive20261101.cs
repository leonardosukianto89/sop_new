using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SOPDB.Migrations.MySql
{
    /// <inheritdoc />
    public partial class FiscalPeriodArchive20261101 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "ArchiveKey",
                table: "FiscalPeriods",
                type: "char(36)",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"),
                collation: "ascii_general_ci");

            migrationBuilder.AddColumn<DateTime>(
                name: "DeletedAt",
                table: "FiscalPeriods",
                type: "datetime(6)",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "DeletedBy",
                table: "FiscalPeriods",
                type: "char(36)",
                nullable: true,
                collation: "ascii_general_ci");

            migrationBuilder.AddColumn<bool>(
                name: "IsDeleted",
                table: "FiscalPeriods",
                type: "tinyint(1)",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTime>(
                name: "DeletedAt",
                table: "FiscalPeriodModuleLocks",
                type: "datetime(6)",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "DeletedBy",
                table: "FiscalPeriodModuleLocks",
                type: "char(36)",
                nullable: true,
                collation: "ascii_general_ci");

            migrationBuilder.AddColumn<bool>(
                name: "IsDeleted",
                table: "FiscalPeriodModuleLocks",
                type: "tinyint(1)",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateIndex(
                name: "IX_FiscalPeriods_DeletedBy",
                table: "FiscalPeriods",
                column: "DeletedBy");

            migrationBuilder.CreateIndex(
                name: "IX_FiscalPeriods_FiscalYearId_PeriodNo_ArchiveKey",
                table: "FiscalPeriods",
                columns: new[] { "FiscalYearId", "PeriodNo", "ArchiveKey" },
                unique: true);

            // InnoDB uses the leading FiscalYearId columns to support its FK.
            // Install the replacement before removing the old supporting index.
            migrationBuilder.DropIndex(
                name: "IX_FiscalPeriods_FiscalYearId_PeriodNo",
                table: "FiscalPeriods");

            migrationBuilder.CreateIndex(
                name: "IX_FiscalPeriodModuleLocks_DeletedBy",
                table: "FiscalPeriodModuleLocks",
                column: "DeletedBy");

            migrationBuilder.AddForeignKey(
                name: "FK_FiscalPeriodModuleLocks_Users_DeletedBy",
                table: "FiscalPeriodModuleLocks",
                column: "DeletedBy",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_FiscalPeriods_Users_DeletedBy",
                table: "FiscalPeriods",
                column: "DeletedBy",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "IX_FiscalPeriods_FiscalYearId_PeriodNo",
                table: "FiscalPeriods",
                columns: new[] { "FiscalYearId", "PeriodNo" },
                unique: true);

            migrationBuilder.DropForeignKey(
                name: "FK_FiscalPeriodModuleLocks_Users_DeletedBy",
                table: "FiscalPeriodModuleLocks");

            migrationBuilder.DropForeignKey(
                name: "FK_FiscalPeriods_Users_DeletedBy",
                table: "FiscalPeriods");

            migrationBuilder.DropIndex(
                name: "IX_FiscalPeriods_DeletedBy",
                table: "FiscalPeriods");

            migrationBuilder.DropIndex(
                name: "IX_FiscalPeriods_FiscalYearId_PeriodNo_ArchiveKey",
                table: "FiscalPeriods");

            migrationBuilder.DropIndex(
                name: "IX_FiscalPeriodModuleLocks_DeletedBy",
                table: "FiscalPeriodModuleLocks");

            migrationBuilder.DropColumn(
                name: "ArchiveKey",
                table: "FiscalPeriods");

            migrationBuilder.DropColumn(
                name: "DeletedAt",
                table: "FiscalPeriods");

            migrationBuilder.DropColumn(
                name: "DeletedBy",
                table: "FiscalPeriods");

            migrationBuilder.DropColumn(
                name: "IsDeleted",
                table: "FiscalPeriods");

            migrationBuilder.DropColumn(
                name: "DeletedAt",
                table: "FiscalPeriodModuleLocks");

            migrationBuilder.DropColumn(
                name: "DeletedBy",
                table: "FiscalPeriodModuleLocks");

            migrationBuilder.DropColumn(
                name: "IsDeleted",
                table: "FiscalPeriodModuleLocks");

        }
    }
}
