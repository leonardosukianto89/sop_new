using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Finance;
using SOPDB.Finance;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Core;
using SOPMODEL.Entities.Finance;
using SOPMODEL.Entities.MasterData;

namespace SOP.Tests;

public sealed partial class GeneralJournalServiceTests
{
    [Theory]
    [InlineData(JournalEntrySources.Operational)]
    [InlineData(JournalEntrySources.Opening)]
    public async Task Operational_and_opening_journals_require_source_correction_instead_of_manual_reversal(string source)
    {
        await using var db = CreateDatabase();var seed = await SeedAsync(db);var principal = Principal(seed.User);
        var journal = new JournalEntry { Number = "SOURCE-CORRECTION", SourceType = source, BranchId = seed.Branch.Id, Status = JournalEntryStatuses.Posted,
            Description = "Immutable source posting", TotalDebit = 100, TotalCredit = 100, CreatedBy = seed.User.Id, UpdatedBy = seed.User.Id };
        db.JournalEntries.Add(journal);
        db.JournalEntryLines.AddRange(new JournalEntryLine { JournalEntryId = journal.Id, LineNumber = 1, FinanceAccountId = seed.CashAccount.Id, DebitAmount = 100, BaseDebitAmount = 100, CreatedBy = seed.User.Id },
            new JournalEntryLine { JournalEntryId = journal.Id, LineNumber = 2, FinanceAccountId = seed.RevenueAccount.Id, CreditAmount = 100, BaseCreditAmount = 100, CreatedBy = seed.User.Id });
        await db.SaveChangesAsync();
        var result = await Service(db).ReverseAsync(new(journal.Id, journal.Version, new(2026, 7, 10), "Require source correction"), principal);
        Assert.False(result.Succeeded);Assert.Single(await db.JournalEntries.ToListAsync());Assert.Equal(JournalEntryStatuses.Posted, journal.Status);Assert.Empty(await db.AuditLogs.ToListAsync());
    }

    [Fact]
    public async Task Create_add_lines_submit_approve_and_post_marks_accounts()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db);
        var service = Service(db);
        var principal = Principal(seed.User);

        var created = await service.CreateAsync(
            new CreateJournalEntryCommand(
                seed.Branch.Id,
                new DateOnly(2026, 7, 10),
                new DateOnly(2026, 7, 10),
                seed.Currency.Id,
                "MAN-001",
                "Manual journal unit test",
                "journal-test-001"),
            principal);
        Assert.True(created.Succeeded, string.Join("; ", created.Errors ?? []));
        Assert.Equal("GL00001", created.Number);

        foreach (var command in BalancedLines(created.Id!.Value, seed))
        {
            var added = await service.AddLineAsync(command, principal);
            Assert.True(added.Succeeded, string.Join("; ", added.Errors ?? []));
        }

        var journal = await db.JournalEntries.SingleAsync(x => x.Id == created.Id);
        Assert.Equal(125m, journal.TotalDebit);
        Assert.Equal(125m, journal.TotalCredit);

        var submitted = await service.SubmitAsync(journal.Id, journal.Version, principal);
        Assert.True(submitted.Succeeded, string.Join("; ", submitted.Errors ?? []));
        await db.Entry(journal).ReloadAsync();
        Assert.Equal(JournalEntryStatuses.PendingApproval, journal.Status);

        var approved = await service.ApproveAsync(journal.Id, journal.Version, principal);
        Assert.True(approved.Succeeded, string.Join("; ", approved.Errors ?? []));
        await db.Entry(journal).ReloadAsync();
        Assert.Equal(JournalEntryStatuses.Approved, journal.Status);

        var posted = await service.PostAsync(journal.Id, journal.Version, principal);
        Assert.True(posted.Succeeded, string.Join("; ", posted.Errors ?? []));
        await db.Entry(journal).ReloadAsync();
        Assert.Equal(JournalEntryStatuses.Posted, journal.Status);
        Assert.NotNull(journal.PostedAt);

        var cash = await db.FinanceAccounts.SingleAsync(
            x => x.Id == seed.CashAccount.Id);
        Assert.True(cash.HasPostedActivity);
        Assert.NotNull(cash.FirstPostedAt);
        Assert.True(await db.AuditLogs.CountAsync(x =>
            x.Resource == PermissionResources.GeneralJournal) >= 7);
    }

    [Fact]
    public async Task Submit_rejects_unbalanced_journal()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db);
        var service = Service(db);
        var principal = Principal(seed.User);
        var created = await service.CreateAsync(
            Header(seed, "Unbalanced"),
            principal);
        Assert.True(created.Succeeded, string.Join("; ", created.Errors ?? []));

        var debit = await service.AddLineAsync(
            new AddJournalEntryLineCommand(
                created.Id!.Value,
                seed.CashAccount.Id,
                null,
                null,
                null,
                seed.Currency.Id,
                100m,
                0m,
                1m,
                "Debit only"),
            principal);
        Assert.True(debit.Succeeded, string.Join("; ", debit.Errors ?? []));
        var credit = await service.AddLineAsync(
            new AddJournalEntryLineCommand(
                created.Id.Value,
                seed.RevenueAccount.Id,
                null,
                null,
                null,
                seed.Currency.Id,
                0m,
                90m,
                1m,
                "Credit short"),
            principal);
        Assert.True(credit.Succeeded, string.Join("; ", credit.Errors ?? []));

        var journal = await db.JournalEntries.SingleAsync(x => x.Id == created.Id);
        var submitted = await service.SubmitAsync(
            journal.Id,
            journal.Version,
            principal);

        Assert.False(submitted.Succeeded);
        Assert.Contains("belum balance", string.Join("; ", submitted.Errors ?? []));
        Assert.Equal(JournalEntryStatuses.Draft, journal.Status);
    }

    [Fact]
    public async Task Reverse_posted_journal_creates_posted_reversal()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db);
        var service = Service(db);
        var principal = Principal(seed.User);
        var journal = await CreatePostedAsync(db, service, seed, principal);

        var reversed = await service.ReverseAsync(
            new ReverseJournalEntryCommand(
                journal.Id,
                journal.Version,
                new DateOnly(2026, 7, 20),
                "Correct wrong accrual"),
            principal);

        Assert.True(reversed.Succeeded, string.Join("; ", reversed.Errors ?? []));
        await db.Entry(journal).ReloadAsync();
        Assert.Equal(JournalEntryStatuses.Reversed, journal.Status);
        Assert.Equal(reversed.Id, journal.ReversalJournalEntryId);
        var reversal = await db.JournalEntries.SingleAsync(x => x.Id == reversed.Id);
        Assert.Equal(JournalEntryStatuses.Posted, reversal.Status);
        Assert.Equal(journal.Id, reversal.ReversalOfJournalEntryId);
        Assert.Equal(journal.TotalDebit, reversal.TotalDebit);
        Assert.Equal(journal.TotalCredit, reversal.TotalCredit);

        var originalFirst = await db.JournalEntryLines.AsNoTracking()
            .Where(x => x.JournalEntryId == journal.Id)
            .OrderBy(x => x.LineNumber)
            .FirstAsync();
        var reversalFirst = await db.JournalEntryLines.AsNoTracking()
            .Where(x => x.JournalEntryId == reversal.Id)
            .OrderBy(x => x.LineNumber)
            .FirstAsync();
        Assert.Equal(originalFirst.CreditAmount, reversalFirst.DebitAmount);
        Assert.Equal(originalFirst.DebitAmount, reversalFirst.CreditAmount);
    }

    [Fact]
    public async Task Db_context_rejects_line_change_after_posted()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db);
        var service = Service(db);
        var journal = await CreatePostedAsync(
            db,
            service,
            seed,
            Principal(seed.User));
        var line = await db.JournalEntryLines.FirstAsync(
            x => x.JournalEntryId == journal.Id);

        line.Description = "Mutasi setelah posted";
        line.Version++;
        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => db.SaveChangesAsync());

        Assert.Contains("Line General Journal", exception.Message);
    }

    [Fact]
    public async Task Create_rejects_hard_closed_finance_period()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db);
        var service = Service(db);

        var result = await service.CreateAsync(
            new CreateJournalEntryCommand(
                seed.Branch.Id,
                new DateOnly(2026, 1, 15),
                new DateOnly(2026, 1, 15),
                seed.Currency.Id,
                null,
                "Should be rejected",
                null),
            Principal(seed.User));

        Assert.False(result.Succeeded);
        Assert.Contains("HardClosed", string.Join("; ", result.Errors ?? []));
    }

    [Fact]
    public async Task Update_header_updates_draft_and_rejects_stale_version()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db);
        var service = Service(db);
        var principal = Principal(seed.User);
        var created = await service.CreateAsync(
            Header(seed, "Original description"),
            principal);
        Assert.True(created.Succeeded, string.Join("; ", created.Errors ?? []));
        var journal = await db.JournalEntries.SingleAsync(x => x.Id == created.Id);

        var updated = await service.UpdateHeaderAsync(
            new UpdateJournalEntryHeaderCommand(
                journal.Id,
                journal.Version,
                seed.Branch.Id,
                new DateOnly(2026, 7, 11),
                new DateOnly(2026, 7, 11),
                seed.Currency.Id,
                "REF-UPDATED",
                "Updated through Integration API"),
            principal);

        Assert.True(updated.Succeeded, string.Join("; ", updated.Errors ?? []));
        await db.Entry(journal).ReloadAsync();
        Assert.Equal(new DateOnly(2026, 7, 11), journal.DocumentDate);
        Assert.Equal("REF-UPDATED", journal.ReferenceNumber);
        Assert.Equal("Updated through Integration API", journal.Description);
        Assert.Equal(2, journal.Version);

        var stale = await service.UpdateHeaderAsync(
            new UpdateJournalEntryHeaderCommand(
                journal.Id,
                1,
                seed.Branch.Id,
                new DateOnly(2026, 7, 12),
                new DateOnly(2026, 7, 12),
                seed.Currency.Id,
                null,
                "Stale update"),
            principal);

        Assert.False(stale.Succeeded);
        Assert.Contains("sudah berubah", string.Join("; ", stale.Errors ?? []));
    }

    private static async Task<JournalEntry> CreatePostedAsync(
        ApplicationDbContext db,
        IGeneralJournalService service,
        SeedState seed,
        ClaimsPrincipal principal)
    {
        var created = await service.CreateAsync(Header(seed, "Posted"), principal);
        Assert.True(created.Succeeded, string.Join("; ", created.Errors ?? []));
        foreach (var command in BalancedLines(created.Id!.Value, seed))
        {
            var added = await service.AddLineAsync(command, principal);
            Assert.True(added.Succeeded, string.Join("; ", added.Errors ?? []));
        }
        var journal = await db.JournalEntries.SingleAsync(x => x.Id == created.Id);
        var submitted = await service.SubmitAsync(journal.Id, journal.Version, principal);
        Assert.True(submitted.Succeeded, string.Join("; ", submitted.Errors ?? []));
        await db.Entry(journal).ReloadAsync();
        var approved = await service.ApproveAsync(journal.Id, journal.Version, principal);
        Assert.True(approved.Succeeded, string.Join("; ", approved.Errors ?? []));
        await db.Entry(journal).ReloadAsync();
        var posted = await service.PostAsync(journal.Id, journal.Version, principal);
        Assert.True(posted.Succeeded, string.Join("; ", posted.Errors ?? []));
        await db.Entry(journal).ReloadAsync();
        return journal;
    }

    private static CreateJournalEntryCommand Header(
        SeedState seed,
        string description) =>
        new(
            seed.Branch.Id,
            new DateOnly(2026, 7, 10),
            new DateOnly(2026, 7, 10),
            seed.Currency.Id,
            null,
            description,
            null);

    private static IReadOnlyList<AddJournalEntryLineCommand> BalancedLines(
        Guid journalEntryId,
        SeedState seed) =>
    [
        new(
            journalEntryId,
            seed.CashAccount.Id,
            seed.Department.Id,
            seed.Partner.Id,
            seed.Product.Id,
            seed.Currency.Id,
            100m,
            0m,
            1m,
            "Cash debit"),
        new(
            journalEntryId,
            seed.ExpenseAccount.Id,
            seed.Department.Id,
            seed.Partner.Id,
            seed.Product.Id,
            seed.Currency.Id,
            25m,
            0m,
            1m,
            "Expense debit"),
        new(
            journalEntryId,
            seed.RevenueAccount.Id,
            seed.Department.Id,
            seed.Partner.Id,
            seed.Product.Id,
            seed.Currency.Id,
            0m,
            125m,
            1m,
            "Revenue credit")
    ];

    private static GeneralJournalService Service(ApplicationDbContext db) =>
        new(
            db,
            new AllowAllPermissionChecker(),
            new TransactionNumberService(db),
            new AuditService(db));

    private static ApplicationDbContext CreateDatabase()
    {
        var options =
            new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
                .Options;
        return new ApplicationDbContext(options);
    }

    private static async Task<SeedState> SeedAsync(ApplicationDbContext db)
    {
        var user = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            UserName = "journal-tester",
            NormalizedUserName = "JOURNAL-TESTER",
            Email = "journal@example.test",
            NormalizedEmail = "JOURNAL@EXAMPLE.TEST",
            EmailCanonical = "journal@example.test",
            FullName = "Journal Tester",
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
        var company = new Company
        {
            Code = "CMP0001",
            LegalName = "Demo Company",
            DisplayName = "Demo Company",
            TaxId = "010000000000000",
            BaseCurrencyId = currency.Id
        };
        var branch = new Branch
        {
            CompanyId = company.Id,
            Code = "BR0001",
            Name = "Head Office",
            IsHeadOffice = true,
            IsActive = true
        };
        var department = new Department
        {
            CompanyId = company.Id,
            BranchId = branch.Id,
            Code = "DP0001",
            Name = "Finance",
            IsActive = true
        };
        var partner = new BusinessPartner
        {
            Code = "BP0001",
            Name = "Customer Test",
            PartnerType = "Customer",
            IsActive = true
        };
        var category = new ProductCategory
        {
            Code = "PC0001",
            Name = "Category",
            IsActive = true
        };
        var brand = new ProductBrand
        {
            Code = "PB0001",
            Name = "Brand",
            IsActive = true
        };
        var type = new ProductTypeMaster
        {
            Code = "PT0001",
            Name = "Stock",
            IsActive = true
        };
        var uomCategory = new UomCategory
        {
            Code = "UC0001",
            Name = "Unit",
            IsActive = true
        };
        var unit = new UnitOfMeasure
        {
            Code = "UOM001",
            Name = "Piece",
            Symbol = "pcs",
            UomCategoryId = uomCategory.Id,
            IsReferenceUom = true,
            IsActive = true
        };
        var product = new Product
        {
            Code = "PR0001",
            Name = "Demo Product",
            CategoryId = category.Id,
            BrandId = brand.Id,
            ProductTypeMasterId = type.Id,
            ProductType = "Stock",
            DefaultUom = unit.Code,
            TrackingType = "None",
            ValuationMethod = "MovingAverage",
            PickingStrategy = "FIFO",
            IsSellable = true,
            IsPurchasable = true,
            IsInventoryItem = true,
            IsActive = true
        };
        var assetType = new FinanceAccountType
        {
            Code = "AST",
            Name = "Assets",
            SystemType = FinanceAccountSystemTypes.Asset,
            NormalBalance = FinanceAccountNormalBalances.Debit,
            CreatedBy = user.Id,
            UpdatedBy = user.Id
        };
        var revenueType = new FinanceAccountType
        {
            Code = "REV",
            Name = "Revenue",
            SystemType = FinanceAccountSystemTypes.Revenue,
            NormalBalance = FinanceAccountNormalBalances.Credit,
            CreatedBy = user.Id,
            UpdatedBy = user.Id
        };
        var expenseType = new FinanceAccountType
        {
            Code = "EXP",
            Name = "Expense",
            SystemType = FinanceAccountSystemTypes.Expense,
            NormalBalance = FinanceAccountNormalBalances.Debit,
            CreatedBy = user.Id,
            UpdatedBy = user.Id
        };
        var cashSubtype = new FinanceAccountSubtype
        {
            Code = "CASH",
            Name = "Cash",
            AccountTypeId = assetType.Id,
            SystemBehaviorKey = "CASH",
            IsActive = true,
            CreatedBy = user.Id,
            UpdatedBy = user.Id
        };
        var revenueSubtype = new FinanceAccountSubtype
        {
            Code = "SALES",
            Name = "Sales",
            AccountTypeId = revenueType.Id,
            SystemBehaviorKey = "SALES",
            IsActive = true,
            CreatedBy = user.Id,
            UpdatedBy = user.Id
        };
        var expenseSubtype = new FinanceAccountSubtype
        {
            Code = "EXP",
            Name = "Expense",
            AccountTypeId = expenseType.Id,
            SystemBehaviorKey = "EXPENSE",
            IsActive = true,
            CreatedBy = user.Id,
            UpdatedBy = user.Id
        };
        var cashAccount = Account(
            "ACC00001",
            "1100",
            "Cash",
            assetType,
            cashSubtype,
            currency.Id,
            user.Id);
        var revenueAccount = Account(
            "ACC00002",
            "4100",
            "Revenue",
            revenueType,
            revenueSubtype,
            currency.Id,
            user.Id);
        var expenseAccount = Account(
            "ACC00003",
            "5100",
            "Expense",
            expenseType,
            expenseSubtype,
            currency.Id,
            user.Id);
        var fiscalYear = new FiscalYear
        {
            Code = "FY2026",
            Name = "Fiscal 2026",
            CalendarType = FiscalCalendarTypes.Monthly,
            StartDate = new DateOnly(2026, 1, 1),
            EndDate = new DateOnly(2026, 12, 31),
            Status = FiscalYearStatuses.Open,
            CreatedBy = user.Id,
            UpdatedBy = user.Id
        };
        var hardClosed = new FiscalPeriod
        {
            FiscalYearId = fiscalYear.Id,
            PeriodNo = 1,
            Name = "January",
            StartDate = new DateOnly(2026, 1, 1),
            EndDate = new DateOnly(2026, 1, 31),
            Status = FiscalPeriodStatuses.HardClosed,
            CreatedBy = user.Id,
            UpdatedBy = user.Id,
            HardClosedBy = user.Id,
            HardClosedAt = DateTime.UtcNow
        };
        var open = new FiscalPeriod
        {
            FiscalYearId = fiscalYear.Id,
            PeriodNo = 7,
            Name = "July",
            StartDate = new DateOnly(2026, 7, 1),
            EndDate = new DateOnly(2026, 7, 31),
            Status = FiscalPeriodStatuses.Open,
            CreatedBy = user.Id,
            UpdatedBy = user.Id
        };
        db.Users.Add(user);
        db.Currencies.Add(currency);
        db.Companies.Add(company);
        db.Branches.Add(branch);
        db.Departments.Add(department);
        db.BusinessPartners.Add(partner);
        db.ProductCategories.Add(category);
        db.ProductBrands.Add(brand);
        db.ProductTypes.Add(type);
        db.UomCategories.Add(uomCategory);
        db.UnitsOfMeasure.Add(unit);
        db.Products.Add(product);
        db.FinanceAccountTypes.AddRange(assetType, revenueType, expenseType);
        db.FinanceAccountSubtypes.AddRange(
            cashSubtype,
            revenueSubtype,
            expenseSubtype);
        db.FinanceAccounts.AddRange(
            cashAccount,
            revenueAccount,
            expenseAccount);
        db.FiscalYears.Add(fiscalYear);
        db.FiscalPeriods.AddRange(hardClosed, open);
        db.FiscalPeriodModuleLocks.AddRange(
            new FiscalPeriodModuleLock
            {
                FiscalPeriodId = hardClosed.Id,
                Module = FiscalModules.Finance,
                Status = FiscalPeriodStatuses.HardClosed,
                UpdatedBy = user.Id,
                ClosedBy = user.Id,
                ClosedAt = DateTime.UtcNow
            },
            new FiscalPeriodModuleLock
            {
                FiscalPeriodId = open.Id,
                Module = FiscalModules.Finance,
                Status = FiscalPeriodStatuses.Open,
                UpdatedBy = user.Id
            });
        await db.SaveChangesAsync();
        return new SeedState(
            user,
            branch,
            department,
            partner,
            product,
            currency,
            cashAccount,
            revenueAccount,
            expenseAccount);
    }

    private static FinanceAccount Account(
        string code,
        string accountNumber,
        string name,
        FinanceAccountType type,
        FinanceAccountSubtype subtype,
        Guid currencyId,
        Guid userId) =>
        new()
        {
            Code = code,
            AccountNumber = accountNumber,
            Name = name,
            AccountTypeId = type.Id,
            AccountSubtypeId = subtype.Id,
            NormalBalance = type.NormalBalance,
            IsPostable = true,
            AllowManualJournal = true,
            Status = FinanceAccountStatuses.Active,
            CurrencyId = currencyId,
            CreatedBy = userId,
            UpdatedBy = userId
        };

    private static ClaimsPrincipal Principal(ApplicationUser user) =>
        new(new ClaimsIdentity(
            [new Claim(ClaimTypes.NameIdentifier, user.Id.ToString())],
            "Test"));

    private sealed class AllowAllPermissionChecker : IPermissionChecker
    {
        public Task<bool> HasPermissionAsync(
            ClaimsPrincipal principal,
            string resource,
            string action) => Task.FromResult(true);
    }

    private sealed record SeedState(
        ApplicationUser User,
        Branch Branch,
        Department Department,
        BusinessPartner Partner,
        Product Product,
        Currency Currency,
        FinanceAccount CashAccount,
        FinanceAccount RevenueAccount,
        FinanceAccount ExpenseAccount);
}
