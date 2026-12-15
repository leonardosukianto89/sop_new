using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SOPDB.Migrations.MySql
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
                type: "longtext",
                nullable: false,
                defaultValue: "{}")
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<string>(
                name: "CustomData",
                table: "WorkflowDefinitions",
                type: "longtext",
                nullable: false,
                defaultValue: "{}")
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<string>(
                name: "CustomData",
                table: "Warehouses",
                type: "longtext",
                nullable: false,
                defaultValue: "{}")
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<string>(
                name: "CustomData",
                table: "Users",
                type: "longtext",
                nullable: false,
                defaultValue: "{}")
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<string>(
                name: "CustomData",
                table: "SystemSettings",
                type: "longtext",
                nullable: false,
                defaultValue: "{}")
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<string>(
                name: "CustomData",
                table: "StockBalances",
                type: "longtext",
                nullable: false,
                defaultValue: "{}")
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<string>(
                name: "CustomData",
                table: "SalesOrders",
                type: "longtext",
                nullable: false,
                defaultValue: "{}")
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<string>(
                name: "CustomData",
                table: "Roles",
                type: "longtext",
                nullable: false,
                defaultValue: "{}")
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<string>(
                name: "CustomData",
                table: "Quotations",
                type: "longtext",
                nullable: false,
                defaultValue: "{}")
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<string>(
                name: "CustomData",
                table: "Products",
                type: "longtext",
                nullable: false,
                defaultValue: "{}")
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AlterColumn<string>(
                name: "CustomData",
                table: "Positions",
                type: "longtext",
                nullable: false,
                defaultValue: "{}",
                oldClrType: typeof(string),
                oldType: "longtext")
                .Annotation("MySql:CharSet", "utf8mb4")
                .OldAnnotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<string>(
                name: "CustomData",
                table: "Opportunities",
                type: "longtext",
                nullable: false,
                defaultValue: "{}")
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<DateTime>(
                name: "CreatedAt",
                table: "FieldDefinitions",
                type: "datetime(6)",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<Guid>(
                name: "CreatedBy",
                table: "FieldDefinitions",
                type: "char(36)",
                nullable: true,
                collation: "ascii_general_ci");

            migrationBuilder.AddColumn<Guid>(
                name: "CustomFieldDefinitionId",
                table: "FieldDefinitions",
                type: "char(36)",
                nullable: true,
                collation: "ascii_general_ci");

            migrationBuilder.AddColumn<string>(
                name: "DefaultExpression",
                table: "FieldDefinitions",
                type: "varchar(300)",
                maxLength: 300,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<bool>(
                name: "DefaultFormVisible",
                table: "FieldDefinitions",
                type: "tinyint(1)",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "DefaultReadOnly",
                table: "FieldDefinitions",
                type: "tinyint(1)",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "DefaultTableVisible",
                table: "FieldDefinitions",
                type: "tinyint(1)",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "DefaultValue",
                table: "FieldDefinitions",
                type: "longtext",
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<bool>(
                name: "IsExportable",
                table: "FieldDefinitions",
                type: "tinyint(1)",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "IsFilterable",
                table: "FieldDefinitions",
                type: "tinyint(1)",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "IsSearchable",
                table: "FieldDefinitions",
                type: "tinyint(1)",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "IsSortable",
                table: "FieldDefinitions",
                type: "tinyint(1)",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "IsSystem",
                table: "FieldDefinitions",
                type: "tinyint(1)",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "NumberPrecision",
                table: "FieldDefinitions",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "NumberScale",
                table: "FieldDefinitions",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "UpdatedAt",
                table: "FieldDefinitions",
                type: "datetime(6)",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<Guid>(
                name: "UpdatedBy",
                table: "FieldDefinitions",
                type: "char(36)",
                nullable: true,
                collation: "ascii_general_ci");

            migrationBuilder.AddColumn<long>(
                name: "Version",
                table: "FieldDefinitions",
                type: "bigint",
                nullable: false,
                defaultValue: 0L);

            migrationBuilder.AddColumn<string>(
                name: "CustomData",
                table: "Departments",
                type: "longtext",
                nullable: false,
                defaultValue: "{}")
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<string>(
                name: "CustomData",
                table: "Currencies",
                type: "longtext",
                nullable: false,
                defaultValue: "{}")
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<string>(
                name: "CustomData",
                table: "Companies",
                type: "longtext",
                nullable: false,
                defaultValue: "{}")
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<string>(
                name: "CustomData",
                table: "BusinessPartners",
                type: "longtext",
                nullable: false,
                defaultValue: "{}")
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<string>(
                name: "CustomData",
                table: "Branches",
                type: "longtext",
                nullable: false,
                defaultValue: "{}")
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "CustomFieldDefinitions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    Resource = table.Column<string>(type: "varchar(50)", maxLength: 50, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    FieldKey = table.Column<string>(type: "varchar(150)", maxLength: 150, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    NormalizedFieldKey = table.Column<string>(type: "varchar(150)", maxLength: 150, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    DataType = table.Column<string>(type: "varchar(30)", maxLength: 30, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    HasEverBeenPublished = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    IsActive = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    UpdatedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    UpdatedBy = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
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
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "FormDefinitions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    Code = table.Column<string>(type: "varchar(50)", maxLength: 50, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Name = table.Column<string>(type: "varchar(200)", maxLength: 200, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Resource = table.Column<string>(type: "varchar(50)", maxLength: 50, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Context = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    IsActive = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    UpdatedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    UpdatedBy = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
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
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "CustomFieldVersions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    CustomFieldDefinitionId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    VersionNumber = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Label = table.Column<string>(type: "varchar(150)", maxLength: 150, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Description = table.Column<string>(type: "varchar(1000)", maxLength: 1000, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    NumberPrecision = table.Column<int>(type: "int", nullable: true),
                    NumberScale = table.Column<int>(type: "int", nullable: true),
                    DefaultKind = table.Column<string>(type: "varchar(30)", maxLength: 30, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    DefaultValueJson = table.Column<string>(type: "longtext", nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    OptionsJson = table.Column<string>(type: "longtext", nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    ReferenceResource = table.Column<string>(type: "varchar(50)", maxLength: 50, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    AllowMultiple = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    IsRequired = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    IsSortable = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    IsFilterable = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    IsSearchable = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    IsExportable = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    IsSensitive = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    IsUnique = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    IndexState = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    IndexRequestedAt = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    IndexCompletedAt = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    IndexedRecordCount = table.Column<int>(type: "int", nullable: false),
                    IndexError = table.Column<string>(type: "varchar(2000)", maxLength: 2000, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    CreatedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    TestedAt = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    TestedBy = table.Column<Guid>(type: "char(36)", nullable: true, collation: "ascii_general_ci"),
                    TestResultJson = table.Column<string>(type: "longtext", nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    PublishedAt = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    PublishedBy = table.Column<Guid>(type: "char(36)", nullable: true, collation: "ascii_general_ci"),
                    InactivatedAt = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    InactivatedBy = table.Column<Guid>(type: "char(36)", nullable: true, collation: "ascii_general_ci"),
                    Version = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CustomFieldVersions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CustomFieldVersions_CustomFieldDefinitions_CustomFieldDefini~",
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
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "FormVersions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    FormDefinitionId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    VersionNumber = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    LayoutJson = table.Column<string>(type: "longtext", nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    CreatedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    TestedAt = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    TestedBy = table.Column<Guid>(type: "char(36)", nullable: true, collation: "ascii_general_ci"),
                    TestResultJson = table.Column<string>(type: "longtext", nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    PublishedAt = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    PublishedBy = table.Column<Guid>(type: "char(36)", nullable: true, collation: "ascii_general_ci"),
                    RetiredAt = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    RetiredBy = table.Column<Guid>(type: "char(36)", nullable: true, collation: "ascii_general_ci"),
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
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "CustomFieldIndexes",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    CustomFieldDefinitionId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    CustomFieldVersionId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    Resource = table.Column<string>(type: "varchar(50)", maxLength: 50, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    EntityId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    TextValueNormalized = table.Column<string>(type: "varchar(500)", maxLength: 500, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    NumberValue = table.Column<decimal>(type: "decimal(28,10)", precision: 28, scale: 10, nullable: true),
                    DateValue = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    DateTimeValue = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    BooleanValue = table.Column<bool>(type: "tinyint(1)", nullable: true),
                    ReferenceValueId = table.Column<Guid>(type: "char(36)", nullable: true, collation: "ascii_general_ci"),
                    SearchValue = table.Column<string>(type: "varchar(2000)", maxLength: 2000, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    UniqueValueHash = table.Column<string>(type: "varchar(64)", maxLength: 64, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    IsRecordActive = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CustomFieldIndexes", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CustomFieldIndexes_CustomFieldDefinitions_CustomFieldDefinit~",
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
                })
                .Annotation("MySql:CharSet", "utf8mb4");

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
                name: "IX_CustomFieldIndexes_CustomFieldDefinitionId_TextValueNormaliz~",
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
                name: "FK_FieldDefinitions_CustomFieldDefinitions_CustomFieldDefinitio~",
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
                name: "FK_FieldDefinitions_CustomFieldDefinitions_CustomFieldDefinitio~",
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
                type: "longtext",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "longtext",
                oldDefaultValue: "{}")
                .Annotation("MySql:CharSet", "utf8mb4")
                .OldAnnotation("MySql:CharSet", "utf8mb4");
        }
    }
}
