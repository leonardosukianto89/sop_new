using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SOPDB.Migrations.MySql
{
    /// <inheritdoc />
    public partial class DemoIntegrationRecordsMySql20261103 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "SupersededAt",
                table: "OutboxMessages",
                type: "datetime(6)",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "SupersededById",
                table: "OutboxMessages",
                type: "char(36)",
                nullable: true,
                collation: "ascii_general_ci");

            migrationBuilder.AddColumn<Guid>(
                name: "SupersededByUserId",
                table: "OutboxMessages",
                type: "char(36)",
                nullable: true,
                collation: "ascii_general_ci");

            migrationBuilder.AddColumn<string>(
                name: "SupersessionReason",
                table: "OutboxMessages",
                type: "varchar(500)",
                maxLength: 500,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "DemoWebhookReceipts",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    WebhookSubscriptionId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    OutboxMessageId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    EventId = table.Column<string>(type: "varchar(100)", maxLength: 100, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    BodySha256 = table.Column<string>(type: "varchar(64)", maxLength: 64, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    BodyMaskedJson = table.Column<string>(type: "longtext", nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    ReceivedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false)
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
                        name: "FK_DemoWebhookReceipts_WebhookSubscriptions_WebhookSubscription~",
                        column: x => x.WebhookSubscriptionId,
                        principalTable: "WebhookSubscriptions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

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
