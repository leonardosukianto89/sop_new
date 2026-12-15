using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SOPDB.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class CompanyBaseCurrencyReference20260726 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "BaseCurrencyId",
                table: "Companies",
                type: "uuid",
                nullable: true);

            migrationBuilder.Sql(
                """
                INSERT INTO "Currencies" (
                    "Id", "Code", "CurrencyCode", "IsoCode", "IsoNumericCode",
                    "Name", "Symbol", "MinorUnitDigits", "RoundingIncrement",
                    "SymbolPosition", "IsIsoCurrency", "IsSalesEnabled",
                    "IsPurchaseEnabled", "IsActive", "CustomData", "IsDeleted",
                    "CreatedAt", "UpdatedAt", "Version")
                SELECT
                    CAST(md5('legacy-currency:' || legacy."CurrencyCode") AS uuid),
                    'MIG-' || legacy."CurrencyCode",
                    legacy."CurrencyCode",
                    CASE
                        WHEN legacy."CurrencyCode" IN ('IDR','USD','SGD','EUR','JPY','GBP','AUD','CNY','MYR','THB')
                        THEN legacy."CurrencyCode"
                        ELSE NULL
                    END,
                    CASE legacy."CurrencyCode"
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
                    legacy."CurrencyCode" || ' (Migrated)',
                    legacy."CurrencyCode",
                    CASE WHEN legacy."CurrencyCode" = 'JPY' THEN 0 ELSE 2 END,
                    CASE WHEN legacy."CurrencyCode" = 'JPY' THEN 1 ELSE 0.01 END,
                    'Before',
                    legacy."CurrencyCode" IN ('IDR','USD','SGD','EUR','JPY','GBP','AUD','CNY','MYR','THB'),
                    TRUE,
                    TRUE,
                    TRUE,
                    '{}',
                    FALSE,
                    CURRENT_TIMESTAMP,
                    CURRENT_TIMESTAMP,
                    1
                FROM (
                    SELECT DISTINCT UPPER("BaseCurrency") AS "CurrencyCode"
                    FROM "Companies"
                ) AS legacy
                WHERE NOT EXISTS (
                    SELECT 1
                    FROM "Currencies" AS existing
                    WHERE existing."CurrencyCode" = legacy."CurrencyCode");

                UPDATE "Companies" AS company
                SET "BaseCurrencyId" = currency."Id"
                FROM "Currencies" AS currency
                WHERE UPPER(company."BaseCurrency") = currency."CurrencyCode";
                """);

            migrationBuilder.AlterColumn<Guid>(
                name: "BaseCurrencyId",
                table: "Companies",
                type: "uuid",
                nullable: false,
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldNullable: true);

            migrationBuilder.DropColumn(
                name: "BaseCurrency",
                table: "Companies");

            migrationBuilder.CreateIndex(
                name: "IX_Companies_BaseCurrencyId",
                table: "Companies",
                column: "BaseCurrencyId");

            migrationBuilder.AddForeignKey(
                name: "FK_Companies_Currencies_BaseCurrencyId",
                table: "Companies",
                column: "BaseCurrencyId",
                principalTable: "Currencies",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Companies_Currencies_BaseCurrencyId",
                table: "Companies");

            migrationBuilder.DropIndex(
                name: "IX_Companies_BaseCurrencyId",
                table: "Companies");

            migrationBuilder.AddColumn<string>(
                name: "BaseCurrency",
                table: "Companies",
                type: "character varying(3)",
                maxLength: 3,
                nullable: true);

            migrationBuilder.Sql(
                """
                UPDATE "Companies" AS company
                SET "BaseCurrency" = currency."CurrencyCode"
                FROM "Currencies" AS currency
                WHERE company."BaseCurrencyId" = currency."Id";
                """);

            migrationBuilder.AlterColumn<string>(
                name: "BaseCurrency",
                table: "Companies",
                type: "character varying(3)",
                maxLength: 3,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(3)",
                oldMaxLength: 3,
                oldNullable: true);

            migrationBuilder.DropColumn(
                name: "BaseCurrencyId",
                table: "Companies");
        }
    }
}
