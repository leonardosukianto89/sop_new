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

public sealed class CurrencyExchangeRateServiceTests
{
    [Fact]
    public async Task Multiple_companies_can_share_a_base_and_different_bases_require_an_explicit_company()
    {
        await using var db = CreateDatabase();
        await VerifyMultipleCompaniesAsync(db);
    }

    [ScratchDatabaseFact]
    [Trait("Category", "Relational")]
    public async Task Native_multiple_companies_base_currency_resolution()
    {
        await using var db = SspRelationalTestDatabase.TryCreate()!;
        try { await VerifyMultipleCompaniesAsync(db); }
        finally { await db.Database.EnsureDeletedAsync(); }
    }

    private static async Task VerifyMultipleCompaniesAsync(ApplicationDbContext db)
    {
        var actor = User();actor.IsBuiltinAdmin = true;actor.Status = "Active";
        var idr = Currency("CUR-A", "IDR", "360", "Rupiah");
        var usd = Currency("CUR-B", "USD", "840", "US Dollar");
        var gbp = Currency("CUR-C", "GBP", "826", "Pound");
        var a = Company(actor.Id, idr.Id);a.Code = "COMPANY-A";
        var b = Company(actor.Id, idr.Id);b.Code = "COMPANY-B";
        db.AddRange(actor, idr, usd, gbp, a, b);await db.SaveChangesAsync();
        var service = ExchangeRateService(db);var principal = Principal(actor);
        var common = await service.CreateAsync(principal, new(usd.Id, new(2026, 11, 4), 16000m, "Common base"));
        Assert.True(common.Succeeded, common.Error);
        Assert.Equal(idr.Id, (await db.ExchangeRates.SingleAsync()).BaseCurrencyId);

        b.BaseCurrencyId = usd.Id;await db.SaveChangesAsync();
        var ambiguous = await service.CreateAsync(principal, new(gbp.Id, new(2026, 11, 4), 1.2m, "Ambiguous"));
        Assert.False(ambiguous.Succeeded);
        Assert.Single(await db.ExchangeRates.ToListAsync());
        db.UserWorkspaceSelections.Add(new() { UserId = actor.Id, CompanyId = b.Id });
        await db.SaveChangesAsync();await db.ConfigureRecordScopeAsync(principal);
        var selected = await service.CreateAsync(principal, new(gbp.Id, new(2026, 11, 4), 1.2m, "Selected company"));
        Assert.True(selected.Succeeded, selected.Error);
        Assert.Equal(usd.Id, (await db.ExchangeRates.SingleAsync(x => x.CurrencyId == gbp.Id)).BaseCurrencyId);
    }

    [Fact]
    public void System_iso_catalog_contains_current_code_numeric_and_minor_unit_metadata()
    {
        Assert.Equal(177, IsoCurrencyCatalog.All.Count);
        Assert.Equal("360", IsoCurrencyCatalog.Find("idr")!.NumericCode);
        Assert.Equal(0, IsoCurrencyCatalog.Find("JPY")!.MinorUnitDigits);
        Assert.Null(IsoCurrencyCatalog.Find("BGN"));
    }

    [Fact]
    public async Task Currency_uses_generated_internal_code_and_protects_company_base()
    {
        await using var db = CreateDatabase();
        var actor = User();
        db.Users.Add(actor);
        await db.SaveChangesAsync();
        var service = CurrencyService(db);

        var created = await service.CreateAsync(
            Principal(actor),
            CreateCurrency("IDR", "360", "Indonesian Rupiah", "Rp"));

        Assert.True(created.Succeeded, created.Error);
        Assert.Equal("CUR0001", created.Code);
        var currency = await db.Currencies.SingleAsync();
        Assert.Equal("IDR", currency.CurrencyCode);
        Assert.Equal(1, await db.AuditLogs.CountAsync());
        db.Companies.Add(Company(actor.Id, currency.Id));
        await db.SaveChangesAsync();

        var deactivate = await service.UpdateAsync(
            Principal(actor),
            UpdateCurrency(currency, isActive: false));
        var delete = await service.SoftDeleteAsync(
            Principal(actor),
            currency.Id,
            currency.Version);

        Assert.False(deactivate.Succeeded);
        Assert.Contains("Base Currency", deactivate.Error);
        Assert.False(delete.Succeeded);
        Assert.Contains("Base Currency", delete.Error);
    }

    [Fact]
    public async Task Currency_financial_metadata_locks_after_first_exchange_rate()
    {
        await using var db = CreateDatabase();
        var actor = User();
        var idr = Currency("CUR0001", "IDR", "360", "Rupiah");
        var usd = Currency("CUR0002", "USD", "840", "US Dollar");
        db.AddRange(actor, Company(actor.Id, idr.Id), idr, usd);
        await db.SaveChangesAsync();
        var rateService = ExchangeRateService(db);
        var createdRate = await rateService.CreateAsync(
            Principal(actor),
            new CreateExchangeRateCommand(
                usd.Id,
                new DateOnly(2026, 7, 1),
                16250m,
                "Initial"));
        Assert.True(createdRate.Succeeded, createdRate.Error);
        var currencyService = CurrencyService(db);

        var changed = await currencyService.UpdateAsync(
            Principal(actor),
            UpdateCurrency(
                usd,
                currencyCode: "EUR",
                isoCode: "EUR",
                isoNumericCode: "978"));

        Assert.False(changed.Succeeded);
        Assert.Contains("terkunci", changed.Error);
    }

    [Fact]
    public async Task Currency_financial_metadata_locks_after_price_list_usage()
    {
        await using var db = CreateDatabase();
        var actor = User();
        var idr = Currency("CUR0001", "IDR", "360", "Rupiah");
        var usd = Currency("CUR0002", "USD", "840", "US Dollar");
        db.AddRange(actor, Company(actor.Id, idr.Id), idr, usd);
        db.SalesPriceLists.Add(new SalesPriceList
        {
            Code = "SPL0001",
            Name = "USD Sales",
            CurrencyId = usd.Id,
            CreatedBy = actor.Id,
            UpdatedBy = actor.Id
        });
        await db.SaveChangesAsync();

        var changed = await CurrencyService(db).UpdateAsync(
            Principal(actor),
            UpdateCurrency(
                usd,
                currencyCode: "EUR",
                isoCode: "EUR",
                isoNumericCode: "978"));

        Assert.False(changed.Succeeded);
        Assert.Contains("terkunci", changed.Error);
    }

    [Fact]
    public async Task Currency_financial_metadata_locks_after_partner_bank_account_usage()
    {
        await using var db = CreateDatabase();
        var actor = User();
        var idr = Currency("CUR0001", "IDR", "360", "Rupiah");
        var usd = Currency("CUR0002", "USD", "840", "US Dollar");
        var partner = new BusinessPartner
        {
            Code = "BP0001",
            Name = "Partner",
            PartnerType = "Both"
        };
        var bank = new Bank
        {
            Code = "BNK0001",
            BankCode = "001",
            Name = "Bank",
            BankType = BankTypes.Commercial,
            CountryCode = "ID"
        };
        var account = new PartnerBankAccount
        {
            BusinessPartnerId = partner.Id,
            Code = "PBA00001",
            BankId = bank.Id,
            AccountNumberEncrypted = [1, 2, 3],
            EncryptionKeyReference = "test:v1",
            AccountNumberHash = new string('A', 64),
            AccountNumberLast4 = "0001",
            AccountHolderName = "Holder",
            CurrencyId = usd.Id,
            Purpose = BankAccountPurposes.Both,
            CreatedBy = actor.Id,
            UpdatedBy = actor.Id
        };
        db.AddRange(
            actor,
            Company(actor.Id, idr.Id),
            idr,
            usd,
            partner,
            bank,
            account);
        await db.SaveChangesAsync();

        var changed = await CurrencyService(db).UpdateAsync(
            Principal(actor),
            UpdateCurrency(
                usd,
                currencyCode: "EUR",
                isoCode: "EUR",
                isoNumericCode: "978"));

        Assert.False(changed.Succeeded);
        Assert.Contains("terkunci", changed.Error);
    }

    [Fact]
    public async Task Correction_creates_new_current_version_and_old_rate_stays_immutable()
    {
        await using var db = CreateDatabase();
        var actor = User();
        var idr = Currency("CUR0001", "IDR", "360", "Rupiah");
        var usd = Currency("CUR0002", "USD", "840", "US Dollar");
        db.AddRange(actor, Company(actor.Id, idr.Id), idr, usd);
        await db.SaveChangesAsync();
        var service = ExchangeRateService(db);
        var created = await service.CreateAsync(
            Principal(actor),
            new CreateExchangeRateCommand(
                usd.Id,
                new DateOnly(2026, 7, 1),
                16250m,
                "Initial"));
        Assert.True(created.Succeeded, created.Error);
        var first = await db.ExchangeRates.SingleAsync();

        var corrected = await service.CorrectAsync(
            Principal(actor),
            new CorrectExchangeRateCommand(
                first.Id,
                first.Version,
                16275m,
                "Correction"));

        Assert.True(corrected.Succeeded, corrected.Error);
        var versions = await db.ExchangeRates
            .OrderBy(x => x.VersionNo)
            .ToListAsync();
        Assert.Equal(2, versions.Count);
        Assert.False(versions[0].IsCurrent);
        Assert.Null(versions[0].CurrentKey);
        Assert.True(versions[1].IsCurrent);
        Assert.Equal(versions[0].Id, versions[1].SupersedesRateId);
        Assert.Equal(16275m, versions[1].Rate);

        versions[0].Rate = 1m;
        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => db.SaveChangesAsync());
        Assert.Contains("immutable", exception.Message);
    }

    [Fact]
    public async Task Current_rate_cannot_be_closed_without_replacement_version()
    {
        await using var db = CreateDatabase();
        var actor = User();
        var idr = Currency("CUR0001", "IDR", "360", "Rupiah");
        var usd = Currency("CUR0002", "USD", "840", "US Dollar");
        db.AddRange(actor, Company(actor.Id, idr.Id), idr, usd);
        await db.SaveChangesAsync();
        var service = ExchangeRateService(db);
        Assert.True((await service.CreateAsync(
            Principal(actor),
            new CreateExchangeRateCommand(
                usd.Id,
                new DateOnly(2026, 7, 1),
                16250m,
                null))).Succeeded);
        var current = await db.ExchangeRates.SingleAsync();

        current.IsCurrent = false;
        current.CurrentKey = null;
        current.Version++;

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => db.SaveChangesAsync());
        Assert.Contains("immutable", exception.Message);
    }

    [Fact]
    public async Task Resolver_supports_latest_prior_inverse_and_cross_rate_with_warning()
    {
        await using var db = CreateDatabase();
        var actor = User();
        var idr = Currency("CUR0001", "IDR", "360", "Rupiah");
        var usd = Currency("CUR0002", "USD", "840", "US Dollar");
        var eur = Currency("CUR0003", "EUR", "978", "Euro");
        db.AddRange(actor, Company(actor.Id, idr.Id), idr, usd, eur);
        await db.SaveChangesAsync();
        var service = ExchangeRateService(db);
        Assert.True((await service.CreateAsync(
            Principal(actor),
            new CreateExchangeRateCommand(
                usd.Id,
                new DateOnly(2026, 7, 1),
                16250m,
                null))).Succeeded);
        Assert.True((await service.CreateAsync(
            Principal(actor),
            new CreateExchangeRateCommand(
                eur.Id,
                new DateOnly(2026, 7, 1),
                19000m,
                null))).Succeeded);

        var same = await service.ResolveAsync(
            usd.Id,
            usd.Id,
            new DateOnly(2026, 7, 2));
        var direct = await service.ResolveAsync(
            eur.Id,
            idr.Id,
            new DateOnly(2026, 7, 2));
        var inverse = await service.ResolveAsync(
            idr.Id,
            eur.Id,
            new DateOnly(2026, 7, 2));
        var cross = await service.ResolveAsync(
            usd.Id,
            eur.Id,
            new DateOnly(2026, 7, 2));

        Assert.True(same.Succeeded);
        Assert.Equal(1m, same.Rate);
        Assert.Equal(19000m, direct.Rate);
        Assert.Single(direct.Warnings);
        Assert.Equal(
            decimal.Round(1m / 19000m, 12),
            inverse.Rate);
        Assert.Single(inverse.Warnings);
        Assert.Equal(
            decimal.Round(16250m / 19000m, 12),
            cross.Rate);
        Assert.Equal(2, cross.Warnings.Count);
    }

    private static CurrencyService CurrencyService(
        ApplicationDbContext db) =>
        new(
            db,
            new AllowAllPermissionChecker(),
            new MasterCodeService(db),
            new AuditService(db));

    private static ExchangeRateService ExchangeRateService(
        ApplicationDbContext db) =>
        new(
            db,
            new AllowAllPermissionChecker(),
            new AuditService(db));

    private static ApplicationDbContext CreateDatabase()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;
        return new ApplicationDbContext(options);
    }

    private static ApplicationUser User() => new()
    {
        Id = Guid.NewGuid(),
        UserName = "tester",
        NormalizedUserName = "TESTER",
        Email = "tester@example.test",
        NormalizedEmail = "TESTER@EXAMPLE.TEST",
        EmailCanonical = "tester@example.test",
        FullName = "Test User",
        Status = UserStatuses.Active
    };

    private static Company Company(
        Guid actorId,
        Guid baseCurrencyId) => new()
    {
        Code = "CMP0001",
        DisplayName = "Test Company",
        LegalName = "Test Company",
        BaseCurrencyId = baseCurrencyId,
        Timezone = "Asia/Jakarta",
        DefaultLanguage = "id-ID",
        CreatedBy = actorId,
        UpdatedBy = actorId
    };

    private static Currency Currency(
        string code,
        string currencyCode,
        string isoNumericCode,
        string name) => new()
    {
        Code = code,
        CurrencyCode = currencyCode,
        IsoCode = currencyCode,
        IsoNumericCode = isoNumericCode,
        Name = name,
        Symbol = currencyCode,
        MinorUnitDigits = 2,
        RoundingIncrement = 0.01m,
        IsIsoCurrency = true
    };

    private static CreateCurrencyCommand CreateCurrency(
        string currencyCode,
        string numericCode,
        string name,
        string symbol) =>
        new(
            null,
            currencyCode,
            currencyCode,
            numericCode,
            name,
            symbol,
            2,
            0.01m,
            CurrencySymbolPositions.Before,
            true,
            true,
            true,
            null);

    private static UpdateCurrencyCommand UpdateCurrency(
        Currency currency,
        bool isActive = true,
        string? currencyCode = null,
        string? isoCode = null,
        string? isoNumericCode = null) =>
        new(
            currency.Id,
            currency.Version,
            currency.ReferenceCode,
            currencyCode ?? currency.CurrencyCode,
            isoCode ?? currency.IsoCode,
            isoNumericCode ?? currency.IsoNumericCode,
            currency.Name,
            currency.Symbol,
            currency.MinorUnitDigits,
            currency.RoundingIncrement,
            currency.SymbolPosition,
            currency.IsIsoCurrency,
            currency.IsSalesEnabled,
            currency.IsPurchaseEnabled,
            isActive,
            currency.InternalNote);

    private static ClaimsPrincipal Principal(ApplicationUser user) =>
        new(new ClaimsIdentity(
        [
            new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new Claim(ClaimTypes.Name, user.UserName!)
        ], "Test"));

    private sealed class AllowAllPermissionChecker : IPermissionChecker
    {
        public Task<bool> HasPermissionAsync(
            ClaimsPrincipal principal,
            string resource,
            string action) => Task.FromResult(true);
    }
}
