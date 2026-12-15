using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SOPDB.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class ChartOfAccounts20260727 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "FinanceAccountTypes",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    Name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    SystemType = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    NormalBalance = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    IsSystem = table.Column<bool>(type: "boolean", nullable: false),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uuid", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedBy = table.Column<Guid>(type: "uuid", nullable: false),
                    Version = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FinanceAccountTypes", x => x.Id);
                    table.ForeignKey(
                        name: "FK_FinanceAccountTypes_Users_CreatedBy",
                        column: x => x.CreatedBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FinanceAccountTypes_Users_UpdatedBy",
                        column: x => x.UpdatedBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "FinanceAccountSubtypes",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    Name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    AccountTypeId = table.Column<Guid>(type: "uuid", nullable: false),
                    SystemBehaviorKey = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    IsSystem = table.Column<bool>(type: "boolean", nullable: false),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uuid", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedBy = table.Column<Guid>(type: "uuid", nullable: false),
                    Version = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FinanceAccountSubtypes", x => x.Id);
                    table.ForeignKey(
                        name: "FK_FinanceAccountSubtypes_FinanceAccountTypes_AccountTypeId",
                        column: x => x.AccountTypeId,
                        principalTable: "FinanceAccountTypes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FinanceAccountSubtypes_Users_CreatedBy",
                        column: x => x.CreatedBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FinanceAccountSubtypes_Users_UpdatedBy",
                        column: x => x.UpdatedBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "FinanceAccounts",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    ReferenceCode = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    AccountNumber = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    ParentAccountId = table.Column<Guid>(type: "uuid", nullable: true),
                    AccountTypeId = table.Column<Guid>(type: "uuid", nullable: false),
                    AccountSubtypeId = table.Column<Guid>(type: "uuid", nullable: false),
                    NormalBalance = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    IsPostable = table.Column<bool>(type: "boolean", nullable: false),
                    IsControlAccount = table.Column<bool>(type: "boolean", nullable: false),
                    AllowManualJournal = table.Column<bool>(type: "boolean", nullable: false),
                    RequiresReconciliation = table.Column<bool>(type: "boolean", nullable: false),
                    CurrencyId = table.Column<Guid>(type: "uuid", nullable: true),
                    SystemAccountKey = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    Status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    InternalNote = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    CustomData = table.Column<string>(type: "text", nullable: false),
                    HasPostedActivity = table.Column<bool>(type: "boolean", nullable: false),
                    FirstPostedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    DeletedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uuid", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedBy = table.Column<Guid>(type: "uuid", nullable: false),
                    Version = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FinanceAccounts", x => x.Id);
                    table.ForeignKey(
                        name: "FK_FinanceAccounts_Currencies_CurrencyId",
                        column: x => x.CurrencyId,
                        principalTable: "Currencies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FinanceAccounts_FinanceAccountSubtypes_AccountSubtypeId",
                        column: x => x.AccountSubtypeId,
                        principalTable: "FinanceAccountSubtypes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FinanceAccounts_FinanceAccountTypes_AccountTypeId",
                        column: x => x.AccountTypeId,
                        principalTable: "FinanceAccountTypes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FinanceAccounts_FinanceAccounts_ParentAccountId",
                        column: x => x.ParentAccountId,
                        principalTable: "FinanceAccounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FinanceAccounts_Users_CreatedBy",
                        column: x => x.CreatedBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FinanceAccounts_Users_DeletedBy",
                        column: x => x.DeletedBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FinanceAccounts_Users_UpdatedBy",
                        column: x => x.UpdatedBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "FinanceAccountChangeRequests",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    FinanceAccountId = table.Column<Guid>(type: "uuid", nullable: false),
                    RevisionNo = table.Column<int>(type: "integer", nullable: false),
                    ChangeType = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    ProposedDataJson = table.Column<string>(type: "text", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uuid", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedBy = table.Column<Guid>(type: "uuid", nullable: false),
                    SubmittedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    SubmittedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    DecidedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    DecidedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    DecisionNote = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    Version = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FinanceAccountChangeRequests", x => x.Id);
                    table.ForeignKey(
                        name: "FK_FinanceAccountChangeRequests_FinanceAccounts_FinanceAccount~",
                        column: x => x.FinanceAccountId,
                        principalTable: "FinanceAccounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FinanceAccountChangeRequests_Users_CreatedBy",
                        column: x => x.CreatedBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FinanceAccountChangeRequests_Users_DecidedBy",
                        column: x => x.DecidedBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FinanceAccountChangeRequests_Users_SubmittedBy",
                        column: x => x.SubmittedBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FinanceAccountChangeRequests_Users_UpdatedBy",
                        column: x => x.UpdatedBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_FinanceAccountChangeRequests_CreatedBy",
                table: "FinanceAccountChangeRequests",
                column: "CreatedBy");

            migrationBuilder.CreateIndex(
                name: "IX_FinanceAccountChangeRequests_DecidedBy",
                table: "FinanceAccountChangeRequests",
                column: "DecidedBy");

            migrationBuilder.CreateIndex(
                name: "IX_FinanceAccountChangeRequests_FinanceAccountId_RevisionNo",
                table: "FinanceAccountChangeRequests",
                columns: new[] { "FinanceAccountId", "RevisionNo" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_FinanceAccountChangeRequests_FinanceAccountId_Status",
                table: "FinanceAccountChangeRequests",
                columns: new[] { "FinanceAccountId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_FinanceAccountChangeRequests_SubmittedBy",
                table: "FinanceAccountChangeRequests",
                column: "SubmittedBy");

            migrationBuilder.CreateIndex(
                name: "IX_FinanceAccountChangeRequests_UpdatedBy",
                table: "FinanceAccountChangeRequests",
                column: "UpdatedBy");

            migrationBuilder.CreateIndex(
                name: "IX_FinanceAccounts_AccountNumber",
                table: "FinanceAccounts",
                column: "AccountNumber",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_FinanceAccounts_AccountSubtypeId",
                table: "FinanceAccounts",
                column: "AccountSubtypeId");

            migrationBuilder.CreateIndex(
                name: "IX_FinanceAccounts_AccountTypeId",
                table: "FinanceAccounts",
                column: "AccountTypeId");

            migrationBuilder.CreateIndex(
                name: "IX_FinanceAccounts_Code",
                table: "FinanceAccounts",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_FinanceAccounts_CreatedBy",
                table: "FinanceAccounts",
                column: "CreatedBy");

            migrationBuilder.CreateIndex(
                name: "IX_FinanceAccounts_CurrencyId",
                table: "FinanceAccounts",
                column: "CurrencyId");

            migrationBuilder.CreateIndex(
                name: "IX_FinanceAccounts_DeletedBy",
                table: "FinanceAccounts",
                column: "DeletedBy");

            migrationBuilder.CreateIndex(
                name: "IX_FinanceAccounts_ParentAccountId_Status",
                table: "FinanceAccounts",
                columns: new[] { "ParentAccountId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_FinanceAccounts_ReferenceCode",
                table: "FinanceAccounts",
                column: "ReferenceCode",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_FinanceAccounts_SystemAccountKey",
                table: "FinanceAccounts",
                column: "SystemAccountKey",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_FinanceAccounts_UpdatedBy",
                table: "FinanceAccounts",
                column: "UpdatedBy");

            migrationBuilder.CreateIndex(
                name: "IX_FinanceAccountSubtypes_AccountTypeId",
                table: "FinanceAccountSubtypes",
                column: "AccountTypeId");

            migrationBuilder.CreateIndex(
                name: "IX_FinanceAccountSubtypes_Code",
                table: "FinanceAccountSubtypes",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_FinanceAccountSubtypes_CreatedBy",
                table: "FinanceAccountSubtypes",
                column: "CreatedBy");

            migrationBuilder.CreateIndex(
                name: "IX_FinanceAccountSubtypes_SystemBehaviorKey",
                table: "FinanceAccountSubtypes",
                column: "SystemBehaviorKey",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_FinanceAccountSubtypes_UpdatedBy",
                table: "FinanceAccountSubtypes",
                column: "UpdatedBy");

            migrationBuilder.CreateIndex(
                name: "IX_FinanceAccountTypes_Code",
                table: "FinanceAccountTypes",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_FinanceAccountTypes_CreatedBy",
                table: "FinanceAccountTypes",
                column: "CreatedBy");

            migrationBuilder.CreateIndex(
                name: "IX_FinanceAccountTypes_SystemType",
                table: "FinanceAccountTypes",
                column: "SystemType",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_FinanceAccountTypes_UpdatedBy",
                table: "FinanceAccountTypes",
                column: "UpdatedBy");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "FinanceAccountChangeRequests");

            migrationBuilder.DropTable(
                name: "FinanceAccounts");

            migrationBuilder.DropTable(
                name: "FinanceAccountSubtypes");

            migrationBuilder.DropTable(
                name: "FinanceAccountTypes");
        }
    }
}
