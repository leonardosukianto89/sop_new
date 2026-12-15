using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using SOPDB;
using SOPDB.Persistence;
using SOPDB.Seeding;
using SOPDB.Setup;
using SOPMODEL.Setup;

namespace SOP.Tests;

public sealed class SetupWizardServiceTests
{
    [Fact]
    public async Task Fresh_database_requires_setup_until_production_mode_selected()
    {
        var configuration = BuildConfiguration(
            "setup-production-" + Guid.NewGuid().ToString("N"));
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSopDatabase(configuration);
        await using var provider = services.BuildServiceProvider();

        await SeedData.InitializeAsync(
            provider,
            configuration,
            new TestEnvironment());

        await using var scope = provider.CreateAsyncScope();
        var db = scope.ServiceProvider
            .GetRequiredService<ApplicationDbContext>();
        var setupWizard = scope.ServiceProvider
            .GetRequiredService<SetupWizardService>();

        var initialState = await setupWizard.GetStateAsync();
        Assert.True(initialState.IsRequired);
        Assert.False(initialState.IsCompleted);
        Assert.Equal(SetupWizardModes.Pending, initialState.Mode);
        Assert.False(initialState.DemoSeeded);
        Assert.Equal(
            0,
            await db.BusinessPartners.CountAsync(x => x.IsActive));

        var adminId = await db.Users
            .Where(x => x.IsBuiltinAdmin)
            .Select(x => x.Id)
            .SingleAsync();
        var result = await setupWizard.CompleteAsync(
            SetupWizardModes.Production,
            adminId);

        Assert.True(result.Succeeded, result.ErrorMessage);
        var completedState = await setupWizard.GetStateAsync();
        Assert.False(completedState.IsRequired);
        Assert.True(completedState.IsCompleted);
        Assert.Equal(SetupWizardModes.Production, completedState.Mode);
        Assert.False(completedState.DemoSeeded);
        Assert.Equal(
            0,
            await db.BusinessPartners.CountAsync(x => x.IsActive));
        Assert.True(await db.SystemSettings.AnyAsync(x =>
            x.SettingKey == SetupWizardSettingKeys.CompletedAt &&
            x.Value != null));
    }

    [Fact]
    public async Task Fresh_database_demo_mode_seeds_demo_data_from_wizard()
    {
        var configuration = BuildConfiguration(
            "setup-demo-" + Guid.NewGuid().ToString("N"));
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSopDatabase(configuration);
        await using var provider = services.BuildServiceProvider();

        await SeedData.InitializeAsync(
            provider,
            configuration,
            new TestEnvironment());

        await using var scope = provider.CreateAsyncScope();
        var db = scope.ServiceProvider
            .GetRequiredService<ApplicationDbContext>();
        var setupWizard = scope.ServiceProvider
            .GetRequiredService<SetupWizardService>();

        Assert.True(await setupWizard.IsSetupRequiredAsync());
        var adminId = await db.Users
            .Where(x => x.IsBuiltinAdmin)
            .Select(x => x.Id)
            .SingleAsync();
        var result = await setupWizard.CompleteAsync(
            SetupWizardModes.Demo,
            adminId);

        Assert.True(result.Succeeded, result.ErrorMessage);
        var completedState = await setupWizard.GetStateAsync();
        Assert.False(completedState.IsRequired);
        Assert.True(completedState.IsCompleted);
        Assert.Equal(SetupWizardModes.Demo, completedState.Mode);
        Assert.True(completedState.DemoSeeded);
        Assert.True(
            await db.BusinessPartners.CountAsync(x => x.IsActive) >= 10);
        Assert.True(
            await db.Products.CountAsync(x => x.IsActive) >= 10);
        Assert.Equal(
            5,
            await db.PurchaseRequests.CountAsync(x =>
                x.Number.StartsWith("PRQ")));
        Assert.Equal(
            15,
            await db.PurchaseRequestLines.CountAsync());
        Assert.Single(await db.SystemSettings.Where(x => x.SettingKey == "demo.baseline.20261029").ToListAsync());
        Assert.Equal(SOPMODEL.Entities.Finance.FiscalYearStatuses.Open,
            (await db.FiscalYears.SingleAsync(x => x.StartDate == new DateOnly(2026, 1, 1))).Status);
        var demoScope = await (from policy in db.UserRoleScopePolicies join account in db.Users on policy.UserId equals account.Id
            where account.Email != null && account.Email.StartsWith("demo.user") select policy).FirstAsync();
        demoScope.ScopeMode = "NONE"; demoScope.Version++;
        await db.SaveChangesAsync();
        await DemoReleaseSeedData.EnsureAsync(db);
        await db.Entry(demoScope).ReloadAsync();
        Assert.Equal("NONE", demoScope.ScopeMode);
    }

    private static IConfiguration BuildConfiguration(string inMemoryName) =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Database:Provider"] = DatabaseProviders.InMemory,
                ["Database:InMemoryName"] = inMemoryName,
                ["DemoData:Enabled"] = "false",
                ["BootstrapAdmin:Password"] = "Admin1234!",
                ["SettingSecrets:MasterKeyBase64"] =
                    Convert.ToBase64String(
                        Enumerable.Range(1, 32)
                            .Select(x => (byte)x)
                            .ToArray()),
                ["SettingSecrets:KeyReference"] = "tests:v1"
            })
            .Build();

    private sealed class TestEnvironment : IHostEnvironment
    {
        public string EnvironmentName { get; set; } =
            Environments.Development;
        public string ApplicationName { get; set; } = "SOP.Tests";
        public string ContentRootPath { get; set; } =
            Directory.GetCurrentDirectory();
        public IFileProvider ContentRootFileProvider { get; set; } =
            new NullFileProvider();
    }
}
