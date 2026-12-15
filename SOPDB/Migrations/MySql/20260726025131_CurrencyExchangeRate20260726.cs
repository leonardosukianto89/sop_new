using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SOPDB.Migrations.MySql
{
    /// <inheritdoc />
    public partial class CurrencyExchangeRate20260726 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // MariaDB 10.4 does not support ALTER TABLE ... RENAME COLUMN.
            // CHANGE COLUMN works on both MariaDB and MySQL while preserving the type.
            migrationBuilder.Sql(
                "ALTER TABLE `Currencies` CHANGE COLUMN `MinorDigits` `MinorUnitDigits` int NOT NULL;");

            migrationBuilder.AlterColumn<string>(
                name: "Symbol",
                table: "Currencies",
                type: "varchar(20)",
                maxLength: 20,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "varchar(10)",
                oldMaxLength: 10)
                .Annotation("MySql:CharSet", "utf8mb4")
                .OldAnnotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AlterColumn<string>(
                name: "Code",
                table: "Currencies",
                type: "varchar(50)",
                maxLength: 50,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "varchar(3)",
                oldMaxLength: 3)
                .Annotation("MySql:CharSet", "utf8mb4")
                .OldAnnotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<Guid>(
                name: "CreatedBy",
                table: "Currencies",
                type: "char(36)",
                nullable: true,
                collation: "ascii_general_ci");

            migrationBuilder.AddColumn<string>(
                name: "CurrencyCode",
                table: "Currencies",
                type: "varchar(10)",
                maxLength: 10,
                nullable: false,
                defaultValue: "")
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<DateTime>(
                name: "DeletedAt",
                table: "Currencies",
                type: "datetime(6)",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "DeletedBy",
                table: "Currencies",
                type: "char(36)",
                nullable: true,
                collation: "ascii_general_ci");

            migrationBuilder.AddColumn<string>(
                name: "InternalNote",
                table: "Currencies",
                type: "varchar(1000)",
                maxLength: 1000,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<bool>(
                name: "IsDeleted",
                table: "Currencies",
                type: "tinyint(1)",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "IsIsoCurrency",
                table: "Currencies",
                type: "tinyint(1)",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsPurchaseEnabled",
                table: "Currencies",
                type: "tinyint(1)",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsSalesEnabled",
                table: "Currencies",
                type: "tinyint(1)",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<string>(
                name: "IsoCode",
                table: "Currencies",
                type: "varchar(3)",
                maxLength: 3,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<string>(
                name: "IsoNumericCode",
                table: "Currencies",
                type: "varchar(3)",
                maxLength: 3,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<string>(
                name: "ReferenceCode",
                table: "Currencies",
                type: "varchar(100)",
                maxLength: 100,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<decimal>(
                name: "RoundingIncrement",
                table: "Currencies",
                type: "decimal(19,9)",
                precision: 19,
                scale: 9,
                nullable: false,
                defaultValue: 0.01m);

            migrationBuilder.AddColumn<string>(
                name: "SymbolPosition",
                table: "Currencies",
                type: "varchar(10)",
                maxLength: 10,
                nullable: false,
                defaultValue: "Before")
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<DateTime>(
                name: "UpdatedAt",
                table: "Currencies",
                type: "datetime(6)",
                nullable: false,
                defaultValueSql: "CURRENT_TIMESTAMP(6)");

            migrationBuilder.AddColumn<Guid>(
                name: "UpdatedBy",
                table: "Currencies",
                type: "char(36)",
                nullable: true,
                collation: "ascii_general_ci");

            migrationBuilder.AddColumn<long>(
                name: "Version",
                table: "Currencies",
                type: "bigint",
                nullable: false,
                defaultValue: 1L);

            migrationBuilder.Sql(
                """
                UPDATE `Currencies`
                SET
                    `CurrencyCode` = UPPER(`Code`),
                    `IsoCode` = CASE
                        WHEN UPPER(`Code`) IN ('IDR','USD','SGD','EUR','JPY','GBP','AUD','CNY','MYR','THB')
                        THEN UPPER(`Code`)
                        ELSE NULL
                    END,
                    `IsoNumericCode` = CASE UPPER(`Code`)
                        WHEN 'IDR' THEN '360'
                        WHEN 'USD' THEN '840'
                        WHEN 'SGD' THEN '702'
                        WHEN 'EUR' THEN '978'
                        WHEN 'JPY' THEN '392'
                        WHEN 'GBP' THEN '826'
                        WHEN 'AUD' THEN '036'
                        WHEN 'CNY' THEN '156'
                        WHEN 'MYR' THEN '458'
                        WHEN 'THB' THEN '764'
                        ELSE NULL
                    END,
                    `IsIsoCurrency` = UPPER(`Code`) IN ('IDR','USD','SGD','EUR','JPY','GBP','AUD','CNY','MYR','THB'),
                    `IsSalesEnabled` = TRUE,
                    `IsPurchaseEnabled` = TRUE,
                    `RoundingIncrement` = CASE
                        WHEN `MinorUnitDigits` <= 0 THEN 1
                        ELSE CAST(POWER(10, -`MinorUnitDigits`) AS DECIMAL(19,9))
                    END,
                    `SymbolPosition` = 'Before',
                    `UpdatedAt` = `CreatedAt`,
                    `Version` = 1;
                """);

            migrationBuilder.CreateTable(
                name: "ExchangeRates",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    CurrencyId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    BaseCurrencyId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    RateDate = table.Column<DateOnly>(type: "date", nullable: false),
                    Rate = table.Column<decimal>(type: "decimal(28,12)", precision: 28, scale: 12, nullable: false),
                    SourceType = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    VersionNo = table.Column<int>(type: "int", nullable: false),
                    EffectiveAt = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    IsCurrent = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    SupersedesRateId = table.Column<Guid>(type: "char(36)", nullable: true, collation: "ascii_general_ci"),
                    CurrentKey = table.Column<string>(type: "varchar(100)", maxLength: 100, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    InternalNote = table.Column<string>(type: "varchar(1000)", maxLength: 1000, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    CreatedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "char(36)", nullable: true, collation: "ascii_general_ci"),
                    Version = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ExchangeRates", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ExchangeRates_Currencies_BaseCurrencyId",
                        column: x => x.BaseCurrencyId,
                        principalTable: "Currencies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ExchangeRates_Currencies_CurrencyId",
                        column: x => x.CurrencyId,
                        principalTable: "Currencies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ExchangeRates_ExchangeRates_SupersedesRateId",
                        column: x => x.SupersedesRateId,
                        principalTable: "ExchangeRates",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ExchangeRates_Users_CreatedBy",
                        column: x => x.CreatedBy,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_Currencies_CreatedBy",
                table: "Currencies",
                column: "CreatedBy");

            migrationBuilder.CreateIndex(
                name: "IX_Currencies_CurrencyCode",
                table: "Currencies",
                column: "CurrencyCode",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Currencies_DeletedBy",
                table: "Currencies",
                column: "DeletedBy");

            migrationBuilder.CreateIndex(
                name: "IX_Currencies_IsDeleted",
                table: "Currencies",
                column: "IsDeleted");

            migrationBuilder.CreateIndex(
                name: "IX_Currencies_IsoCode",
                table: "Currencies",
                column: "IsoCode",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Currencies_ReferenceCode",
                table: "Currencies",
                column: "ReferenceCode",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Currencies_UpdatedBy",
                table: "Currencies",
                column: "UpdatedBy");

            migrationBuilder.CreateIndex(
                name: "IX_ExchangeRates_BaseCurrencyId",
                table: "ExchangeRates",
                column: "BaseCurrencyId");

            migrationBuilder.CreateIndex(
                name: "IX_ExchangeRates_CreatedBy",
                table: "ExchangeRates",
                column: "CreatedBy");

            migrationBuilder.CreateIndex(
                name: "IX_ExchangeRates_CurrencyId_BaseCurrencyId_IsCurrent_RateDate",
                table: "ExchangeRates",
                columns: new[] { "CurrencyId", "BaseCurrencyId", "IsCurrent", "RateDate" });

            migrationBuilder.CreateIndex(
                name: "IX_ExchangeRates_CurrencyId_BaseCurrencyId_RateDate_VersionNo",
                table: "ExchangeRates",
                columns: new[] { "CurrencyId", "BaseCurrencyId", "RateDate", "VersionNo" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ExchangeRates_CurrentKey",
                table: "ExchangeRates",
                column: "CurrentKey",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ExchangeRates_SupersedesRateId",
                table: "ExchangeRates",
                column: "SupersedesRateId");

            migrationBuilder.AddForeignKey(
                name: "FK_Currencies_Users_CreatedBy",
                table: "Currencies",
                column: "CreatedBy",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Currencies_Users_DeletedBy",
                table: "Currencies",
                column: "DeletedBy",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Currencies_Users_UpdatedBy",
                table: "Currencies",
                column: "UpdatedBy",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Currencies_Users_CreatedBy",
                table: "Currencies");

            migrationBuilder.DropForeignKey(
                name: "FK_Currencies_Users_DeletedBy",
                table: "Currencies");

            migrationBuilder.DropForeignKey(
                name: "FK_Currencies_Users_UpdatedBy",
                table: "Currencies");

            migrationBuilder.DropTable(
                name: "ExchangeRates");

            migrationBuilder.DropIndex(
                name: "IX_Currencies_CreatedBy",
                table: "Currencies");

            migrationBuilder.DropIndex(
                name: "IX_Currencies_CurrencyCode",
                table: "Currencies");

            migrationBuilder.DropIndex(
                name: "IX_Currencies_DeletedBy",
                table: "Currencies");

            migrationBuilder.DropIndex(
                name: "IX_Currencies_IsDeleted",
                table: "Currencies");

            migrationBuilder.DropIndex(
                name: "IX_Currencies_IsoCode",
                table: "Currencies");

            migrationBuilder.DropIndex(
                name: "IX_Currencies_ReferenceCode",
                table: "Currencies");

            migrationBuilder.DropIndex(
                name: "IX_Currencies_UpdatedBy",
                table: "Currencies");

            migrationBuilder.DropColumn(
                name: "CreatedBy",
                table: "Currencies");

            migrationBuilder.DropColumn(
                name: "CurrencyCode",
                table: "Currencies");

            migrationBuilder.DropColumn(
                name: "DeletedAt",
                table: "Currencies");

            migrationBuilder.DropColumn(
                name: "DeletedBy",
                table: "Currencies");

            migrationBuilder.DropColumn(
                name: "InternalNote",
                table: "Currencies");

            migrationBuilder.DropColumn(
                name: "IsDeleted",
                table: "Currencies");

            migrationBuilder.DropColumn(
                name: "IsIsoCurrency",
                table: "Currencies");

            migrationBuilder.DropColumn(
                name: "IsPurchaseEnabled",
                table: "Currencies");

            migrationBuilder.DropColumn(
                name: "IsSalesEnabled",
                table: "Currencies");

            migrationBuilder.DropColumn(
                name: "IsoCode",
                table: "Currencies");

            migrationBuilder.DropColumn(
                name: "IsoNumericCode",
                table: "Currencies");

            migrationBuilder.DropColumn(
                name: "ReferenceCode",
                table: "Currencies");

            migrationBuilder.DropColumn(
                name: "RoundingIncrement",
                table: "Currencies");

            migrationBuilder.DropColumn(
                name: "SymbolPosition",
                table: "Currencies");

            migrationBuilder.DropColumn(
                name: "UpdatedAt",
                table: "Currencies");

            migrationBuilder.DropColumn(
                name: "UpdatedBy",
                table: "Currencies");

            migrationBuilder.DropColumn(
                name: "Version",
                table: "Currencies");

            migrationBuilder.Sql(
                "ALTER TABLE `Currencies` CHANGE COLUMN `MinorUnitDigits` `MinorDigits` int NOT NULL;");

            migrationBuilder.AlterColumn<string>(
                name: "Symbol",
                table: "Currencies",
                type: "varchar(10)",
                maxLength: 10,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "varchar(20)",
                oldMaxLength: 20)
                .Annotation("MySql:CharSet", "utf8mb4")
                .OldAnnotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AlterColumn<string>(
                name: "Code",
                table: "Currencies",
                type: "varchar(3)",
                maxLength: 3,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "varchar(50)",
                oldMaxLength: 50)
                .Annotation("MySql:CharSet", "utf8mb4")
                .OldAnnotation("MySql:CharSet", "utf8mb4");
        }
    }
}
