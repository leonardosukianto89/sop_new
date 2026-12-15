using Microsoft.EntityFrameworkCore;
using SOPDB.Finance;
using SOPDB.Services;
using SOPMODEL.Entities.Inventory;
using SOPMODEL.Entities.Sales;

namespace SOP.Tests;

public sealed partial class SalesInvoiceServiceTests
{
    [Fact]
    public async Task Minimum_price_uses_net_line_price_in_base_currency_before_approving_invoice()
    {
        await using var db = CreateDatabase(); var seed = await SeedAsync(db); var user = Principal(seed.User);
        seed.ProductOne.MinimumSellingPrice = 181; await db.SaveChangesAsync();
        var service = Service(db);
        var created = await service.CreateAsync(new(seed.Branch.Id, new(2026, 7, 30), new(2026, 8, 30), 0, null, null, [new(seed.OrderOneLineOne.Id, 1, null)]), user);
        Assert.True(created.Succeeded, string.Join(";", created.Errors ?? []));
        var invoice = await db.SalesInvoices.SingleAsync(); var line = await db.SalesInvoiceLines.SingleAsync();
        invoice.ExchangeRateSnapshot = 2;
        var minimum = (line.UnitPrice - line.DiscountAmount / line.Quantity) * invoice.ExchangeRateSnapshot;
        seed.ProductOne.MinimumSellingPrice = minimum + 1; await db.SaveChangesAsync();
        Assert.False((await service.ApproveAsync(new(invoice.Id, invoice.Version), user)).Succeeded); Assert.Empty(db.OpenItems.Local);
        seed.ProductOne.MinimumSellingPrice = minimum; await db.SaveChangesAsync();
        Assert.True((await service.ApproveAsync(new(invoice.Id, invoice.Version), user)).Succeeded);
    }

    [Fact]
    public async Task Nonserial_return_uses_exact_issue_line_cost_and_excludes_future_deliveries()
    {
        await using var db = CreateDatabase(); var seed = await SeedAsync(db); seed.User.IsBuiltinAdmin = true;
        var issue = new SalesGoodsIssue { Number = "GI-COST", SalesOrderId = seed.OrderOne.Id, CustomerId = seed.Customer.Id, IssueDate = new(2026, 7, 29), CreatedBy = seed.User.Id, PostedBy = seed.User.Id };
        var issuedLine = new SalesGoodsIssueLine { SalesGoodsIssueId = issue.Id, SalesOrderLineId = seed.OrderOneLineOne.Id, ProductId = seed.ProductOne.Id, Quantity = 1, WarehouseId = seed.Warehouse.Id };
        var unrelated = Guid.NewGuid();
        var issuePostedAt = new DateTime(2026, 7, 29, 0, 0, 0, DateTimeKind.Utc);
        db.AddRange(issue, issuedLine, new WarehouseProductLocation { ProductId = seed.ProductOne.Id, WarehouseId = seed.Warehouse.Id, Shelf = "A" },
            new StockLedgerEntry { SourceType = "SalesOrder", SourceNumber = issue.Number, ProductId = seed.ProductOne.Id, WarehouseId = seed.Warehouse.Id, Quantity = -1, UnitCost = 50, PostedAt = issuePostedAt, IdempotencyKey = $"sales-goods-issue:{issue.Id:N}:{issuedLine.Id:N}" },
            new StockLedgerEntry { SourceType = "SalesOrder", SourceNumber = issue.Number, ProductId = seed.ProductOne.Id, WarehouseId = seed.Warehouse.Id, Quantity = -10, UnitCost = 999, PostedAt = issuePostedAt, IdempotencyKey = $"sales-goods-issue:{issue.Id:N}:{unrelated:N}" });
        await db.SaveChangesAsync(); var invoices = Service(db); var user = Principal(seed.User);
        var created = await invoices.CreateAsync(new(seed.Branch.Id, new(2026, 7, 30), new(2026, 8, 30), 0, null, null, [new(seed.OrderOneLineOne.Id, 1, null)]), user);
        Assert.True(created.Succeeded, string.Join(";", created.Errors ?? [])); var invoice = await db.SalesInvoices.SingleAsync();
        Assert.True((await invoices.ApproveAsync(new(invoice.Id, invoice.Version), user)).Succeeded);
        var invoiceLine = await db.SalesInvoiceLines.SingleAsync();
        var returns = new TradeReturnService(db, new AllowAllPermissionChecker(), new TransactionNumberService(db), new AuditService(db));
        Assert.True((await returns.CreateAsync(new("Sales", invoice.Id, seed.Warehouse.Id, new(2026, 8, 2), "Customer return", null, null, null, [new(invoiceLine.Id, 1, null, null, null)]), user)).Succeeded);
        var document = await db.TradeReturns.SingleAsync(); var posted = await returns.PostAsync(document.Id, document.Version, user);
        Assert.True(posted.Succeeded, string.Join(";", posted.Errors ?? [])); Assert.Equal(50, (await db.StockLedgerEntries.SingleAsync(x => x.SourceType == "TradeReturn")).UnitCost);
    }
}
