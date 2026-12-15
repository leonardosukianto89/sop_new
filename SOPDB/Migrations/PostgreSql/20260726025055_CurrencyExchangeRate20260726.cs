using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SOPDB.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class CurrencyExchangeRate20260726 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "MinorDigits",
                table: "Currencies",
                newName: "MinorUnitDigits");

            migrationBuilder.AlterColumn<string>(
                name: "Symbol",
                table: "Currencies",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(10)",
                oldMaxLength: 10);

            migrationBuilder.AlterColumn<string>(
                name: "Code",
                table: "Currencies",
                type: "character varying(50)",
                maxLength: 50,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(3)",
                oldMaxLength: 3);

            migrationBuilder.AddColumn<Guid>(
                name: "CreatedBy",
                table: "Currencies",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CurrencyCode",
                table: "Currencies",
                type: "character varying(10)",
                maxLength: 10,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<DateTime>(
                name: "DeletedAt",
                table: "Currencies",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "DeletedBy",
                table: "Currencies",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "InternalNote",
                table: "Currencies",
                type: "character varying(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsDeleted",
                table: "Currencies",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "IsIsoCurrency",
                table: "Currencies",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsPurchaseEnabled",
                table: "Currencies",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsSalesEnabled",
                table: "Currencies",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<string>(
                name: "IsoCode",
                table: "Currencies",
                type: "character varying(3)",
                maxLength: 3,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "IsoNumericCode",
                table: "Currencies",
                type: "character varying(3)",
                maxLength: 3,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ReferenceCode",
                table: "Currencies",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "RoundingIncrement",
                table: "Currencies",
                type: "numeric(19,9)",
                precision: 19,
                scale: 9,
                nullable: false,
                defaultValue: 0.01m);

            migrationBuilder.AddColumn<string>(
                name: "SymbolPosition",
                table: "Currencies",
                type: "character varying(10)",
                maxLength: 10,
                nullable: false,
                defaultValue: "Before");

            migrationBuilder.AddColumn<DateTime>(
                name: "UpdatedAt",
                table: "Currencies",
                type: "timestamp with time zone",
                nullable: false,
                defaultValueSql: "CURRENT_TIMESTAMP");

            migrationBuilder.AddColumn<Guid>(
                name: "UpdatedBy",
                table: "Currencies",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "Version",
                table: "Currencies",
                type: "bigint",
                nullable: false,
                defaultValue: 1L);

            migrationBuilder.Sql(
                """
                UPDATE "Currencies"
                SET
                    "CurrencyCode" = UPPER("Code"),
                    "IsoCode" = CASE
                        WHEN UPPER("Code") IN ('IDR','USD','SGD','EUR','JPY','GBP','AUD','CNY','MYR','THB')
                        THEN UPPER("Code")
                        ELSE NULL
                    END,
                    "IsoNumericCode" = CASE UPPER("Code")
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
                    "IsIsoCurrency" = UPPER("Code") IN ('IDR','USD','SGD','EUR','JPY','GBP','AUD','CNY','MYR','THB'),
                    "IsSalesEnabled" = TRUE,
                    "IsPurchaseEnabled" = TRUE,
                    "RoundingIncrement" = CASE
                        WHEN "MinorUnitDigits" <= 0 THEN 1
                        ELSE POWER(10::numeric, -"MinorUnitDigits")
                    END,
                    "SymbolPosition" = 'Before',
                    "UpdatedAt" = "CreatedAt",
                    "Version" = 1;
                """);

            migrationBuilder.CreateTable(
                name: "ExchangeRates",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    CurrencyId = table.Column<Guid>(type: "uuid", nullable: false),
                    BaseCurrencyId = table.Column<Guid>(type: "uuid", nullable: false),
                    RateDate = table.Column<DateOnly>(type: "date", nullable: false),
                    Rate = table.Column<decimal>(type: "numeric(28,12)", precision: 28, scale: 12, nullable: false),
                    SourceType = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    VersionNo = table.Column<int>(type: "integer", nullable: false),
                    EffectiveAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    IsCurrent = table.Column<bool>(type: "boolean", nullable: false),
                    SupersedesRateId = table.Column<Guid>(type: "uuid", nullable: true),
                    CurrentKey = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    InternalNote = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uuid", nullable: true),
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
                });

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

            migrationBuilder.RenameColumn(
                name: "MinorUnitDigits",
                table: "Currencies",
                newName: "MinorDigits");

            migrationBuilder.AlterColumn<string>(
                name: "Symbol",
                table: "Currencies",
                type: "character varying(10)",
                maxLength: 10,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(20)",
                oldMaxLength: 20);

            migrationBuilder.AlterColumn<string>(
                name: "Code",
                table: "Currencies",
                type: "character varying(3)",
                maxLength: 3,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(50)",
                oldMaxLength: 50);
        }
    }
}
