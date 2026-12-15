using Microsoft.EntityFrameworkCore;
using SOPDB.Persistence;
using SOPMODEL.Entities.Finance;

namespace SOPDB.Sales;

public sealed record CustomerCreditCheck(bool Allowed, string? Error, decimal Limit, decimal ExposureBefore, decimal ExposureAfter);

public sealed class CustomerCreditService(ApplicationDbContext db)
{
    public async Task<CustomerCreditCheck> CheckAsync(Guid customerId, Guid currencyId, decimal newAmount, CancellationToken token = default)
    {
        var customer = await db.BusinessPartners.AsNoTracking().SingleOrDefaultAsync(x => x.Id == customerId, token);
        if (customer is null || !customer.IsActive || customer.PartnerType is not "Customer" and not "Both") return Deny("Customer tidak aktif atau tidak valid.");
        if (customer.IsBlacklisted) return Deny("Customer diblokir: " + customer.BlacklistReason);
        if (newAmount < 0) return Deny("Nilai transaksi tidak valid.");
        var openItems = db.OpenItems.IgnoreQueryFilters().AsNoTracking().Where(x => x.BusinessPartnerId == customerId && x.ItemType == OpenItemTypes.Receivable && x.Status != OpenItemStatuses.Cancelled);
        if (customer.BlockOverdue)
        {
            var timezone = await db.Companies.AsNoTracking().Where(x => !x.IsDeleted).Select(x => x.Timezone).FirstOrDefaultAsync(token);
            var now = DateTime.UtcNow;
            if (!string.IsNullOrWhiteSpace(timezone))
            {
                try { now = TimeZoneInfo.ConvertTimeFromUtc(now, TimeZoneInfo.FindSystemTimeZoneById(timezone)); }
                catch (Exception ex) when (ex is TimeZoneNotFoundException or InvalidTimeZoneException) { return Deny("Zona waktu company tidak valid."); }
            }
            var today = DateOnly.FromDateTime(now);
            if (await openItems.AnyAsync(x => x.DueDate < today && x.OriginalAmount > x.SettledAmount, token)) return Deny("Customer memiliki piutang lewat jatuh tempo.");
        }
        if (customer.EnforceCreditLimit && customer.CreditLimitCurrencyId != currencyId) return Deny("Mata uang transaksi berbeda dari mata uang plafon customer.");
        var exposure = await openItems.Where(x => x.CurrencyId == currencyId).SumAsync(x => x.OriginalAmount - x.SettledAmount, token);
        var after = exposure + newAmount;
        return customer.EnforceCreditLimit && after > customer.CreditLimit
            ? new(false, "Transaksi melampaui sisa plafon customer.", customer.CreditLimit, exposure, after)
            : new(true, null, customer.CreditLimit, exposure, after);
    }
    private static CustomerCreditCheck Deny(string reason) => new(false, reason, 0, 0, 0);
}
