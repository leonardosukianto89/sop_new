using System.Globalization;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using SOP.Localization;
using SOPAPPLICATION.Inventory;
using SOPAPPLICATION.Purchasing;
using SOPDB.Inventory;
using SOPDB.Reporting;
using SOPDB.Services;
using SOPMODEL.Entities.Distribution;
using SOPMODEL.Entities.Core;
using SOPMODEL.Entities.Inventory;
using SOPMODEL.Entities.MasterData;
using SOPMODEL.Entities.Purchasing;

namespace SOP.Tests;

public sealed partial class PaymentServiceTests
{
    [Fact]
    public async Task Serial_receipt_checks_count_duplicates_and_imei_format_before_mutation()
    {
        await using var db = CreateDatabase();
        var product = new Product { Code = "SER", Name = "Phone", TrackingType = "Serial" };
        db.Products.Add(product); await db.SaveChangesAsync();
        var line = new PurchaseOrderLine { ProductId = product.Id };
        var lines = new Dictionary<Guid, PurchaseOrderLine> { [line.Id] = line };
        var posting = new SerialUnitPosting(db);
        CreatePurchaseReceiptCommand Command(decimal quantity, params ReceivedSerialUnit[] units) => new(Guid.NewGuid(), "Goods", new(2026, 10, 28), null, null, [new(line.Id, quantity, quantity, 0, 100, null, null, SerialUnits: units)]);
        var valid = new ReceivedSerialUnit(null, "123456789012345", "123456789012346", null, null, null);
        Assert.Single((await posting.PrepareReceiptAsync(Command(1, valid), lines, default))[line.Id]);
        await Assert.ThrowsAsync<InvalidOperationException>(() => posting.PrepareReceiptAsync(Command(2, valid), lines, default));
        await Assert.ThrowsAsync<InvalidOperationException>(() => posting.PrepareReceiptAsync(Command(2, valid, valid), lines, default));
        await Assert.ThrowsAsync<InvalidOperationException>(() => posting.PrepareReceiptAsync(Command(1, valid with { Imei1 = "123" }), lines, default));
        Assert.Empty(db.StockLotSerials.Local);
    }

    [Fact]
    public async Task Service_condition_and_transfer_preserve_stock_and_append_immutable_history()
    {
        await using var db = CreateDatabase(); var seed = await SeedAsync(db); seed.User.IsBuiltinAdmin = true;
        var source = new Warehouse { BranchId = seed.Branch.Id, Code = "WH1", Name = "One" };
        var target = new Warehouse { BranchId = seed.Branch.Id, Code = "WH2", Name = "Two" };
        var product = new Product { Code = "PHONE", Name = "Phone", TrackingType = "Serial" };
        var unit = new StockLotSerial { ProductId = product.Id, WarehouseId = source.Id, TrackingType = "Serial", Number = "123456789012345", Quantity = 1, UnitCost = 100 };
        var balance = new StockBalance { ProductId = product.Id, WarehouseId = source.Id, OnHandQuantity = 1 };
        db.AddRange(source, target, product, unit, balance, new WarehouseProductLocation { ProductId = product.Id, WarehouseId = target.Id, Shelf = "A" }); await db.SaveChangesAsync();
        var service = new StockUnitOperationsService(db, new AllowAllPermissionChecker(), new TransactionNumberService(db), new AuditService(db)); var user = Principal(seed.User);
        var send = await service.ExecuteAsync(new(unit.Id, unit.Version, "SendService", new(2026, 10, 27), "Repair", ServicePartnerId: seed.Partner.Id), user);
        Assert.True(send.Succeeded, send.Error); Assert.Equal(0, balance.AvailableQuantity); Assert.Equal(1, balance.OnHandQuantity);
        Assert.False((await service.ExecuteAsync(new(unit.Id, unit.Version, "Transfer", new(2026, 10, 27), "Move", WarehouseId: target.Id), user)).Succeeded);
        Assert.True((await service.ExecuteAsync(new(unit.Id, unit.Version, "ReceiveService", new(2026, 10, 28), "Received"), user)).Succeeded);
        Assert.True((await service.ExecuteAsync(new(unit.Id, unit.Version, "Transfer", new(2026, 10, 28), "Move", WarehouseId: target.Id), user)).Succeeded);
        Assert.Equal(target.Id, unit.WarehouseId); Assert.Equal(0, balance.OnHandQuantity);
        Assert.Equal(1, (await db.StockBalances.SingleAsync(x => x.WarehouseId == target.Id)).OnHandQuantity);
        Assert.Equal(0, await db.StockLedgerEntries.SumAsync(x => x.Quantity));
        Assert.Equal(3, await db.StockUnitEvents.CountAsync());
        (await db.StockUnitEvents.FirstAsync()).Note = "Changed";
        await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync());
    }
}

public sealed class ReportAggregationTests
{
    [Theory]
    [InlineData("[{}]")]
    [InlineData("[null]")]
    [InlineData("[{\"field\":\"Amount\",\"operation\":5}]")]
    [InlineData("[{\"field\":\"Amount\",\"operation\":\"sum\",\"operator\":\"count\"}]")]
    [InlineData("[{\"field\":\"Amount\",\"operation\":\"sum\",\"alias\":5}]")]
    public void Invalid_aggregate_shapes_have_actionable_validation(string json)
        => Assert.Throws<InvalidOperationException>(() => ReportAggregation.Parse(json));

    [Fact]
    public void Grouping_uses_typed_keys_and_numeric_operators()
    {
        var table = new ReportTable(["Partner", "Amount"], [new() { ["Partner"] = "A", ["Amount"] = 10m }, new() { ["Partner"] = "A", ["Amount"] = -2m }, new() { ["Partner"] = "B", ["Amount"] = 5m }]);
        var result = ReportAggregation.Apply(table, ["Partner"], ReportAggregation.Parse("""[{"field":"Amount","operation":"sum","alias":"Net"},{"field":"*","operation":"count","alias":"Count"}]"""), 100);
        Assert.Equal(8m, result.Rows[0]["Net"]); Assert.Equal(2, result.Rows[0]["Count"]);
        using var filter = JsonDocument.Parse("""{"gte":5,"lte":10}""");
        Assert.True(ReportValueFilter.Matches(8m, filter.RootElement)); Assert.False(ReportValueFilter.Matches(11m, filter.RootElement));
        using var date = JsonDocument.Parse("""{"gte":"2026-10-01"}"""); Assert.True(ReportValueFilter.Matches(new DateOnly(2026, 10, 28), date.RootElement));
    }

    [Theory]
    [InlineData("id", "Save", "Simpan")]
    [InlineData("en", "Simpan", "Save")]
    public void Shared_resources_resolve_both_languages(string language, string key, string expected)
    {
        using var services = new ServiceCollection().AddLogging().AddLocalization(x => x.ResourcesPath = "Resources").BuildServiceProvider();
        var previous = CultureInfo.CurrentUICulture;
        try { CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(language); Assert.Equal(expected, services.GetRequiredService<IStringLocalizer<SharedResource>>()[key].Value); }
        finally { CultureInfo.CurrentUICulture = previous; }
    }
}
