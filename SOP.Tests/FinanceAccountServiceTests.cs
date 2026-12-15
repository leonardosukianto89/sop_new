using System.Security.Claims;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.MasterData;
using SOPDB.MasterData;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;
using SOPMODEL.Entities;
using SOPMODEL.Entities.MasterData;

namespace SOP.Tests;

public sealed class FinanceAccountServiceTests
{
    [Fact]
    public async Task Reference_report_can_count_accounts_across_currencies_without_combining_monetary_values()
    {
        await using var db = CreateDatabase(); var seed = await SeedAsync(db); seed.User.IsBuiltinAdmin = true;
        var usd = new Currency { Code = "CUR-USD", CurrencyCode = "USD", Name = "US Dollar", Symbol = "$", IsoCode = "USD", IsoNumericCode = "840" };
        db.Currencies.Add(usd); await db.SaveChangesAsync();
        Assert.True((await Service(db).CreateDraftAsync(Principal(seed.User), Command(seed, "1100", "IDR cash", true))).Succeeded);
        Assert.True((await Service(db).CreateDraftAsync(Principal(seed.User), Command(seed, "1101", "USD cash", true) with { CurrencyId = usd.Id })).Succeeded);
        var report = new SOPMODEL.Entities.Reporting.ReportDefinition { DatasetCode = "FinanceReference", RequiredResource = PermissionResources.FinanceAccount,
            ColumnJson = "[]", AggregateJson = "[{\"field\":\"*\",\"operation\":\"count\",\"alias\":\"accountCount\"}]" };
        var table = await new SOPDB.Reporting.ReportDataEngine(db).ReadAsync(report, Principal(seed.User), null, "{}", "[]", "[]", 100, default);
        Assert.Equal(2, Convert.ToInt32(Assert.Single(table.Rows)["accountCount"]));
    }

    [Fact]
    public async Task Create_draft_generates_internal_code_and_derives_normal_balance()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db);
        var service = Service(db);

        var result = await service.CreateDraftAsync(
            Principal(seed.User),
            Command(seed, "1100", "Cash", isPostable: true));

        Assert.True(result.Succeeded, result.Error);
        Assert.Equal("ACC00001", result.Code);
        var account = await db.FinanceAccounts.SingleAsync();
        Assert.Equal(FinanceAccountStatuses.Draft, account.Status);
        Assert.Equal(FinanceAccountNormalBalances.Debit, account.NormalBalance);
        Assert.Contains(
            await db.AuditLogs.ToListAsync(),
            x => x.Action == "CREATE_DRAFT" &&
                 x.Resource == PermissionResources.FinanceAccount);
    }

    [Fact]
    public async Task Administrator_can_add_extensible_subtype_with_system_behavior()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db);
        var service = Service(db);

        var created = await service.CreateSubtypeAsync(
            Principal(seed.User),
            new CreateFinanceAccountSubtypeCommand(
                "OCA",
                "Other Current Asset",
                seed.AssetType.Id,
                "OTHER_CURRENT_ASSET"));
        Assert.True(created.Succeeded, created.Error);
        var subtype = await db.FinanceAccountSubtypes.SingleAsync(
            x => x.Id == created.EntityId);
        Assert.False(subtype.IsSystem);
        Assert.Equal("OTHER_CURRENT_ASSET", subtype.SystemBehaviorKey);

        var duplicate = await service.CreateSubtypeAsync(
            Principal(seed.User),
            new CreateFinanceAccountSubtypeCommand(
                "OCA2",
                "Duplicate Behavior",
                seed.AssetType.Id,
                "other_current_asset"));
        Assert.False(duplicate.Succeeded);
        Assert.Contains("digunakan", duplicate.Error!);
    }

    [Fact]
    public async Task Creator_can_submit_and_self_approve_create()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db);
        var service = Service(db);
        var principal = Principal(seed.User);
        var created = await service.CreateDraftAsync(
            principal,
            Command(seed, "1100", "Cash", isPostable: true));
        var account = await db.FinanceAccounts.SingleAsync();

        var submitted = await service.SubmitAsync(
            principal,
            new SubmitFinanceAccountChangeCommand(
                account.Id,
                null,
                account.Version));
        Assert.True(submitted.Succeeded, submitted.Error);
        var request = await db.FinanceAccountChangeRequests.SingleAsync();
        Assert.Equal(FinanceAccountApprovalStatuses.Pending, request.Status);
        Assert.Equal(FinanceAccountChangeTypes.Create, request.ChangeType);

        var approved = await service.ApproveAsync(
            principal,
            new DecideFinanceAccountChangeCommand(
                request.Id,
                request.Version,
                "Valid."));

        Assert.True(approved.Succeeded, approved.Error);
        await db.Entry(account).ReloadAsync();
        await db.Entry(request).ReloadAsync();
        Assert.Equal(FinanceAccountStatuses.Active, account.Status);
        Assert.Equal(FinanceAccountApprovalStatuses.Approved, request.Status);
        Assert.Equal(seed.User.Id, request.DecidedBy);
    }

    [Fact]
    public async Task Revision_does_not_change_live_account_until_approved()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db);
        var service = Service(db);
        var principal = Principal(seed.User);
        var account = await CreateApprovedAsync(
            service,
            db,
            principal,
            Command(seed, "1100", "Cash", isPostable: true));

        var started = await service.StartRevisionAsync(
            principal,
            new StartFinanceAccountRevisionCommand(
                account.Id,
                account.Version));
        Assert.True(started.Succeeded, started.Error);
        var request = await db.FinanceAccountChangeRequests
            .OrderByDescending(x => x.RevisionNo)
            .FirstAsync();
        var proposal = FinanceAccountService.Deserialize(
            request.ProposedDataJson) with
        {
            Name = "Cash and Bank",
            Status = FinanceAccountStatuses.Inactive
        };
        request.ProposedDataJson =
            FinanceAccountService.Serialize(proposal);
        request.Version++;
        await db.SaveChangesAsync();

        var submitted = await service.SubmitAsync(
            principal,
            new SubmitFinanceAccountChangeCommand(
                account.Id,
                request.Id,
                request.Version));
        Assert.True(submitted.Succeeded, submitted.Error);
        await db.Entry(account).ReloadAsync();
        Assert.Equal("Cash", account.Name);
        Assert.Equal(FinanceAccountStatuses.Active, account.Status);

        await db.Entry(request).ReloadAsync();
        var approved = await service.ApproveAsync(
            principal,
            new DecideFinanceAccountChangeCommand(
                request.Id,
                request.Version,
                null));
        Assert.True(approved.Succeeded, approved.Error);
        await db.Entry(account).ReloadAsync();
        Assert.Equal("Cash and Bank", account.Name);
        Assert.Equal(FinanceAccountStatuses.Inactive, account.Status);
    }

    [Fact]
    public async Task Control_account_forces_manual_journal_off()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db);
        var service = Service(db);

        var command = Command(
            seed,
            "2100",
            "Accounts Payable",
            isPostable: true) with
        {
            AccountTypeId = seed.LiabilityType.Id,
            AccountSubtypeId = seed.PayableSubtype.Id,
            IsControlAccount = true,
            AllowManualJournal = true,
            RequiresReconciliation = true,
            SystemAccountKey = "AP"
        };
        var result = await service.CreateDraftAsync(
            Principal(seed.User),
            command);

        Assert.True(result.Succeeded, result.Error);
        var account = await db.FinanceAccounts.SingleAsync();
        Assert.True(account.IsControlAccount);
        Assert.False(account.AllowManualJournal);
    }

    [Fact]
    public async Task Hierarchy_rejects_posting_parent_and_cycle()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db);
        var service = Service(db);
        var principal = Principal(seed.User);
        var postingParent = await CreateApprovedAsync(
            service,
            db,
            principal,
            Command(seed, "1100", "Posting Parent", isPostable: true));

        var invalidChild = await service.CreateDraftAsync(
            principal,
            Command(seed, "1110", "Child") with
            {
                ParentAccountId = postingParent.Id
            });
        Assert.False(invalidChild.Succeeded);
        Assert.Contains("parent", invalidChild.Error!, StringComparison.OrdinalIgnoreCase);

        var root = await CreateApprovedAsync(
            service,
            db,
            principal,
            Command(seed, "1000", "Asset Header"));
        var child = await CreateApprovedAsync(
            service,
            db,
            principal,
            Command(seed, "1200", "Current Asset Header") with
            {
                ParentAccountId = root.Id
            });
        var started = await service.StartRevisionAsync(
            principal,
            new StartFinanceAccountRevisionCommand(root.Id, root.Version));
        Assert.True(started.Succeeded, started.Error);
        var request = await db.FinanceAccountChangeRequests
            .SingleAsync(x => x.Id == started.EntityId);
        request.ProposedDataJson = FinanceAccountService.Serialize(
            FinanceAccountService.Deserialize(request.ProposedDataJson) with
            {
                ParentAccountId = child.Id
            });
        request.Version++;
        await db.SaveChangesAsync();

        var submitted = await service.SubmitAsync(
            principal,
            new SubmitFinanceAccountChangeCommand(
                root.Id,
                request.Id,
                request.Version));
        Assert.False(submitted.Succeeded);
        Assert.Contains("cycle", submitted.Error!, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Posted_account_locks_structure_but_allows_name_revision()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db);
        var service = Service(db);
        var principal = Principal(seed.User);
        var account = await CreateApprovedAsync(
            service,
            db,
            principal,
            Command(seed, "1100", "Cash", isPostable: true));
        account.HasPostedActivity = true;
        account.FirstPostedAt = DateTime.UtcNow;
        account.Version++;
        await db.SaveChangesAsync();

        var started = await service.StartRevisionAsync(
            principal,
            new StartFinanceAccountRevisionCommand(
                account.Id,
                account.Version));
        var request = await db.FinanceAccountChangeRequests
            .SingleAsync(x => x.Id == started.EntityId);
        request.ProposedDataJson = FinanceAccountService.Serialize(
            FinanceAccountService.Deserialize(request.ProposedDataJson) with
            {
                AccountNumber = "1199",
                Name = "Renamed Cash"
            });
        request.Version++;
        await db.SaveChangesAsync();

        var structural = await service.SubmitAsync(
            principal,
            new SubmitFinanceAccountChangeCommand(
                account.Id,
                request.Id,
                request.Version));
        Assert.False(structural.Succeeded);
        Assert.Contains("mengunci", structural.Error!);

        request.ProposedDataJson = FinanceAccountService.Serialize(
            FinanceAccountService.Deserialize(request.ProposedDataJson) with
            {
                AccountNumber = account.AccountNumber
            });
        request.Version++;
        await db.SaveChangesAsync();
        var nameOnly = await service.SubmitAsync(
            principal,
            new SubmitFinanceAccountChangeCommand(
                account.Id,
                request.Id,
                request.Version));
        Assert.True(nameOnly.Succeeded, nameOnly.Error);
    }

    [Fact]
    public async Task Delete_requires_approval_and_rejects_used_account()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db);
        var service = Service(db);
        var principal = Principal(seed.User);
        var account = await CreateApprovedAsync(
            service,
            db,
            principal,
            Command(seed, "1100", "Cash", isPostable: true));

        var requested = await service.RequestDeleteAsync(
            principal,
            new StartFinanceAccountRevisionCommand(
                account.Id,
                account.Version));
        Assert.True(requested.Succeeded, requested.Error);
        await db.Entry(account).ReloadAsync();
        Assert.False(account.IsDeleted);
        var request = await db.FinanceAccountChangeRequests
            .SingleAsync(x => x.Id == requested.EntityId);
        var approved = await service.ApproveAsync(
            principal,
            new DecideFinanceAccountChangeCommand(
                request.Id,
                request.Version,
                null));
        Assert.True(approved.Succeeded, approved.Error);
        await db.Entry(account).ReloadAsync();
        Assert.True(account.IsDeleted);

        var second = await CreateApprovedAsync(
            service,
            db,
            principal,
            Command(seed, "1200", "Bank", isPostable: true));
        second.HasPostedActivity = true;
        second.FirstPostedAt = DateTime.UtcNow;
        second.Version++;
        await db.SaveChangesAsync();
        var denied = await service.RequestDeleteAsync(
            principal,
            new StartFinanceAccountRevisionCommand(
                second.Id,
                second.Version));
        Assert.False(denied.Succeeded);
        Assert.Contains("diposting", denied.Error!);
    }

    [Fact]
    public async Task Delete_approval_page_redirects_to_accessible_account_list()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db);
        var service = Service(db);
        var principal = Principal(seed.User);
        var account = await CreateApprovedAsync(service, db, principal,
            Command(seed, "1100", "Disposable Cash", isPostable: true));
        var requested = await service.RequestDeleteAsync(principal,
            new StartFinanceAccountRevisionCommand(account.Id, account.Version));
        Assert.True(requested.Succeeded, requested.Error);
        var request = await db.FinanceAccountChangeRequests.SingleAsync(x => x.Id == requested.EntityId);
        var http = new Microsoft.AspNetCore.Http.DefaultHttpContext { User = principal };
        var page = new SOP.Pages.FinanceAccounts.EditModel(db, service, new AllowAllPermissionChecker())
        {
            AccountId = account.Id, RequestId = request.Id, ActionVersion = request.Version,
            PageContext = new Microsoft.AspNetCore.Mvc.RazorPages.PageContext { HttpContext = http },
            TempData = new Microsoft.AspNetCore.Mvc.ViewFeatures.TempDataDictionary(http, new EmptyTempDataProvider())
        };
        var redirect = Assert.IsType<Microsoft.AspNetCore.Mvc.RedirectToPageResult>(
            await page.OnPostApproveAsync(default));
        Assert.Equal("/MasterData/Index", redirect.PageName);
        Assert.Equal("finance-account", redirect.RouteValues!["type"]);
        Assert.True((await db.FinanceAccounts.IgnoreQueryFilters().SingleAsync(x => x.Id == account.Id)).IsDeleted);
    }

    private sealed class EmptyTempDataProvider : Microsoft.AspNetCore.Mvc.ViewFeatures.ITempDataProvider
    {
        public IDictionary<string, object> LoadTempData(Microsoft.AspNetCore.Http.HttpContext context) => new Dictionary<string, object>();
        public void SaveTempData(Microsoft.AspNetCore.Http.HttpContext context, IDictionary<string, object> values) { }
    }

    [Fact]
    public async Task Current_account_and_terminal_approval_cannot_be_mutated_directly()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db);
        var service = Service(db);
        var principal = Principal(seed.User);
        var account = await CreateApprovedAsync(
            service,
            db,
            principal,
            Command(seed, "1100", "Cash", isPostable: true));

        account.Name = "Bypass";
        account.Version++;
        var accountError = await Assert.ThrowsAsync<InvalidOperationException>(
            () => db.SaveChangesAsync());
        Assert.Contains("approval request", accountError.Message);

        db.ChangeTracker.Clear();
        var request = await db.FinanceAccountChangeRequests
            .SingleAsync();
        request.ProposedDataJson = JsonSerializer.Serialize(
            new { bypass = true });
        request.Version++;
        var approvalError = await Assert.ThrowsAsync<InvalidOperationException>(
            () => db.SaveChangesAsync());
        Assert.Contains("Draft-Pending", approvalError.Message);
    }

    private static async Task<FinanceAccount> CreateApprovedAsync(
        FinanceAccountService service,
        ApplicationDbContext db,
        ClaimsPrincipal principal,
        CreateFinanceAccountDraftCommand command)
    {
        var created = await service.CreateDraftAsync(principal, command);
        Assert.True(created.Succeeded, created.Error);
        var account = await db.FinanceAccounts.SingleAsync(
            x => x.Id == created.EntityId);
        var submitted = await service.SubmitAsync(
            principal,
            new SubmitFinanceAccountChangeCommand(
                account.Id,
                null,
                account.Version));
        Assert.True(submitted.Succeeded, submitted.Error);
        var request = await db.FinanceAccountChangeRequests
            .SingleAsync(x => x.Id == submitted.EntityId);
        var approved = await service.ApproveAsync(
            principal,
            new DecideFinanceAccountChangeCommand(
                request.Id,
                request.Version,
                null));
        Assert.True(approved.Succeeded, approved.Error);
        await db.Entry(account).ReloadAsync();
        return account;
    }

    private static CreateFinanceAccountDraftCommand Command(
        SeedResult seed,
        string number,
        string name,
        bool isPostable = false) =>
        new(
            null,
            number,
            name,
            null,
            seed.AssetType.Id,
            seed.CashSubtype.Id,
            isPostable,
            false,
            isPostable,
            false,
            seed.Currency.Id,
            null,
            null);

    private static FinanceAccountService Service(ApplicationDbContext db) =>
        new(
            db,
            new AllowAllPermissionChecker(),
            new MasterCodeService(db),
            new AuditService(db));

    private static ApplicationDbContext CreateDatabase()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;
        return new ApplicationDbContext(options);
    }

    private static async Task<SeedResult> SeedAsync(
        ApplicationDbContext db)
    {
        var user = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            UserName = "coa-tester",
            NormalizedUserName = "COA-TESTER",
            Email = "coa@example.test",
            NormalizedEmail = "COA@EXAMPLE.TEST",
            EmailCanonical = "coa@example.test",
            FullName = "COA Tester",
            Status = UserStatuses.Active
        };
        var currency = new Currency
        {
            Code = "CUR0001",
            CurrencyCode = "IDR",
            Name = "Rupiah",
            Symbol = "Rp",
            IsoCode = "IDR",
            IsoNumericCode = "360",
            MinorUnitDigits = 2,
            RoundingIncrement = 0.01m,
            IsActive = true,
            CreatedBy = user.Id,
            UpdatedBy = user.Id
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
        var liabilityType = new FinanceAccountType
        {
            Code = "LIA",
            Name = "Liabilities",
            SystemType = FinanceAccountSystemTypes.Liability,
            NormalBalance = FinanceAccountNormalBalances.Credit,
            CreatedBy = user.Id,
            UpdatedBy = user.Id
        };
        var cashSubtype = new FinanceAccountSubtype
        {
            Code = "CASH",
            Name = "Cash",
            AccountTypeId = assetType.Id,
            SystemBehaviorKey = "CASH",
            CreatedBy = user.Id,
            UpdatedBy = user.Id
        };
        var payableSubtype = new FinanceAccountSubtype
        {
            Code = "AP",
            Name = "Accounts Payable",
            AccountTypeId = liabilityType.Id,
            SystemBehaviorKey = "ACCOUNTS_PAYABLE",
            CreatedBy = user.Id,
            UpdatedBy = user.Id
        };
        db.AddRange(
            user,
            currency,
            assetType,
            liabilityType,
            cashSubtype,
            payableSubtype);
        await db.SaveChangesAsync();
        return new(
            user,
            currency,
            assetType,
            liabilityType,
            cashSubtype,
            payableSubtype);
    }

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

    private sealed record SeedResult(
        ApplicationUser User,
        Currency Currency,
        FinanceAccountType AssetType,
        FinanceAccountType LiabilityType,
        FinanceAccountSubtype CashSubtype,
        FinanceAccountSubtype PayableSubtype);
}
