using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SOPDB.Migrations.MySql
{
    /// <inheritdoc />
    public partial class PaymentTermLineArchive20261031 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_PaymentTermLines_PaymentTerms_PaymentTermId",
                table: "PaymentTermLines");

            migrationBuilder.AddColumn<DateTime>(
                name: "DeletedAt",
                table: "PaymentTermLines",
                type: "datetime(6)",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "DeletedBy",
                table: "PaymentTermLines",
                type: "char(36)",
                nullable: true,
                collation: "ascii_general_ci");

            migrationBuilder.AddColumn<bool>(
                name: "IsDeleted",
                table: "PaymentTermLines",
                type: "tinyint(1)",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateIndex(
                name: "IX_PaymentTermLines_DeletedBy",
                table: "PaymentTermLines",
                column: "DeletedBy");

            migrationBuilder.AddForeignKey(
                name: "FK_PaymentTermLines_PaymentTerms_PaymentTermId",
                table: "PaymentTermLines",
                column: "PaymentTermId",
                principalTable: "PaymentTerms",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_PaymentTermLines_Users_DeletedBy",
                table: "PaymentTermLines",
                column: "DeletedBy",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_PaymentTermLines_PaymentTerms_PaymentTermId",
                table: "PaymentTermLines");

            migrationBuilder.DropForeignKey(
                name: "FK_PaymentTermLines_Users_DeletedBy",
                table: "PaymentTermLines");

            migrationBuilder.DropIndex(
                name: "IX_PaymentTermLines_DeletedBy",
                table: "PaymentTermLines");

            migrationBuilder.DropColumn(
                name: "DeletedAt",
                table: "PaymentTermLines");

            migrationBuilder.DropColumn(
                name: "DeletedBy",
                table: "PaymentTermLines");

            migrationBuilder.DropColumn(
                name: "IsDeleted",
                table: "PaymentTermLines");

            migrationBuilder.AddForeignKey(
                name: "FK_PaymentTermLines_PaymentTerms_PaymentTermId",
                table: "PaymentTermLines",
                column: "PaymentTermId",
                principalTable: "PaymentTerms",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }
    }
}
