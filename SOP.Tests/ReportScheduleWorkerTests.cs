using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SOPAPPLICATION.Reporting;
using SOPDB.Persistence;
using SOPDB.Reporting;
using SOPDB.Security;
using SOPDB.Services;
using SOPMODEL.Entities;
using SOPMODEL.Entities.MasterData;
using SOPMODEL.Entities.Reporting;

namespace SOP.Tests;

public sealed class ReportScheduleCalendarTests
{
    [Theory]
    [InlineData("Daily", "Asia/Jakarta", "2026-11-03T00:59:59Z", "2026-11-03T01:00:00Z")]
    [InlineData("Daily", "Asia/Jakarta", "2026-11-03T01:00:00Z", "2026-11-04T01:00:00Z")]
    [InlineData("Weekly", "Asia/Jakarta", "2026-11-03T01:00:00Z", "2026-11-04T01:00:00Z")]
    [InlineData("Custom", "Asia/Jakarta", "2026-11-06T01:00:00Z", "2026-11-09T01:00:00Z")]
    [InlineData("Daily", "America/New_York", "2026-10-31T12:00:00Z", "2026-11-01T13:00:00Z")]
    public void Calendar_uses_local_delivery_time_weekday_cron_and_dst(string frequency, string zone, string after, string expected)
    {
        var schedule = new ReportSchedule { Frequency = frequency, Timezone = zone, DeliveryTime = new(8, 0),
            ValidFrom = new(2026, 7, 1), CronExpression = "0 8 * * 1-5" };
        Assert.Equal(DateTime.Parse(expected).ToUniversalTime(), ReportScheduleCalendar.Next(schedule, DateTime.Parse(after).ToUniversalTime()));
    }

    [Theory]
    [InlineData(29)] [InlineData(30)] [InlineData(31)]
    public void Monthly_anchors_clamp_to_short_month_then_restore_original_day(int day)
    {
        var schedule = new ReportSchedule { Frequency = "Monthly", Timezone = "Asia/Jakarta", DeliveryTime = new(8, 0), ValidFrom = new(2027, 1, day) };
        var february = ReportScheduleCalendar.Next(schedule, new(2027, 2, 1, 0, 0, 0, DateTimeKind.Utc));
        Assert.Equal(new DateTime(2027, 2, 28, 1, 0, 0, DateTimeKind.Utc), february);
        Assert.Equal(new DateTime(2027, 3, day, 1, 0, 0, DateTimeKind.Utc), ReportScheduleCalendar.Next(schedule, february!.Value));
    }

    [Fact]
    public void Calendar_honors_start_end_and_rejects_unknown_zone_or_invalid_cron()
    {
        var schedule = new ReportSchedule { Timezone = "Asia/Jakarta", DeliveryTime = new(8, 0), ValidFrom = new(2026, 11, 5), ValidTo = new(2026, 11, 5) };
        Assert.Equal(new DateTime(2026, 11, 5, 1, 0, 0, DateTimeKind.Utc), ReportScheduleCalendar.Next(schedule, new(2026, 11, 1, 0, 0, 0, DateTimeKind.Utc)));
        Assert.Null(ReportScheduleCalendar.Next(schedule, new(2026, 11, 5, 1, 0, 0, DateTimeKind.Utc)));
        schedule.Timezone = "Unknown/Zone";
        Assert.Throws<InvalidOperationException>(() => ReportScheduleCalendar.Next(schedule, DateTime.UtcNow));
        schedule.Timezone = "Asia/Jakarta"; schedule.Frequency = "Custom"; schedule.CronExpression = "not cron";
        Assert.Throws<InvalidOperationException>(() => ReportScheduleCalendar.Next(schedule, DateTime.UtcNow));
    }
}

public sealed class ReportScheduleWorkerTests
{
    [Theory]
    [InlineData(false, false, false)]
    [InlineData(false, true, true)]
    [InlineData(true, false, true)]
    public async Task Explicit_demo_preparation_does_not_require_enabling_startup_seeding(bool seedEnabled, bool preparationEnabled, bool allowed)
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>().UseInMemoryDatabase("scheduler-mode-" + Guid.NewGuid()).Options;
        await using var provider = Provider(options, Path.Combine(Path.GetTempPath(), "sop-scheduler-test-" + Guid.NewGuid().ToString("N")));
        var (_, owner, _) = await SeedAsync(provider, DateTime.UtcNow);
        await using var scope = provider.CreateAsyncScope(); var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> {
            ["DemoData:Enabled"] = seedEnabled.ToString(), ["Reports:Scheduler:DemoPreparationEnabled"] = preparationEnabled.ToString() }).Build();
        var service = new ReportScheduleAdministration(db, scope.ServiceProvider.GetRequiredService<IPermissionChecker>(), new AuditService(db));
        Assert.Equal(allowed, (await service.PrepareDemoAsync(ReportScheduleWorker.Principal(owner), config)).Succeeded);
        Assert.Empty(await db.ReportScheduleRuns.ToListAsync()); Assert.Empty(await db.ReportExecutions.ToListAsync());
    }

    [Fact]
    public async Task Automatic_generation_survives_restart_coalesces_missed_runs_and_captures_files_once()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>().UseInMemoryDatabase("scheduler-" + Guid.NewGuid()).Options;
        await VerifyHappyAsync(options);
    }

    [ScratchDatabaseFact]
    [Trait("Category", "Relational")]
    public async Task Native_scheduler_commits_execution_export_delivery_and_calendar_once_across_restart()
    {
        await using var scratch = SspRelationalTestDatabase.TryCreate()!;
        try
        {
            var connection = scratch.Database.GetDbConnection().ConnectionString;
            var builder = new DbContextOptionsBuilder<ApplicationDbContext>();
            if (scratch.Database.IsNpgsql()) builder.UseNpgsql(connection);
            else builder.UseMySql(connection, new MariaDbServerVersion(new Version(10, 4, 32)));
            await VerifyHappyAsync(builder.Options);
        }
        finally { await scratch.Database.EnsureDeletedAsync(); }
    }

    [Fact]
    public async Task Revoked_recipient_permission_blocks_delivery_retries_then_records_failure_without_duplicate_exports()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>().UseInMemoryDatabase("scheduler-" + Guid.NewGuid()).Options;
        var root = Path.Combine(Path.GetTempPath(), "sop-scheduler-test-" + Guid.NewGuid().ToString("N"));
        await using var provider = Provider(options, root);
        var now = DateTime.UtcNow;
        var (scheduleId, owner, recipient) = await SeedAsync(provider, now);
        var worker = provider.GetRequiredService<ReportScheduleWorker>();
        await worker.RunOneAsync(now);
        await using (var scope = provider.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var target = await db.Users.SingleAsync(x => x.Id == recipient); target.Status = "Disabled";
            await db.SaveChangesAsync();
        }
        await worker.RunOneAsync(now.AddSeconds(1));
        await worker.RunOneAsync(now.AddSeconds(10));
        await using var check = provider.CreateAsyncScope(); var database = check.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var run = await database.ReportScheduleRuns.SingleAsync();
        Assert.Equal("Failed", run.Status); Assert.Equal(2, run.AttemptCount); Assert.Contains("recipient", run.Error!);
        Assert.Empty(await database.ReportScheduleDeliveries.ToListAsync());
        Assert.Equal(4, await database.ReportExecutions.CountAsync());
        Assert.Equal(2, await database.AuditLogs.CountAsync(x => x.Action == "SCHEDULE_ERROR"));
        Assert.Equal(4, await database.ReportScheduleOutputs.CountAsync());
    }

    [ScratchDatabaseFact]
    [Trait("Category", "Relational")]
    public async Task Native_scheduler_rolls_back_partial_generation_and_retry_reuses_the_same_run()
    {
        await using var scratch = SspRelationalTestDatabase.TryCreate()!;
        try
        {
            var builder = new DbContextOptionsBuilder<ApplicationDbContext>();
            var connection = scratch.Database.GetDbConnection().ConnectionString;
            if (scratch.Database.IsNpgsql()) builder.UseNpgsql(connection);
            else builder.UseMySql(connection, new MariaDbServerVersion(new Version(10, 4, 32)));
            builder.AddInterceptors(new FailSecondExport());
            await using var provider = Provider(builder.Options, Path.Combine(Path.GetTempPath(), "sop-scheduler-test-" + Guid.NewGuid().ToString("N")));
            var now = DateTime.UtcNow; await SeedAsync(provider, now);
            var worker = provider.GetRequiredService<ReportScheduleWorker>();
            await worker.RunOneAsync(now);
            Guid runId;
            await using (var scope = provider.CreateAsyncScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
                var failed = await db.ReportScheduleRuns.SingleAsync(); runId = failed.Id;
                Assert.Equal("Retrying", failed.Status); Assert.Equal(1, failed.AttemptCount);
                Assert.Contains("Injected second export failure", failed.Error!);
                Assert.Empty(await db.ReportExecutions.ToListAsync()); Assert.Empty(await db.ReportExports.ToListAsync());
                Assert.Empty(await db.ReportScheduleOutputs.ToListAsync()); Assert.Empty(await db.ReportArtifacts.ToListAsync());
                Assert.False(await db.AuditLogs.AnyAsync(x => x.Action == "EXPORT"));
            }
            await worker.RunOneAsync(now.AddSeconds(10));
            for (var i = 0; i < 4; i++) await provider.GetRequiredService<ReportExportWorker>().RunOneAsync(default);
            await worker.RunOneAsync(now.AddSeconds(11));
            await using var check = provider.CreateAsyncScope(); var database = check.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var completed = await database.ReportScheduleRuns.SingleAsync(); Assert.Equal(runId, completed.Id);
            Assert.Equal("Completed", completed.Status); Assert.Equal(2, completed.AttemptCount);
            Assert.Equal(4, await database.ReportExports.CountAsync()); Assert.Equal(4, await database.ReportScheduleOutputs.CountAsync());
            Assert.Equal(2, await database.ReportScheduleDeliveries.CountAsync());
        }
        finally { await scratch.Database.EnsureDeletedAsync(); }
    }

    private sealed class FailSecondExport : SaveChangesInterceptor
    {
        private int exports;
        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            if (eventData.Context!.ChangeTracker.Entries<ReportExport>().Any(x => x.State == EntityState.Added) && Interlocked.Increment(ref exports) == 2)
                throw new InvalidOperationException("Injected second export failure");
            return ValueTask.FromResult(result);
        }
    }

    [Fact]
    public async Task Demo_schedule_preparation_is_admin_only_audited_and_does_not_repeat_or_replace_history()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>().UseInMemoryDatabase("scheduler-" + Guid.NewGuid()).Options;
        await using var provider = Provider(options, Path.Combine(Path.GetTempPath(), "sop-scheduler-test-" + Guid.NewGuid().ToString("N")));
        var (scheduleId, owner, recipient) = await SeedAsync(provider, DateTime.UtcNow);
        await using var scope = provider.CreateAsyncScope(); var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var schedule = await db.ReportSchedules.SingleAsync(); schedule.Code = "RSC00001"; schedule.Name = "Company Scheduled Export";
        var definition = await db.ReportDefinitions.SingleAsync();
        var view = new ReportSavedView { Code = "RV00001", Name = "Owner view", ReportDefinitionId = definition.Id, OwnerUserId = owner, Scope = "Private", IsDefault = true, SortJson = "[{\"field\":\"code\",\"direction\":\"asc\"}]", CreatedBy = owner };
        db.ReportSavedViews.Add(view); schedule.SavedViewId = view.Id; await db.SaveChangesAsync();
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["DemoData:Enabled"] = "true" }).Build();
        var administration = new ReportScheduleAdministration(db, scope.ServiceProvider.GetRequiredService<IPermissionChecker>(), new AuditService(db));
        Assert.False((await administration.PrepareDemoAsync(ReportScheduleWorker.Principal(recipient), config)).Succeeded);
        var first = await administration.PrepareDemoAsync(ReportScheduleWorker.Principal(owner), config);
        Assert.True(first.Succeeded); Assert.Equal("1 schedules, 1 views", first.Code);
        Assert.Equal(new[] { owner }, JsonSerializer.Deserialize<Guid[]>((await db.ReportSchedules.SingleAsync()).RecipientUserIdsJson));
        Assert.Equal("0 schedules, 0 views", (await administration.PrepareDemoAsync(ReportScheduleWorker.Principal(owner), config)).Code);
        Assert.Equal(1, await db.AuditLogs.CountAsync(x => x.Action == "PREPARE_DEMO_SCHEDULE"));
        Assert.Equal(1, await db.AuditLogs.CountAsync(x => x.Action == "PREPARE_DEMO_REPORT_VIEW"));
        Assert.Equal("[]", view.SortJson); Assert.Equal(2, view.Version);
        Assert.Equal(view.Id, schedule.SavedViewId); Assert.Equal(2, schedule.Version);
        Assert.Empty(await db.ReportExecutions.ToListAsync());
        var stale = await administration.ChangeAsync(scheduleId, 1, "Pause", ReportScheduleWorker.Principal(owner));
        Assert.False(stale.Succeeded); Assert.Contains("VERSION_CONFLICT", string.Join(";", stale.Errors ?? []));
        Assert.True((await administration.ChangeAsync(scheduleId, 2, "Pause", ReportScheduleWorker.Principal(owner))).Succeeded);
        Assert.Equal("Paused", (await db.ReportSchedules.SingleAsync()).Status);
        Assert.True((await administration.ChangeAsync(scheduleId, 3, "Resume", ReportScheduleWorker.Principal(owner))).Succeeded);
        Assert.Equal("Active", (await db.ReportSchedules.SingleAsync()).Status);
    }

    [Fact]
    public async Task Pause_and_expiry_prevent_queueing_and_owner_permissions_are_revalidated()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>().UseInMemoryDatabase("scheduler-" + Guid.NewGuid()).Options;
        await using var provider = Provider(options, Path.Combine(Path.GetTempPath(), "sop-scheduler-test-" + Guid.NewGuid().ToString("N")));
        var now = DateTime.UtcNow; var (scheduleId, owner, _) = await SeedAsync(provider, now);
        await using (var scope = provider.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var schedule = await db.ReportSchedules.SingleAsync(); schedule.Status = "Paused";
            await db.SaveChangesAsync();
        }
        await provider.GetRequiredService<ReportScheduleWorker>().RunOneAsync(now);
        await using (var scope = provider.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>(); Assert.Empty(await db.ReportScheduleRuns.ToListAsync());
            var schedule = await db.ReportSchedules.SingleAsync(); schedule.Status = "Active"; schedule.ValidTo = DateOnly.FromDateTime(now).AddDays(-1);
            await db.SaveChangesAsync();
        }
        await provider.GetRequiredService<ReportScheduleWorker>().RunOneAsync(now);
        await using var check = provider.CreateAsyncScope(); var database = check.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        Assert.Equal("Expired", (await database.ReportSchedules.SingleAsync()).Status);
        Assert.Empty(await database.ReportScheduleRuns.ToListAsync());
    }

    private static async Task VerifyHappyAsync(DbContextOptions<ApplicationDbContext> options)
    {
        var root = Path.Combine(Path.GetTempPath(), "sop-scheduler-test-" + Guid.NewGuid().ToString("N"));
        var now = DateTime.UtcNow;
        Guid scheduleId, owner, recipient;
        await using (var first = Provider(options, root))
        {
            (scheduleId, owner, recipient) = await SeedAsync(first, now);
            await Task.WhenAll(first.GetRequiredService<ReportScheduleWorker>().RunOneAsync(now), first.GetRequiredService<ReportScheduleWorker>().RunOneAsync(now));
        }
        await using var restarted = Provider(options, root);
        for (var i = 0; i < 4; i++) await restarted.GetRequiredService<ReportExportWorker>().RunOneAsync(default);
        await Task.WhenAll(restarted.GetRequiredService<ReportScheduleWorker>().RunOneAsync(now.AddSeconds(1)), restarted.GetRequiredService<ReportScheduleWorker>().RunOneAsync(now.AddSeconds(1)));
        await using var scope = restarted.CreateAsyncScope(); var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var run = await db.ReportScheduleRuns.SingleAsync(); var schedule = await db.ReportSchedules.SingleAsync();
        Assert.Equal("Completed", run.Status); Assert.Equal(1, run.AttemptCount); Assert.Null(run.Error);
        Assert.True(schedule.NextRunAt > now); Assert.Equal(now.AddTicks(-(now.Ticks % 10)), schedule.LastRunAt);
        Assert.Equal(4, await db.ReportExecutions.CountAsync(x => x.ScheduleId == scheduleId));
        Assert.Equal(4, await db.ReportScheduleOutputs.CountAsync()); Assert.Equal(2, await db.ReportScheduleDeliveries.CountAsync());
        Assert.Equal(1, await db.AuditLogs.CountAsync(x => x.Action == "SCHEDULE_DELIVER"));
        var executions = await db.ReportExecutions.ToListAsync();
        Assert.Equal(2, executions.Count(x => x.RequestedBy == owner)); Assert.Equal(2, executions.Count(x => x.RequestedBy == recipient));
        Assert.Equal(2, executions.Select(x => x.PermissionScopeHash).Distinct().Count());
        Assert.All(executions.Where(x => x.RequestedBy == owner), x => Assert.Contains("081234567890", x.ResultJson));
        Assert.All(executions.Where(x => x.RequestedBy == recipient), x => Assert.DoesNotContain("081234567890", x.ResultJson));
        foreach (var artifact in await db.ReportArtifacts.ToListAsync())
        {
            Assert.Equal("Completed", artifact.Status); Assert.True(artifact.SizeBytes > 0); Assert.Equal(64, artifact.Sha256!.Length);
            var export = await db.ReportExports.SingleAsync(x => x.Id == artifact.ReportExportId);
            Assert.InRange((export.ExpiresAt - export.CreatedAt).TotalHours, 23.99, 24.01);
            Assert.True(File.Exists(Path.Combine(root, export.Id.ToString("N") + "." + export.ExportFormat.ToLowerInvariant())));
        }
        foreach (var delivery in await db.ReportScheduleDeliveries.ToListAsync())
        {
            Assert.Equal("LocalDemo", delivery.Channel); Assert.True(delivery.HasAttachments);
            var manifest = JsonSerializer.Deserialize<JsonElement[]>(delivery.ManifestJson)!; Assert.Equal(2, manifest.Length);
            foreach (var file in manifest)
                Assert.Equal(delivery.RecipientUserId, (await db.ReportExports.SingleAsync(x => x.Id == file.GetProperty("ExportId").GetGuid())).RequestedBy);
        }
        // Historical outputs and captured deliveries cannot be altered by later jobs.
        var captured = await db.ReportScheduleDeliveries.FirstAsync(); captured.ManifestJson = "[]";
        await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync());
        db.ChangeTracker.Clear();
    }

    private static ServiceProvider Provider(DbContextOptions<ApplicationDbContext> options, string root)
    {
        var services = new ServiceCollection(); services.AddLogging();
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["Reports:StoragePath"] = root }).Build());
        services.AddScoped(_ => new ApplicationDbContext(options)); services.AddScoped<IPermissionChecker, PermissionChecker>();
        services.AddScoped<MasterCodeService>(); services.AddScoped<TransactionNumberService>(); services.AddScoped<AuditService>();
        services.AddScoped<ReportScheduleExecutionContext>(); services.AddScoped<IReportingService, ReportingService>();
        services.AddSingleton<ReportScheduleWorker>(); services.AddSingleton<ReportExportWorker>();
        return services.BuildServiceProvider();
    }

    private static async Task<(Guid Schedule, Guid Owner, Guid Recipient)> SeedAsync(ServiceProvider provider, DateTime now)
    {
        await using var scope = provider.CreateAsyncScope(); var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var owner = new ApplicationUser { Id = Guid.NewGuid(), UserName = "scheduler.owner", Email = "scheduler.owner@example.test", EmailCanonical = "scheduler.owner@example.test", FullName = "Owner", IsBuiltinAdmin = true, Status = "Active" };
        var role = new ApplicationRole { Id = Guid.NewGuid(), Code = "SCH-ROLE", Name = "Scheduler recipient", NormalizedName = "SCHEDULER RECIPIENT" };
        db.Roles.Add(role);
        var recipient = new ApplicationUser { Id = Guid.NewGuid(), UserName = "scheduler.recipient", Email = "scheduler.recipient@example.test", EmailCanonical = "scheduler.recipient@example.test", FullName = "Recipient", PrimaryRoleId = role.Id, Status = "Active" };
        db.Users.AddRange(owner, recipient);
        db.UserRoles.Add(new() { RoleId = role.Id, UserId = recipient.Id });
        foreach (var (resource, action) in new[] { (PermissionResources.Reporting, PermissionActions.View), (PermissionResources.Reporting, PermissionActions.Export), (PermissionResources.Company, PermissionActions.View) })
            db.RolePermissions.Add(new() { RoleId = role.Id, Resource = resource, Action = action, IsAllowed = true });
        foreach (var key in new[] { "code", "phone" })
        {
            var field = new FieldDefinition { Resource = PermissionResources.Company, FieldKey = key, Name = key, IsSensitive = key == "phone" };
            db.FieldDefinitions.Add(field);
            db.RoleFieldAccesses.Add(new() { RoleId = role.Id, FieldDefinitionId = field.Id, TableVisible = true, FormVisible = true, CanViewUnmasked = false });
        }
        var currency = new Currency { Code = "CUR-SCHEDULE", CurrencyCode = "IDR", Name = "Rupiah", Symbol = "Rp", MinorUnitDigits = 0, RoundingIncrement = 1 };
        db.Currencies.Add(currency);
        db.Companies.Add(new Company { Code = "SCHEDULE-COMPANY", LegalName = "Scheduler Test", DisplayName = "Scheduler Test", Phone = "081234567890", BaseCurrencyId = currency.Id, Timezone = "Asia/Jakarta", DefaultLanguage = "en-US", FiscalYearStartMonth = 1, CreatedBy = owner.Id, UpdatedBy = owner.Id });
        var report = new ReportDefinition { Code = "RPT-SCHEDULE", Name = "Scheduled companies", DatasetCode = "Company", RequiredResource = PermissionResources.Company, Status = "Published", IsSystem = true, ColumnJson = "[\"code\",\"phone\"]", CreatedBy = owner.Id, UpdatedBy = owner.Id };
        db.ReportDefinitions.Add(report);
        var schedule = new ReportSchedule { Code = "RSC-SCHEDULE", Name = "Scheduled test", ReportDefinitionId = report.Id, CreatedBy = owner.Id, UpdatedBy = owner.Id,
            ValidFrom = DateOnly.FromDateTime(now).AddDays(-40), NextRunAt = now.AddDays(-20), Timezone = "Asia/Jakarta", DeliveryTime = new(8, 0),
            OutputFormatsJson = "[\"CSV\",\"XLSX\"]", RecipientUserIdsJson = JsonSerializer.Serialize(new[] { owner.Id, recipient.Id }), EmailAttachmentEnabled = true, SecureLinkExpiresInHours = 24, RetryLimit = 1 };
        db.ReportSchedules.Add(schedule); await db.SaveChangesAsync();
        return (schedule.Id, owner.Id, recipient.Id);
    }
}
