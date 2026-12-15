using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using SOPDB.Persistence;
using SOPMODEL.Entities.Finance;

namespace SOPDB.Security;

public static class PaymentRecordAccess
{
    public static async Task<Payment?> FindAsync(ApplicationDbContext db, ClaimsPrincipal user, Guid id,
        string action = PermissionActions.View, CancellationToken token = default)
    {
        // Match the header visibility used by the Payment overview, including scoped masters.
        var payment = await (from header in db.Payments.AsNoTracking()
            join branch in db.Branches.AsNoTracking() on header.BranchId equals branch.Id
            join currency in db.Currencies.AsNoTracking() on header.CurrencyId equals currency.Id
            join method in db.PaymentMethods.AsNoTracking() on header.PaymentMethodId equals method.Id
            where header.Id == id select header).SingleOrDefaultAsync(token);
        if (payment is null || !await RecordScopeGuard.AllowsAsync(db, user, PermissionResources.Payment, action,
                payment.BranchId, ownerId: payment.CreatedBy, token: token)) return null;
        return payment;
    }
}
