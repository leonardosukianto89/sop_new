using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Sales;
using SOPMODEL.Entities.Inventory;
using SOPMODEL.Entities.Sales;

namespace SOP.Tests;

public sealed partial class SalesInvoiceServiceTests
{
    [Fact]
    public async Task Direct_invoice_keeps_stock_until_approval_and_creates_receivable_without_an_order()
    {
        await using var db = CreateDatabase(); var seed = await SeedAsync(db);
        var orderCount = await db.SalesOrders.CountAsync();
        db.WarehouseProductLocations.Add(new() { WarehouseId = seed.Warehouse.Id, ProductId = seed.ProductOne.Id,
            Shelf = "DIRECT", IsActive = true, IsDefaultIssue = true });
        db.StockBalances.Add(new() { WarehouseId = seed.Warehouse.Id, ProductId = seed.ProductOne.Id, Shelf = "DIRECT", OnHandQuantity = 3 });
        await db.SaveChangesAsync();
        var service = Service(db); var principal = Principal(seed.User);
        var command = new CreateDirectSalesInvoiceCommand(seed.Branch.Id, seed.Customer.Id, seed.Currency.Id, null,
            seed.PaymentTerm.Id, seed.Warehouse.Id, new(2026, 11, 6), new(2026, 12, 6), 1, 0, null,
            "direct-invoice-test", [new(seed.ProductOne.Id, null, 2, 0, 0)]);
        var created = await service.CreateDirectAsync(command, principal);
        Assert.True(created.Succeeded, string.Join("; ", created.Errors ?? []));
        var invoice = await db.SalesInvoices.SingleAsync(); var line = await db.SalesInvoiceLines.SingleAsync();
        Assert.True(invoice.IsDirectSale); Assert.Null(line.SalesOrderId); Assert.Null(line.SalesOrderLineId);
        Assert.Equal(orderCount, await db.SalesOrders.CountAsync()); Assert.Empty(db.StockLedgerEntries); Assert.Empty(db.OpenItems);
        Assert.Equal(3, (await db.StockBalances.SingleAsync()).OnHandQuantity);
        Assert.True((await service.CreateDirectAsync(command, principal)).Succeeded); Assert.Single(db.SalesInvoices);
        Assert.False((await service.CreateDirectAsync(command with { FreightAmount = 1 }, principal)).Succeeded);
        var approved = await service.ApproveAsync(new(invoice.Id, invoice.Version), principal);
        Assert.True(approved.Succeeded, string.Join("; ", approved.Errors ?? []));
        Assert.Equal(1, (await db.StockBalances.SingleAsync()).OnHandQuantity);
        Assert.Equal(-2, (await db.StockLedgerEntries.SingleAsync()).Quantity);
        Assert.Equal(invoice.TotalAmount, (await db.OpenItems.SingleAsync()).OriginalAmount);
        Assert.False((await service.ApproveAsync(new(invoice.Id, invoice.Version), principal)).Succeeded);
        Assert.Single(db.OpenItems); Assert.Single(db.StockLedgerEntries);
    }

    [Fact]
    public async Task Direct_service_invoice_approval_and_draft_cancellation_do_not_touch_stock_or_source_orders()
    {
        await using var db = CreateDatabase(); var seed = await SeedAsync(db);
        seed.ProductOne.IsInventoryItem = false; seed.ProductOne.ProductType = "Service"; await db.SaveChangesAsync();
        var service = Service(db); var principal = Principal(seed.User);
        var command = new CreateDirectSalesInvoiceCommand(seed.Branch.Id, seed.Customer.Id, seed.Currency.Id, null,
            seed.PaymentTerm.Id, null, new(2026, 11, 6), new(2026, 12, 6), 1, 0, null,
            "direct-service-test", [new(seed.ProductOne.Id, null, 1, 0, 0)]);
        var result = await service.CreateDirectAsync(command, principal); Assert.True(result.Succeeded, string.Join("; ", result.Errors ?? []));
        var draft = await db.SalesInvoices.SingleAsync();
        var cancelled = await service.CancelAsync(new(draft.Id, "Customer cancelled", draft.Version), principal);
        Assert.True(cancelled.Succeeded, string.Join("; ", cancelled.Errors ?? []));
        var second = await service.CreateDirectAsync(command with { IdempotencyKey = "second-direct-service" }, principal);
        Assert.True(second.Succeeded);
        var invoice = await db.SalesInvoices.SingleAsync(x => x.Id == second.Id);
        var approved = await service.ApproveAsync(new(invoice.Id, invoice.Version), principal);
        Assert.True(approved.Succeeded, string.Join("; ", approved.Errors ?? []));
        Assert.Empty(db.StockBalances); Assert.Empty(db.StockLedgerEntries);
        Assert.All(await db.SalesOrderLines.ToListAsync(), x => Assert.Equal(0, x.InvoicedQuantity));
    }
}
