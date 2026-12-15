using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Finance;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;
using SOPMODEL.Entities.Distribution;
using SOPMODEL.Entities.Finance;

namespace SOPDB.Finance;

public sealed class PartnerAdvanceService(ApplicationDbContext db, IPermissionChecker permissions, TransactionNumberService numbers, AuditService audit) : IPartnerAdvanceService
{
    public async Task<PaymentResult> ApplyAsync(Guid creditOpenItemId, long creditVersion, Guid targetOpenItemId, DateOnly date, decimal amount, string? note, ClaimsPrincipal user, CancellationToken token = default)
    {
        if (!await permissions.HasPermissionAsync(user, PermissionResources.Payment, PermissionActions.Post)) return Fail("Akses pemakaian titipan tidak diberikan.");
        using var scope = new RecordCommandScope(db, PermissionResources.Payment, PermissionActions.Post);
        var credit = await db.OpenItems.SingleOrDefaultAsync(x => x.Id == creditOpenItemId && x.SourceType == "PaymentAdvance", token);
        var target = await db.OpenItems.SingleOrDefaultAsync(x => x.Id == targetOpenItemId, token);
        if (credit is null || credit.Version != creditVersion || credit.ItemType is not OpenItemTypes.CustomerAdvance and not OpenItemTypes.SupplierAdvance || credit.Status is OpenItemStatuses.Cancelled or OpenItemStatuses.OnHold) return Fail("Titipan atau versi tidak valid.");
        var deferred = await db.OperationalAccountMappings.AnyAsync(token);
        if (!await db.Payments.IgnoreQueryFilters().AnyAsync(x => x.Id == credit.SourceId && (x.Status == PaymentStatuses.Posted || x.Status == PaymentStatuses.Approved && !deferred && !db.PaymentMethods.Any(m => m.Id == x.PaymentMethodId && m.RequiresInstrument) && !db.PaymentInstruments.Any(i => i.PaymentId == x.Id && i.Status != PaymentInstrumentStatuses.Cancelled)), token)) return Fail("Pembayaran sumber titipan belum efektif.");
        if (target is null || target.Id == credit.Id || target.BranchId != credit.BranchId || target.BusinessPartnerId != credit.BusinessPartnerId || target.CurrencyId != credit.CurrencyId || target.ItemType != (credit.ItemType == OpenItemTypes.CustomerAdvance ? OpenItemTypes.Receivable : OpenItemTypes.Payable) || target.Status is OpenItemStatuses.Cancelled or OpenItemStatuses.OnHold) return Fail("Tagihan harus sesuai pihak, cabang dan mata uang titipan.");
        if (!await RecordScopeGuard.AllowsAsync(db, user, PermissionResources.Payment, PermissionActions.Post, credit.BranchId, token: token)) return Fail("Scope cabang titipan tidak diberikan.");
        if (date < credit.DocumentDate || date < target.DocumentDate || amount <= 0 || decimal.Round(amount, 4) != amount || note?.Length > 500) return Fail("Tanggal, jumlah atau catatan pemakaian titipan tidak valid.");
        if (amount + await ReservedAsync(credit.Id, token) > credit.OutstandingAmount || amount + await ReservedAsync(target.Id, token) > target.OutstandingAmount) return Fail("Pemakaian melebihi sisa titipan/tagihan yang belum dialokasikan.");
        var application = new AdvanceApplication { Number = await numbers.NextAsync("ADVANCE_APPLICATION", "USE", 6), CreditOpenItemId = credit.Id, TargetOpenItemId = target.Id, ApplicationDate = date, Amount = amount, Note = note?.Trim(), CreatedBy = Actor(user) };
        db.AdvanceApplications.Add(application);
        Settle(credit, amount); Settle(target, amount);
        Event(credit, application, date, amount, user); Event(target, application, date, amount, user);
        await audit.WriteAsync(user, "APPLY_ADVANCE", PermissionResources.Payment, application.Id.ToString(), "memakai titipan " + application.Number, after: new { application.Number, application.CreditOpenItemId, application.TargetOpenItemId, application.Amount }, cancellationToken: token);
        return PaymentResult.Success(credit.Id, application.Number);
    }

    public async Task<PaymentResult> CancelAsync(Guid applicationId, long version, string reason, ClaimsPrincipal user, CancellationToken token = default)
    {
        if (!await permissions.HasPermissionAsync(user, PermissionResources.Payment, PermissionActions.Cancel)) return Fail("Akses pembatalan pemakaian titipan tidak diberikan.");
        using var scope = new RecordCommandScope(db, PermissionResources.Payment, PermissionActions.Cancel);
        var application = await db.AdvanceApplications.SingleOrDefaultAsync(x => x.Id == applicationId, token);
        if (application is null || application.Version != version || application.Status != "Posted" || string.IsNullOrWhiteSpace(reason) || reason.Length > 500) return Fail("Pemakaian, versi atau alasan tidak valid.");
        var credit = await db.OpenItems.SingleOrDefaultAsync(x => x.Id == application.CreditOpenItemId, token);
        var target = await db.OpenItems.SingleOrDefaultAsync(x => x.Id == application.TargetOpenItemId, token);
        if (credit is null || target is null || credit.NonCashSettledAmount < application.Amount || target.NonCashSettledAmount < application.Amount) return Fail("Saldo titipan/tagihan tidak konsisten atau tidak dapat diakses.");
        if (!await RecordScopeGuard.AllowsAsync(db, user, PermissionResources.Payment, PermissionActions.Cancel, credit.BranchId, token: token)) return Fail("Scope pembatalan cabang tidak diberikan.");
        var date = await BusinessDateClock.TodayAsync(db, credit.BranchId, token); if (date < application.ApplicationDate) date = application.ApplicationDate;
        Settle(credit, -application.Amount); Settle(target, -application.Amount);
        Event(credit, application, date, -application.Amount, user); Event(target, application, date, -application.Amount, user);
        application.Status = "Cancelled"; application.CancelledAt = DateTime.UtcNow; application.CancellationDate = date; application.CancelledBy = Actor(user); application.CancellationReason = reason.Trim(); application.Version++;
        await audit.WriteAsync(user, "CANCEL_ADVANCE_APPLICATION", PermissionResources.Payment, application.Id.ToString(), "membatalkan pemakaian titipan " + application.Number, after: new { application.Number, application.Amount, Reason = reason }, cancellationToken: token);
        return PaymentResult.Success(credit.Id, application.Number);
    }

    private async Task<decimal> ReservedAsync(Guid itemId, CancellationToken token)
    {
        var deferred = await db.OperationalAccountMappings.AnyAsync(token);
        return await (from allocation in db.PaymentAllocations join payment in db.Payments.IgnoreQueryFilters() on allocation.PaymentId equals payment.Id
            where allocation.OpenItemId == itemId && (payment.Status == PaymentStatuses.Draft || payment.Status == PaymentStatuses.PendingApproval || payment.Status == PaymentStatuses.Approved && (deferred || db.PaymentMethods.Any(m => m.Id == payment.PaymentMethodId && m.RequiresInstrument) || db.PaymentInstruments.Any(i => i.PaymentId == payment.Id && i.Status != PaymentInstrumentStatuses.Cancelled)))
            select allocation.Amount + allocation.DiscountAmount + allocation.WriteOffAmount).SumAsync(token);
    }
    private static void Settle(OpenItem item, decimal amount) { item.NonCashSettledAmount += amount; item.SettledAmount += amount; item.Status = item.OutstandingAmount == 0 ? OpenItemStatuses.Settled : item.SettledAmount == 0 ? OpenItemStatuses.Open : OpenItemStatuses.PartiallySettled; item.Version++; item.UpdatedAt = DateTime.UtcNow; }
    private void Event(OpenItem item, AdvanceApplication application, DateOnly date, decimal amount, ClaimsPrincipal user) => db.OpenItemSettlementEvents.Add(new OpenItemSettlementEvent { OpenItemId = item.Id, SourceType = "AdvanceApplication", SourceId = application.Id, SourceNumber = application.Number, EffectiveDate = date, Amount = amount, CreatedBy = Actor(user) });
    private static Guid Actor(ClaimsPrincipal user) => Guid.Parse(user.FindFirstValue(ClaimTypes.NameIdentifier)!);
    private static PaymentResult Fail(string error) => PaymentResult.Failure(error);
}
