using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Finance;
using SOPDB.Finance;
using SOPDB.Services;
using SOPMODEL.Entities.Distribution;
using SOPMODEL.Entities.Finance;
using SOPMODEL.Entities.Core;

namespace SOP.Tests;

public sealed partial class PaymentServiceTests
{
    [Fact]
    public async Task Return_offset_survives_cancellation_of_an_approved_payment_reservation()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db);
        seed.User.IsBuiltinAdmin = true;
        var user = Principal(seed.User);
        var warehouse = new Warehouse { BranchId = seed.Branch.Id, Code = "WH-RETURN-OFFSET", Name = "Return offset fixture", IsActive = true };
        db.Warehouses.Add(warehouse);
        var credit = new OpenItem { Number = "RC001", ItemType = OpenItemTypes.CreditNote, BranchId = seed.Branch.Id, BusinessPartnerId = seed.Partner.Id, CurrencyId = seed.Currency.Id, OriginalAmount = 20, DocumentDate = new(2026, 7, 2), DueDate = new(2026, 7, 2) };
        var document = new TradeReturn { Number = "SR001", Direction = "Sales", Status = "Posted", BranchId = seed.Branch.Id, WarehouseId = warehouse.Id, BusinessPartnerId = seed.Partner.Id, CurrencyId = seed.Currency.Id, ReturnDate = new(2026, 7, 2), TotalAmount = 20, CreditOpenItemId = credit.Id, Reason = "Test" };
        db.OpenItems.Add(credit); db.TradeReturns.Add(document); await db.SaveChangesAsync();
        var returns = new TradeReturnService(db, new AllowAllPermissionChecker(), new TransactionNumberService(db), new AuditService(db));
        var offset = await returns.OffsetAsync(document.Id, document.Version, seed.OpenItem.Id, new(2026, 7, 3), 20, null, user);
        Assert.True(offset.Succeeded, string.Join(";", offset.Errors ?? []));
        Assert.Equal(80, seed.OpenItem.OutstandingAmount);
        Assert.Equal(0, credit.OutstandingAmount);
        Assert.False((await returns.OffsetAsync(document.Id, document.Version, seed.OpenItem.Id, new(2026, 7, 3), 1, null, user)).Succeeded);
        var payments = Service(db);
        var created = await payments.CreateAsync(new(PaymentDirections.Inbound, seed.Branch.Id, seed.Partner.Id, seed.Currency.Id, seed.Method.Id, seed.CashAccount.Id, null, new(2026, 7, 4), new(2026, 7, 4), 80, 1, null, null, null), user);
        Assert.True(created.Succeeded);
        var payment = await db.Payments.SingleAsync();
        Assert.True((await payments.AddAllocationAsync(new(payment.Id, seed.OpenItem.Id, 80, 0, 0, 0, 1, null), user)).Succeeded);
        Assert.True((await payments.SubmitAsync(payment.Id, payment.Version, user)).Succeeded);
        Assert.True((await payments.ApproveAsync(payment.Id, payment.Version, user)).Succeeded);
        Assert.Equal(20, seed.OpenItem.SettledAmount);
        Assert.True((await payments.CancelAsync(payment.Id, payment.Version, user)).Succeeded);
        Assert.Equal(20, seed.OpenItem.SettledAmount);
        var savedOffset = await db.ReturnOffsets.SingleAsync();
        Assert.True((await returns.CancelOffsetAsync(savedOffset.Id, savedOffset.Version, "Test cancellation", user)).Succeeded);
        Assert.Equal(0, seed.OpenItem.SettledAmount);
        Assert.Equal(20, credit.OutstandingAmount);
        Assert.Equal("Cancelled", savedOffset.Status);
    }
}
