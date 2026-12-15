using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.MasterData;
using SOPDB.MasterData;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;
using SOPMODEL.Entities;
using SOPMODEL.Entities.MasterData;

namespace SOP.Tests;

public sealed class BusinessPartnerGroupServiceTests
{
    [Fact]
    public async Task Create_assign_and_resolve_customer_defaults()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db);
        var service = Service(db);

        var created = await service.CreateAsync(
            Principal(seed.User),
            new CreateBusinessPartnerGroupCommand(
                BusinessPartnerGroupKinds.Customer,
                "CUST-RETAIL",
                "Retail Customer",
                seed.SalesPriceList.Id,
                null,
                seed.SalesPaymentTerm.Id,
                "Default retail sales"));

        Assert.True(created.Succeeded, created.Error);
        Assert.Equal("CG0001", created.Code);
        var assigned = await service.AssignToPartnerAsync(
            Principal(seed.User),
            new AssignBusinessPartnerGroupCommand(
                seed.Customer.Id,
                seed.Customer.Version,
                created.EntityId,
                null));
        Assert.True(assigned.Succeeded, assigned.Error);

        var defaults = await service.ResolveDefaultsAsync(
            new BusinessPartnerCommercialDefaultsRequest(
                seed.Customer.Id,
                PriceListKinds.Sales));

        Assert.True(defaults.Succeeded, defaults.Error);
        Assert.Equal(seed.SalesPriceList.Id, defaults.SalesPriceListId);
        Assert.Equal(seed.SalesPaymentTerm.Id, defaults.PaymentTermId);
    }

    [Fact]
    public async Task Supplier_group_requires_purchase_price_list()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db);

        var result = await Service(db).CreateAsync(
            Principal(seed.User),
            new CreateBusinessPartnerGroupCommand(
                BusinessPartnerGroupKinds.Supplier,
                null,
                "Supplier Wrong Default",
                seed.SalesPriceList.Id,
                null,
                seed.PurchasePaymentTerm.Id,
                null));

        Assert.False(result.Succeeded);
        Assert.Contains("Purchase Price List", result.Error);
    }

    [Fact]
    public async Task Assignment_rejects_group_that_does_not_match_partner_type()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db);
        var service = Service(db);
        var supplierGroup = await service.CreateAsync(
            Principal(seed.User),
            new CreateBusinessPartnerGroupCommand(
                BusinessPartnerGroupKinds.Supplier,
                null,
                "Supplier Group",
                null,
                seed.PurchasePriceList.Id,
                seed.PurchasePaymentTerm.Id,
                null));
        Assert.True(supplierGroup.Succeeded, supplierGroup.Error);

        var assigned = await service.AssignToPartnerAsync(
            Principal(seed.User),
            new AssignBusinessPartnerGroupCommand(
                seed.Customer.Id,
                seed.Customer.Version,
                null,
                supplierGroup.EntityId));

        Assert.False(assigned.Succeeded);
        Assert.Contains("bukan supplier", assigned.Error);
    }

    [Fact]
    public async Task Soft_delete_rejects_group_used_by_active_partner()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db);
        var service = Service(db);
        var created = await service.CreateAsync(
            Principal(seed.User),
            new CreateBusinessPartnerGroupCommand(
                BusinessPartnerGroupKinds.Customer,
                null,
                "Retail Customer",
                seed.SalesPriceList.Id,
                null,
                seed.SalesPaymentTerm.Id,
                null));
        Assert.True(created.Succeeded, created.Error);
        var assigned = await service.AssignToPartnerAsync(
            Principal(seed.User),
            new AssignBusinessPartnerGroupCommand(
                seed.Customer.Id,
                seed.Customer.Version,
                created.EntityId,
                null));
        Assert.True(assigned.Succeeded, assigned.Error);
        var group = await db.BusinessPartnerGroups.SingleAsync();

        var deleted = await service.SoftDeleteAsync(
            Principal(seed.User),
            group.Id,
            group.Version);

        Assert.False(deleted.Succeeded);
        Assert.Contains("dipakai partner aktif", deleted.Error);
        var generic = new SOP.Pages.RecordActions.DeleteModel(db, new AllowAllPermissionChecker(), new AuditService(db), null!, null!)
        {
            Kind = "business-partner-group", Id = group.Id,
            PageContext = new Microsoft.AspNetCore.Mvc.RazorPages.PageContext
            { HttpContext = new Microsoft.AspNetCore.Http.DefaultHttpContext { User = Principal(seed.User) } }
        };
        await generic.OnGetAsync(default);
        Assert.False(generic.CanDelete);
        Assert.Contains("dipakai partner aktif", generic.BlockReason);
        Assert.False(group.IsDeleted);
    }

    [Fact]
    public async Task Db_context_rejects_customer_group_with_purchase_price_list()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db);
        db.BusinessPartnerGroups.Add(new BusinessPartnerGroup
        {
            Code = "CGX001",
            Name = "Invalid Customer",
            GroupKind = BusinessPartnerGroupKinds.Customer,
            PurchasePriceListId = seed.PurchasePriceList.Id,
            PaymentTermId = seed.SalesPaymentTerm.Id,
            IsActive = true,
            CreatedBy = seed.User.Id,
            UpdatedBy = seed.User.Id
        });

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => db.SaveChangesAsync());
        Assert.Contains("Customer Group wajib", exception.Message);
    }

    private static BusinessPartnerGroupService Service(
        ApplicationDbContext db) =>
        new(
            db,
            new AllowAllPermissionChecker(),
            new MasterCodeService(db),
            new AuditService(db));

    private static ApplicationDbContext CreateDatabase()
    {
        var options =
            new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
                .Options;
        return new ApplicationDbContext(options);
    }

    private static async Task<SeedState> SeedAsync(
        ApplicationDbContext db)
    {
        var user = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            UserName = "bp-group-tester",
            NormalizedUserName = "BP-GROUP-TESTER",
            Email = "bp-group@example.test",
            NormalizedEmail = "BP-GROUP@EXAMPLE.TEST",
            EmailCanonical = "bp-group@example.test",
            FullName = "BP Group Tester",
            Status = UserStatuses.Active
        };
        var currency = new Currency
        {
            Code = "CUR0001",
            CurrencyCode = "IDR",
            IsoCode = "IDR",
            IsoNumericCode = "360",
            Name = "Rupiah",
            Symbol = "Rp",
            MinorUnitDigits = 2,
            RoundingIncrement = 0.01m,
            SymbolPosition = CurrencySymbolPositions.Before,
            IsIsoCurrency = true,
            IsSalesEnabled = true,
            IsPurchaseEnabled = true,
            IsActive = true,
            CreatedBy = user.Id,
            UpdatedBy = user.Id
        };
        var salesPriceList = new SalesPriceList
        {
            Code = "SPL0001",
            Name = "Sales Retail",
            CurrencyId = currency.Id,
            IsActive = true,
            CreatedBy = user.Id,
            UpdatedBy = user.Id
        };
        var purchasePriceList = new PurchasePriceList
        {
            Code = "PPL0001",
            Name = "Purchase Supplier",
            CurrencyId = currency.Id,
            IsActive = true,
            CreatedBy = user.Id,
            UpdatedBy = user.Id
        };
        var salesPaymentTerm = new PaymentTerm
        {
            Code = "PTM0001",
            Name = "Sales Net 30",
            AppliesTo = PaymentTermAppliesTo.Sales,
            BusinessDayAdjustment =
                PaymentTermBusinessDayAdjustments.NextBusinessDay,
            IsActive = true,
            CreatedBy = user.Id,
            UpdatedBy = user.Id
        };
        var purchasePaymentTerm = new PaymentTerm
        {
            Code = "PTM0002",
            Name = "Purchase Net 30",
            AppliesTo = PaymentTermAppliesTo.Purchase,
            BusinessDayAdjustment =
                PaymentTermBusinessDayAdjustments.NextBusinessDay,
            IsActive = true,
            CreatedBy = user.Id,
            UpdatedBy = user.Id
        };
        var customer = new BusinessPartner
        {
            Code = "BP0001",
            Name = "Customer A",
            PartnerType = "Customer",
            IsActive = true
        };
        var salesLine = new PaymentTermLine
        {
            PaymentTermId = salesPaymentTerm.Id,
            SequenceNo = 1,
            Percentage = 100m,
            DueBasis = PaymentTermDueBases.InvoiceDate,
            DueDays = 30,
            CreatedBy = user.Id,
            UpdatedBy = user.Id
        };
        var purchaseLine = new PaymentTermLine
        {
            PaymentTermId = purchasePaymentTerm.Id,
            SequenceNo = 1,
            Percentage = 100m,
            DueBasis = PaymentTermDueBases.InvoiceDate,
            DueDays = 30,
            CreatedBy = user.Id,
            UpdatedBy = user.Id
        };
        db.AddRange(
            user,
            currency,
            salesPriceList,
            purchasePriceList,
            salesPaymentTerm,
            purchasePaymentTerm,
            salesLine,
            purchaseLine,
            customer);
        await db.SaveChangesAsync();
        return new SeedState(
            user,
            salesPriceList,
            purchasePriceList,
            salesPaymentTerm,
            purchasePaymentTerm,
            customer);
    }

    private static ClaimsPrincipal Principal(
        ApplicationUser user) =>
        new(new ClaimsIdentity(
        [
            new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new Claim(ClaimTypes.Name, user.UserName!)
        ], "Test"));

    private sealed record SeedState(
        ApplicationUser User,
        SalesPriceList SalesPriceList,
        PurchasePriceList PurchasePriceList,
        PaymentTerm SalesPaymentTerm,
        PaymentTerm PurchasePaymentTerm,
        BusinessPartner Customer);

    private sealed class AllowAllPermissionChecker : IPermissionChecker
    {
        public Task<bool> HasPermissionAsync(
            ClaimsPrincipal principal,
            string resource,
            string action) => Task.FromResult(true);
    }
}
