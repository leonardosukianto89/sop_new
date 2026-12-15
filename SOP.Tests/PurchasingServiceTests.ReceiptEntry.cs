using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using SOP.Pages.Purchasing;
using SOPAPPLICATION.Inventory;

namespace SOP.Tests;

public sealed partial class PurchasingServiceTests
{
    [Fact]
    public async Task Receipt_entry_selects_supplier_and_po_then_posts_only_the_lines_added()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db);
        seed.User.IsBuiltinAdmin = true;
        seed.Product.TrackingType = "Serial";
        await db.SaveChangesAsync();
        var purchasing = Service(db);
        var user = Principal(seed.User);
        var command = DirectCommand(seed) with { Lines = [new(seed.Product.Id, 2, 100, 0, 0), new(seed.Product.Id, 3, 100, 0, 0)] };
        var created = await purchasing.CreateDirectPurchaseOrderAsync(command, user);
        Assert.True(created.Succeeded, string.Join("; ", created.Errors ?? []));
        var order = await db.PurchaseOrders.SingleAsync();
        Assert.True((await purchasing.ApprovePurchaseOrderAsync(order.Id, order.Version, user)).Succeeded);
        var sourceLines = await db.PurchaseOrderLines.OrderBy(x => x.LineNumber).ToListAsync();
        CreateReceiptModel Page() => new(db, new AllowAllPermissionChecker(), purchasing)
        {
            PageContext = new PageContext { HttpContext = new DefaultHttpContext { User = user } }
        };

        var source = Page();
        Assert.IsType<PageResult>(await source.OnGetAsync());
        Assert.Equal(seed.Supplier.Id, Assert.Single(source.Suppliers).Id);
        Assert.Empty(source.Orders);
        source.SupplierId = seed.Supplier.Id;
        Assert.IsType<PageResult>(await source.OnGetAsync());
        Assert.Equal(order.Id, Assert.Single(source.Orders).Id);

        var entry = Page();
        entry.PurchaseOrderId = order.Id;
        entry.SupplierId = Guid.NewGuid();
        Assert.IsType<NotFoundResult>(await entry.OnGetAsync());
        entry.SupplierId = seed.Supplier.Id;
        Assert.IsType<PageResult>(await entry.OnGetAsync());
        Assert.Equal(2, entry.AvailableLines.Count);
        Assert.Empty(entry.Input.Lines);

        Assert.IsType<PageResult>(await entry.OnPostAddLineAsync(Guid.NewGuid()));
        Assert.Empty(entry.Input.Lines);
        entry.ModelState.Clear();
        Assert.IsType<PageResult>(await entry.OnPostAddLineAsync(sourceLines[0].Id));
        var added = Assert.Single(entry.Input.Lines);
        added.ReceivedQuantity = 1;
        added.AcceptedQuantity = 1;
        Assert.IsType<PageResult>(await entry.OnPostAddLineAsync(sourceLines[0].Id));
        Assert.Single(entry.Input.Lines);
        entry.ModelState.Clear();
        Assert.IsType<PageResult>(await entry.OnPostAddLineAsync(sourceLines[1].Id));
        Assert.Empty(entry.AvailableLines);
        Assert.IsType<PageResult>(await entry.OnPostRemoveLineAsync(sourceLines[1].Id));
        Assert.Equal(1m, Assert.Single(entry.Input.Lines).AcceptedQuantity);
        Assert.Empty(db.PurchaseReceipts);
        Assert.Empty(db.StockLedgerEntries);

        foreach (var invalidSerial in new[] { "A1", new string('X', 51) })
        {
            added.SerialText = invalidSerial;
            Assert.IsType<PageResult>(await entry.OnPostPostReceiptAsync());
            Assert.False(entry.ModelState.IsValid);
            Assert.Empty(db.PurchaseReceipts);
            entry.ModelState.Clear();
        }

        var longSerial = new string('Z', 47) + "#/9";
        added.ReceivedQuantity = 2;
        added.AcceptedQuantity = 2;
        added.SerialText = "A;1\n" + longSerial;
        var posted = Assert.IsType<RedirectToPageResult>(await entry.OnPostPostReceiptAsync());
        Assert.Equal("relation-line", posted.Fragment);
        var receiptLine = await db.PurchaseReceiptLines.SingleAsync();
        Assert.Equal(sourceLines[0].Id, receiptLine.PurchaseOrderLineId);
        Assert.Equal(2m, receiptLine.AcceptedQuantity);
        Assert.Equal(2m, (await db.StockBalances.SingleAsync()).OnHandQuantity);
        Assert.Equal(new[] { "A;1", longSerial }, await db.StockLotSerials.OrderBy(x => x.Number).Select(x => x.Number).ToArrayAsync());
        Assert.All(db.StockSerialIdentifiers, identifier => Assert.Equal("Serial", identifier.IdentifierType));
    }

    [Fact]
    public void Receipt_serial_input_keeps_numeric_serials_and_explicit_imei_distinct()
    {
        const string number = "123456789012345";
        Assert.Equal(number, Assert.Single(SerialUnitText.Parse(number, SerialEntryFormat.SerialNumber)).SerialNumber);
        Assert.Equal(number, Assert.Single(SerialUnitText.Parse(number, SerialEntryFormat.Imei)).Imei1);
        var unit = Assert.Single(SerialUnitText.Parse("SN;#9\t" + number, SerialEntryFormat.UnitDetails));
        Assert.Equal("SN;#9", unit.SerialNumber);
        Assert.Equal(number, unit.Imei1);
    }
}
