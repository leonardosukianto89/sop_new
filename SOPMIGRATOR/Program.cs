using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using SOPDB;
using SOPDB.Persistence;
using SOPMIGRATOR;
using System.Text.Json;

var parsed = MigrationArguments.Parse(args);
var connectionString = Environment.GetEnvironmentVariable(
    "ConnectionStrings__DefaultConnection");
if (string.IsNullOrWhiteSpace(connectionString))
{
    if (parsed.Command != MigrationCommand.Script)
    {
        Console.Error.WriteLine(
            "ConnectionStrings__DefaultConnection wajib diberikan melalui environment variable.");
        return 2;
    }

    connectionString = parsed.Provider switch
    {
        DatabaseProviders.PostgreSql =>
            "Host=localhost;Database=sop_migration_script;" +
            "Username=sop_script;Password=unused",
        DatabaseProviders.MySql =>
            "Server=localhost;Database=sop_migration_script;" +
            "User=sop_script;Password=unused",
        _ => string.Empty
    };
}

try
{
    return parsed.Provider switch
    {
        DatabaseProviders.PostgreSql => await RunPostgreSqlAsync(
            parsed, connectionString),
        DatabaseProviders.MySql => await RunMySqlAsync(
            parsed, connectionString),
        _ => InvalidProvider(parsed.Provider)
    };
}
catch (Exception exception)
{
    Console.Error.WriteLine($"Migration gagal: {exception.Message}");
    return 1;
}

static async Task<int> RunPostgreSqlAsync(
    MigrationArguments arguments,
    string connectionString)
{
    var options = new DbContextOptionsBuilder<PostgreSqlMigrationDbContext>()
        .UseNpgsql(
            connectionString,
            provider => provider.MigrationsHistoryTable(
                "__EFMigrationsHistory", "infra"))
        .Options;
    await using var db = new PostgreSqlMigrationDbContext(options);
    return await ExecuteAsync(db, arguments);
}

static async Task<int> RunMySqlAsync(
    MigrationArguments arguments,
    string connectionString)
{
    var versionText = Environment.GetEnvironmentVariable(
            "Database__MySqlServerVersion")
        ?? "8.0.36";
    if (!Version.TryParse(versionText, out var version))
    {
        throw new InvalidOperationException(
            $"Database__MySqlServerVersion '{versionText}' tidak valid.");
    }

    var options = new DbContextOptionsBuilder<MySqlMigrationDbContext>()
        .UseMySql(
            connectionString,
            new MySqlServerVersion(version),
            provider => provider.MigrationsHistoryTable(
                "__EFMigrationsHistory"))
        .Options;
    await using var db = new MySqlMigrationDbContext(options);
    return await ExecuteAsync(db, arguments);
}

static async Task<int> ExecuteAsync(
    DbContext db,
    MigrationArguments arguments)
{
    var migrator = db.GetService<IMigrator>();
    if (arguments.Command == MigrationCommand.Script)
    {
        var sql = migrator.GenerateScript(
            null,
            arguments.TargetMigration,
            MigrationsSqlGenerationOptions.Idempotent);
        var outputPath = Path.GetFullPath(arguments.OutputPath!);
        var outputDirectory = Path.GetDirectoryName(outputPath);
        if (!string.IsNullOrWhiteSpace(outputDirectory))
        {
            Directory.CreateDirectory(outputDirectory);
        }
        await File.WriteAllTextAsync(outputPath, sql);
        Console.WriteLine($"Script migration dibuat: {outputPath}");
        return 0;
    }

    if (!await db.Database.CanConnectAsync())
    {
        throw new InvalidOperationException(
            "Database tidak dapat dihubungi dengan konfigurasi yang diberikan.");
    }

    var applied = (await db.Database.GetAppliedMigrationsAsync()).ToList();
    var pending = (await db.Database.GetPendingMigrationsAsync()).ToList();

    if (arguments.Command is MigrationCommand.PreviewDemoFinanceOpening or MigrationCommand.ApplyDemoFinanceOpening)
    {
        if (!arguments.ActorId.HasValue || !arguments.CompanyId.HasValue || !arguments.EquityAccountId.HasValue || !arguments.OpeningDate.HasValue || pending.Count != 0)
            throw new InvalidOperationException("Apply migrations and provide --actor ID --company ID --equity-account ID --opening-date YYYY-MM-DD.");
        if (arguments.Command == MigrationCommand.PreviewDemoFinanceOpening)
            Console.WriteLine(JsonSerializer.Serialize(await DemoFinanceOpeningMaintenance.PreviewAsync((ApplicationDbContext)db,
                arguments.ActorId.Value, arguments.CompanyId.Value, arguments.EquityAccountId.Value, arguments.OpeningDate.Value)));
        else
            Console.WriteLine(JsonSerializer.Serialize(await DemoFinanceOpeningMaintenance.ApplyAsync((ApplicationDbContext)db,
                arguments.ActorId.Value, arguments.CompanyId.Value, arguments.EquityAccountId.Value, arguments.OpeningDate.Value,
                arguments.PreviewHash ?? "", arguments.Reason ?? "", arguments.Confirmed)));
        return 0;
    }

    if (arguments.Command is MigrationCommand.PreviewDemoPaymentHistory or MigrationCommand.ApplyDemoPaymentHistory)
    {
        if (!arguments.ActorId.HasValue || !arguments.CompanyId.HasValue || pending.Count != 0)
            throw new InvalidOperationException("Apply migrations and provide --actor ID --company ID.");
        if (arguments.Command == MigrationCommand.PreviewDemoPaymentHistory)
            Console.WriteLine(JsonSerializer.Serialize(await DemoPaymentHistoryMaintenance.PreviewAsync((ApplicationDbContext)db,
                arguments.ActorId.Value, arguments.CompanyId.Value)));
        else
            Console.WriteLine(JsonSerializer.Serialize(await DemoPaymentHistoryMaintenance.ApplyAsync((ApplicationDbContext)db,
                arguments.ActorId.Value, arguments.CompanyId.Value, arguments.PreviewHash ?? "", arguments.Reason ?? "", arguments.Confirmed)));
        return 0;
    }

    if (arguments.Command is MigrationCommand.PreviewDemoInventoryOpening or MigrationCommand.ApplyDemoInventoryOpening)
    {
        if (!arguments.ActorId.HasValue || !arguments.CompanyId.HasValue || !arguments.EquityAccountId.HasValue || !arguments.OpeningDate.HasValue || pending.Count != 0)
            throw new InvalidOperationException("Apply migrations and provide --actor ID --company ID --equity-account ID --opening-date YYYY-MM-DD.");
        if (arguments.Command == MigrationCommand.PreviewDemoInventoryOpening)
            Console.WriteLine(JsonSerializer.Serialize(await DemoInventoryOpeningMaintenance.PreviewAsync((ApplicationDbContext)db,
                arguments.ActorId.Value, arguments.CompanyId.Value, arguments.EquityAccountId.Value, arguments.OpeningDate.Value)));
        else
            Console.WriteLine(JsonSerializer.Serialize(await DemoInventoryOpeningMaintenance.ApplyAsync((ApplicationDbContext)db,
                arguments.ActorId.Value, arguments.CompanyId.Value, arguments.EquityAccountId.Value, arguments.OpeningDate.Value,
                arguments.PreviewHash ?? "", arguments.Reason ?? "", arguments.Confirmed)));
        return 0;
    }

    if (arguments.Command is MigrationCommand.RepairDemoIdentifiers or MigrationCommand.AllocateDemoSerialOpening)
    {
        if (!arguments.Confirmed || !arguments.ActorId.HasValue || string.IsNullOrWhiteSpace(arguments.Reason) || pending.Count != 0)
            throw new InvalidOperationException("Apply migrations, enable maintenance, verify backup, and provide --actor ID --reason TEXT --yes.");
        if (arguments.Command == MigrationCommand.RepairDemoIdentifiers)
            Console.WriteLine(JsonSerializer.Serialize(new {Changed=await DemoSerialFixtureMaintenance.RepairIdentifiersAsync((ApplicationDbContext)db,arguments.ActorId.Value,arguments.Reason,true)}));
        else
        {
            if(!arguments.UnitId.HasValue||!arguments.LayerId.HasValue||arguments.UnitVersion<=0||arguments.LayerVersion<=0)throw new InvalidOperationException("--unit, --unit-version, --layer and --layer-version are required.");
            Console.WriteLine(JsonSerializer.Serialize(new {Changed=await DemoSerialFixtureMaintenance.AllocateOpeningAsync((ApplicationDbContext)db,arguments.ActorId.Value,arguments.UnitId.Value,arguments.UnitVersion,arguments.LayerId.Value,arguments.LayerVersion,arguments.Reason,true)}));
        }
        return 0;
    }

    if (arguments.Command == MigrationCommand.FinalizeFailedSalesRequest)
    {
        if (!arguments.Confirmed || !arguments.RequestId.HasValue || !arguments.ActorId.HasValue || string.IsNullOrWhiteSpace(arguments.Reason))
        {Console.Error.WriteLine("Gunakan --finalize-failed-sales-request ID --actor ID --reason ALASAN --yes setelah backup dan maintenance mode.");return 2;}
        if (pending.Count != 0) {Console.Error.WriteLine("Terapkan migration terlebih dahulu sebelum pemulihan request.");return 3;}
        var result = await FailedSalesRequestMaintenance.FinalizeAsync((ApplicationDbContext)db,arguments.RequestId.Value,arguments.ActorId.Value,arguments.Reason,true);
        Console.WriteLine(JsonSerializer.Serialize(result));return 0;
    }

    if (arguments.Command == MigrationCommand.Status)
    {
        Console.WriteLine($"Applied: {applied.Count}");
        foreach (var migration in applied) Console.WriteLine($"  [x] {migration}");
        Console.WriteLine($"Pending: {pending.Count}");
        foreach (var migration in pending) Console.WriteLine($"  [ ] {migration}");
        return pending.Count == 0 ? 0 : 3;
    }

    if (arguments.Command == MigrationCommand.AdoptBaseline)
    {
        if (!arguments.Confirmed)
        {
            Console.Error.WriteLine(
                "Adopsi baseline memerlukan flag --yes setelah backup diverifikasi.");
            return 2;
        }

        var migrationId = await BaselineAdopter.AdoptAsync(db);
        Console.WriteLine(
            $"Baseline {migrationId} berhasil diadopsi setelah verifikasi seluruh tabel dan kolom.");
        return 0;
    }

    if (!arguments.Confirmed)
    {
        Console.Error.WriteLine(
            "Operasi mutation database memerlukan flag --yes setelah backup diverifikasi.");
        return 2;
    }

    await migrator.MigrateAsync(arguments.TargetMigration);
    Console.WriteLine(arguments.Command == MigrationCommand.Rollback
        ? $"Rollback selesai ke {arguments.TargetMigration}."
        : "Seluruh migration pending berhasil diterapkan.");
    return 0;
}

static int InvalidProvider(string provider)
{
    Console.Error.WriteLine(
        $"Provider '{provider}' tidak didukung. Gunakan PostgreSQL atau MySQL.");
    return 2;
}

internal enum MigrationCommand
{
    Status,
    Script,
    AdoptBaseline,
    Apply,
    Rollback,
    FinalizeFailedSalesRequest,
    RepairDemoIdentifiers,
    AllocateDemoSerialOpening,
    PreviewDemoInventoryOpening,
    ApplyDemoInventoryOpening,
    PreviewDemoPaymentHistory,
    ApplyDemoPaymentHistory,
    PreviewDemoFinanceOpening,
    ApplyDemoFinanceOpening
}

internal sealed record MigrationArguments(
    string Provider,
    MigrationCommand Command,
    bool Confirmed,
    string? TargetMigration,
    string? OutputPath,
    Guid? RequestId = null,
    Guid? ActorId = null,
    string? Reason = null,
    Guid? UnitId = null, long UnitVersion = 0, Guid? LayerId = null, long LayerVersion = 0,
    Guid? CompanyId = null, Guid? EquityAccountId = null, DateOnly? OpeningDate = null, string? PreviewHash = null)
{
    public static MigrationArguments Parse(string[] args)
    {
        var provider = ValueAfter(args, "--provider")
            ?? Environment.GetEnvironmentVariable("Database__Provider")
            ?? DatabaseProviders.PostgreSql;
        provider = provider.Equals(
            DatabaseProviders.MySql,
            StringComparison.OrdinalIgnoreCase)
            ? DatabaseProviders.MySql
            : provider.Equals(
                DatabaseProviders.PostgreSql,
                StringComparison.OrdinalIgnoreCase)
                ? DatabaseProviders.PostgreSql
                : provider;

        var confirmed = args.Contains("--yes", StringComparer.OrdinalIgnoreCase);
        if (args.Contains("--preview-demo-finance-opening", StringComparer.OrdinalIgnoreCase) || args.Contains("--apply-demo-finance-opening", StringComparer.OrdinalIgnoreCase))
            return new(provider, args.Contains("--preview-demo-finance-opening", StringComparer.OrdinalIgnoreCase) ? MigrationCommand.PreviewDemoFinanceOpening : MigrationCommand.ApplyDemoFinanceOpening,
                confirmed, null, null, ActorId: Guid.TryParse(ValueAfter(args, "--actor"), out var financeActor) ? financeActor : null,
                CompanyId: Guid.TryParse(ValueAfter(args, "--company"), out var financeCompany) ? financeCompany : null,
                EquityAccountId: Guid.TryParse(ValueAfter(args, "--equity-account"), out var financeEquity) ? financeEquity : null,
                OpeningDate: DateOnly.TryParseExact(ValueAfter(args, "--opening-date"), "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var financeDate) ? financeDate : null,
                Reason: ValueAfter(args, "--reason"), PreviewHash: ValueAfter(args, "--preview-hash"));
        if (args.Contains("--preview-demo-payment-history", StringComparer.OrdinalIgnoreCase) || args.Contains("--apply-demo-payment-history", StringComparer.OrdinalIgnoreCase))
            return new(provider, args.Contains("--preview-demo-payment-history", StringComparer.OrdinalIgnoreCase) ? MigrationCommand.PreviewDemoPaymentHistory : MigrationCommand.ApplyDemoPaymentHistory,
                confirmed, null, null, ActorId: Guid.TryParse(ValueAfter(args, "--actor"), out var historyActor) ? historyActor : null,
                CompanyId: Guid.TryParse(ValueAfter(args, "--company"), out var historyCompany) ? historyCompany : null,
                Reason: ValueAfter(args, "--reason"), PreviewHash: ValueAfter(args, "--preview-hash"));
        if (args.Contains("--preview-demo-inventory-opening", StringComparer.OrdinalIgnoreCase) || args.Contains("--apply-demo-inventory-opening", StringComparer.OrdinalIgnoreCase))
            return new(provider, args.Contains("--preview-demo-inventory-opening", StringComparer.OrdinalIgnoreCase) ? MigrationCommand.PreviewDemoInventoryOpening : MigrationCommand.ApplyDemoInventoryOpening,
                confirmed, null, null, ActorId: Guid.TryParse(ValueAfter(args, "--actor"), out var openingActor) ? openingActor : null,
                Reason: ValueAfter(args, "--reason"), CompanyId: Guid.TryParse(ValueAfter(args, "--company"), out var openingCompany) ? openingCompany : null,
                EquityAccountId: Guid.TryParse(ValueAfter(args, "--equity-account"), out var openingEquity) ? openingEquity : null,
                OpeningDate: DateOnly.TryParseExact(ValueAfter(args, "--opening-date"), "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var openingDate) ? openingDate : null,
                PreviewHash: ValueAfter(args, "--preview-hash"));
        if(args.Contains("--repair-demo-serial-identifiers",StringComparer.OrdinalIgnoreCase)||args.Contains("--allocate-demo-serial-opening",StringComparer.OrdinalIgnoreCase))
            return new(provider,args.Contains("--repair-demo-serial-identifiers",StringComparer.OrdinalIgnoreCase)?MigrationCommand.RepairDemoIdentifiers:MigrationCommand.AllocateDemoSerialOpening,confirmed,null,null,
                ActorId:Guid.TryParse(ValueAfter(args,"--actor"),out var serialActor)?serialActor:null,Reason:ValueAfter(args,"--reason"),
                UnitId:Guid.TryParse(ValueAfter(args,"--unit"),out var unitId)?unitId:null,UnitVersion:long.TryParse(ValueAfter(args,"--unit-version"),out var unitVersion)?unitVersion:0,
                LayerId:Guid.TryParse(ValueAfter(args,"--layer"),out var layerId)?layerId:null,LayerVersion:long.TryParse(ValueAfter(args,"--layer-version"),out var layerVersion)?layerVersion:0);
        if (args.Contains("--finalize-failed-sales-request",StringComparer.OrdinalIgnoreCase))
            return new(provider,MigrationCommand.FinalizeFailedSalesRequest,confirmed,null,null,
                Guid.TryParse(ValueAfter(args,"--finalize-failed-sales-request"),out var requestId)?requestId:null,
                Guid.TryParse(ValueAfter(args,"--actor"),out var actorId)?actorId:null,ValueAfter(args,"--reason"));
        if (args.Contains("--apply", StringComparer.OrdinalIgnoreCase))
        {
            return new(provider, MigrationCommand.Apply, confirmed, null, null);
        }

        if (args.Contains(
                "--adopt-baseline", StringComparer.OrdinalIgnoreCase))
        {
            return new(
                provider, MigrationCommand.AdoptBaseline, confirmed, null, null);
        }

        var rollback = ValueAfter(args, "--rollback");
        if (rollback is not null)
        {
            return new(
                provider, MigrationCommand.Rollback, confirmed, rollback, null);
        }

        var output = ValueAfter(args, "--script");
        if (output is not null)
        {
            return new(
                provider,
                MigrationCommand.Script,
                confirmed,
                ValueAfter(args, "--to"),
                output);
        }

        return new(provider, MigrationCommand.Status, confirmed, null, null);
    }

    private static string? ValueAfter(string[] args, string option)
    {
        for (var index = 0; index < args.Length - 1; index++)
        {
            if (args[index].Equals(option, StringComparison.OrdinalIgnoreCase))
            {
                return args[index + 1];
            }
        }
        return null;
    }
}
