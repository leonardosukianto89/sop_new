using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SOPDB.Migrations.MySql
{
    /// <inheritdoc />
    public partial class ReportScheduleRuntimeMySql20261103 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ReportScheduleRuns",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    ScheduleId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    ScheduledFor = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    Status = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    AttemptCount = table.Column<int>(type: "int", nullable: false),
                    NextAttemptAt = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    LastAttemptAt = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    CompletedAt = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    Error = table.Column<string>(type: "varchar(2000)", maxLength: 2000, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Version = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReportScheduleRuns", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ReportScheduleRuns_ReportSchedules_ScheduleId",
                        column: x => x.ScheduleId,
                        principalTable: "ReportSchedules",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "ReportScheduleDeliveries",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    RunId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    RecipientUserId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    Channel = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    HasAttachments = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    ManifestJson = table.Column<string>(type: "longtext", nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    DeliveredAt = table.Column<DateTime>(type: "datetime(6)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReportScheduleDeliveries", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ReportScheduleDeliveries_ReportScheduleRuns_RunId",
                        column: x => x.RunId,
                        principalTable: "ReportScheduleRuns",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ReportScheduleDeliveries_Users_RecipientUserId",
                        column: x => x.RecipientUserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "ReportScheduleOutputs",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    RunId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    RecipientUserId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    Format = table.Column<string>(type: "varchar(10)", maxLength: 10, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    ExecutionId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    ExportId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReportScheduleOutputs", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ReportScheduleOutputs_ReportExecutions_ExecutionId",
                        column: x => x.ExecutionId,
                        principalTable: "ReportExecutions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ReportScheduleOutputs_ReportExports_ExportId",
                        column: x => x.ExportId,
                        principalTable: "ReportExports",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ReportScheduleOutputs_ReportScheduleRuns_RunId",
                        column: x => x.RunId,
                        principalTable: "ReportScheduleRuns",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ReportScheduleOutputs_Users_RecipientUserId",
                        column: x => x.RecipientUserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_ReportScheduleDeliveries_RecipientUserId",
                table: "ReportScheduleDeliveries",
                column: "RecipientUserId");

            migrationBuilder.CreateIndex(
                name: "IX_ReportScheduleDeliveries_RunId_RecipientUserId",
                table: "ReportScheduleDeliveries",
                columns: new[] { "RunId", "RecipientUserId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ReportScheduleOutputs_ExecutionId",
                table: "ReportScheduleOutputs",
                column: "ExecutionId");

            migrationBuilder.CreateIndex(
                name: "IX_ReportScheduleOutputs_ExportId",
                table: "ReportScheduleOutputs",
                column: "ExportId");

            migrationBuilder.CreateIndex(
                name: "IX_ReportScheduleOutputs_RecipientUserId",
                table: "ReportScheduleOutputs",
                column: "RecipientUserId");

            migrationBuilder.CreateIndex(
                name: "IX_ReportScheduleOutputs_RunId_RecipientUserId_Format",
                table: "ReportScheduleOutputs",
                columns: new[] { "RunId", "RecipientUserId", "Format" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ReportScheduleRuns_ScheduleId_ScheduledFor",
                table: "ReportScheduleRuns",
                columns: new[] { "ScheduleId", "ScheduledFor" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ReportScheduleRuns_Status_NextAttemptAt",
                table: "ReportScheduleRuns",
                columns: new[] { "Status", "NextAttemptAt" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ReportScheduleDeliveries");

            migrationBuilder.DropTable(
                name: "ReportScheduleOutputs");

            migrationBuilder.DropTable(
                name: "ReportScheduleRuns");
        }
    }
}
