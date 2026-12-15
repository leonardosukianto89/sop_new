using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SOPDB.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class JournalSchedules20261105 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "JournalSchedules",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    FamilyId = table.Column<Guid>(type: "uuid", nullable: false),
                    PublishedKey = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    Name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    RevisionNo = table.Column<int>(type: "integer", nullable: false),
                    BranchId = table.Column<Guid>(type: "uuid", nullable: false),
                    CurrencyId = table.Column<Guid>(type: "uuid", nullable: false),
                    Kind = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Frequency = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    StartDate = table.Column<DateOnly>(type: "date", nullable: false),
                    EndDate = table.Column<DateOnly>(type: "date", nullable: false),
                    ReversalOffsetDays = table.Column<int>(type: "integer", nullable: false),
                    Description = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    Status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    PublishedSnapshotHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    CreateRequestId = table.Column<Guid>(type: "uuid", nullable: false),
                    CreateRequestHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    PublishRequestId = table.Column<Guid>(type: "uuid", nullable: true),
                    PublishRequestHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uuid", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedBy = table.Column<Guid>(type: "uuid", nullable: false),
                    PublishedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    PublishedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    Version = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_JournalSchedules", x => x.Id);
                    table.ForeignKey(
                        name: "FK_JournalSchedules_Branches_BranchId",
                        column: x => x.BranchId,
                        principalTable: "Branches",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_JournalSchedules_Currencies_CurrencyId",
                        column: x => x.CurrencyId,
                        principalTable: "Currencies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_JournalSchedules_Users_CreatedBy",
                        column: x => x.CreatedBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_JournalSchedules_Users_PublishedBy",
                        column: x => x.PublishedBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_JournalSchedules_Users_UpdatedBy",
                        column: x => x.UpdatedBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "JournalScheduleLines",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    JournalScheduleId = table.Column<Guid>(type: "uuid", nullable: false),
                    LineNumber = table.Column<int>(type: "integer", nullable: false),
                    FinanceAccountId = table.Column<Guid>(type: "uuid", nullable: false),
                    DepartmentId = table.Column<Guid>(type: "uuid", nullable: true),
                    DebitAmount = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                    CreditAmount = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                    ExchangeRateSnapshot = table.Column<decimal>(type: "numeric(19,8)", precision: 19, scale: 8, nullable: false),
                    Description = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                    ArchiveKey = table.Column<Guid>(type: "uuid", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    DeletedBy = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_JournalScheduleLines", x => x.Id);
                    table.ForeignKey(
                        name: "FK_JournalScheduleLines_Departments_DepartmentId",
                        column: x => x.DepartmentId,
                        principalTable: "Departments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_JournalScheduleLines_FinanceAccounts_FinanceAccountId",
                        column: x => x.FinanceAccountId,
                        principalTable: "FinanceAccounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_JournalScheduleLines_JournalSchedules_JournalScheduleId",
                        column: x => x.JournalScheduleId,
                        principalTable: "JournalSchedules",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_JournalScheduleLines_Users_DeletedBy",
                        column: x => x.DeletedBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "JournalScheduleOccurrences",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    JournalScheduleId = table.Column<Guid>(type: "uuid", nullable: false),
                    FamilyId = table.Column<Guid>(type: "uuid", nullable: false),
                    DueDate = table.Column<DateOnly>(type: "date", nullable: false),
                    ReversalDueDate = table.Column<DateOnly>(type: "date", nullable: true),
                    JournalEntryId = table.Column<Guid>(type: "uuid", nullable: false),
                    DefinitionSnapshotJson = table.Column<string>(type: "text", nullable: false),
                    GenerateRequestId = table.Column<Guid>(type: "uuid", nullable: false),
                    GenerateRequestHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    ReversalRequestId = table.Column<Guid>(type: "uuid", nullable: true),
                    ReversalRequestHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uuid", nullable: false),
                    Version = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_JournalScheduleOccurrences", x => x.Id);
                    table.ForeignKey(
                        name: "FK_JournalScheduleOccurrences_JournalEntries_JournalEntryId",
                        column: x => x.JournalEntryId,
                        principalTable: "JournalEntries",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_JournalScheduleOccurrences_JournalSchedules_JournalSchedule~",
                        column: x => x.JournalScheduleId,
                        principalTable: "JournalSchedules",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_JournalScheduleOccurrences_Users_CreatedBy",
                        column: x => x.CreatedBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_JournalScheduleLines_DeletedBy",
                table: "JournalScheduleLines",
                column: "DeletedBy");

            migrationBuilder.CreateIndex(
                name: "IX_JournalScheduleLines_DepartmentId",
                table: "JournalScheduleLines",
                column: "DepartmentId");

            migrationBuilder.CreateIndex(
                name: "IX_JournalScheduleLines_FinanceAccountId",
                table: "JournalScheduleLines",
                column: "FinanceAccountId");

            migrationBuilder.CreateIndex(
                name: "IX_JournalScheduleLines_JournalScheduleId_LineNumber_ArchiveKey",
                table: "JournalScheduleLines",
                columns: new[] { "JournalScheduleId", "LineNumber", "ArchiveKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_JournalScheduleOccurrences_CreatedBy",
                table: "JournalScheduleOccurrences",
                column: "CreatedBy");

            migrationBuilder.CreateIndex(
                name: "IX_JournalScheduleOccurrences_FamilyId_DueDate",
                table: "JournalScheduleOccurrences",
                columns: new[] { "FamilyId", "DueDate" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_JournalScheduleOccurrences_GenerateRequestId",
                table: "JournalScheduleOccurrences",
                column: "GenerateRequestId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_JournalScheduleOccurrences_JournalEntryId",
                table: "JournalScheduleOccurrences",
                column: "JournalEntryId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_JournalScheduleOccurrences_JournalScheduleId",
                table: "JournalScheduleOccurrences",
                column: "JournalScheduleId");

            migrationBuilder.CreateIndex(
                name: "IX_JournalScheduleOccurrences_ReversalRequestId",
                table: "JournalScheduleOccurrences",
                column: "ReversalRequestId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_JournalSchedules_BranchId",
                table: "JournalSchedules",
                column: "BranchId");

            migrationBuilder.CreateIndex(
                name: "IX_JournalSchedules_Code_RevisionNo",
                table: "JournalSchedules",
                columns: new[] { "Code", "RevisionNo" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_JournalSchedules_CreatedBy",
                table: "JournalSchedules",
                column: "CreatedBy");

            migrationBuilder.CreateIndex(
                name: "IX_JournalSchedules_CreateRequestId",
                table: "JournalSchedules",
                column: "CreateRequestId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_JournalSchedules_CurrencyId",
                table: "JournalSchedules",
                column: "CurrencyId");

            migrationBuilder.CreateIndex(
                name: "IX_JournalSchedules_FamilyId_PublishedKey",
                table: "JournalSchedules",
                columns: new[] { "FamilyId", "PublishedKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_JournalSchedules_FamilyId_RevisionNo",
                table: "JournalSchedules",
                columns: new[] { "FamilyId", "RevisionNo" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_JournalSchedules_PublishedBy",
                table: "JournalSchedules",
                column: "PublishedBy");

            migrationBuilder.CreateIndex(
                name: "IX_JournalSchedules_PublishRequestId",
                table: "JournalSchedules",
                column: "PublishRequestId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_JournalSchedules_UpdatedBy",
                table: "JournalSchedules",
                column: "UpdatedBy");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "JournalScheduleLines");

            migrationBuilder.DropTable(
                name: "JournalScheduleOccurrences");

            migrationBuilder.DropTable(
                name: "JournalSchedules");
        }
    }
}
