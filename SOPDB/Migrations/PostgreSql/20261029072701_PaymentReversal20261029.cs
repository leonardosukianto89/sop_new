using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SOPDB.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class PaymentReversal20261029 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateOnly>(
                name: "ReversalDate",
                table: "Payments",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ReversalJournalEntryId",
                table: "Payments",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ReversalReason",
                table: "Payments",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ReversedAt",
                table: "Payments",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ReversedBy",
                table: "Payments",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Payments_ReversalJournalEntryId",
                table: "Payments",
                column: "ReversalJournalEntryId");

            migrationBuilder.CreateIndex(
                name: "IX_Payments_ReversedBy",
                table: "Payments",
                column: "ReversedBy");

            migrationBuilder.AddForeignKey(
                name: "FK_Payments_JournalEntries_ReversalJournalEntryId",
                table: "Payments",
                column: "ReversalJournalEntryId",
                principalTable: "JournalEntries",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Payments_Users_ReversedBy",
                table: "Payments",
                column: "ReversedBy",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Payments_JournalEntries_ReversalJournalEntryId",
                table: "Payments");

            migrationBuilder.DropForeignKey(
                name: "FK_Payments_Users_ReversedBy",
                table: "Payments");

            migrationBuilder.DropIndex(
                name: "IX_Payments_ReversalJournalEntryId",
                table: "Payments");

            migrationBuilder.DropIndex(
                name: "IX_Payments_ReversedBy",
                table: "Payments");

            migrationBuilder.DropColumn(
                name: "ReversalDate",
                table: "Payments");

            migrationBuilder.DropColumn(
                name: "ReversalJournalEntryId",
                table: "Payments");

            migrationBuilder.DropColumn(
                name: "ReversalReason",
                table: "Payments");

            migrationBuilder.DropColumn(
                name: "ReversedAt",
                table: "Payments");

            migrationBuilder.DropColumn(
                name: "ReversedBy",
                table: "Payments");
        }
    }
}
