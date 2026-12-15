using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.RazorPages;
using SOPAPPLICATION.Inventory;
using SOPAPPLICATION.Purchasing;
using SOPDB.Purchasing;
using SOPDB.Persistence;
using SOPDB.Services;
using SOPMODEL.Entities.Finance;
using SOPMODEL.Entities.MasterData;
using SOPMODEL.Entities.Purchasing;

namespace SOP.Tests;

public sealed partial class PurchasingServiceTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Supplier_price_refund_offsets_invoice_without_moving_or_revaluing_stock(bool serialTracked)
    {
        await using var db = CreateDatabase();
        try
        {
            var seed = await SeedAsync(db);
            seed.User.IsBuiltinAdmin = true;
            if (serialTracked) seed.Product.TrackingType = "Serial";
            await db.SaveChangesAsync();
            var user = Principal(seed.User);
            var purchasing = Service(db);
            const decimal oldPrice = 10_000_000m;
            var purchase = DirectCommand(seed) with { Lines = [new(seed.Product.Id, 10, oldPrice, 0, 0)] };
            var date = purchase.OrderDate;
            Assert.True((await purchasing.CreateDirectPurchaseOrderAsync(purchase, user)).Succeeded);
            var order = await db.PurchaseOrders.SingleAsync();
            var line = await db.PurchaseOrderLines.SingleAsync();
            Assert.True((await purchasing.ApprovePurchaseOrderAsync(order.Id, order.Version, user)).Succeeded);
            var receivedUnits = serialTracked
                ? Enumerable.Range(1, 10).Select(n => new ReceivedSerialUnit($"REF-UNIT-{n:00}", null, null, null, null, null)).ToArray()
                : [];
            Assert.True((await purchasing.CreatePurchaseReceiptAsync(new(order.Id, PurchaseReceiptTypes.Goods,
                date, null, "refund-receipt", [new(line.Id, 10, 10, 0, oldPrice, null, null, SerialUnits: receivedUnits)]), user)).Succeeded);
            var receiptLine = await db.PurchaseReceiptLines.SingleAsync();
            var stockUnits = await db.StockLotSerials.OrderBy(x => x.Number).ToListAsync();
            Assert.True((await purchasing.CreateSupplierInvoiceAsync(new(order.Id, "REFUND-INVOICE", date,
                date.AddDays(30), 0, null, "refund-invoice",
                [new(line.Id, receiptLine.Id, 10, oldPrice, 0, null, stockUnits.Select(x => x.Id).ToArray())]), user)).Succeeded);
            var invoice = await db.SupplierInvoices.SingleAsync();
            Assert.True((await purchasing.ApproveSupplierInvoiceAsync(invoice.Id, invoice.Version, user)).Succeeded);
            var payable = await db.OpenItems.SingleAsync();

            var balance = await db.StockBalances.SingleAsync();
            balance.OnHandQuantity = 4;
            balance.Version++;
            if (serialTracked)
            {
                foreach (var unit in stockUnits.Take(6))
                {
                    unit.Status = "Sold";
                    unit.Quantity = 0;
                    unit.Version++;
                }
            }
            else
            {
                var movement = await db.StockLedgerEntries.SingleAsync();
                db.InventoryCostLayers.Add(new InventoryCostLayer
                {
                    ProductId = seed.Product.Id, WarehouseId = seed.Warehouse.Id, SourceLedgerId = movement.Id,
                    SourceKey = "receipt:" + movement.Id.ToString("N"), ReceivedQuantity = 10, RemainingQuantity = 4, UnitCost = oldPrice
                });
            }
            var liability = new FinanceAccountType
            {
                Code = "REF-LIA", Name = "Liabilities", SystemType = FinanceAccountSystemTypes.Liability, NormalBalance = "Credit",
                CreatedBy = seed.User.Id, UpdatedBy = seed.User.Id
            };
            var revenue = new FinanceAccountType
            {
                Code = "REF-REV", Name = "Revenue", SystemType = FinanceAccountSystemTypes.Revenue, NormalBalance = "Credit",
                CreatedBy = seed.User.Id, UpdatedBy = seed.User.Id
            };
            db.AddRange(liability, revenue);
            FinanceAccount Account(FinanceAccountType type, string key)
            {
                var subtype = new FinanceAccountSubtype
                {
                    Code = key, Name = key, AccountTypeId = type.Id, SystemBehaviorKey = key,
                    CreatedBy = seed.User.Id, UpdatedBy = seed.User.Id
                };
                var account = new FinanceAccount
                {
                    Code = key, AccountNumber = key, Name = key, SystemAccountKey = key, AccountTypeId = type.Id,
                    AccountSubtypeId = subtype.Id, NormalBalance = "Credit", IsPostable = true, Status = FinanceAccountStatuses.Active,
                    CreatedBy = seed.User.Id, UpdatedBy = seed.User.Id
                };
                db.AddRange(subtype, account);
                return account;
            }
            var ap = Account(liability, "AP");
            var refundAccount = Account(revenue, "SUPPLIER_REFUND");
            db.OperationalAccountMappings.Add(new OperationalAccountMapping { Role = "AP", FinanceAccountId = ap.Id });
            var year = new FiscalYear
            {
                Code = "REF-FY", Name = "Refund test year", StartDate = new(date.Year, 1, 1), EndDate = new(date.Year, 12, 31),
                Status = "Open", CreatedBy = seed.User.Id, UpdatedBy = seed.User.Id
            };
            db.AddRange(year, new FiscalPeriod
            {
                FiscalYearId = year.Id, PeriodNo = 1, Name = "Refund test period", StartDate = year.StartDate, EndDate = year.EndDate,
                Status = FiscalPeriodStatuses.Open, CreatedBy = seed.User.Id, UpdatedBy = seed.User.Id
            });
            await db.SaveChangesAsync();
            await db.ConfigureRecordScopeAsync(user);

            var service = DomainIntegrationEventAssertions.Atomic<ISupplierRefundService>(db,
                new SupplierRefundService(db, new AllowAllPermissionChecker(), new TransactionNumberService(db), new AuditService(db)));
            var supplierSource = Assert.Single(await service.GetSourcesAsync(user, supplierId: seed.Supplier.Id));
            var itemSource = Assert.Single(await service.GetSourcesAsync(user, productId: seed.Product.Id));
            Assert.Equal(supplierSource, itemSource);
            Assert.Equal(4m, itemSource.EligibleQuantity);
            Assert.Equal(oldPrice, itemSource.OriginalUnitPrice);

            var command = new CreateSupplierRefundCommand(Guid.NewGuid(), receiptLine.Id, date, 4, 9_000_000, null, null);
            Assert.False((await service.CreateAsync(command with { Quantity = 5 }, user)).Succeeded);
            Assert.False((await service.CreateAsync(command with { NewUnitPrice = oldPrice }, user)).Succeeded);
            var created = await service.CreateAsync(command, user);
            Assert.True(created.Succeeded, string.Join("; ", created.Errors ?? []));
            var overview = await LoadPurchaseOrderOverviewAsync(db, purchasing, user, order.Id);
            var gr = Assert.Single(overview.Relations.Single(x => x.Key == "receipt").Items);
            Assert.Equal(receiptLine.PurchaseReceiptId, gr.Id);
            var refundLink = Assert.Single(overview.Relations.Single(x => x.Key == "supplier-refund").Items);
            Assert.Equal(created.Id, refundLink.Id);
            Assert.Equal(gr.Code, refundLink.Type);
            Assert.Equal(serialTracked, overview.ShowReceivedSerials);
            Assert.Equal(stockUnits.Select(x => x.Number), overview.ReceivedSerials[line.Id].Select(x => x.Number));
            Assert.All(overview.ReceivedSerials[line.Id], serial => Assert.Equal(gr.Id, serial.ReceiptId));
            var receiptOverview = await LoadPurchasingOverviewAsync(db, purchasing, user, gr.Id, "receipt");
            var receiptItem = Assert.Single(receiptOverview.Relations.Single(x => x.Key == "line").Items);
            Assert.Equal(receiptLine.Id, receiptItem.Id);
            Assert.Equal(10m, receiptItem.AcceptedQuantity);
            Assert.Equal(stockUnits.Select(x => x.Number), receiptOverview.ReceivedSerials[receiptItem.Id].Select(x => x.Number));
            Assert.Equal(invoice.Id, Assert.Single(receiptOverview.Relations.Single(x => x.Key == "invoice").Items).Id);
            Assert.Equal(created.Id, Assert.Single(receiptOverview.Relations.Single(x => x.Key == "supplier-refund").Items).Id);
            Assert.Equal(created.Id, (await service.CreateAsync(command, user)).Id);
            Assert.False((await service.CreateAsync(command with { RequestId = Guid.NewGuid() }, user)).Succeeded);
            var refund = await db.SupplierRefunds.SingleAsync();
            Assert.Equal(4_000_000m, refund.TotalAmount);
            Assert.Equal(seed.Branch.Id, refund.BranchId);
            Assert.Equal(seed.Branch.CompanyId, refund.CompanyId);
            Assert.Equal(100_000_000m, payable.OutstandingAmount);
            Assert.Empty(db.JournalEntries);

            var apply = new ApplySupplierRefundCommand(Guid.NewGuid(), created.Id!.Value, payable.Id, date, 1_500_000m);
            Assert.False((await service.ApplyAsync(apply with { Amount = 4_000_001m }, user)).Succeeded);
            if (db.Database.IsRelational())
            {
                Assert.False((await service.ApplyAsync(apply with { Date = date.AddYears(1) }, user)).Succeeded);
                Assert.Empty(db.SupplierRefundOffsets);
                Assert.Empty(db.OpenItemSettlementEvents);
                Assert.Equal(100_000_000m, (await db.OpenItems.SingleAsync()).OutstandingAmount);
            }
            var applied = await service.ApplyAsync(apply, user);
            Assert.True(applied.Succeeded, string.Join("; ", applied.Errors ?? []));
            Assert.True((await service.ApplyAsync(apply, user)).Succeeded);
            Assert.Equal(98_500_000m, (await db.OpenItems.SingleAsync()).OutstandingAmount);
            var offset = await db.SupplierRefundOffsets.SingleAsync();
            Assert.Equal(refund.BranchId, offset.BranchId);
            Assert.Equal(refund.CompanyId, offset.CompanyId);
            var settlement = await db.OpenItemSettlementEvents.SingleAsync();
            Assert.Equal(apply.Amount, settlement.Amount);
            var journal = await db.JournalEntries.SingleAsync();
            Assert.Equal(apply.Amount, journal.TotalDebit);
            Assert.Equal(apply.Amount, journal.TotalCredit);
            Assert.Equal(apply.Amount, (await db.JournalEntryLines.SingleAsync(x => x.FinanceAccountId == ap.Id)).BaseDebitAmount);
            Assert.Equal(apply.Amount, (await db.JournalEntryLines.SingleAsync(x => x.FinanceAccountId == refundAccount.Id)).BaseCreditAmount);
            Assert.Equal(4m, (await db.StockBalances.SingleAsync()).OnHandQuantity);
            Assert.Equal(serialTracked ? 10 : 1, await db.StockLedgerEntries.CountAsync());
            if (serialTracked)
            {
                Assert.Equal(4, await db.StockLotSerials.CountAsync(x => x.Quantity == 1 && x.UnitCost == oldPrice));
            }
            else
            {
                var layer = await db.InventoryCostLayers.SingleAsync();
                Assert.Equal(4m, layer.RemainingQuantity);
                Assert.Equal(oldPrice, layer.UnitCost);
            }
        }
        finally
        {
            if (db.Database.IsRelational()) await db.Database.EnsureDeletedAsync();
        }
    }
    private static async Task<SOP.Pages.Purchasing.OverviewModel> LoadPurchaseOrderOverviewAsync(
        ApplicationDbContext db, IPurchasingService purchasing, System.Security.Claims.ClaimsPrincipal user, Guid orderId)
        => await LoadPurchasingOverviewAsync(db, purchasing, user, orderId, "order");

    private static async Task<SOP.Pages.Purchasing.OverviewModel> LoadPurchasingOverviewAsync(
        ApplicationDbContext db, IPurchasingService purchasing, System.Security.Claims.ClaimsPrincipal user, Guid id, string type)
    {
        var page = new SOP.Pages.Purchasing.OverviewModel(db, new AllowAllPermissionChecker(), purchasing,
            null!, new UiPreferenceService(db))
        {
            Type = type,
            PageContext = new PageContext { HttpContext = new DefaultHttpContext { User = user } }
        };
        Assert.IsType<PageResult>(await page.OnGetAsync(id));
        return page;
    }
}
