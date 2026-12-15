using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SOPDB.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class UserTransactionDefaults20261109 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "DefaultCompanyId",
                table: "Users",
                type: "uuid",
                nullable: true);

            migrationBuilder.Sql("UPDATE \"Users\" AS u SET \"DefaultCompanyId\" = (SELECT b.\"CompanyId\" FROM \"Branches\" b WHERE b.\"Id\" = u.\"DefaultBranchId\") WHERE u.\"DefaultBranchId\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Users_DefaultCompanyId",
                table: "Users",
                column: "DefaultCompanyId");

            migrationBuilder.AddForeignKey(
                name: "FK_Users_Companies_DefaultCompanyId",
                table: "Users",
                column: "DefaultCompanyId",
                principalTable: "Companies",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Users_Companies_DefaultCompanyId",
                table: "Users");

            migrationBuilder.DropIndex(
                name: "IX_Users_DefaultCompanyId",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "DefaultCompanyId",
                table: "Users");
        }
    }
}
