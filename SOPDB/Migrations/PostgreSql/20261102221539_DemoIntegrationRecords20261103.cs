using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SOPDB.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class DemoIntegrationRecords20261103 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "SupersededAt",
                table: "OutboxMessages",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "SupersededById",
                table: "OutboxMessages",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "SupersededByUserId",
                table: "OutboxMessages",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SupersessionReason",
                table: "OutboxMessages",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "DemoWebhookReceipts",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    WebhookSubscriptionId = table.Column<Guid>(type: "uuid", nullable: false),
                    OutboxMessageId = table.Column<Guid>(type: "uuid", nullable: false),
                    EventId = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    BodySha256 = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    BodyMaskedJson = table.Column<string>(type: "text", nullable: false),
                    ReceivedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DemoWebhookReceipts", x => x.Id);
                    table.ForeignKey(
                        name: "FK_DemoWebhookReceipts_OutboxMessages_OutboxMessageId",
                        column: x => x.OutboxMessageId,
                        principalTable: "OutboxMessages",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DemoWebhookReceipts_WebhookSubscriptions_WebhookSubscriptio~",
                        column: x => x.WebhookSubscriptionId,
                        principalTable: "WebhookSubscriptions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_OutboxMessages_SupersededById",
                table: "OutboxMessages",
                column: "SupersededById");

            migrationBuilder.CreateIndex(
                name: "IX_OutboxMessages_SupersededByUserId",
                table: "OutboxMessages",
                column: "SupersededByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_DemoWebhookReceipts_OutboxMessageId",
                table: "DemoWebhookReceipts",
                column: "OutboxMessageId");

            migrationBuilder.CreateIndex(
                name: "IX_DemoWebhookReceipts_WebhookSubscriptionId_OutboxMessageId",
                table: "DemoWebhookReceipts",
                columns: new[] { "WebhookSubscriptionId", "OutboxMessageId" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_OutboxMessages_OutboxMessages_SupersededById",
                table: "OutboxMessages",
                column: "SupersededById",
                principalTable: "OutboxMessages",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_OutboxMessages_Users_SupersededByUserId",
                table: "OutboxMessages",
                column: "SupersededByUserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_OutboxMessages_OutboxMessages_SupersededById",
                table: "OutboxMessages");

            migrationBuilder.DropForeignKey(
                name: "FK_OutboxMessages_Users_SupersededByUserId",
                table: "OutboxMessages");

            migrationBuilder.DropTable(
                name: "DemoWebhookReceipts");

            migrationBuilder.DropIndex(
                name: "IX_OutboxMessages_SupersededById",
                table: "OutboxMessages");

            migrationBuilder.DropIndex(
                name: "IX_OutboxMessages_SupersededByUserId",
                table: "OutboxMessages");

            migrationBuilder.DropColumn(
                name: "SupersededAt",
                table: "OutboxMessages");

            migrationBuilder.DropColumn(
                name: "SupersededById",
                table: "OutboxMessages");

            migrationBuilder.DropColumn(
                name: "SupersededByUserId",
                table: "OutboxMessages");

            migrationBuilder.DropColumn(
                name: "SupersessionReason",
                table: "OutboxMessages");
        }
    }
}
