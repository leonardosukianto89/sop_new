using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SOPDB.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class PresenceAttendance : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<double>(
                name: "Latitude",
                table: "Branches",
                type: "double precision",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "Longitude",
                table: "Branches",
                type: "double precision",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "DailyPresences",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    CompanyId = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    Date = table.Column<DateOnly>(type: "date", nullable: false),
                    Timezone = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    CheckInUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CheckOutUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    Corrected = table.Column<bool>(type: "boolean", nullable: false),
                    Version = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DailyPresences", x => x.Id);
                    table.ForeignKey(
                        name: "FK_DailyPresences_Companies_CompanyId",
                        column: x => x.CompanyId,
                        principalTable: "Companies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DailyPresences_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PresenceCorrections",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    CompanyId = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    Date = table.Column<DateOnly>(type: "date", nullable: false),
                    Timezone = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    Kind = table.Column<int>(type: "integer", nullable: false),
                    Reason = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    ProposedInUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ProposedOutUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    PreviousInUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    PreviousOutUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    SourceVersion = table.Column<long>(type: "bigint", nullable: true),
                    AttachmentId = table.Column<Guid>(type: "uuid", nullable: true),
                    Status = table.Column<int>(type: "integer", nullable: false),
                    PendingSlot = table.Column<int>(type: "integer", nullable: true),
                    RequestedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    DecidedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    DecidedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    DecisionReason = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PresenceCorrections", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PresenceCorrections_Companies_CompanyId",
                        column: x => x.CompanyId,
                        principalTable: "Companies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PresenceCorrections_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PresenceCaptures",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    PresenceId = table.Column<Guid>(type: "uuid", nullable: false),
                    IsCheckIn = table.Column<bool>(type: "boolean", nullable: false),
                    CapturedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    Latitude = table.Column<double>(type: "double precision", nullable: false),
                    Longitude = table.Column<double>(type: "double precision", nullable: false),
                    Accuracy = table.Column<double>(type: "double precision", nullable: false),
                    BranchId = table.Column<Guid>(type: "uuid", nullable: true),
                    BranchName = table.Column<string>(type: "character varying(240)", maxLength: 240, nullable: true),
                    PhotoId = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PresenceCaptures", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PresenceCaptures_DailyPresences_PresenceId",
                        column: x => x.PresenceId,
                        principalTable: "DailyPresences",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_DailyPresences_CompanyId_Date_UserId",
                table: "DailyPresences",
                columns: new[] { "CompanyId", "Date", "UserId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DailyPresences_UserId",
                table: "DailyPresences",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_PresenceCaptures_PresenceId_IsCheckIn_CapturedAtUtc",
                table: "PresenceCaptures",
                columns: new[] { "PresenceId", "IsCheckIn", "CapturedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_PresenceCorrections_CompanyId_Date_UserId_PendingSlot",
                table: "PresenceCorrections",
                columns: new[] { "CompanyId", "Date", "UserId", "PendingSlot" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PresenceCorrections_UserId",
                table: "PresenceCorrections",
                column: "UserId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PresenceCaptures");

            migrationBuilder.DropTable(
                name: "PresenceCorrections");

            migrationBuilder.DropTable(
                name: "DailyPresences");

            migrationBuilder.DropColumn(
                name: "Latitude",
                table: "Branches");

            migrationBuilder.DropColumn(
                name: "Longitude",
                table: "Branches");
        }
    }
}
