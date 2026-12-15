using Microsoft.EntityFrameworkCore;
using SOPDB.Persistence;
using SOPMODEL.Entities.MasterData;

namespace SOPDB.Finance;

/// <summary>Cash eligibility comes from the configured CASH asset subtype, never the account's name or number.</summary>
public static class CashBankAccountPolicy
{
    public const string InvalidAccount = "Cash/Bank Account harus akun aset kas/bank aktif dan postable, bukan control account, dengan currency yang sesuai Payment.";

    public static IQueryable<FinanceAccount> Eligible(ApplicationDbContext db, Guid? currencyId = null) =>
        db.FinanceAccounts.AsNoTracking().Where(account =>
            !account.IsDeleted && account.Status == FinanceAccountStatuses.Active &&
            account.IsPostable && !account.IsControlAccount &&
            (account.SystemAccountKey == null || account.SystemAccountKey == "" || account.SystemAccountKey == "CASH") &&
            (!currencyId.HasValue || !account.CurrencyId.HasValue || account.CurrencyId == currencyId) &&
            db.FinanceAccountSubtypes.Any(subtype => subtype.Id == account.AccountSubtypeId &&
                subtype.IsActive && subtype.SystemBehaviorKey == "CASH" && subtype.AccountTypeId == account.AccountTypeId) &&
            db.FinanceAccountTypes.Any(type => type.Id == account.AccountTypeId &&
                type.IsActive && type.SystemType == FinanceAccountSystemTypes.Asset));

    public static async Task<string?> ValidateAsync(ApplicationDbContext db, Guid? accountId, Guid currencyId, CancellationToken token = default)
    {
        if (!accountId.HasValue) return null;
        // Include related entities staged in the same save, while retaining the ordinary query's access filters.
        var account = db.FinanceAccounts.Local.FirstOrDefault(x => x.Id == accountId) ??
            await db.FinanceAccounts.AsNoTracking().SingleOrDefaultAsync(x => x.Id == accountId, token);
        if (account is null || db.Entry(account).State == EntityState.Deleted || account.IsDeleted ||
            account.Status != FinanceAccountStatuses.Active || !account.IsPostable || account.IsControlAccount ||
            !string.IsNullOrEmpty(account.SystemAccountKey) && account.SystemAccountKey != "CASH" ||
            account.CurrencyId.HasValue && account.CurrencyId != currencyId) return InvalidAccount;
        var subtype = db.FinanceAccountSubtypes.Local.FirstOrDefault(x => x.Id == account.AccountSubtypeId) ??
            await db.FinanceAccountSubtypes.AsNoTracking().SingleOrDefaultAsync(x => x.Id == account.AccountSubtypeId, token);
        var type = db.FinanceAccountTypes.Local.FirstOrDefault(x => x.Id == account.AccountTypeId) ??
            await db.FinanceAccountTypes.AsNoTracking().SingleOrDefaultAsync(x => x.Id == account.AccountTypeId, token);
        return subtype is null || type is null || !subtype.IsActive || !type.IsActive ||
            db.Entry(subtype).State == EntityState.Deleted || db.Entry(type).State == EntityState.Deleted ||
            subtype.AccountTypeId != account.AccountTypeId || subtype.SystemBehaviorKey != "CASH" ||
            type.SystemType != FinanceAccountSystemTypes.Asset ? InvalidAccount : null;
    }
}
