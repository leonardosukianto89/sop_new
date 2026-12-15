using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using SOPDB.Persistence;

namespace SOPDB.Migrations.MySql;

[DbContext(typeof(MySqlMigrationDbContext))]
[Migration("20261123090000_BaseCurrencyOpenItemOpening")]
public sealed class BaseCurrencyOpenItemOpening : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) =>
        migrationBuilder.AlterColumn<Guid>(
            name: "ExchangeRateId", table: "ForeignCurrencyOpenings", type: "char(36)",
            nullable: true, oldClrType: typeof(Guid), oldType: "char(36)");

    protected override void Down(MigrationBuilder migrationBuilder) =>
        migrationBuilder.AlterColumn<Guid>(
            name: "ExchangeRateId", table: "ForeignCurrencyOpenings", type: "char(36)",
            nullable: false, oldClrType: typeof(Guid), oldType: "char(36)", oldNullable: true);
}
