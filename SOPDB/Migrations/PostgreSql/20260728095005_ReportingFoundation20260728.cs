using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SOPDB.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class ReportingFoundation20260728 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Dashboards",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    OwnerType = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    OwnerUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    RoleId = table.Column<Guid>(type: "uuid", nullable: true),
                    LayoutJson = table.Column<string>(type: "text", nullable: false),
                    IsDefault = table.Column<bool>(type: "boolean", nullable: false),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
                    CustomData = table.Column<string>(type: "text", nullable: false, defaultValue: "{}"),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    Version = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Dashboards", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Dashboards_Roles_RoleId",
                        column: x => x.RoleId,
                        principalTable: "Roles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Dashboards_Users_CreatedBy",
                        column: x => x.CreatedBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Dashboards_Users_OwnerUserId",
                        column: x => x.OwnerUserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Dashboards_Users_UpdatedBy",
                        column: x => x.UpdatedBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ReportDefinitions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Description = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    DatasetCode = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    ReportType = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    Status = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    RequiredResource = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    ColumnJson = table.Column<string>(type: "text", nullable: false),
                    FilterJson = table.Column<string>(type: "text", nullable: false),
                    SortJson = table.Column<string>(type: "text", nullable: false),
                    GroupJson = table.Column<string>(type: "text", nullable: false),
                    AggregateJson = table.Column<string>(type: "text", nullable: false),
                    CalculatedFieldJson = table.Column<string>(type: "text", nullable: false),
                    VisualizationJson = table.Column<string>(type: "text", nullable: false),
                    PreviewRowLimit = table.Column<int>(type: "integer", nullable: false),
                    IsSystem = table.Column<bool>(type: "boolean", nullable: false),
                    SourceReportDefinitionId = table.Column<Guid>(type: "uuid", nullable: true),
                    CustomData = table.Column<string>(type: "text", nullable: false, defaultValue: "{}"),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    DeletedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    TestedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    TestedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    TestResultJson = table.Column<string>(type: "text", nullable: true),
                    PublishedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    PublishedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    RetiredAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    RetiredBy = table.Column<Guid>(type: "uuid", nullable: true),
                    Version = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReportDefinitions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ReportDefinitions_ReportDefinitions_SourceReportDefinitionId",
                        column: x => x.SourceReportDefinitionId,
                        principalTable: "ReportDefinitions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ReportDefinitions_Users_CreatedBy",
                        column: x => x.CreatedBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ReportDefinitions_Users_DeletedBy",
                        column: x => x.DeletedBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ReportDefinitions_Users_PublishedBy",
                        column: x => x.PublishedBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ReportDefinitions_Users_RetiredBy",
                        column: x => x.RetiredBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ReportDefinitions_Users_TestedBy",
                        column: x => x.TestedBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ReportDefinitions_Users_UpdatedBy",
                        column: x => x.UpdatedBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ReportSavedViews",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    ReportDefinitionId = table.Column<Guid>(type: "uuid", nullable: false),
                    OwnerUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Scope = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    RoleId = table.Column<Guid>(type: "uuid", nullable: true),
                    AssignmentGroupId = table.Column<Guid>(type: "uuid", nullable: true),
                    FilterJson = table.Column<string>(type: "text", nullable: false),
                    SortJson = table.Column<string>(type: "text", nullable: false),
                    ColumnJson = table.Column<string>(type: "text", nullable: false),
                    IsDefault = table.Column<bool>(type: "boolean", nullable: false),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    Version = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReportSavedViews", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ReportSavedViews_AssignmentGroups_AssignmentGroupId",
                        column: x => x.AssignmentGroupId,
                        principalTable: "AssignmentGroups",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ReportSavedViews_ReportDefinitions_ReportDefinitionId",
                        column: x => x.ReportDefinitionId,
                        principalTable: "ReportDefinitions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ReportSavedViews_Roles_RoleId",
                        column: x => x.RoleId,
                        principalTable: "Roles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ReportSavedViews_Users_CreatedBy",
                        column: x => x.CreatedBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ReportSavedViews_Users_OwnerUserId",
                        column: x => x.OwnerUserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ReportSavedViews_Users_UpdatedBy",
                        column: x => x.UpdatedBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "DashboardWidgets",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    DashboardId = table.Column<Guid>(type: "uuid", nullable: false),
                    WidgetKey = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    WidgetType = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    ReportDefinitionId = table.Column<Guid>(type: "uuid", nullable: true),
                    SavedViewId = table.Column<Guid>(type: "uuid", nullable: true),
                    Title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    PositionJson = table.Column<string>(type: "text", nullable: false),
                    ConfigurationJson = table.Column<string>(type: "text", nullable: false),
                    DrilldownRoute = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    Version = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DashboardWidgets", x => x.Id);
                    table.ForeignKey(
                        name: "FK_DashboardWidgets_Dashboards_DashboardId",
                        column: x => x.DashboardId,
                        principalTable: "Dashboards",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_DashboardWidgets_ReportDefinitions_ReportDefinitionId",
                        column: x => x.ReportDefinitionId,
                        principalTable: "ReportDefinitions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DashboardWidgets_ReportSavedViews_SavedViewId",
                        column: x => x.SavedViewId,
                        principalTable: "ReportSavedViews",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DashboardWidgets_Users_CreatedBy",
                        column: x => x.CreatedBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ReportSchedules",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    ReportDefinitionId = table.Column<Guid>(type: "uuid", nullable: false),
                    SavedViewId = table.Column<Guid>(type: "uuid", nullable: true),
                    Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Frequency = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    Timezone = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    CronExpression = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    DeliveryTime = table.Column<TimeOnly>(type: "time without time zone", nullable: true),
                    ValidFrom = table.Column<DateOnly>(type: "date", nullable: false),
                    ValidTo = table.Column<DateOnly>(type: "date", nullable: true),
                    OutputFormatsJson = table.Column<string>(type: "text", nullable: false),
                    RecipientUserIdsJson = table.Column<string>(type: "text", nullable: false),
                    EmailAttachmentEnabled = table.Column<bool>(type: "boolean", nullable: false),
                    SecureLinkExpiresInHours = table.Column<int>(type: "integer", nullable: false),
                    RetryLimit = table.Column<int>(type: "integer", nullable: false),
                    Status = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    LastRunAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    NextRunAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    Version = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReportSchedules", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ReportSchedules_ReportDefinitions_ReportDefinitionId",
                        column: x => x.ReportDefinitionId,
                        principalTable: "ReportDefinitions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ReportSchedules_ReportSavedViews_SavedViewId",
                        column: x => x.SavedViewId,
                        principalTable: "ReportSavedViews",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ReportSchedules_Users_CreatedBy",
                        column: x => x.CreatedBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ReportSchedules_Users_UpdatedBy",
                        column: x => x.UpdatedBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ReportExecutions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Number = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    ReportDefinitionId = table.Column<Guid>(type: "uuid", nullable: false),
                    SavedViewId = table.Column<Guid>(type: "uuid", nullable: true),
                    ScheduleId = table.Column<Guid>(type: "uuid", nullable: true),
                    RequestedBy = table.Column<Guid>(type: "uuid", nullable: false),
                    RequestedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    AsOfDate = table.Column<DateOnly>(type: "date", nullable: true),
                    SnapshotKey = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    ParameterJson = table.Column<string>(type: "text", nullable: false),
                    EffectiveFilterJson = table.Column<string>(type: "text", nullable: false),
                    OutputFormat = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    Status = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    RowCount = table.Column<int>(type: "integer", nullable: false),
                    CompletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ErrorMessage = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    PermissionScopeHash = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    Version = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReportExecutions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ReportExecutions_ReportDefinitions_ReportDefinitionId",
                        column: x => x.ReportDefinitionId,
                        principalTable: "ReportDefinitions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ReportExecutions_ReportSavedViews_SavedViewId",
                        column: x => x.SavedViewId,
                        principalTable: "ReportSavedViews",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ReportExecutions_ReportSchedules_ScheduleId",
                        column: x => x.ScheduleId,
                        principalTable: "ReportSchedules",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ReportExecutions_Users_RequestedBy",
                        column: x => x.RequestedBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ReportExports",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ReportExecutionId = table.Column<Guid>(type: "uuid", nullable: false),
                    ExportFormat = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    FileName = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    StorageKey = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    RowCount = table.Column<int>(type: "integer", nullable: false),
                    MaskingApplied = table.Column<bool>(type: "boolean", nullable: false),
                    SensitiveFieldsSuppressed = table.Column<bool>(type: "boolean", nullable: false),
                    DownloadTokenHash = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                    ExpiresAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    RequestedBy = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    DownloadCount = table.Column<int>(type: "integer", nullable: false),
                    LastDownloadedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    Version = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReportExports", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ReportExports_ReportExecutions_ReportExecutionId",
                        column: x => x.ReportExecutionId,
                        principalTable: "ReportExecutions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ReportExports_Users_RequestedBy",
                        column: x => x.RequestedBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Dashboards_Code",
                table: "Dashboards",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Dashboards_CreatedBy",
                table: "Dashboards",
                column: "CreatedBy");

            migrationBuilder.CreateIndex(
                name: "IX_Dashboards_OwnerType_OwnerUserId_RoleId_IsDefault",
                table: "Dashboards",
                columns: new[] { "OwnerType", "OwnerUserId", "RoleId", "IsDefault" });

            migrationBuilder.CreateIndex(
                name: "IX_Dashboards_OwnerUserId",
                table: "Dashboards",
                column: "OwnerUserId");

            migrationBuilder.CreateIndex(
                name: "IX_Dashboards_RoleId",
                table: "Dashboards",
                column: "RoleId");

            migrationBuilder.CreateIndex(
                name: "IX_Dashboards_UpdatedBy",
                table: "Dashboards",
                column: "UpdatedBy");

            migrationBuilder.CreateIndex(
                name: "IX_DashboardWidgets_CreatedBy",
                table: "DashboardWidgets",
                column: "CreatedBy");

            migrationBuilder.CreateIndex(
                name: "IX_DashboardWidgets_DashboardId_WidgetKey",
                table: "DashboardWidgets",
                columns: new[] { "DashboardId", "WidgetKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DashboardWidgets_ReportDefinitionId",
                table: "DashboardWidgets",
                column: "ReportDefinitionId");

            migrationBuilder.CreateIndex(
                name: "IX_DashboardWidgets_SavedViewId",
                table: "DashboardWidgets",
                column: "SavedViewId");

            migrationBuilder.CreateIndex(
                name: "IX_ReportDefinitions_Code",
                table: "ReportDefinitions",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ReportDefinitions_CreatedBy",
                table: "ReportDefinitions",
                column: "CreatedBy");

            migrationBuilder.CreateIndex(
                name: "IX_ReportDefinitions_DatasetCode_Status_IsDeleted",
                table: "ReportDefinitions",
                columns: new[] { "DatasetCode", "Status", "IsDeleted" });

            migrationBuilder.CreateIndex(
                name: "IX_ReportDefinitions_DeletedBy",
                table: "ReportDefinitions",
                column: "DeletedBy");

            migrationBuilder.CreateIndex(
                name: "IX_ReportDefinitions_PublishedBy",
                table: "ReportDefinitions",
                column: "PublishedBy");

            migrationBuilder.CreateIndex(
                name: "IX_ReportDefinitions_RequiredResource_Status",
                table: "ReportDefinitions",
                columns: new[] { "RequiredResource", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_ReportDefinitions_RetiredBy",
                table: "ReportDefinitions",
                column: "RetiredBy");

            migrationBuilder.CreateIndex(
                name: "IX_ReportDefinitions_SourceReportDefinitionId",
                table: "ReportDefinitions",
                column: "SourceReportDefinitionId");

            migrationBuilder.CreateIndex(
                name: "IX_ReportDefinitions_TestedBy",
                table: "ReportDefinitions",
                column: "TestedBy");

            migrationBuilder.CreateIndex(
                name: "IX_ReportDefinitions_UpdatedBy",
                table: "ReportDefinitions",
                column: "UpdatedBy");

            migrationBuilder.CreateIndex(
                name: "IX_ReportExecutions_Number",
                table: "ReportExecutions",
                column: "Number",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ReportExecutions_ReportDefinitionId_RequestedAt",
                table: "ReportExecutions",
                columns: new[] { "ReportDefinitionId", "RequestedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_ReportExecutions_RequestedBy_RequestedAt",
                table: "ReportExecutions",
                columns: new[] { "RequestedBy", "RequestedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_ReportExecutions_SavedViewId",
                table: "ReportExecutions",
                column: "SavedViewId");

            migrationBuilder.CreateIndex(
                name: "IX_ReportExecutions_ScheduleId",
                table: "ReportExecutions",
                column: "ScheduleId");

            migrationBuilder.CreateIndex(
                name: "IX_ReportExecutions_SnapshotKey",
                table: "ReportExecutions",
                column: "SnapshotKey");

            migrationBuilder.CreateIndex(
                name: "IX_ReportExports_DownloadTokenHash",
                table: "ReportExports",
                column: "DownloadTokenHash",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ReportExports_ReportExecutionId_ExportFormat",
                table: "ReportExports",
                columns: new[] { "ReportExecutionId", "ExportFormat" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ReportExports_RequestedBy_CreatedAt",
                table: "ReportExports",
                columns: new[] { "RequestedBy", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_ReportSavedViews_AssignmentGroupId",
                table: "ReportSavedViews",
                column: "AssignmentGroupId");

            migrationBuilder.CreateIndex(
                name: "IX_ReportSavedViews_Code",
                table: "ReportSavedViews",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ReportSavedViews_CreatedBy",
                table: "ReportSavedViews",
                column: "CreatedBy");

            migrationBuilder.CreateIndex(
                name: "IX_ReportSavedViews_OwnerUserId",
                table: "ReportSavedViews",
                column: "OwnerUserId");

            migrationBuilder.CreateIndex(
                name: "IX_ReportSavedViews_ReportDefinitionId_OwnerUserId_Name",
                table: "ReportSavedViews",
                columns: new[] { "ReportDefinitionId", "OwnerUserId", "Name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ReportSavedViews_RoleId",
                table: "ReportSavedViews",
                column: "RoleId");

            migrationBuilder.CreateIndex(
                name: "IX_ReportSavedViews_Scope_RoleId_AssignmentGroupId",
                table: "ReportSavedViews",
                columns: new[] { "Scope", "RoleId", "AssignmentGroupId" });

            migrationBuilder.CreateIndex(
                name: "IX_ReportSavedViews_UpdatedBy",
                table: "ReportSavedViews",
                column: "UpdatedBy");

            migrationBuilder.CreateIndex(
                name: "IX_ReportSchedules_Code",
                table: "ReportSchedules",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ReportSchedules_CreatedBy",
                table: "ReportSchedules",
                column: "CreatedBy");

            migrationBuilder.CreateIndex(
                name: "IX_ReportSchedules_ReportDefinitionId_Status_NextRunAt",
                table: "ReportSchedules",
                columns: new[] { "ReportDefinitionId", "Status", "NextRunAt" });

            migrationBuilder.CreateIndex(
                name: "IX_ReportSchedules_SavedViewId",
                table: "ReportSchedules",
                column: "SavedViewId");

            migrationBuilder.CreateIndex(
                name: "IX_ReportSchedules_Status_NextRunAt",
                table: "ReportSchedules",
                columns: new[] { "Status", "NextRunAt" });

            migrationBuilder.CreateIndex(
                name: "IX_ReportSchedules_UpdatedBy",
                table: "ReportSchedules",
                column: "UpdatedBy");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "DashboardWidgets");

            migrationBuilder.DropTable(
                name: "ReportExports");

            migrationBuilder.DropTable(
                name: "Dashboards");

            migrationBuilder.DropTable(
                name: "ReportExecutions");

            migrationBuilder.DropTable(
                name: "ReportSchedules");

            migrationBuilder.DropTable(
                name: "ReportSavedViews");

            migrationBuilder.DropTable(
                name: "ReportDefinitions");
        }
    }
}
