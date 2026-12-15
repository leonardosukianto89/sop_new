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

public sealed class TaxCodeServiceTests
{
    [Fact]
    public async Task Create_generates_code_and_initial_draft_rate()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db);
        var result = await Service(db).CreateAsync(
            Principal(seed.User), Command(seed));

        Assert.True(result.Succeeded, result.Error);
        Assert.Equal("TAX0001", result.Code);
        var code = await db.TaxCodes.SingleAsync();
        var rate = await db.TaxRateVersions.SingleAsync();
        Assert.Equal(TaxRateStatuses.Draft, rate.Status);
        Assert.Equal(11m, rate.RatePercentage);
        Assert.Equal(code.Id, rate.TaxCodeId);
    }

    [Fact]
    public async Task Sales_tax_requires_output_account()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db);
        var command = Command(seed) with
        {
            AppliesTo = TaxAppliesTo.Sales,
            IsRecoverable = false,
            InputTaxAccountId = null,
            OutputTaxAccountId = null
        };
        var result = await Service(db).CreateAsync(
            Principal(seed.User), command);
        Assert.False(result.Succeeded);
        Assert.Contains("Output Tax Account", result.Error!);
    }

    [Fact]
    public async Task Creator_can_submit_and_self_approve()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db);
        var service = Service(db);
        var principal = Principal(seed.User);
        Assert.True((await service.CreateAsync(principal, Command(seed))).Succeeded);
        var rate = await db.TaxRateVersions.SingleAsync();

        var submitted = await service.SubmitRateAsync(
            principal, rate.Id, rate.Version);
        Assert.True(submitted.Succeeded, submitted.Error);
        await db.Entry(rate).ReloadAsync();
        var approved = await service.ApproveRateAsync(
            principal, rate.Id, rate.Version);

        Assert.True(approved.Succeeded, approved.Error);
        await db.Entry(rate).ReloadAsync();
        Assert.Equal(TaxRateStatuses.Published, rate.Status);
        Assert.Equal(seed.User.Id, rate.PublishedBy);
        var code = await db.TaxCodes.SingleAsync();
        var generic = new SOP.Pages.RecordActions.DeleteModel(db, new AllowAllPermissionChecker(), new AuditService(db), null!, null!)
        {
            Kind = "tax-code", Id = code.Id,
            PageContext = new Microsoft.AspNetCore.Mvc.RazorPages.PageContext
            { HttpContext = new Microsoft.AspNetCore.Http.DefaultHttpContext { User = principal } }
        };
        await generic.OnGetAsync(default);
        Assert.False(generic.CanDelete);
        Assert.Contains("Published", generic.BlockReason);
        Assert.False(code.IsDeleted);
    }

    [Fact]
    public async Task New_rate_supersedes_and_closes_previous_published_rate()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db);
        var service = Service(db);
        var principal = Principal(seed.User);
        Assert.True((await service.CreateAsync(principal, Command(seed))).Succeeded);
        var first = await db.TaxRateVersions.SingleAsync();
        Assert.True((await service.SubmitRateAsync(
            principal, first.Id, first.Version)).Succeeded);
        await db.Entry(first).ReloadAsync();
        Assert.True((await service.ApproveRateAsync(
            principal, first.Id, first.Version)).Succeeded);
        var code = await db.TaxCodes.SingleAsync();

        var created = await service.CreateRateVersionAsync(
            principal,
            new CreateTaxRateVersionCommand(
                code.Id, code.Version, 12m, null,
                new DateOnly(2026, 1, 1), new DateOnly(9999, 12, 31)));
        Assert.True(created.Succeeded, created.Error);
        var second = await db.TaxRateVersions.SingleAsync(x => x.VersionNo == 2);
        Assert.Equal(TaxRateStatuses.Draft, second.Status);
        var currentBeforeApproval = await db.TaxRateVersions.AsNoTracking()
            .SingleAsync(x => x.Id == first.Id);
        Assert.Equal(TaxRateStatuses.Published, currentBeforeApproval.Status);
        Assert.Equal(new DateOnly(9999, 12, 31), currentBeforeApproval.ValidTo);
        Assert.True((await service.SubmitRateAsync(
            principal, second.Id, second.Version)).Succeeded);
        await db.Entry(second).ReloadAsync();
        Assert.True((await service.ApproveRateAsync(
            principal, second.Id, second.Version)).Succeeded);

        await db.Entry(first).ReloadAsync();
        await db.Entry(second).ReloadAsync();
        Assert.Equal(TaxRateStatuses.Superseded, first.Status);
        Assert.Equal(new DateOnly(2025, 12, 31), first.ValidTo);
        Assert.Equal(TaxRateStatuses.Published, second.Status);
    }

    [Fact]
    public async Task Pending_rate_can_be_rejected_with_reason()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db);
        var service = Service(db);
        var principal = Principal(seed.User);
        Assert.True((await service.CreateAsync(principal, Command(seed))).Succeeded);
        var rate = await db.TaxRateVersions.SingleAsync();
        Assert.True((await service.SubmitRateAsync(
            principal, rate.Id, rate.Version)).Succeeded);
        await db.Entry(rate).ReloadAsync();

        var rejected = await service.RejectRateAsync(
            principal, rate.Id, rate.Version, "Dokumen belum lengkap.");
        Assert.True(rejected.Succeeded, rejected.Error);
        await db.Entry(rate).ReloadAsync();
        Assert.Equal(TaxRateStatuses.Rejected, rate.Status);
        Assert.Equal("Dokumen belum lengkap.", rate.RejectionReason);
    }

    [Fact]
    public async Task Published_tax_code_cannot_be_deleted()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db);
        var service = Service(db);
        var principal = Principal(seed.User);
        Assert.True((await service.CreateAsync(principal, Command(seed))).Succeeded);
        var rate = await db.TaxRateVersions.SingleAsync();
        Assert.True((await service.SubmitRateAsync(
            principal, rate.Id, rate.Version)).Succeeded);
        await db.Entry(rate).ReloadAsync();
        Assert.True((await service.ApproveRateAsync(
            principal, rate.Id, rate.Version)).Succeeded);
        var code = await db.TaxCodes.SingleAsync();

        var deleted = await service.SoftDeleteAsync(
            principal, code.Id, code.Version);
        Assert.False(deleted.Succeeded);
        Assert.Contains("Published", deleted.Error!);
    }

    [Fact]
    public async Task Calculation_method_is_locked_after_first_rate_exists()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db);
        var result = await Service(db).CreateAsync(
            Principal(seed.User), Command(seed));
        Assert.True(result.Succeeded, result.Error);
        var code = await db.TaxCodes.SingleAsync();

        code.CalculationMethod = TaxCalculationMethods.FixedAmount;
        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => db.SaveChangesAsync());
        Assert.Contains("terkunci", exception.Message);
    }

    private static CreateTaxCodeCommand Command(Seed seed) => new(
        "VAT-11", "PPN11", "PPN 11%", TaxTypes.Ppn, TaxAppliesTo.Both,
        TaxCalculationMethods.Percentage, TaxRoundingLevels.Line, 1,
        false, true, seed.Input.Id, seed.Output.Id, null, null,
        null, 11m, null, new DateOnly(2025, 1, 1),
        new DateOnly(9999, 12, 31));

    private static TaxCodeService Service(ApplicationDbContext db) => new(
        db, new AllowAllPermissionChecker(), new MasterCodeService(db),
        new AuditService(db));
    private static ApplicationDbContext CreateDatabase() => new(
        new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N")).Options);

    private static async Task<Seed> SeedAsync(ApplicationDbContext db)
    {
        var user = new ApplicationUser
        {
            Id = Guid.NewGuid(), UserName = "tax-tester",
            NormalizedUserName = "TAX-TESTER", Email = "tax@example.test",
            NormalizedEmail = "TAX@EXAMPLE.TEST",
            EmailCanonical = "tax@example.test", FullName = "Tax Tester",
            Status = UserStatuses.Active
        };
        var type = new FinanceAccountType
        {
            Code = "AST", Name = "Asset", SystemType = FinanceAccountSystemTypes.Asset,
            NormalBalance = FinanceAccountNormalBalances.Debit,
            CreatedBy = user.Id, UpdatedBy = user.Id
        };
        var subtype = new FinanceAccountSubtype
        {
            Code = "TAX", Name = "Tax", AccountTypeId = type.Id,
            SystemBehaviorKey = "TAX", CreatedBy = user.Id, UpdatedBy = user.Id
        };
        var input = Account("1100", "Input Tax", type, subtype, user);
        var output = Account("2100", "Output Tax", type, subtype, user);
        db.AddRange(user, type, subtype, input, output);
        await db.SaveChangesAsync();
        return new(user, input, output);
    }
    private static FinanceAccount Account(
        string number, string name, FinanceAccountType type,
        FinanceAccountSubtype subtype, ApplicationUser user) => new()
    {
        Code = "ACC" + number, AccountNumber = number, Name = name,
        AccountTypeId = type.Id, AccountSubtypeId = subtype.Id,
        NormalBalance = type.NormalBalance, IsPostable = true,
        Status = FinanceAccountStatuses.Active,
        CreatedBy = user.Id, UpdatedBy = user.Id
    };
    private static ClaimsPrincipal Principal(ApplicationUser user) => new(
        new ClaimsIdentity(
        [
            new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new Claim(ClaimTypes.Name, user.UserName!)
        ], "Test"));
    private sealed class AllowAllPermissionChecker : IPermissionChecker
    {
        public Task<bool> HasPermissionAsync(
            ClaimsPrincipal principal, string resource, string action) =>
            Task.FromResult(true);
    }
    private sealed record Seed(
        ApplicationUser User, FinanceAccount Input, FinanceAccount Output);
}
