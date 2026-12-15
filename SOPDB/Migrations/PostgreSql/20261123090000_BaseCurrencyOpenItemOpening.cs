using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using SOPDB.Persistence;

namespace SOPDB.Migrations.PostgreSql;

[DbContext(typeof(PostgreSqlMigrationDbContext))]
[Migration("20261123090000_BaseCurrencyOpenItemOpening")]
public sealed class BaseCurrencyOpenItemOpening : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) =>
        migrationBuilder.AlterColumn<Guid>(
            name: "ExchangeRateId", table: "ForeignCurrencyOpenings", type: "uuid",
            nullable: true, oldClrType: typeof(Guid), oldType: "uuid");

    protected override void Down(MigrationBuilder migrationBuilder) =>
        migrationBuilder.AlterColumn<Guid>(
            name: "ExchangeRateId", table: "ForeignCurrencyOpenings", type: "uuid",
            nullable: false, oldClrType: typeof(Guid), oldType: "uuid", oldNullable: true);
}
