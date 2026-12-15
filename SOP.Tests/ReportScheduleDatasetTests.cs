using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SOPAPPLICATION.Reporting;
using SOPDB;
using SOPDB.Persistence;
using SOPDB.Reporting;
using SOPDB.Seeding;

namespace SOP.Tests;

public sealed partial class DemoDataBootstrapTests
{
    [ScratchDatabaseFact]
    [Trait("Category", "Relational")]
    public async Task Native_all_ten_demo_schedule_datasets_support_their_default_view_and_as_of_date()
    {
        await using var scratch = SspRelationalTestDatabase.TryCreate()!;
        try
        {
            var configuration = IntegrationBootstrapConfiguration(scratch.Database.IsNpgsql() ? DatabaseProviders.PostgreSql : DatabaseProviders.MySql,
                scratch.Database.GetDbConnection().ConnectionString);
            var services = new ServiceCollection(); services.AddLogging(); services.AddSopDatabase(configuration);
            await using var provider = services.BuildServiceProvider();
            await SeedData.InitializeAsync(provider, configuration, new TestEnvironment());
            await using var scope = provider.CreateAsyncScope(); var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var admin = await db.Users.SingleAsync(x => x.IsBuiltinAdmin);
            var schedules = await db.ReportSchedules.AsNoTracking().OrderBy(x => x.Code).ToListAsync(); Assert.Equal(10, schedules.Count);
            var previousExecutions = await db.ReportExecutions.CountAsync();
            var previousExports = await db.ReportExports.CountAsync();
            var previousRuns = await db.ReportScheduleRuns.CountAsync();
            var reporting = scope.ServiceProvider.GetRequiredService<IReportingService>();
            foreach (var schedule in schedules)
            {
                var result = await reporting.RunAsync(new(schedule.ReportDefinitionId, schedule.SavedViewId,
                    await SOPDB.Services.BusinessDateClock.CompanyTodayAsync(db), "{}", "Screen"), ReportScheduleWorker.Principal(admin.Id));
                Assert.True(result.Succeeded, schedule.Code + ": " + string.Join("; ", result.Errors ?? []));
                Assert.True(result.RowCount > 0); Assert.NotNull(result.ExecutionId);
            }
            Assert.Equal(previousExecutions + 10, await db.ReportExecutions.CountAsync());
            Assert.Equal(previousExports, await db.ReportExports.CountAsync()); Assert.Equal(previousRuns, await db.ReportScheduleRuns.CountAsync());
        }
        finally { await scratch.Database.EnsureDeletedAsync(); }
    }
}
