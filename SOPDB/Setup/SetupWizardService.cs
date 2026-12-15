using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using SOPDB.Integration;
using SOPDB.MasterData;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Seeding;
using SOPMODEL.Entities;
using SOPMODEL.Setup;
using SOPMODEL.Security;

namespace SOPDB.Setup;

public sealed class SetupWizardService(
    ApplicationDbContext db,
    RoleManager<ApplicationRole> roleManager,
    UserManager<ApplicationUser> userManager,
    IPartnerBankAccountProtector bankAccountProtector,
    IWebhookSecretProtector webhookSecretProtector,
    IServiceProvider services)
{
    private const string ModuleName = "Setup";

    public async Task<SetupWizardState> GetStateAsync(
        CancellationToken cancellationToken = default)
    {
        var values = await db.SystemSettings.AsNoTracking()
            .Where(x =>
                x.SettingKey == SetupWizardSettingKeys.Required ||
                x.SettingKey == SetupWizardSettingKeys.Completed ||
                x.SettingKey == SetupWizardSettingKeys.Mode ||
                x.SettingKey == SetupWizardSettingKeys.DemoSeeded)
            .ToDictionaryAsync(x => x.SettingKey, x => x.Value, cancellationToken);

        var completed = ParseBoolean(values.GetValueOrDefault(
            SetupWizardSettingKeys.Completed));
        var required = values.TryGetValue(
                SetupWizardSettingKeys.Required,
                out var rawRequired)
            ? ParseBoolean(rawRequired)
            : !completed;
        var mode = values.GetValueOrDefault(SetupWizardSettingKeys.Mode);
        if (string.IsNullOrWhiteSpace(mode))
        {
            mode = completed
                ? SetupWizardModes.Production
                : SetupWizardModes.Pending;
        }

        return new SetupWizardState(
            IsRequired: !completed && required,
            IsCompleted: completed,
            Mode: mode,
            DemoSeeded: ParseBoolean(values.GetValueOrDefault(
                SetupWizardSettingKeys.DemoSeeded)));
    }

    public async Task<bool> IsSetupRequiredAsync(
        CancellationToken cancellationToken = default) =>
        (await GetStateAsync(cancellationToken)).IsRequired;

    public async Task<SetupWizardResult> CompleteAsync(
        string mode,
        Guid? actorUserId = null,
        CancellationToken cancellationToken = default)
    {
        if (!SetupWizardModes.IsSupported(mode))
        {
            return SetupWizardResult.Failed(
                "Pilih mode setup Production atau Demo.");
        }

        var normalizedMode = SetupWizardModes.Normalize(mode);
        var state = await GetStateAsync(cancellationToken);
        if (state.IsCompleted)
        {
            return SetupWizardResult.Success();
        }

        var administratorRole = await roleManager.FindByNameAsync(
            "Administrator");
        if (administratorRole is null)
        {
            return SetupWizardResult.Failed(
                "Role Administrator belum tersedia. Jalankan bootstrap database terlebih dahulu.");
        }

        var administrator = await userManager.FindByEmailAsync(
                SeedData.BuiltinAdminEmail) ??
            await db.Users.FirstOrDefaultAsync(
                x => x.IsBuiltinAdmin && !x.IsDeleted,
                cancellationToken);
        if (administrator is null)
        {
            return SetupWizardResult.Failed(
                "Built-in Administrator belum tersedia. Jalankan bootstrap database terlebih dahulu.");
        }

        var company = await db.Companies
            .FirstOrDefaultAsync(x => !x.IsDeleted, cancellationToken);
        if (company is null)
        {
            return SetupWizardResult.Failed(
                "Company default belum tersedia. Jalankan bootstrap database terlebih dahulu.");
        }

        if (normalizedMode == SetupWizardModes.Demo)
        {
            await DemoDataSeeder.SeedAsync(
                db,
                roleManager,
                userManager,
                company,
                administrator,
                bankAccountProtector,
                webhookSecretProtector,
                services);
            await ConfigurationSeedData.EnsureAsync(
                db,
                administratorRole.Id);
            await DemoDataSeeder.SeedFormConfigurationsAsync(
                db,
                administrator);
        }

        await ConfigurationSeedData.EnsureAsync(
            db,
            administratorRole.Id);
        await MarkSetupCompletedAsync(
            db,
            normalizedMode,
            actorUserId ?? administrator.Id,
            normalizedMode == SetupWizardModes.Demo,
            cancellationToken);

        var actor = actorUserId.HasValue
            ? await userManager.FindByIdAsync(actorUserId.Value.ToString())
            : administrator;
        db.AuditLogs.Add(new AuditLog
        {
            ActorUserId = actorUserId ?? administrator.Id,
            ActorName = actor?.FullName ?? administrator.FullName,
            Action = "SETUP_COMPLETE",
            Resource = "SYSTEM",
            Summary = normalizedMode == SetupWizardModes.Demo
                ? "Setup awal selesai dengan dataset demo otomatis."
                : "Setup awal selesai tanpa dataset demo."
        });
        await db.SaveChangesAsync(cancellationToken);
        if (normalizedMode == SetupWizardModes.Demo)
            await DemoReleaseSeedData.EnsureAsync(db, cancellationToken);
        return SetupWizardResult.Success();
    }

    public static async Task MarkSetupRequiredAsync(
        ApplicationDbContext db,
        Guid updatedBy,
        CancellationToken cancellationToken = default)
    {
        await UpsertSettingAsync(
            db,
            SetupWizardSettingKeys.Required,
            "Setup wajib diselesaikan",
            "Boolean",
            "true",
            "Menandai database baru yang masih menunggu keputusan mode setup.",
            updatedBy,
            cancellationToken);
        await UpsertSettingAsync(
            db,
            SetupWizardSettingKeys.Completed,
            "Setup selesai",
            "Boolean",
            "false",
            "Setup awal belum diselesaikan.",
            updatedBy,
            cancellationToken);
        await UpsertSettingAsync(
            db,
            SetupWizardSettingKeys.Mode,
            "Mode setup",
            "Select",
            SetupWizardModes.Pending,
            "Mode setup awal: Production atau Demo.",
            updatedBy,
            cancellationToken);
        await UpsertSettingAsync(
            db,
            SetupWizardSettingKeys.DemoSeeded,
            "Demo data sudah dibuat",
            "Boolean",
            "false",
            "Menandai apakah demo data pernah dibuat oleh setup wizard.",
            updatedBy,
            cancellationToken);
    }

    public static async Task MarkSetupCompletedAsync(
        ApplicationDbContext db,
        string mode,
        Guid updatedBy,
        bool demoSeeded,
        CancellationToken cancellationToken = default)
    {
        var normalizedMode = SetupWizardModes.IsSupported(mode)
            ? SetupWizardModes.Normalize(mode)
            : SetupWizardModes.Production;
        await UpsertSettingAsync(
            db,
            SetupWizardSettingKeys.Required,
            "Setup wajib diselesaikan",
            "Boolean",
            "false",
            "Menandai database baru yang masih menunggu keputusan mode setup.",
            updatedBy,
            cancellationToken);
        await UpsertSettingAsync(
            db,
            SetupWizardSettingKeys.Completed,
            "Setup selesai",
            "Boolean",
            "true",
            "Setup awal sudah diselesaikan.",
            updatedBy,
            cancellationToken);
        await UpsertSettingAsync(
            db,
            SetupWizardSettingKeys.Mode,
            "Mode setup",
            "Select",
            normalizedMode,
            "Mode setup awal: Production atau Demo.",
            updatedBy,
            cancellationToken);
        await UpsertSettingAsync(
            db,
            SetupWizardSettingKeys.DemoSeeded,
            "Demo data sudah dibuat",
            "Boolean",
            demoSeeded ? "true" : "false",
            "Menandai apakah demo data pernah dibuat oleh setup wizard.",
            updatedBy,
            cancellationToken);
        await UpsertSettingAsync(
            db,
            SetupWizardSettingKeys.CompletedAt,
            "Waktu setup selesai",
            "DateTime",
            DateTime.UtcNow.ToString("O"),
            "Timestamp UTC ketika setup awal diselesaikan.",
            updatedBy,
            cancellationToken);
    }

    private static async Task UpsertSettingAsync(
        ApplicationDbContext db,
        string key,
        string label,
        string dataType,
        string value,
        string description,
        Guid updatedBy,
        CancellationToken cancellationToken)
    {
        var setting = await db.SystemSettings.SingleOrDefaultAsync(
            x => x.SettingKey == key,
            cancellationToken);
        if (setting is null)
        {
            db.SystemSettings.Add(new SystemSetting
            {
                Module = ModuleName,
                SettingKey = key,
                Label = label,
                DataType = dataType,
                Scope = "System",
                Value = value,
                Description = description,
                IsSystem = true,
                IsCritical = true,
                UpdatedBy = updatedBy
            });
            return;
        }

        setting.Module = ModuleName;
        setting.Label = label;
        setting.DataType = dataType;
        setting.Scope = "System";
        setting.Value = value;
        setting.Description = description;
        setting.IsSystem = true;
        setting.IsCritical = true;
        setting.UpdatedAt = DateTime.UtcNow;
        setting.UpdatedBy = updatedBy;
        setting.Version++;
    }

    private static bool ParseBoolean(string? value) =>
        bool.TryParse(value, out var parsed) && parsed;
}
