using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SOPDB.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class WebhookDeliveryWorker20260729 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<byte[]>(
                name: "SigningSecretEncrypted",
                table: "WebhookSubscriptions",
                type: "bytea",
                maxLength: 512,
                nullable: false,
                defaultValue: new byte[0]);

            migrationBuilder.AddColumn<string>(
                name: "SigningSecretKeyReference",
                table: "WebhookSubscriptions",
                type: "character varying(100)",
                maxLength: 100,
                nullable: false,
                defaultValue: "");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "SigningSecretEncrypted",
                table: "WebhookSubscriptions");

            migrationBuilder.DropColumn(
                name: "SigningSecretKeyReference",
                table: "WebhookSubscriptions");
        }
    }
}
