using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Purchasing;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Core;
using SOPMODEL.Entities.Identity;
using SOPMODEL.Entities.Purchasing;

namespace SOP.Tests;

public sealed partial class PurchasingServiceTests
{
    [Fact]
    public async Task Direct_purchase_order_can_use_user_default_branch_outside_workspace_filter()
    {
        await using var db = CreateDatabase();
        try
        {
            var seed = await SeedAsync(db);
            seed.User.IsBuiltinAdmin = true;
            seed.User.DefaultCompanyId = seed.Branch.CompanyId;
            seed.User.DefaultBranchId = seed.Branch.Id;
            var otherCompany = new Company
            {
                Code = "VIEW-COMPANY", DisplayName = "View company", LegalName = "View company",
                BaseCurrencyId = seed.Currency.Id
            };
            var otherBranch = new Branch { Code = "VIEW-BRANCH", Name = "View branch", CompanyId = otherCompany.Id };
            db.AddRange(otherCompany, otherBranch, new UserWorkspaceSelection
            {
                UserId = seed.User.Id, CompanyId = otherCompany.Id, BranchId = otherBranch.Id
            });
            await db.SaveChangesAsync();
            var user = Principal(seed.User);
            await db.ConfigureRecordScopeAsync(user);
            var service = DomainIntegrationEventAssertions.Atomic<IPurchasingService>(db, Service(db));

            var created = await service.CreateDirectPurchaseOrderAsync(DirectCommand(seed) with { BranchId = Guid.Empty }, user);
            Assert.True(created.Succeeded, string.Join("; ", created.Errors ?? []));
            Assert.Equal(otherBranch.Id, db.ActiveBranchId);
            Assert.Equal(otherCompany.Id, db.ActiveCompanyId);
            Assert.Empty(await db.PurchaseOrders.AsNoTracking().ToListAsync());
            var purchaseOrder = await db.PurchaseOrders.IgnoreQueryFilters().AsNoTracking().SingleAsync();
            Assert.Equal(seed.Branch.Id, purchaseOrder.BranchId);
            Assert.Equal(seed.Branch.CompanyId, purchaseOrder.CompanyId);
        }
        finally
        {
            if (db.Database.IsRelational()) await db.Database.EnsureDeletedAsync();
        }
    }

    [Fact]
    public async Task Direct_po_has_no_pr_and_completes_receipt_matching_and_ap()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db);
        seed.User.IsBuiltinAdmin = true;
        await db.SaveChangesAsync();
        var service = Service(db);
        var principal = Principal(seed.User);
        var command = DirectCommand(seed);
        var result = await service.CreateDirectPurchaseOrderAsync(command, principal);
        Assert.True(result.Succeeded, string.Join("; ", result.Errors ?? []));
        var order = await db.PurchaseOrders.SingleAsync();
        var line = await db.PurchaseOrderLines.SingleAsync();
        Assert.Null(line.PurchaseRequestLineId);
        Assert.Empty(db.PurchaseRequests);
        Assert.Empty(db.PurchaseRequestLines);
        Assert.Empty(db.PurchaseRequestPurchaseOrders);
        Assert.Equal(200m, order.TotalAmount);
        Assert.Empty(db.StockLedgerEntries);
        var approval = await service.ApprovePurchaseOrderAsync(order.Id, order.Version, principal);
        Assert.True(approval.Succeeded, string.Join("; ", approval.Errors ?? []));
        var receipt = await service.CreatePurchaseReceiptAsync(new(order.Id, PurchaseReceiptTypes.Goods,
            command.OrderDate, null, "direct-gr", [new(line.Id, 2, 2, 0, 100, "{}", null)]), principal);
        Assert.True(receipt.Succeeded, string.Join("; ", receipt.Errors ?? []));
        var receiptLine = await db.PurchaseReceiptLines.SingleAsync();
        var invoice = await service.CreateSupplierInvoiceAsync(new(order.Id, "DIRECT-SUPPLIER-001", command.OrderDate,
            command.OrderDate.AddDays(30), 0, null, "direct-ap", [new(line.Id, receiptLine.Id, 2, 100, 0, null)]), principal);
        Assert.True(invoice.Succeeded, string.Join("; ", invoice.Errors ?? []));
        var supplierInvoice = await db.SupplierInvoices.SingleAsync();
        Assert.Equal(SupplierInvoiceStatuses.Matched, supplierInvoice.Status);
        var posted = await service.ApproveSupplierInvoiceAsync(supplierInvoice.Id, supplierInvoice.Version, principal);
        Assert.True(posted.Succeeded, string.Join("; ", posted.Errors ?? []));
        Assert.Equal(200, (await db.OpenItems.SingleAsync()).OriginalAmount);
        Assert.Equal(2, (await db.StockBalances.SingleAsync()).OnHandQuantity);
        Assert.Empty(db.PurchaseRequests);
    }

    [Fact]
    public async Task Direct_po_retry_returns_original_but_changed_payload_is_rejected()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db);
        seed.User.IsBuiltinAdmin = true;
        await db.SaveChangesAsync();
        var command = DirectCommand(seed);
        var service = Service(db);
        var first = await service.CreateDirectPurchaseOrderAsync(command, Principal(seed.User));
        var retry = await service.CreateDirectPurchaseOrderAsync(command, Principal(seed.User));
        Assert.True(first.Succeeded, string.Join("; ", first.Errors ?? []));
        Assert.True(retry.Succeeded);
        Assert.Equal(first.Id, retry.Id);
        var changed = await service.CreateDirectPurchaseOrderAsync(command with { FreightAmount = 1 }, Principal(seed.User));
        Assert.False(changed.Succeeded);
        Assert.Single(db.PurchaseOrders);
        Assert.Single(db.PurchaseOrderLines);
    }

    [Fact]
    public async Task Direct_po_rejects_blocked_supplier_without_creating_documents()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db);
        seed.User.IsBuiltinAdmin = true;
        seed.Supplier.IsBlacklisted = true;
        await db.SaveChangesAsync();
        var result = await Service(db).CreateDirectPurchaseOrderAsync(DirectCommand(seed), Principal(seed.User));
        Assert.False(result.Succeeded);
        Assert.Contains("blocked", string.Join("; ", result.Errors ?? []));
        Assert.Empty(db.PurchaseOrders);
        Assert.Empty(db.PurchaseOrderLines);
    }

    [Fact]
    public async Task Direct_po_rejects_out_of_scope_branch_even_with_create_permission()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db);
        var result = await Service(db).CreateDirectPurchaseOrderAsync(DirectCommand(seed), Principal(seed.User));
        Assert.False(result.Succeeded);
        Assert.Contains("scope", string.Join("; ", result.Errors ?? []));
        Assert.Empty(db.PurchaseOrders);
    }

    [Fact]
    public async Task Direct_po_validates_all_lines_before_saving()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db);
        seed.User.IsBuiltinAdmin = true;
        await db.SaveChangesAsync();
        var command = DirectCommand(seed) with { Lines = [new(seed.Product.Id, 2, 100, 0, 0), new(seed.Product.Id, 1, 100, 101, 0)] };
        var result = await Service(db).CreateDirectPurchaseOrderAsync(command, Principal(seed.User));
        Assert.False(result.Succeeded);
        Assert.Empty(db.PurchaseOrders);
        Assert.Empty(db.PurchaseOrderLines);
        Assert.Empty(db.PurchaseRequestLines);
    }

    [Fact]
    public async Task Direct_po_empty_draft_adds_lines_with_version_checks_and_recalculates_totals()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db);seed.User.IsBuiltinAdmin = true;await db.SaveChangesAsync();
        var service = Service(db);var user = Principal(seed.User);
        var created = await service.CreateDirectPurchaseOrderAsync(DirectCommand(seed) with { Lines = [], FreightAmount = 10 }, user);
        Assert.True(created.Succeeded, string.Join("; ", created.Errors ?? []));
        var order = await db.PurchaseOrders.SingleAsync();
        Assert.Empty(db.PurchaseOrderLines);Assert.Equal(10m, order.TotalAmount);
        Assert.False((await service.ApprovePurchaseOrderAsync(order.Id, order.Version, user)).Succeeded);
        var version = order.Version;
        var added = await service.AddDirectPurchaseOrderLineAsync(new(order.Id, version, new(seed.Product.Id, 2, 100, 10, 20)), user);
        Assert.True(added.Succeeded, string.Join("; ", added.Errors ?? []));
        Assert.Equal(190m, order.SubtotalAmount);Assert.Equal(10m, order.DiscountAmount);
        Assert.Equal(20m, order.TaxAmount);Assert.Equal(220m, order.TotalAmount);
        Assert.False((await service.AddDirectPurchaseOrderLineAsync(new(order.Id, version, new(seed.Product.Id, 1, 100, 0, 0)), user)).Succeeded);
        Assert.Single(db.PurchaseOrderLines);
        var second = await service.AddDirectPurchaseOrderLineAsync(new(order.Id, order.Version, new(seed.Product.Id, 1, 50, 0, 0)), user);
        Assert.True(second.Succeeded, string.Join("; ", second.Errors ?? []));
        Assert.Equal(270m, order.TotalAmount);Assert.Equal(new[] { 1, 2 }, await db.PurchaseOrderLines.OrderBy(x => x.LineNumber).Select(x => x.LineNumber).ToArrayAsync());
        Assert.True((await service.ApprovePurchaseOrderAsync(order.Id, order.Version, user)).Succeeded);
        Assert.False((await service.AddDirectPurchaseOrderLineAsync(new(order.Id, order.Version, new(seed.Product.Id, 1, 50, 0, 0)), user)).Succeeded);
        Assert.Empty(db.PurchaseRequests);Assert.Empty(db.StockLedgerEntries);
    }

    [Fact]
    public async Task Direct_po_add_line_rejects_invalid_amounts_and_sourced_documents()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db);seed.User.IsBuiltinAdmin = true;await db.SaveChangesAsync();
        var service = Service(db);var user = Principal(seed.User);
        Assert.True((await service.CreateDirectPurchaseOrderAsync(DirectCommand(seed) with { Lines = [] }, user)).Succeeded);
        var order = await db.PurchaseOrders.SingleAsync();
        Assert.False((await service.AddDirectPurchaseOrderLineAsync(new(order.Id, order.Version, new(seed.Product.Id, 1, 50, 51, 0)), user)).Succeeded);
        Assert.Empty(db.PurchaseOrderLines);Assert.Equal(0m, order.TotalAmount);
        order.CustomData = "{}";await db.SaveChangesAsync();
        Assert.False((await service.AddDirectPurchaseOrderLineAsync(new(order.Id, order.Version, new(seed.Product.Id, 1, 50, 0, 0)), user)).Succeeded);
        Assert.Empty(db.PurchaseOrderLines);
    }

    private static CreateDirectPurchaseOrderCommand DirectCommand(SeedState seed) => new(
        seed.Supplier.Id, seed.Branch.Id, seed.Department.Id, seed.Warehouse.Id, seed.Currency.Id, seed.PaymentTerm.Id,
        DateOnly.FromDateTime(DateTime.Today), DateOnly.FromDateTime(DateTime.Today.AddDays(7)), 1, 0, "Direct PO", "direct-po-test",
        [new(seed.Product.Id, 2, 100, 0, 0)]);
}
