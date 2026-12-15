using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Security;
using SOPDB.Printing;
using SOPDB.Security;
using Microsoft.AspNetCore.Identity;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Sales;
using SOPMODEL.Entities.Core;

namespace SOP.Tests;

public sealed partial class DocumentPrintServiceTests
{
    [Fact]
    public async Task Delivery_print_requires_scope_to_every_source_order()
    {
        await using var db = Database(); var seeded = await SeedAsync(db);
        seeded.Order.CreatedBy = seeded.User.Id;
        seeded.Order.UpdatedBy = seeded.User.Id;
        var other = new ApplicationUser { Id = Guid.NewGuid(), UserName = "other.print", Email = "other@example.test", FullName = "Other owner", Status = UserStatuses.Active };
        var foreign = new SalesOrder { Number = "SO-FOREIGN", QuotationId = seeded.Quotation.Id, CustomerId = seeded.Partner.Id, CurrencyId = seeded.Currency.Id,
            OrderDate = seeded.Order.OrderDate, BranchId = seeded.Branch.Id, CreatedBy = other.Id, UpdatedBy = other.Id };
        var ownDelivery = new OrderDelivery { Number = "DO-OWN", CustomerId = seeded.Partner.Id, BranchId = seeded.Branch.Id, CreatedBy = seeded.User.Id, UpdatedBy = seeded.User.Id };
        var mixedDelivery = new OrderDelivery { Number = "DO-MIXED", CustomerId = seeded.Partner.Id, BranchId = seeded.Branch.Id, CreatedBy = seeded.User.Id, UpdatedBy = seeded.User.Id };
        var role = new ApplicationRole { Id = Guid.NewGuid(), Name = "Own sales", Code = "OWN-SALES", NormalizedName = "OWN SALES" };
        db.AddRange(other, foreign, ownDelivery, mixedDelivery, role);
        db.UserRoles.Add(new IdentityUserRole<Guid> { UserId = seeded.User.Id, RoleId = role.Id });
        db.RolePermissions.Add(new RolePermission { RoleId = role.Id, Resource = PermissionResources.SalesOrder, Action = PermissionActions.View, IsAllowed = true });
        foreach (var dimension in ScopeDimensions.All)
            db.UserRoleScopePolicies.Add(new UserRoleScopePolicy { UserId = seeded.User.Id, RoleId = role.Id, DimensionType = dimension, ScopeMode = dimension == ScopeDimensions.Ownership ? ScopeModes.Own : ScopeModes.All });
        db.SalesOrderDeliveries.AddRange(new SalesOrderDelivery { SalesOrderId = seeded.Order.Id, OrderDeliveryId = ownDelivery.Id },
            new SalesOrderDelivery { SalesOrderId = seeded.Order.Id, OrderDeliveryId = mixedDelivery.Id }, new SalesOrderDelivery { SalesOrderId = foreign.Id, OrderDeliveryId = mixedDelivery.Id });
        await db.SaveChangesAsync();
        var user = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, seeded.User.Id.ToString())], "Test"));
        var service = new DocumentPrintService(db, new PermissionChecker(db));
        Assert.True(await new PermissionChecker(db).HasPermissionAsync(user, PermissionResources.SalesOrder, PermissionActions.View));
        Assert.Contains(seeded.Order.Id, await db.SalesOrders.Select(x => x.Id).ToListAsync());
        Assert.DoesNotContain(foreign.Id, await db.SalesOrders.Select(x => x.Id).ToListAsync());
        Assert.Equal(SOPAPPLICATION.Printing.DocumentPrintStatus.Found, (await service.GetAsync(user, "delivery-order", ownDelivery.Id)).Status);
        Assert.Equal(SOPAPPLICATION.Printing.DocumentPrintStatus.NotFound, (await service.GetAsync(user, "delivery-order", mixedDelivery.Id)).Status);
    }
    [Fact]
    public async Task Print_hides_denied_fields_and_masks_sensitive_prices_without_exposing_digits()
    {
        await using var db = Database();
        var seeded = await SeedAsync(db);
        var fields = new PrintPolicies(new Dictionary<string, FieldAccessPolicy>
        {
            [PermissionResources.SalesOrder] = Policy(
                Rule("number"), Rule("status"), Rule("orderDate"), Rule("line.productId"), Rule("line.quantity"),
                Rule("line.baseUnitPrice", sensitive: true), Rule("line.discountPercent"), Rule("line.taxPercent"), Rule("grandTotal", sensitive: true))
        });
        var document = (await new DocumentPrintService(db, new TestPermissions(true), fields).GetAsync(User(), "sales-order", seeded.Order.Id)).Document!;
        Assert.Equal(seeded.Order.Number, document.Number);
        Assert.Null(document.Partner);
        Assert.Null(document.Company);
        Assert.DoesNotContain(document.Columns, x => x.Label == "UOM");
        Assert.All(document.Rows, row =>
        {
            Assert.Contains("••••", row);
            Assert.DoesNotContain(row, cell => cell.Contains("123"));
        });
        Assert.All(document.Totals, total => Assert.Equal("••••", total.Value));
        Assert.DoesNotContain(document.Fields, field => field.Label == "Pembayaran");
    }

    [Fact]
    public async Task Print_party_fields_obey_master_field_access()
    {
        await using var db = Database();
        var seeded = await SeedAsync(db);
        seeded.Partner.TaxId = "123456789012345";
        await db.SaveChangesAsync();
        var fields = new PrintPolicies(new Dictionary<string, FieldAccessPolicy>
        {
            [PermissionResources.SalesOrder] = Policy(Rule("number"), Rule("customerId")),
            [PermissionResources.BusinessPartner] = Policy(Rule("code"), Rule("name"), Rule("taxId", sensitive: true))
        });
        var document = (await new DocumentPrintService(db, new TestPermissions(true), fields).GetAsync(User(), "sales-order", seeded.Order.Id)).Document!;
        Assert.Contains("Print Partner", document.Partner!.Name);
        Assert.Equal("••••", document.Partner.TaxId);
        Assert.Null(document.Partner.Address);
        Assert.Empty(document.Columns.Where(x => x.Label != "No"));
        Assert.Empty(document.Totals);
    }

    private static FieldAccessRule Rule(string key, bool sensitive = false) => new(key, true, 0, true, 0, false, sensitive, false);
    private static FieldAccessPolicy Policy(params FieldAccessRule[] rules) => new(rules.ToDictionary(x => x.FieldKey));
    private sealed class PrintPolicies(IReadOnlyDictionary<string, FieldAccessPolicy> policies) : IFieldAccessService
    {
        public Task<FieldAccessPolicy> GetPolicyAsync(ClaimsPrincipal principal, string resource, bool auditUnmasked = false, string? contextEntityId = null, CancellationToken cancellationToken = default)
            => Task.FromResult(policies.GetValueOrDefault(resource) ?? Policy());
        public Task<bool> CanEditAsync(ClaimsPrincipal principal, string resource, string fieldKey, CancellationToken cancellationToken = default) => Task.FromResult(false);
    }
}
