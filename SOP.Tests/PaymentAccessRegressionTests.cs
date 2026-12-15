using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Identity;
using SOPDB.Printing;
using SOPDB.Security;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Finance;

namespace SOP.Tests;

public sealed partial class PaymentServiceTests
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task Payment_direct_pages_and_print_require_the_same_owner_scope(bool ownsPayment, bool enforceMasterScope)
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db);
        var role = new ApplicationRole { Code = "PAY-SCOPE", Name = "Payment scoped" };
        db.Roles.Add(role);
        db.UserRoles.Add(new IdentityUserRole<Guid> { UserId = seed.User.Id, RoleId = role.Id });
        foreach (var action in new[] { PermissionActions.View, PermissionActions.Edit })
            db.RolePermissions.Add(new RolePermission { RoleId = role.Id, Resource = PermissionResources.Payment, Action = action, IsAllowed = true });
        db.UserRoleScopePolicies.AddRange(
            new UserRoleScopePolicy { UserId = seed.User.Id, RoleId = role.Id, DimensionType = "BRANCH", ScopeMode = "ALL" },
            new UserRoleScopePolicy { UserId = seed.User.Id, RoleId = role.Id, DimensionType = "OWNERSHIP", ScopeMode = "OWN" });
        var payment = new Payment { Number = "PAY-SCOPE", BranchId = seed.Branch.Id, BusinessPartnerId = seed.Partner.Id,
            CurrencyId = seed.Currency.Id, PaymentMethodId = seed.Method.Id, CashBankAccountId = seed.CashAccount.Id,
            Amount = 100, TransactionDate = new(2026,10,31), ValueDate = new(2026,10,31),
            CreatedBy = ownsPayment ? seed.User.Id : Guid.NewGuid(), Status = PaymentStatuses.Draft };
        if (!ownsPayment)
            db.Users.Add(new ApplicationUser { Id = payment.CreatedBy!.Value, UserName = "other-payment-owner", NormalizedUserName = "OTHER-PAYMENT-OWNER",
                FullName = "Other payment owner", Status = "Active" });
        db.Payments.Add(payment);
        await db.SaveChangesAsync();
        var user = Principal(seed.User);
        // Payment permission alone must not expose a header whose scoped Branch is unavailable.
        if (enforceMasterScope) await db.ConfigureRecordScopeAsync(user);
        var allowed = ownsPayment && !enforceMasterScope;
        PageContext Context() => new() { HttpContext = new DefaultHttpContext { User = user } };
        var details = new SOP.Pages.Payments.DetailsModel(db, Service(db), new AllowAllPermissionChecker())
            { PaymentId = payment.Id, PageContext = Context() };
        var allocation = new SOP.Pages.Payments.AddAllocationModel(db, Service(db), new AllowAllPermissionChecker())
            { PaymentId = payment.Id, PageContext = Context() };
        Assert.Equal(allowed, await details.OnGetAsync() is PageResult);
        Assert.Equal(allowed, await allocation.OnGetAsync() is PageResult);
        var print = await new DocumentPrintService(db, new AllowAllPermissionChecker()).GetAsync(user, "payment", payment.Id);
        Assert.Equal(allowed ? SOPAPPLICATION.Printing.DocumentPrintStatus.Found : SOPAPPLICATION.Printing.DocumentPrintStatus.NotFound, print.Status);
        if (!allowed)
        {
            Assert.IsType<NotFoundResult>(await details.OnPostDeleteAsync(Guid.NewGuid()));
            Assert.IsType<NotFoundResult>(await details.OnPostEditAsync());
            Assert.IsType<NotFoundResult>(await details.OnPostAddInstrumentAsync());
            Assert.IsType<NotFoundResult>(await details.OnPostStatusAsync(Guid.NewGuid(), "Cleared", new(2026,10,31), null));
            Assert.IsType<NotFoundResult>(await allocation.OnPostAsync());
            Assert.Equal(1, payment.Version);
        }
    }
}
