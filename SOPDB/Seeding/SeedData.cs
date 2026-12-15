using System.Data.Common;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using SOPDB.Presence;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using SOPDB.Persistence;
using SOPDB.Integration;
using SOPDB.MasterData;
using SOPDB.Security;
using SOPDB.Services;
using SOPDB.Setup;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Finance;
using SOPMODEL.Entities.MasterData;
using SOPMODEL.Setup;
using SOPMODEL.Security;

namespace SOPDB.Seeding;

public static class SeedData
{
    public const string BuiltinAdminEmail = "yuckzzzz89@gmail.com";
    public const string DevelopmentAdminPassword = "Admin1234!";

    public static async Task InitializeAsync(
        IServiceProvider services,
        IConfiguration configuration,
        IHostEnvironment environment)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        if (db.Database.IsInMemory())
        {
            await db.Database.EnsureCreatedAsync();
        }
        else
        {
            if (DevelopmentDatabaseMigrator.IsAutoMigrateEnabled(
                    configuration,
                    environment))
            {
                await DevelopmentDatabaseMigrator
                    .ApplyPendingMigrationsAsync(configuration);
            }

            await EnsureCompatibleSchemaAsync(db);
        }

        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<ApplicationRole>>();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var isFreshDatabase = !await db.Users.AnyAsync() &&
            !await db.Companies.AnyAsync();

        var administrator = await EnsureRoleAsync(roleManager, "RL0001", "Administrator",
            "Akses administrasi penuh untuk seluruh resource.", true, false, 100);
        var standardUser = await EnsureRoleAsync(roleManager, "RL0002", "Standard User",
            "Akses operasional dasar sesuai permission yang diberikan.", true, false, 50);
        var guest = await EnsureRoleAsync(roleManager, "RL0003", "Guest",
            "Role default untuk user yang belum memperoleh role operasional.", true, true, 0);

        await EnsurePermissionsAsync(db, administrator.Id, allowAll: true);
        await EnsurePermissionsAsync(db, standardUser.Id, allowAll: false, PermissionResources.Dashboard, PermissionResources.Company);
        await EnsurePermissionsAsync(db, guest.Id, allowAll: false, PermissionResources.Dashboard);

        var admin = await userManager.FindByEmailAsync(BuiltinAdminEmail);
        if (admin is null)
        {
            admin = new ApplicationUser
            {
                Id = Guid.NewGuid(),
                UserName = BuiltinAdminEmail,
                Email = BuiltinAdminEmail,
                EmailCanonical = EmailCanonicalizer.Canonicalize(BuiltinAdminEmail),
                EmailConfirmed = true,
                FullName = "Built-in Administrator",
                Status = UserStatuses.Active,
                IsBuiltinAdmin = true,
                PrimaryRoleId = administrator.Id,
                PreferredLanguage = "id-ID",
                PreferredTimezone = "Asia/Jakarta"
            };

            var configuredPassword = configuration["BootstrapAdmin:Password"];
            var adminPassword = !string.IsNullOrWhiteSpace(configuredPassword)
                ? configuredPassword
                : environment.IsDevelopment()
                    ? DevelopmentAdminPassword
                    : throw new InvalidOperationException(
                        "BootstrapAdmin:Password wajib dikonfigurasi untuk bootstrap environment non-development.");

            var result = await userManager.CreateAsync(admin, adminPassword);
            EnsureSuccess(result, "membuat built-in administrator");
            EnsureSuccess(await userManager.AddToRoleAsync(admin, administrator.Name!), "memberikan role administrator");
        }

        // An existing workspace may contain several companies. Bootstrap uses a
        // stable existing company for defaults without changing its master data.
        var company = await db.Companies.Where(x => !x.IsDeleted)
            .OrderByDescending(x => x.IsActive).ThenBy(x => x.Code).FirstOrDefaultAsync();
        Currency baseCurrency;
        if (company is null)
        {
            baseCurrency = await db.Currencies.SingleOrDefaultAsync(x =>
                x.CurrencyCode == "IDR" &&
                !x.IsDeleted) ?? new Currency();
            if (baseCurrency.CurrencyCode.Length == 0)
            {
                var currencyCodeService = new MasterCodeService(db);
                baseCurrency.Code = await currencyCodeService.NextCodeAsync(
                    PermissionResources.Currency,
                    "CUR",
                    4);
                baseCurrency.CurrencyCode = "IDR";
                baseCurrency.IsoCode = "IDR";
                baseCurrency.IsoNumericCode = "360";
                baseCurrency.Name = "Indonesian Rupiah";
                baseCurrency.Symbol = "Rp";
                baseCurrency.MinorUnitDigits = 2;
                baseCurrency.RoundingIncrement = 0.01m;
                baseCurrency.SymbolPosition = CurrencySymbolPositions.Before;
                baseCurrency.IsIsoCurrency = true;
                baseCurrency.IsSalesEnabled = true;
                baseCurrency.IsPurchaseEnabled = true;
                baseCurrency.IsActive = true;
                baseCurrency.CreatedBy = admin.Id;
                baseCurrency.UpdatedBy = admin.Id;
                db.Currencies.Add(baseCurrency);
                await db.SaveChangesAsync();
            }

            company = new Company
            {
                Code = "CMP0001",
                LegalName = "PT Perusahaan Contoh Indonesia",
                DisplayName = "Perusahaan Contoh",
                BusinessEntityType = "PT",
                BaseCurrencyId = baseCurrency.Id,
                Timezone = "Asia/Jakarta",
                DefaultLanguage = "id-ID",
                FiscalYearStartMonth = 1,
                Address = "Jakarta, Indonesia",
                Email = "hello@example.co.id",
                CreatedBy = admin.Id,
                UpdatedBy = admin.Id
            };
            db.Companies.Add(company);
        }
        else
        {
            baseCurrency = await db.Currencies.SingleOrDefaultAsync(x =>
                x.Id == company.BaseCurrencyId &&
                x.IsActive &&
                !x.IsDeleted) ??
                throw new InvalidOperationException(
                    "Base Currency Company tidak ditemukan atau tidak aktif.");
        }

        var coreSettings = new[]
        {
            Setting("Presence", PresenceService.ValidateLocationKey, "Validasi lokasi absensi", "Boolean", "false",
                "Wajib berada dalam radius cabang saat check in dan check out."),
            Setting("Presence", PresenceService.RadiusKey, "Radius absensi (meter)", "Integer", "100",
                "Jarak maksimum dari lokasi cabang."),
            Setting("General", "company.default_language", "Bahasa default", "Select", "id-ID", "Bahasa antarmuka yang dipakai jika user tidak memiliki preferensi."),
            Setting("General", "company.timezone", "Zona waktu default", "Select", "Asia/Jakarta", "Zona waktu perusahaan untuk tampilan tanggal dan waktu."),
            Setting("General", "company.date_format", "Format tanggal", "Select", "dd/MM/yyyy", "Format tanggal standar pada seluruh modul."),
            Setting("Security", "security.password_min_length", "Panjang minimum password", "Integer", "10", "Jumlah karakter minimum password.", true),
            Setting("Security", "security.max_failed_login", "Maksimum login gagal", "Integer", "5", "Percobaan gagal sebelum akun dikunci sementara.", true),
            Setting("Security", "security.lockout_minutes", "Durasi lockout", "Integer", "15", "Durasi penguncian akun dalam menit.", true),
            Setting("Audit", "audit.retention_days", "Retensi audit", "Integer", "365", "Jumlah hari histori audit dipertahankan.", true),
            Setting("Session", "session.limit_per_user", "Batas sesi per user", "Integer", "0", "Nilai 0 berarti tidak dibatasi."),
            Setting("Attachment", SOPDB.Attachments.AttachmentPolicyOptions.MaximumFileMbKey,
                "Ukuran maksimum per attachment (MB)", "Integer", "2", "Batas unggah per file, 1 sampai 25 MB."),
            Setting("Attachment", "attachment.max_total_storage_bytes", "Batas total storage attachment", "Integer", "10737418240",
                "Batas total objek attachment aktif dalam byte.", true),
            Setting("Attachment", "attachment.purge_retention_days", "Retensi attachment sebelum purge", "Integer", "30",
                "Jumlah hari minimum setelah soft delete sebelum physical purge.", true),
            Setting("Tampilan", "ui.list_page_size", "Maksimum baris per halaman", "Integer", "10",
                "Jumlah maksimal record yang ditampilkan pada satu halaman list."),
            Setting("Sales", "sales.quotation_discount_approval_percent", "Batas approval diskon quotation", "Decimal", "10",
                "Diskon line quotation di atas persentase ini otomatis membutuhkan approval.")
        };
        var existingSettingKeys = await db.SystemSettings
            .Select(x => x.SettingKey)
            .ToListAsync();
        foreach (var setting in coreSettings.Where(
                     setting => !existingSettingKeys.Contains(setting.SettingKey)))
        {
            db.SystemSettings.Add(setting);
        }

        if (!await db.AuditLogs.AnyAsync())
        {
            db.AuditLogs.Add(new AuditLog
            {
                ActorUserId = admin.Id,
                ActorName = admin.FullName,
                Action = "BOOTSTRAP",
                Resource = "SYSTEM",
                EntityId = null,
                Summary = "Fondasi ERP dan built-in administrator berhasil dibuat."
            });
        }

        await db.SaveChangesAsync();

        var demoDataEnabled = configuration.GetValue(
            "DemoData:Enabled", false);
        var alreadySeeded = await db.AuditLogs.AnyAsync(x => x.Action == "DEMO_SEED") ||
            await db.SystemSettings.AnyAsync(x => x.SettingKey == SetupWizardSettingKeys.DemoSeeded && x.Value == "true");
        var productionSelected = await db.SystemSettings.AnyAsync(x => x.SettingKey == SetupWizardSettingKeys.Mode && x.Value == SetupWizardModes.Production);
        var seedDemoData = demoDataEnabled && !alreadySeeded && !productionSelected;
        if (seedDemoData)
        {
            var bankAccountProtector = scope.ServiceProvider
                .GetRequiredService<IPartnerBankAccountProtector>();
            var webhookSecretProtector = scope.ServiceProvider
                .GetRequiredService<IWebhookSecretProtector>();
            await DemoDataSeeder.SeedAsync(
                db,
                roleManager,
                userManager,
                company,
                admin,
                bankAccountProtector,
                webhookSecretProtector,
                scope.ServiceProvider);
            await SetupWizardService.MarkSetupCompletedAsync(
                db,
                SetupWizardModes.Demo,
                admin.Id,
                demoSeeded: true);
        }
        else if (!await db.SystemSettings.AnyAsync(
                     x => x.SettingKey == SetupWizardSettingKeys.Completed))
        {
            if (isFreshDatabase)
            {
                await SetupWizardService.MarkSetupRequiredAsync(
                    db,
                    admin.Id);
            }
            else
            {
                await SetupWizardService.MarkSetupCompletedAsync(
                    db,
                    SetupWizardModes.Production,
                    admin.Id,
                    demoSeeded: false);
            }
        }

        await ConfigurationSeedData.EnsureAsync(db, administrator.Id);
        if (seedDemoData)
        {
            await DemoDataSeeder.SeedFormConfigurationsAsync(
                db, admin);
            await ConfigurationSeedData.EnsureAsync(
                db, administrator.Id);
        }
        await DemoRoleAccessSeedData.EnsureAsync(db);
        await DemoWorkspaceSeedData.EnsureAsync(db);
    }

    private static async Task EnsureCompatibleSchemaAsync(
        ApplicationDbContext db)
    {
        if (!await db.Database.CanConnectAsync())
        {
            throw new InvalidOperationException(
                "Database tidak dapat dihubungi. Periksa provider dan connection string.");
        }

        try
        {
            await db.Companies.AsNoTracking()
                .Select(x => new
                {
                    x.Id,
                    x.BaseCurrencyId,
                    x.IsActive,
                    x.Version
                })
                .Take(1)
                .ToListAsync();
            await db.Roles.AsNoTracking()
                .Select(x => new { x.Id, x.Version })
                .Take(1)
                .ToListAsync();
            await db.Users.AsNoTracking()
                .Select(x => new { x.Id, x.Version })
                .Take(1)
                .ToListAsync();
            await db.Products.AsNoTracking()
                .Select(x => new { x.Id, x.Version })
                .Take(1)
                .ToListAsync();
            await db.StockBalances.AsNoTracking()
                .Select(x => new { x.Id, x.Version })
                .Take(1)
                .ToListAsync();
            await db.Currencies.AsNoTracking()
                .Select(x => new
                {
                    x.Id,
                    x.CurrencyCode,
                    x.RoundingIncrement,
                    x.Version
                })
                .Take(1)
                .ToListAsync();
            await db.ExchangeRates.AsNoTracking()
                .Select(x => new { x.Id, x.Version })
                .Take(1)
                .ToListAsync();
            await db.SalesPriceLists.AsNoTracking()
                .Select(x => new { x.Id, x.CurrencyId, x.Version })
                .Take(1)
                .ToListAsync();
            await db.SalesPriceListVersions.AsNoTracking()
                .Select(x => new { x.Id, x.Status, x.Version })
                .Take(1)
                .ToListAsync();
            await db.SalesPriceListItems.AsNoTracking()
                .Select(x => new { x.Id, x.UnitPrice, x.Version })
                .Take(1)
                .ToListAsync();
            await db.PurchasePriceLists.AsNoTracking()
                .Select(x => new { x.Id, x.CurrencyId, x.Version })
                .Take(1)
                .ToListAsync();
            await db.PurchasePriceListVersions.AsNoTracking()
                .Select(x => new { x.Id, x.Status, x.Version })
                .Take(1)
                .ToListAsync();
            await db.PurchasePriceListItems.AsNoTracking()
                .Select(x => new { x.Id, x.UnitPrice, x.Version })
                .Take(1)
                .ToListAsync();
            await db.PriceListImportBatches.AsNoTracking()
                .Select(x => new { x.Id, x.Status, x.Version })
                .Take(1)
                .ToListAsync();
            await db.BusinessPartners.AsNoTracking()
                .Select(x => new
                {
                    x.Id,
                    x.CustomerGroupId,
                    x.SupplierGroupId,
                    x.Version
                })
                .Take(1)
                .ToListAsync();
            await db.BusinessPartnerGroups.AsNoTracking()
                .Select(x => new
                {
                    x.Id,
                    x.GroupKind,
                    x.SalesPriceListId,
                    x.PurchasePriceListId,
                    x.PaymentTermId,
                    x.Version
                })
                .Take(1)
                .ToListAsync();
            await db.HolidayCalendarEvents.AsNoTracking()
                .Select(x => new
                {
                    x.Id,
                    x.CompanyId,
                    x.BranchId,
                    x.HolidayDate,
                    x.IsRecurringAnnual,
                    x.Version
                })
                .Take(1)
                .ToListAsync();
            await db.PaymentMethods.AsNoTracking()
                .Select(x => new
                {
                    x.Id,
                    x.MethodType,
                    x.Version
                })
                .Take(1)
                .ToListAsync();
            await db.OpenItems.AsNoTracking()
                .Select(x => new
                {
                    x.Id,
                    x.ItemType,
                    x.Status,
                    x.Version
                })
                .Take(1)
                .ToListAsync();
            await db.Payments.AsNoTracking()
                .Select(x => new
                {
                    x.Id,
                    x.Direction,
                    x.Status,
                    x.Version
                })
                .Take(1)
                .ToListAsync();
            await db.PaymentAllocations.AsNoTracking()
                .Select(x => new { x.Id, x.PaymentId, x.Version })
                .Take(1)
                .ToListAsync();
            await db.PaymentInstruments.AsNoTracking()
                .Select(x => new { x.Id, x.Status, x.Version })
                .Take(1)
                .ToListAsync();
            await db.PurchaseRequests.AsNoTracking()
                .Select(x => new { x.Id, x.Status, x.Version })
                .Take(1)
                .ToListAsync();
            await db.PurchaseRequestLines.AsNoTracking()
                .Select(x => new { x.Id, x.PurchaseRequestId, x.Version })
                .Take(1)
                .ToListAsync();
            await db.PurchaseOrders.AsNoTracking()
                .Select(x => new { x.Id, x.Status, x.Version })
                .Take(1)
                .ToListAsync();
            await db.PurchaseOrderLines.AsNoTracking()
                .Select(x => new { x.Id, x.PurchaseOrderId, x.Version })
                .Take(1)
                .ToListAsync();
            await db.PurchaseReceipts.AsNoTracking()
                .Select(x => new { x.Id, x.Status, x.Version })
                .Take(1)
                .ToListAsync();
            await db.PurchaseReceiptLines.AsNoTracking()
                .Select(x => new { x.Id, x.PurchaseReceiptId, x.Version })
                .Take(1)
                .ToListAsync();
            await db.SupplierInvoices.AsNoTracking()
                .Select(x => new { x.Id, x.Status, x.Version })
                .Take(1)
                .ToListAsync();
            await db.SupplierInvoiceLines.AsNoTracking()
                .Select(x => new { x.Id, x.SupplierInvoiceId, x.Version })
                .Take(1)
                .ToListAsync();
            await db.SalesInvoices.AsNoTracking()
                .Select(x => new { x.Id, x.Status, x.OpenItemId, x.Version })
                .Take(1)
                .ToListAsync();
            await db.SalesInvoiceLines.AsNoTracking()
                .Select(x => new { x.Id, x.SalesInvoiceId, x.Version })
                .Take(1)
                .ToListAsync();
            await db.ThreeWayMatches.AsNoTracking()
                .Select(x => new { x.Id, x.Status, x.Version })
                .Take(1)
                .ToListAsync();
            await db.ReportDefinitions.AsNoTracking()
                .Select(x => new { x.Id, x.Status, x.Version })
                .Take(1)
                .ToListAsync();
            await db.ReportSavedViews.AsNoTracking()
                .Select(x => new { x.Id, x.Scope, x.Version })
                .Take(1)
                .ToListAsync();
            await db.Dashboards.AsNoTracking()
                .Select(x => new { x.Id, x.OwnerType, x.Version })
                .Take(1)
                .ToListAsync();
            await db.DashboardWidgets.AsNoTracking()
                .Select(x => new { x.Id, x.WidgetType, x.Version })
                .Take(1)
                .ToListAsync();
            await db.ReportSchedules.AsNoTracking()
                .Select(x => new { x.Id, x.Frequency, x.Version })
                .Take(1)
                .ToListAsync();
            await db.ReportExecutions.AsNoTracking()
                .Select(x => new { x.Id, x.Status, x.Version })
                .Take(1)
                .ToListAsync();
            await db.ReportExports.AsNoTracking()
                .Select(x => new { x.Id, x.ExportFormat, x.Version })
                .Take(1)
                .ToListAsync();
            await db.ServiceCases.AsNoTracking()
                .Select(x => new { x.Id, x.Status, x.Version })
                .Take(1)
                .ToListAsync();
            await db.WorkOrders.AsNoTracking()
                .Select(x => new { x.Id, x.ServiceCaseId, x.Status, x.Version })
                .Take(1)
                .ToListAsync();
            await db.ServiceAssignments.AsNoTracking()
                .Select(x => new { x.Id, x.WorkOrderId, x.Status, x.Version })
                .Take(1)
                .ToListAsync();
            await db.WorkOrderLineItems.AsNoTracking()
                .Select(x => new { x.Id, x.WorkOrderId, x.Status, x.Version })
                .Take(1)
                .ToListAsync();
            await db.FinanceAccounts.AsNoTracking()
                .Select(x => new
                {
                    x.Id,
                    x.AccountNumber,
                    x.AccountTypeId,
                    x.AccountSubtypeId,
                    x.Status,
                    x.Version
                })
                .Take(1)
                .ToListAsync();
            await db.FinanceAccountChangeRequests.AsNoTracking()
                .Select(x => new { x.Id, x.Status, x.Version })
                .Take(1)
                .ToListAsync();
            await db.TaxCodes.AsNoTracking()
                .Select(x => new { x.Id, x.Code, x.Version })
                .Take(1)
                .ToListAsync();
            await db.TaxRateVersions.AsNoTracking()
                .Select(x => new { x.Id, x.Status, x.Version })
                .Take(1)
                .ToListAsync();
            await db.FiscalYears.AsNoTracking()
                .Select(x => new { x.Id, x.Code, x.Version })
                .Take(1)
                .ToListAsync();
            await db.FiscalPeriods.AsNoTracking()
                .Select(x => new { x.Id, x.FiscalYearId, x.Version })
                .Take(1)
                .ToListAsync();
            await db.FiscalPeriodModuleLocks.AsNoTracking()
                .Select(x => new { x.Id, x.Module, x.Version })
                .Take(1)
                .ToListAsync();
            await db.FiscalPeriodReopenRequests.AsNoTracking()
                .Select(x => new { x.Id, x.Status, x.Version })
                .Take(1)
                .ToListAsync();
            await db.FiscalClosingChecklistItems.AsNoTracking()
                .Select(x => new { x.Id, x.Status, x.Version })
                .Take(1)
                .ToListAsync();
            await db.FiscalPostingExceptions.AsNoTracking()
                .Select(x => new { x.Id, x.Module, x.Version })
                .Take(1)
                .ToListAsync();
            await db.JournalEntries.AsNoTracking()
                .Select(x => new { x.Id, x.Status, x.Version })
                .Take(1)
                .ToListAsync();
            await db.JournalEntryLines.AsNoTracking()
                .Select(x => new { x.Id, x.JournalEntryId, x.Version })
                .Take(1)
                .ToListAsync();
            await db.AttachmentObjects.AsNoTracking()
                .Select(x => new { x.Id, x.Version })
                .Take(1)
                .ToListAsync();
            await db.AuthSessions.AsNoTracking()
                .Select(x => x.Id)
                .Take(1)
                .ToListAsync();
            await db.UserIdentities.AsNoTracking()
                .Select(x => x.Id)
                .Take(1)
                .ToListAsync();
            await db.SettingSecrets.AsNoTracking()
                .Select(x => new { x.Id, x.Version })
                .Take(1)
                .ToListAsync();
            await db.AuditLogs.AsNoTracking()
                .Select(x => new { x.Id, x.EventHash, x.CorrelationId })
                .Take(1)
                .ToListAsync();
        }
        catch (Exception exception)
            when (exception is DbException or DbUpdateException)
        {
            throw new InvalidOperationException(
                "Schema database belum kompatibel. Jalankan SOPMIGRATOR --status lalu "
                + "--apply untuk database baru, atau --adopt-baseline untuk database existing "
                + "yang sudah memiliki seluruh tabel/kolom baseline.",
                exception);
        }
    }

    private static async Task<ApplicationRole> EnsureRoleAsync(
        RoleManager<ApplicationRole> roleManager,
        string code,
        string name,
        string description,
        bool isSystem,
        bool isDefault,
        int priority)
    {
        var role = await roleManager.FindByNameAsync(name);
        if (role is not null)
        {
            return role;
        }

        role = new ApplicationRole
        {
            Id = Guid.NewGuid(),
            Code = code,
            Name = name,
            NormalizedName = name.ToUpperInvariant(),
            Description = description,
            IsSystem = isSystem,
            IsDefault = isDefault,
            Priority = priority
        };
        EnsureSuccess(await roleManager.CreateAsync(role), $"membuat role {name}");
        return role;
    }

    private static async Task EnsurePermissionsAsync(
        ApplicationDbContext db,
        Guid roleId,
        bool allowAll,
        params string[] viewResources)
    {
        var existing = await db.RolePermissions.Where(x => x.RoleId == roleId).ToListAsync();
        foreach (var resource in PermissionResources.All)
        {
            foreach (var action in PermissionActions.All)
            {
                if (existing.Any(x => x.Resource == resource && x.Action == action))
                {
                    continue;
                }

                db.RolePermissions.Add(new RolePermission
                {
                    RoleId = roleId,
                    Resource = resource,
                    Action = action,
                    IsAllowed = allowAll || (action == PermissionActions.View && viewResources.Contains(resource))
                });
            }
        }

        await db.SaveChangesAsync();
    }

    private static SystemSetting Setting(
        string module,
        string key,
        string label,
        string type,
        string value,
        string description,
        bool critical = false) => new()
        {
            Module = module,
            SettingKey = key,
            Label = label,
            DataType = type,
            Scope = "Company",
            Value = value,
            Description = description,
            IsSystem = true,
            IsCritical = critical
        };

    private static void EnsureSuccess(IdentityResult result, string operation)
    {
        if (!result.Succeeded)
        {
            throw new InvalidOperationException($"Gagal {operation}: {string.Join(", ", result.Errors.Select(x => x.Description))}");
        }
    }
}
