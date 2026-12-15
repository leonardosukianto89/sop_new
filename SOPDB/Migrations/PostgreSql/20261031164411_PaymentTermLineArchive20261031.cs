using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SOPDB.Migrations.PostgreSql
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
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "DeletedBy",
                table: "PaymentTermLines",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsDeleted",
                table: "PaymentTermLines",
                type: "boolean",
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
