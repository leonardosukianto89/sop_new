using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Sales;
using SOPMODEL.Entities.Sales;

namespace SOP.Tests;

public sealed partial class SalesOrderServiceTests
{
    [Fact]
    public async Task Direct_so_rejects_fractional_serial_quantity_before_creating_a_document()
    {
        await using var db = CreateDatabase(); var seed = await SeedAsync(db);
        seed.ProductOne.TrackingType = "Serial"; await db.SaveChangesAsync();
        var result = await Service(db).CreateDirectAsync(new(seed.Partner.Id, seed.Currency.Id, null, seed.PaymentTerm.Id,
            seed.Warehouse.Id, new(2026, 11, 6), 1, null, "direct-fractional-serial", [new(seed.ProductOne.Id, null, 1.5m, 0, 0)]), Principal(seed.User));
        Assert.False(result.Succeeded); Assert.Empty(db.SalesOrders); Assert.Empty(db.SalesOrderLines);
    }

    [Fact]
    public async Task Direct_so_does_not_create_opportunity_or_quotation_and_reserves_on_submit()
    {
        await using var db = CreateDatabase(); var seed = await SeedAsync(db);
        var quoteCount = await db.Quotations.CountAsync(); var opportunityCount = await db.Opportunities.CountAsync();
        var command = new CreateDirectSalesOrderCommand(seed.Partner.Id, seed.Currency.Id, null, seed.PaymentTerm.Id,
            seed.Warehouse.Id, new(2026, 11, 6), 1, "Direct customer", "direct-so-test", [new(seed.ProductOne.Id, null, 2, 0, 10)]);
        var service = Service(db); var principal = Principal(seed.User);
        var created = await service.CreateDirectAsync(command, principal);
        Assert.True(created.Succeeded, string.Join("; ", created.Errors ?? []));
        var order = await db.SalesOrders.SingleAsync(); var line = await db.SalesOrderLines.SingleAsync();
        Assert.Null(order.QuotationId); Assert.Null(line.QuotationLineId); Assert.Empty(db.SalesOrderQuotations);
        Assert.Equal(quoteCount, await db.Quotations.CountAsync()); Assert.Equal(opportunityCount, await db.Opportunities.CountAsync());
        Assert.Equal(220, order.GrandTotal); Assert.Equal(0, line.ReservedQuantity);
        var retry = await service.CreateDirectAsync(command, principal); Assert.True(retry.Succeeded); Assert.Equal(created.Id, retry.Id);
        var changed = await service.CreateDirectAsync(command with { Notes = "different" }, principal); Assert.False(changed.Succeeded);
        var submit = await service.SubmitAsync(new(order.Id, order.Version), principal);
        Assert.True(submit.Succeeded, string.Join("; ", submit.Errors ?? []));
        Assert.Equal(SalesOrderStatuses.Confirmed, order.Status); Assert.Equal(2, line.ReservedQuantity);
        Assert.Empty(db.StockLedgerEntries);
    }

    [Fact]
    public async Task Direct_so_large_discount_still_requires_approval_and_no_stock_is_reserved_early()
    {
        await using var db = CreateDatabase(); var seed = await SeedAsync(db);
        var service = Service(db); var principal = Principal(seed.User);
        var created = await service.CreateDirectAsync(new(seed.Partner.Id, seed.Currency.Id, null, seed.PaymentTerm.Id,
            seed.Warehouse.Id, new(2026, 11, 6), 1, null, "direct-so-discount", [new(seed.ProductOne.Id, null, 1, 20, 0)]), principal);
        Assert.True(created.Succeeded, string.Join("; ", created.Errors ?? []));
        var order = await db.SalesOrders.SingleAsync(); Assert.True(order.RequiresApproval);
        Assert.True((await service.SubmitAsync(new(order.Id, order.Version), principal)).Succeeded);
        Assert.Equal(SalesOrderStatuses.PendingApproval, order.Status);
        Assert.Equal(0, (await db.SalesOrderLines.SingleAsync()).ReservedQuantity);
    }

}
