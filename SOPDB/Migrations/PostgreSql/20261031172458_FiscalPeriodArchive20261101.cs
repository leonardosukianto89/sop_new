using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SOPDB.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class FiscalPeriodArchive20261101 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_FiscalPeriods_FiscalYearId_PeriodNo",
                table: "FiscalPeriods");

            migrationBuilder.AddColumn<Guid>(
                name: "ArchiveKey",
                table: "FiscalPeriods",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<DateTime>(
                name: "DeletedAt",
                table: "FiscalPeriods",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "DeletedBy",
                table: "FiscalPeriods",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsDeleted",
                table: "FiscalPeriods",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTime>(
                name: "DeletedAt",
                table: "FiscalPeriodModuleLocks",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "DeletedBy",
                table: "FiscalPeriodModuleLocks",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsDeleted",
                table: "FiscalPeriodModuleLocks",
                type: "boolean",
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

            migrationBuilder.CreateIndex(
                name: "IX_FiscalPeriods_FiscalYearId_PeriodNo",
                table: "FiscalPeriods",
                columns: new[] { "FiscalYearId", "PeriodNo" },
                unique: true);
        }
    }
}
