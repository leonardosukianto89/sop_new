using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Sales;
using SOPDB.Persistence;
using SOPDB.Sales;
using SOPDB.Security;
using SOPDB.Services;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Crm;
using SOPMODEL.Entities.MasterData;
using SOPMODEL.Entities.Sales;
using SOPMODEL.Entities.Settings;

namespace SOP.Tests;

public sealed class QuotationServiceTests
{
    [Fact]
    public async Task Adding_and_editing_quotation_lines_respects_zero_decimal_currency()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db);
        seed.Currency.CurrencyCode = "JPY";
        seed.Currency.MinorUnitDigits = 0;
        var quotation = Quotation(seed);
        db.Quotations.Add(quotation);
        await db.SaveChangesAsync();

        var service = Service(db);
        var user = Principal(seed.User);
        var added = await service.AddLineAsync(new AddQuotationLineCommand(quotation.Id, seed.Product.Id,
            seed.UnitOfMeasure.Id, 1, 0, 5.05m, false, null, quotation.Version), user);
        Assert.True(added.Succeeded, string.Join("; ", added.Errors ?? []));
        var line = await db.QuotationLines.SingleAsync();
        Assert.Equal(5m, line.TaxAmount);
        Assert.Equal(105m, quotation.GrandTotal);

        var updated = await service.UpdateLineAsync(new UpdateQuotationLineCommand(quotation.Id, line.Id,
            seed.Product.Id, seed.UnitOfMeasure.Id, 1, 0, 5.5m, false, null, quotation.Version), user);
        Assert.True(updated.Succeeded, string.Join("; ", updated.Errors ?? []));
        Assert.Equal(6m, line.TaxAmount);
        Assert.Equal(100m, quotation.Subtotal);
        Assert.Equal(106m, quotation.GrandTotal);
    }

    [Fact]
    public async Task Direct_quotation_keeps_customer_currency_and_can_be_submitted_without_opportunity()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db);
        var service = Service(db);
        var principal = Principal(seed.User);
        var created = await service.CreateAsync(new CreateQuotationCommand(
            Guid.Empty, null, seed.PaymentTerm.Id, new DateTime(2026, 11, 13),
            new DateTime(2026, 12, 13), 1, null, null, "direct-quotation",
            seed.Partner.Id, seed.Currency.Id), principal);
        Assert.True(created.Succeeded, string.Join("; ", created.Errors ?? []));
        var quotation = await db.Quotations.SingleAsync();
        Assert.Null(quotation.OpportunityId);
        Assert.Equal(seed.Partner.Id, quotation.CustomerId);
        Assert.Equal(seed.Currency.Id, quotation.CurrencyId);
        var added = await service.AddLineAsync(new AddQuotationLineCommand(
            quotation.Id, seed.Product.Id, seed.UnitOfMeasure.Id, 2, 0, 0,
            false, null, quotation.Version), principal);
        Assert.True(added.Succeeded, string.Join("; ", added.Errors ?? []));
        var submitted = await service.SubmitAsync(new SubmitQuotationCommand(
            quotation.Id, quotation.Version), principal);
        Assert.True(submitted.Succeeded, string.Join("; ", submitted.Errors ?? []));
    }

    [Fact]
    public async Task Default_product_price_remains_available_without_a_price_list_or_explicit_sales_uom()
    {
        await using var db = CreateDatabase(); var seed = await SeedAsync(db);
        foreach (var uom in await db.ProductUoms.ToListAsync()) uom.IsActive = false;
        var quotation = Quotation(seed); db.Quotations.Add(quotation); await db.SaveChangesAsync();
        var page = new SOP.Pages.Lookups.SalesModel(db, new AllowAllPermissionChecker()) {
            PageContext = new Microsoft.AspNetCore.Mvc.RazorPages.PageContext { HttpContext = new Microsoft.AspNetCore.Http.DefaultHttpContext() } };
        var products = Assert.IsType<Microsoft.AspNetCore.Mvc.JsonResult>(await page.OnGetAsync("QUOTATION", "products", seed.Product.Code, quotation.Id, null, null));
        Assert.Equal(seed.Product.Id, Assert.Single(Assert.IsAssignableFrom<IEnumerable<SOP.Pages.Lookups.SalesModel.LookupOption>>(products.Value)).Id);
        var units = Assert.IsType<Microsoft.AspNetCore.Mvc.JsonResult>(await page.OnGetAsync("QUOTATION", "uoms", null, quotation.Id, null, seed.Product.Id));
        var unit = System.Text.Json.JsonSerializer.SerializeToElement(units.Value).EnumerateArray().Single();
        Assert.Equal("", unit.GetProperty("id").GetString());
        var result = await Service(db).AddLineAsync(new AddQuotationLineCommand(quotation.Id, seed.Product.Id,
            null, 2, 0, 11, false, null, quotation.Version), Principal(seed.User));
        Assert.True(result.Succeeded, string.Join("; ", result.Errors ?? []));
        Assert.Equal(222, quotation.GrandTotal);
    }

    [Fact]
    public async Task Draft_line_edit_reprices_recalculates_and_rejects_stale_foreign_or_submitted_edits()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db);
        var quotation = Quotation(seed); db.Quotations.Add(quotation); await db.SaveChangesAsync();
        var service = Service(db); var user = Principal(seed.User);
        Assert.True((await service.AddLineAsync(new AddQuotationLineCommand(quotation.Id, seed.Product.Id,
            seed.UnitOfMeasure.Id, 2, 0, 11, false, null, quotation.Version), user)).Succeeded);
        var line = await db.QuotationLines.SingleAsync(); var version = quotation.Version;
        var edit = new UpdateQuotationLineCommand(quotation.Id, line.Id, seed.Product.Id, seed.UnitOfMeasure.Id,
            3, 20, 10, false, null, version);
        var result = await service.UpdateLineAsync(edit, user);
        Assert.True(result.Succeeded, string.Join("; ", result.Errors ?? []));
        Assert.Equal(240, quotation.Subtotal); Assert.Equal(24, quotation.TaxAmount); Assert.Equal(264, quotation.GrandTotal);
        Assert.True(quotation.RequiresApproval); Assert.Equal(2, line.Version);
        var audit = await db.AuditLogs.SingleAsync(x => x.Action == "UPDATE_LINE");
        Assert.Equal(quotation.Id.ToString(), audit.EntityId); Assert.Contains("Quantity", audit.BeforeJson);
        Assert.False((await service.UpdateLineAsync(edit, user)).Succeeded);
        Assert.False((await service.UpdateLineAsync(edit with { LineId = Guid.NewGuid(), BaseVersion = quotation.Version }, user)).Succeeded);
        Assert.True((await service.SubmitAsync(new SubmitQuotationCommand(quotation.Id, quotation.Version), user)).Succeeded);
        Assert.False((await service.UpdateLineAsync(edit with { BaseVersion = quotation.Version }, user)).Succeeded);
        Assert.Equal(264, quotation.GrandTotal);
    }

    [Fact]
    public async Task Create_add_line_and_submit_without_discount_auto_approves()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db);
        var service = Service(db);
        var principal = Principal(seed.User);

        var created = await service.CreateAsync(
            new CreateQuotationCommand(
                seed.Opportunity.Id,
                null,
                seed.PaymentTerm.Id,
                new DateTime(2026, 7, 28),
                new DateTime(2026, 12, 31),
                1m,
                "Unit test quotation",
                "Term unit test",
                "quote-create-001"),
            principal);
        Assert.True(created.Succeeded, string.Join("; ", created.Errors ?? []));
        Assert.Equal("QT0001", created.Number);

        var quotation = await db.Quotations.SingleAsync();
        Assert.Equal(DateTimeKind.Utc, quotation.QuotationDate.Kind);
        Assert.Equal(DateTimeKind.Utc, quotation.ValidUntil.Kind);
        var invalidLine = new AddQuotationLineCommand(
            quotation.Id, seed.Product.Id, seed.UnitOfMeasure.Id,
            0m, 0m, 11m, false, null, quotation.Version);
        foreach (var invalid in new[]
        {
            invalidLine,
            invalidLine with { Quantity = 2m, ProductId = Guid.NewGuid() },
            invalidLine with { Quantity = 2m, DiscountPercent = 101m }
        })
        {
            Assert.False((await service.AddLineAsync(invalid, principal)).Succeeded);
        }
        Assert.Empty(await db.QuotationLines.ToListAsync());

        var addedLine = await service.AddLineAsync(
            new AddQuotationLineCommand(
                quotation.Id,
                seed.Product.Id,
                seed.UnitOfMeasure.Id,
                2m,
                0m,
                11m,
                false,
                null,
                quotation.Version),
            principal);
        Assert.True(addedLine.Succeeded, string.Join("; ", addedLine.Errors ?? []));

        await db.Entry(quotation).ReloadAsync();
        Assert.Equal(200m, quotation.Subtotal);
        Assert.Equal(22m, quotation.TaxAmount);
        Assert.Equal(222m, quotation.GrandTotal);
        Assert.False(quotation.RequiresApproval);

        var submitted = await service.SubmitAsync(
            new SubmitQuotationCommand(quotation.Id, quotation.Version),
            principal);
        Assert.True(submitted.Succeeded, string.Join("; ", submitted.Errors ?? []));

        await db.Entry(quotation).ReloadAsync();
        Assert.Equal(QuotationStatuses.Approved, quotation.Status);
        Assert.NotNull(quotation.SubmittedAt);
        Assert.NotNull(quotation.ApprovedAt);
        Assert.Equal(3, await db.AuditLogs.CountAsync(x =>
            x.Resource == PermissionResources.Quotation));
    }

    [Fact]
    public async Task Discount_above_threshold_requires_approval_and_accepts_partial_quantity()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db);
        var service = DomainIntegrationEventAssertions.Atomic<IQuotationService>(db, Service(db));
        var principal = Principal(seed.User);

        var created = await service.CreateAsync(
            new CreateQuotationCommand(
                seed.Opportunity.Id,
                null,
                seed.PaymentTerm.Id,
                new DateTime(2026, 7, 28),
                new DateTime(2026, 12, 31),
                1m,
                null,
                null,
                "quote-create-002"),
            principal);
        Assert.True(created.Succeeded, string.Join("; ", created.Errors ?? []));

        var quotation = await db.Quotations.SingleAsync();
        Assert.Equal(DateTimeKind.Utc, quotation.QuotationDate.Kind);
        Assert.Equal(DateTimeKind.Utc, quotation.ValidUntil.Kind);
        var addedLine = await service.AddLineAsync(
            new AddQuotationLineCommand(
                quotation.Id,
                seed.Product.Id,
                seed.UnitOfMeasure.Id,
                5m,
                12m,
                11m,
                true,
                "ALT-UNIT",
                quotation.Version),
            principal);
        Assert.True(addedLine.Succeeded, string.Join("; ", addedLine.Errors ?? []));
        await db.Entry(quotation).ReloadAsync();
        Assert.True(quotation.RequiresApproval);

        var submitted = await service.SubmitAsync(
            new SubmitQuotationCommand(quotation.Id, quotation.Version),
            principal);
        Assert.True(submitted.Succeeded, string.Join("; ", submitted.Errors ?? []));
        await db.Entry(quotation).ReloadAsync();
        Assert.Equal(QuotationStatuses.PendingApproval, quotation.Status);

        var approved = await service.ApproveAsync(
            new ApproveQuotationCommand(quotation.Id, quotation.Version),
            principal);
        Assert.True(approved.Succeeded, string.Join("; ", approved.Errors ?? []));
        await db.Entry(quotation).ReloadAsync();
        Assert.Equal(QuotationStatuses.Approved, quotation.Status);

        var line = await db.QuotationLines.SingleAsync();
        var accepted = await service.AcceptAsync(
            new AcceptQuotationCommand(
                quotation.Id,
                new Dictionary<Guid, decimal>
                {
                    [line.Id] = 2m
                },
                quotation.Version),
            principal);
        Assert.True(accepted.Succeeded, string.Join("; ", accepted.Errors ?? []));
        await db.Entry(quotation).ReloadAsync();
        await db.Entry(line).ReloadAsync();
        Assert.Equal(QuotationStatuses.Accepted, quotation.Status);
        Assert.Equal(2m, line.AcceptedQuantity);
        await DomainIntegrationEventAssertions.VerifyAsync(db, "sales.quotation.accepted", quotation.Id, quotation.Version);
    }

    [Fact]
    public async Task Pending_quotation_rejection_requires_and_stores_reason()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db);
        var quotation = Quotation(seed);
        quotation.Status = QuotationStatuses.PendingApproval;
        quotation.RequiresApproval = true;
        quotation.ApprovalReason = "Diskon memerlukan persetujuan.";
        db.Quotations.Add(quotation);
        await db.SaveChangesAsync();
        var service = Service(db);
        var actor = Principal(seed.User);

        var missing = await service.RejectAsync(new(quotation.Id, " ", quotation.Version), actor);
        Assert.False(missing.Succeeded);
        Assert.Contains("Reason wajib diisi.", missing.Errors ?? []);
        await db.Entry(quotation).ReloadAsync();
        Assert.Equal(QuotationStatuses.PendingApproval, quotation.Status);

        var rejected = await service.RejectAsync(new(quotation.Id, "Harga perlu direvisi.", quotation.Version), actor);
        Assert.True(rejected.Succeeded, string.Join("; ", rejected.Errors ?? []));
        await db.Entry(quotation).ReloadAsync();
        Assert.Equal(QuotationStatuses.Rejected, quotation.Status);
        Assert.Equal("Harga perlu direvisi.", quotation.ApprovalReason);
        Assert.NotNull(quotation.RejectedAt);
        Assert.Contains(await db.AuditLogs.ToListAsync(), entry => entry.Action == "REJECT");
    }

    [Fact]
    public async Task Create_rejects_new_stage_opportunity()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db);
        seed.Opportunity.Stage = OpportunityStages.New;
        await db.SaveChangesAsync();

        var result = await Service(db).CreateAsync(
            new CreateQuotationCommand(
                seed.Opportunity.Id,
                null,
                null,
                new DateTime(2026, 7, 28),
                new DateTime(2026, 12, 31),
                1m,
                null,
                null,
                null),
            Principal(seed.User));

        Assert.False(result.Succeeded);
        Assert.Contains("Qualified/Open", string.Join("; ", result.Errors ?? []));
    }

    [Fact]
    public async Task Stale_version_is_rejected()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db);
        var quotation = Quotation(seed);
        db.Quotations.Add(quotation);
        await db.SaveChangesAsync();

        var result = await Service(db).AddLineAsync(
            new AddQuotationLineCommand(
                quotation.Id,
                seed.Product.Id,
                seed.UnitOfMeasure.Id,
                1m,
                0m,
                11m,
                false,
                null,
                99),
            Principal(seed.User));

        Assert.False(result.Succeeded);
        Assert.StartsWith(
            "VERSION_CONFLICT",
            string.Join("; ", result.Errors ?? []));
    }

    [Fact]
    public async Task Db_context_rejects_line_price_that_differs_from_base_price()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db);
        var quotation = Quotation(seed);
        db.Quotations.Add(quotation);
        db.QuotationLines.Add(new QuotationLine
        {
            QuotationId = quotation.Id,
            ProductId = seed.Product.Id,
            UnitOfMeasureId = seed.UnitOfMeasure.Id,
            LineNumber = 1,
            Description = seed.Product.Name,
            Quantity = 1m,
            BaseUnitPrice = 100m,
            UnitPrice = 99m,
            TaxPercent = 11m,
            TaxAmount = 10.89m,
            LineTotal = 109.89m
        });

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => db.SaveChangesAsync());
        Assert.Contains("line Quotation", exception.Message);
    }

    private static QuotationService Service(ApplicationDbContext db) => new(
        db,
        new AllowAllPermissionChecker(),
        new TransactionNumberService(db),
        new AuditService(db));

    private static ApplicationDbContext CreateDatabase()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;
        return new ApplicationDbContext(options);
    }

    private static async Task<SeedState> SeedAsync(ApplicationDbContext db)
    {
        var user = User("sales.tester");
        var partner = new BusinessPartner
        {
            Code = "BP0001",
            Name = "PT Customer Demo",
            PartnerType = "Customer",
            IsActive = true
        };
        var currency = new Currency
        {
            Code = "CUR0001",
            CurrencyCode = "IDR",
            IsoCode = "IDR",
            Name = "Rupiah",
            Symbol = "Rp",
            IsActive = true
        };
        var opportunity = new Opportunity
        {
            BusinessPartnerId = partner.Id,
            OwnerUserId = user.Id,
            CurrencyId = currency.Id,
            Number = "OPP0001",
            Title = "Existing opportunity",
            Stage = OpportunityStages.Qualified,
            Status = OpportunityStatuses.Open,
            Probability = 50,
            EstimatedValue = 10_000_000m,
            ExpectedCloseDate = new DateTime(2026, 8, 15),
            Source = "Manual",
            LeadScore = 50,
            CreatedBy = user.Id,
            UpdatedBy = user.Id
        };
        var category = new UomCategory
        {
            Code = "UOMCAT",
            Name = "Unit"
        };
        var uom = new UnitOfMeasure
        {
            UomCategoryId = category.Id,
            Code = "PCS",
            Name = "Pieces",
            Symbol = "pcs",
            IsReferenceUom = true,
            FactorToReference = 1m,
            IsActive = true
        };
        var product = new Product
        {
            Code = "PR0001",
            Name = "Sellable Item",
            ProductType = "Stock",
            DefaultUom = "PCS",
            UnitPrice = 100m,
            IsSellable = true,
            IsPurchasable = true,
            IsInventoryItem = true,
            IsActive = true
        };
        var productUom = new ProductUom
        {
            ProductId = product.Id,
            UnitOfMeasureId = uom.Id,
            IsBaseUom = true,
            IsSalesUom = true,
            IsPurchaseUom = true,
            IsInventoryUom = true,
            IsCurrent = true,
            IsActive = true
        };
        var paymentTerm = new PaymentTerm
        {
            Code = "PTM0001",
            Name = "Net 30",
            AppliesTo = PaymentTermAppliesTo.Sales,
            BusinessDayAdjustment = PaymentTermBusinessDayAdjustments.NextBusinessDay,
            IsActive = true,
            CreatedBy = user.Id,
            UpdatedBy = user.Id
        };
        var paymentTermLine = new PaymentTermLine
        {
            PaymentTermId = paymentTerm.Id,
            SequenceNo = 1,
            Percentage = 100m,
            DueBasis = PaymentTermDueBases.InvoiceDate,
            DueDays = 30,
            CreatedBy = user.Id,
            UpdatedBy = user.Id
        };
        db.Users.Add(user);
        db.BusinessPartners.Add(partner);
        db.Currencies.Add(currency);
        db.Opportunities.Add(opportunity);
        db.UomCategories.Add(category);
        db.UnitsOfMeasure.Add(uom);
        db.Products.Add(product);
        db.ProductUoms.Add(productUom);
        db.PaymentTerms.Add(paymentTerm);
        db.PaymentTermLines.Add(paymentTermLine);
        db.SystemSettings.Add(new SystemSetting
        {
            Module = "Sales",
            SettingKey = QuotationService.DiscountApprovalSettingKey,
            Label = "Quotation discount approval",
            DataType = "Decimal",
            Scope = "Company",
            Value = "10",
            IsSystem = true
        });
        await db.SaveChangesAsync();
        return new SeedState(user, partner, currency, opportunity, product, uom, paymentTerm);
    }

    private static Quotation Quotation(SeedState seed) => new()
    {
        OpportunityId = seed.Opportunity.Id,
        CustomerId = seed.Partner.Id,
        CurrencyId = seed.Currency.Id,
        CreatedBy = seed.User.Id,
        Number = "QT0001",
        Status = QuotationStatuses.Draft,
        RevisionNumber = 1,
        QuotationDate = new DateTime(2026, 7, 28),
        ValidUntil = new DateTime(2026, 12, 31),
        ExchangeRate = 1m,
        UpdatedBy = seed.User.Id
    };

    private static ApplicationUser User(string name) => new()
    {
        Id = Guid.NewGuid(),
        UserName = name,
        Email = name + "@example.co.id",
        FullName = name,
        Status = UserStatuses.Active
    };

    private static ClaimsPrincipal Principal(ApplicationUser user) => new(
        new ClaimsIdentity(
            [
                new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
                new Claim(ClaimTypes.Name, user.FullName)
            ],
            "Test"));

    private sealed class AllowAllPermissionChecker : IPermissionChecker
    {
        public Task<bool> HasPermissionAsync(
            ClaimsPrincipal principal,
            string resource,
            string action) =>
            Task.FromResult(true);
    }

    private sealed record SeedState(
        ApplicationUser User,
        BusinessPartner Partner,
        Currency Currency,
        Opportunity Opportunity,
        Product Product,
        UnitOfMeasure UnitOfMeasure,
        PaymentTerm PaymentTerm);
}
