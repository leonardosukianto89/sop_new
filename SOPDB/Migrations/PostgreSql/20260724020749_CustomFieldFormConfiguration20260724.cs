using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SOPDB.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class CustomFieldFormConfiguration20260724 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "CustomData",
                table: "WorkTasks",
                type: "text",
                nullable: false,
                defaultValue: "{}");

            migrationBuilder.AddColumn<string>(
                name: "CustomData",
                table: "WorkflowDefinitions",
                type: "text",
                nullable: false,
                defaultValue: "{}");

            migrationBuilder.AddColumn<string>(
                name: "CustomData",
                table: "Warehouses",
                type: "text",
                nullable: false,
                defaultValue: "{}");

            migrationBuilder.AddColumn<string>(
                name: "CustomData",
                table: "Users",
                type: "text",
                nullable: false,
                defaultValue: "{}");

            migrationBuilder.AddColumn<string>(
                name: "CustomData",
                table: "SystemSettings",
                type: "text",
                nullable: false,
                defaultValue: "{}");

            migrationBuilder.AddColumn<string>(
                name: "CustomData",
                table: "StockBalances",
                type: "text",
                nullable: false,
                defaultValue: "{}");

            migrationBuilder.AddColumn<string>(
                name: "CustomData",
                table: "SalesOrders",
                type: "text",
                nullable: false,
                defaultValue: "{}");

            migrationBuilder.AddColumn<string>(
                name: "CustomData",
                table: "Roles",
                type: "text",
                nullable: false,
                defaultValue: "{}");

            migrationBuilder.AddColumn<string>(
                name: "CustomData",
                table: "Quotations",
                type: "text",
                nullable: false,
                defaultValue: "{}");

            migrationBuilder.AddColumn<string>(
                name: "CustomData",
                table: "Products",
                type: "text",
                nullable: false,
                defaultValue: "{}");

            migrationBuilder.AlterColumn<string>(
                name: "CustomData",
                table: "Positions",
                type: "text",
                nullable: false,
                defaultValue: "{}",
                oldClrType: typeof(string),
                oldType: "text");

            migrationBuilder.AddColumn<string>(
                name: "CustomData",
                table: "Opportunities",
                type: "text",
                nullable: false,
                defaultValue: "{}");

            migrationBuilder.AddColumn<DateTime>(
                name: "CreatedAt",
                table: "FieldDefinitions",
                type: "timestamp with time zone",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<Guid>(
                name: "CreatedBy",
                table: "FieldDefinitions",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "CustomFieldDefinitionId",
                table: "FieldDefinitions",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DefaultExpression",
                table: "FieldDefinitions",
                type: "character varying(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "DefaultFormVisible",
                table: "FieldDefinitions",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "DefaultReadOnly",
                table: "FieldDefinitions",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "DefaultTableVisible",
                table: "FieldDefinitions",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "DefaultValue",
                table: "FieldDefinitions",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsExportable",
                table: "FieldDefinitions",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "IsFilterable",
                table: "FieldDefinitions",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "IsSearchable",
                table: "FieldDefinitions",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "IsSortable",
                table: "FieldDefinitions",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "IsSystem",
                table: "FieldDefinitions",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "NumberPrecision",
                table: "FieldDefinitions",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "NumberScale",
                table: "FieldDefinitions",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "UpdatedAt",
                table: "FieldDefinitions",
                type: "timestamp with time zone",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<Guid>(
                name: "UpdatedBy",
                table: "FieldDefinitions",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "Version",
                table: "FieldDefinitions",
                type: "bigint",
                nullable: false,
                defaultValue: 0L);

            migrationBuilder.AddColumn<string>(
                name: "CustomData",
                table: "Departments",
                type: "text",
                nullable: false,
                defaultValue: "{}");

            migrationBuilder.AddColumn<string>(
                name: "CustomData",
                table: "Currencies",
                type: "text",
                nullable: false,
                defaultValue: "{}");

            migrationBuilder.AddColumn<string>(
                name: "CustomData",
                table: "Companies",
                type: "text",
                nullable: false,
                defaultValue: "{}");

            migrationBuilder.AddColumn<string>(
                name: "CustomData",
                table: "BusinessPartners",
                type: "text",
                nullable: false,
                defaultValue: "{}");

            migrationBuilder.AddColumn<string>(
                name: "CustomData",
                table: "Branches",
                type: "text",
                nullable: false,
                defaultValue: "{}");

            migrationBuilder.CreateTable(
                name: "CustomFieldDefinitions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Resource = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    FieldKey = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    NormalizedFieldKey = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    DataType = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    HasEverBeenPublished = table.Column<bool>(type: "boolean", nullable: false),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uuid", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedBy = table.Column<Guid>(type: "uuid", nullable: false),
                    Version = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CustomFieldDefinitions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CustomFieldDefinitions_Users_CreatedBy",
                        column: x => x.CreatedBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CustomFieldDefinitions_Users_UpdatedBy",
                        column: x => x.UpdatedBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "FormDefinitions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Resource = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    Context = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uuid", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedBy = table.Column<Guid>(type: "uuid", nullable: false),
                    Version = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FormDefinitions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_FormDefinitions_Users_CreatedBy",
                        column: x => x.CreatedBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FormDefinitions_Users_UpdatedBy",
                        column: x => x.UpdatedBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CustomFieldVersions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    CustomFieldDefinitionId = table.Column<Guid>(type: "uuid", nullable: false),
                    VersionNumber = table.Column<int>(type: "integer", nullable: false),
                    Status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Label = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    Description = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    NumberPrecision = table.Column<int>(type: "integer", nullable: true),
                    NumberScale = table.Column<int>(type: "integer", nullable: true),
                    DefaultKind = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    DefaultValueJson = table.Column<string>(type: "text", nullable: true),
                    OptionsJson = table.Column<string>(type: "text", nullable: false),
                    ReferenceResource = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    AllowMultiple = table.Column<bool>(type: "boolean", nullable: false),
                    IsRequired = table.Column<bool>(type: "boolean", nullable: false),
                    IsSortable = table.Column<bool>(type: "boolean", nullable: false),
                    IsFilterable = table.Column<bool>(type: "boolean", nullable: false),
                    IsSearchable = table.Column<bool>(type: "boolean", nullable: false),
                    IsExportable = table.Column<bool>(type: "boolean", nullable: false),
                    IsSensitive = table.Column<bool>(type: "boolean", nullable: false),
                    IsUnique = table.Column<bool>(type: "boolean", nullable: false),
                    IndexState = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    IndexRequestedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    IndexCompletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    IndexedRecordCount = table.Column<int>(type: "integer", nullable: false),
                    IndexError = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uuid", nullable: false),
                    TestedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    TestedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    TestResultJson = table.Column<string>(type: "text", nullable: true),
                    PublishedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    PublishedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    InactivatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    InactivatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    Version = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CustomFieldVersions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CustomFieldVersions_CustomFieldDefinitions_CustomFieldDefin~",
                        column: x => x.CustomFieldDefinitionId,
                        principalTable: "CustomFieldDefinitions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CustomFieldVersions_Users_CreatedBy",
                        column: x => x.CreatedBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CustomFieldVersions_Users_InactivatedBy",
                        column: x => x.InactivatedBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CustomFieldVersions_Users_PublishedBy",
                        column: x => x.PublishedBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CustomFieldVersions_Users_TestedBy",
                        column: x => x.TestedBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "FormVersions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    FormDefinitionId = table.Column<Guid>(type: "uuid", nullable: false),
                    VersionNumber = table.Column<int>(type: "integer", nullable: false),
                    Status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    LayoutJson = table.Column<string>(type: "text", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uuid", nullable: false),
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
                    table.PrimaryKey("PK_FormVersions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_FormVersions_FormDefinitions_FormDefinitionId",
                        column: x => x.FormDefinitionId,
                        principalTable: "FormDefinitions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FormVersions_Users_CreatedBy",
                        column: x => x.CreatedBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FormVersions_Users_PublishedBy",
                        column: x => x.PublishedBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FormVersions_Users_RetiredBy",
                        column: x => x.RetiredBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FormVersions_Users_TestedBy",
                        column: x => x.TestedBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CustomFieldIndexes",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    CustomFieldDefinitionId = table.Column<Guid>(type: "uuid", nullable: false),
                    CustomFieldVersionId = table.Column<Guid>(type: "uuid", nullable: false),
                    Resource = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    EntityId = table.Column<Guid>(type: "uuid", nullable: false),
                    TextValueNormalized = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    NumberValue = table.Column<decimal>(type: "numeric(28,10)", precision: 28, scale: 10, nullable: true),
                    DateValue = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    DateTimeValue = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    BooleanValue = table.Column<bool>(type: "boolean", nullable: true),
                    ReferenceValueId = table.Column<Guid>(type: "uuid", nullable: true),
                    SearchValue = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    UniqueValueHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    IsRecordActive = table.Column<bool>(type: "boolean", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CustomFieldIndexes", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CustomFieldIndexes_CustomFieldDefinitions_CustomFieldDefini~",
                        column: x => x.CustomFieldDefinitionId,
                        principalTable: "CustomFieldDefinitions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CustomFieldIndexes_CustomFieldVersions_CustomFieldVersionId",
                        column: x => x.CustomFieldVersionId,
                        principalTable: "CustomFieldVersions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_FieldDefinitions_CustomFieldDefinitionId",
                table: "FieldDefinitions",
                column: "CustomFieldDefinitionId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CustomFieldDefinitions_CreatedBy",
                table: "CustomFieldDefinitions",
                column: "CreatedBy");

            migrationBuilder.CreateIndex(
                name: "IX_CustomFieldDefinitions_Resource_NormalizedFieldKey",
                table: "CustomFieldDefinitions",
                columns: new[] { "Resource", "NormalizedFieldKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CustomFieldDefinitions_UpdatedBy",
                table: "CustomFieldDefinitions",
                column: "UpdatedBy");

            migrationBuilder.CreateIndex(
                name: "IX_CustomFieldIndexes_CustomFieldDefinitionId_BooleanValue",
                table: "CustomFieldIndexes",
                columns: new[] { "CustomFieldDefinitionId", "BooleanValue" });

            migrationBuilder.CreateIndex(
                name: "IX_CustomFieldIndexes_CustomFieldDefinitionId_DateTimeValue",
                table: "CustomFieldIndexes",
                columns: new[] { "CustomFieldDefinitionId", "DateTimeValue" });

            migrationBuilder.CreateIndex(
                name: "IX_CustomFieldIndexes_CustomFieldDefinitionId_DateValue",
                table: "CustomFieldIndexes",
                columns: new[] { "CustomFieldDefinitionId", "DateValue" });

            migrationBuilder.CreateIndex(
                name: "IX_CustomFieldIndexes_CustomFieldDefinitionId_EntityId",
                table: "CustomFieldIndexes",
                columns: new[] { "CustomFieldDefinitionId", "EntityId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CustomFieldIndexes_CustomFieldDefinitionId_NumberValue",
                table: "CustomFieldIndexes",
                columns: new[] { "CustomFieldDefinitionId", "NumberValue" });

            migrationBuilder.CreateIndex(
                name: "IX_CustomFieldIndexes_CustomFieldDefinitionId_ReferenceValueId",
                table: "CustomFieldIndexes",
                columns: new[] { "CustomFieldDefinitionId", "ReferenceValueId" });

            migrationBuilder.CreateIndex(
                name: "IX_CustomFieldIndexes_CustomFieldDefinitionId_TextValueNormali~",
                table: "CustomFieldIndexes",
                columns: new[] { "CustomFieldDefinitionId", "TextValueNormalized" });

            migrationBuilder.CreateIndex(
                name: "IX_CustomFieldIndexes_CustomFieldDefinitionId_UniqueValueHash",
                table: "CustomFieldIndexes",
                columns: new[] { "CustomFieldDefinitionId", "UniqueValueHash" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CustomFieldIndexes_CustomFieldVersionId",
                table: "CustomFieldIndexes",
                column: "CustomFieldVersionId");

            migrationBuilder.CreateIndex(
                name: "IX_CustomFieldVersions_CreatedBy",
                table: "CustomFieldVersions",
                column: "CreatedBy");

            migrationBuilder.CreateIndex(
                name: "IX_CustomFieldVersions_CustomFieldDefinitionId_Status",
                table: "CustomFieldVersions",
                columns: new[] { "CustomFieldDefinitionId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_CustomFieldVersions_CustomFieldDefinitionId_VersionNumber",
                table: "CustomFieldVersions",
                columns: new[] { "CustomFieldDefinitionId", "VersionNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CustomFieldVersions_InactivatedBy",
                table: "CustomFieldVersions",
                column: "InactivatedBy");

            migrationBuilder.CreateIndex(
                name: "IX_CustomFieldVersions_PublishedBy",
                table: "CustomFieldVersions",
                column: "PublishedBy");

            migrationBuilder.CreateIndex(
                name: "IX_CustomFieldVersions_TestedBy",
                table: "CustomFieldVersions",
                column: "TestedBy");

            migrationBuilder.CreateIndex(
                name: "IX_FormDefinitions_Code",
                table: "FormDefinitions",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_FormDefinitions_CreatedBy",
                table: "FormDefinitions",
                column: "CreatedBy");

            migrationBuilder.CreateIndex(
                name: "IX_FormDefinitions_Resource_Context",
                table: "FormDefinitions",
                columns: new[] { "Resource", "Context" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_FormDefinitions_UpdatedBy",
                table: "FormDefinitions",
                column: "UpdatedBy");

            migrationBuilder.CreateIndex(
                name: "IX_FormVersions_CreatedBy",
                table: "FormVersions",
                column: "CreatedBy");

            migrationBuilder.CreateIndex(
                name: "IX_FormVersions_FormDefinitionId_Status",
                table: "FormVersions",
                columns: new[] { "FormDefinitionId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_FormVersions_FormDefinitionId_VersionNumber",
                table: "FormVersions",
                columns: new[] { "FormDefinitionId", "VersionNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_FormVersions_PublishedBy",
                table: "FormVersions",
                column: "PublishedBy");

            migrationBuilder.CreateIndex(
                name: "IX_FormVersions_RetiredBy",
                table: "FormVersions",
                column: "RetiredBy");

            migrationBuilder.CreateIndex(
                name: "IX_FormVersions_TestedBy",
                table: "FormVersions",
                column: "TestedBy");

            migrationBuilder.AddForeignKey(
                name: "FK_FieldDefinitions_CustomFieldDefinitions_CustomFieldDefiniti~",
                table: "FieldDefinitions",
                column: "CustomFieldDefinitionId",
                principalTable: "CustomFieldDefinitions",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_FieldDefinitions_CustomFieldDefinitions_CustomFieldDefiniti~",
                table: "FieldDefinitions");

            migrationBuilder.DropTable(
                name: "CustomFieldIndexes");

            migrationBuilder.DropTable(
                name: "FormVersions");

            migrationBuilder.DropTable(
                name: "CustomFieldVersions");

            migrationBuilder.DropTable(
                name: "FormDefinitions");

            migrationBuilder.DropTable(
                name: "CustomFieldDefinitions");

            migrationBuilder.DropIndex(
                name: "IX_FieldDefinitions_CustomFieldDefinitionId",
                table: "FieldDefinitions");

            migrationBuilder.DropColumn(
                name: "CustomData",
                table: "WorkTasks");

            migrationBuilder.DropColumn(
                name: "CustomData",
                table: "WorkflowDefinitions");

            migrationBuilder.DropColumn(
                name: "CustomData",
                table: "Warehouses");

            migrationBuilder.DropColumn(
                name: "CustomData",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "CustomData",
                table: "SystemSettings");

            migrationBuilder.DropColumn(
                name: "CustomData",
                table: "StockBalances");

            migrationBuilder.DropColumn(
                name: "CustomData",
                table: "SalesOrders");

            migrationBuilder.DropColumn(
                name: "CustomData",
                table: "Roles");

            migrationBuilder.DropColumn(
                name: "CustomData",
                table: "Quotations");

            migrationBuilder.DropColumn(
                name: "CustomData",
                table: "Products");

            migrationBuilder.DropColumn(
                name: "CustomData",
                table: "Opportunities");

            migrationBuilder.DropColumn(
                name: "CreatedAt",
                table: "FieldDefinitions");

            migrationBuilder.DropColumn(
                name: "CreatedBy",
                table: "FieldDefinitions");

            migrationBuilder.DropColumn(
                name: "CustomFieldDefinitionId",
                table: "FieldDefinitions");

            migrationBuilder.DropColumn(
                name: "DefaultExpression",
                table: "FieldDefinitions");

            migrationBuilder.DropColumn(
                name: "DefaultFormVisible",
                table: "FieldDefinitions");

            migrationBuilder.DropColumn(
                name: "DefaultReadOnly",
                table: "FieldDefinitions");

            migrationBuilder.DropColumn(
                name: "DefaultTableVisible",
                table: "FieldDefinitions");

            migrationBuilder.DropColumn(
                name: "DefaultValue",
                table: "FieldDefinitions");

            migrationBuilder.DropColumn(
                name: "IsExportable",
                table: "FieldDefinitions");

            migrationBuilder.DropColumn(
                name: "IsFilterable",
                table: "FieldDefinitions");

            migrationBuilder.DropColumn(
                name: "IsSearchable",
                table: "FieldDefinitions");

            migrationBuilder.DropColumn(
                name: "IsSortable",
                table: "FieldDefinitions");

            migrationBuilder.DropColumn(
                name: "IsSystem",
                table: "FieldDefinitions");

            migrationBuilder.DropColumn(
                name: "NumberPrecision",
                table: "FieldDefinitions");

            migrationBuilder.DropColumn(
                name: "NumberScale",
                table: "FieldDefinitions");

            migrationBuilder.DropColumn(
                name: "UpdatedAt",
                table: "FieldDefinitions");

            migrationBuilder.DropColumn(
                name: "UpdatedBy",
                table: "FieldDefinitions");

            migrationBuilder.DropColumn(
                name: "Version",
                table: "FieldDefinitions");

            migrationBuilder.DropColumn(
                name: "CustomData",
                table: "Departments");

            migrationBuilder.DropColumn(
                name: "CustomData",
                table: "Currencies");

            migrationBuilder.DropColumn(
                name: "CustomData",
                table: "Companies");

            migrationBuilder.DropColumn(
                name: "CustomData",
                table: "BusinessPartners");

            migrationBuilder.DropColumn(
                name: "CustomData",
                table: "Branches");

            migrationBuilder.AlterColumn<string>(
                name: "CustomData",
                table: "Positions",
                type: "text",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "text",
                oldDefaultValue: "{}");
        }
    }
}
