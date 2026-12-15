using System.Globalization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;
using SOPMODEL.Entities;

namespace SOP.Pages.Settings;

[Authorize(Policy = PermissionPolicies.SettingView)]
public sealed class IndexModel(
    ApplicationDbContext db,
    IPermissionChecker permissionChecker,
    AuditService audit,
    WorkspaceSelectionService workspace,
    TransactionNumberService numbers) : PageModel
{
    [BindProperty(SupportsGet = true)] public string? Module { get; set; }
    [BindProperty] public List<Guid> SelectedIds { get; set; } = [];
    public IReadOnlyList<SystemSetting> Settings { get; private set; } = [];
    public IReadOnlyList<CodeSequence> CodeSequences { get; private set; } = [];
    public IReadOnlyList<TransactionSequence> TransactionSequences { get; private set; } = [];
    public string? LeadNumberPreview { get; private set; }
    public IReadOnlyList<ModuleItem> Modules { get; private set; } = [];
    public string CompanyName { get; private set; } = "-";
    public string Timezone { get; private set; } = "-";
    public string Language { get; private set; } = "-";
    public int TotalCount { get; private set; }
    public int CriticalCount { get; private set; }

    public async Task OnGetAsync() => await LoadAsync();

    public async Task<IActionResult> OnPostUpdateAsync(Guid id, string? value, long baseVersion = 0)
    {
        if (!await permissionChecker.HasPermissionAsync(User, PermissionResources.Setting, PermissionActions.Edit)) return Forbid();
        var setting = await db.SystemSettings.SingleOrDefaultAsync(x => x.Id == id && x.CustomData != SoftDeletedMarker);
        if (setting is null) return NotFound();
        if (baseVersion <= 0 || setting.Version != baseVersion)
        {
            TempData["Error"] = "VERSION_CONFLICT: Setting sudah berubah. Muat ulang halaman.";
            return RedirectToPage(new { module = Module });
        }
        if (!ValidateValue(setting.DataType, value, out var error))
        {
            TempData["Error"] = error;
            return RedirectToPage(new { module = Module });
        }
        if (setting.SettingKey == SOPDB.Attachments.AttachmentPolicyOptions.MaximumFileMbKey &&
            !SOPDB.Attachments.AttachmentPolicyOptions.ValidMaximumFileMb(value))
        {
            TempData["Error"] = "Ukuran maksimum per attachment harus antara 1 dan 25 MB.";
            return RedirectToPage(new { module = Module });
        }
        if (setting.SettingKey == SOPDB.Presence.PresenceService.RadiusKey &&
            !SOPDB.Presence.PresenceService.ValidRadius(value))
        {
            TempData["Error"] = "Radius absensi harus bilangan bulat positif.";
            return RedirectToPage(new { module = Module });
        }
        if (setting.SettingKey == UiPreferenceService.ListPageSizeKey &&
            (!int.TryParse(value, out var pageSize) ||
             pageSize < UiPreferenceService.MinimumListPageSize ||
             pageSize > UiPreferenceService.MaximumListPageSize))
        {
            TempData["Error"] =
                $"Jumlah baris per halaman harus antara {UiPreferenceService.MinimumListPageSize} dan {UiPreferenceService.MaximumListPageSize}.";
            return RedirectToPage(new { module = Module });
        }

        setting.Version++;
        setting.Value = value?.Trim();
        setting.UpdatedAt = DateTime.UtcNow;
        setting.UpdatedBy = Guid.TryParse(User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value, out var actorId) ? actorId : null;
        await db.SaveChangesAsync();
        await audit.WriteAsync(User, "UPDATE", PermissionResources.Setting, setting.Id.ToString(), $"memperbarui {setting.SettingKey}.");
        TempData["Success"] = $"Setting “{setting.Label}” berhasil diperbarui.";
        return RedirectToPage(new { module = Module });
    }

    public async Task<IActionResult> OnPostDeleteAsync(Guid id)
    {
        if (!await permissionChecker.HasPermissionAsync(
                User,
                PermissionResources.Setting,
                PermissionActions.Delete))
        {
            return Forbid();
        }
        var setting = await db.SystemSettings.SingleOrDefaultAsync(
            x => x.Id == id && x.CustomData != SoftDeletedMarker);
        if (setting is null) return NotFound();
        if (setting.IsSystem)
        {
            TempData["Error"] = "Setting bawaan sistem dilindungi dan tidak dapat dihapus.";
            return RedirectToPage(new { module = Module });
        }
        SoftDelete(setting);
        await db.SaveChangesAsync();
        await audit.WriteAsync(
            User,
            "DELETE",
            PermissionResources.Setting,
            setting.Id.ToString(),
            $"menghapus custom setting {setting.SettingKey} secara soft delete.");
        TempData["Success"] = "Custom setting berhasil dihapus secara soft delete.";
        return RedirectToPage(new { module = Module });
    }

    public async Task<IActionResult> OnPostBulkDeleteAsync()
    {
        if (!await permissionChecker.HasPermissionAsync(
                User,
                PermissionResources.Setting,
                PermissionActions.Delete))
        {
            return Forbid();
        }
        var selectedIds = SelectedIds.Where(x => x != Guid.Empty).Distinct().Take(201).ToList();
        if (selectedIds.Count == 0 || selectedIds.Count > 200)
        {
            TempData["Error"] = selectedIds.Count == 0
                ? "Pilih minimal satu custom setting untuk dihapus."
                : "Maksimal 200 custom setting dapat dihapus sekaligus.";
            return RedirectToPage(new { module = Module });
        }
        var settings = await db.SystemSettings
            .Where(x => selectedIds.Contains(x.Id) && !x.IsSystem && x.CustomData != SoftDeletedMarker)
            .ToListAsync();
        foreach (var setting in settings) SoftDelete(setting);
        await db.SaveChangesAsync();
        foreach (var setting in settings)
        {
            await audit.WriteAsync(
                User,
                "DELETE",
                PermissionResources.Setting,
                setting.Id.ToString(),
                $"menghapus custom setting {setting.SettingKey} melalui multiple soft delete.");
        }
        TempData["Success"] = $"{settings.Count} custom setting berhasil dihapus secara soft delete.";
        var skipped = selectedIds.Count - settings.Count;
        if (skipped > 0)
            TempData["Error"] = $"{skipped} setting dilewati karena merupakan setting sistem atau sudah dihapus.";
        return RedirectToPage(new { module = Module });
    }

    public string GetModuleDescription(string module) => module switch
    {
        "General" => "Bahasa, zona waktu, dan format umum perusahaan.",
        "Security" => "Kebijakan password dan perlindungan akses akun.",
        "Audit" => "Retensi dan pencatatan jejak aktivitas sistem.",
        "Session" => "Aturan sesi autentikasi per user.",
        "Tampilan" => "Preferensi daftar, paging, dan kepadatan tampilan aplikasi.",
        "Penomoran" => "Prefix dan panjang digit untuk kode master serta nomor transaksi.",
        _ => "Custom setting untuk kebutuhan internal perusahaan."
    };

    private async Task LoadAsync()
    {
        var query = db.SystemSettings.AsNoTracking()
            .Where(x => x.CustomData != SoftDeletedMarker);
        TotalCount = await query.CountAsync();
        CriticalCount = await query.CountAsync(x => x.IsCritical);
        var modules = await query.GroupBy(x => x.Module).OrderBy(x => x.Key)
            .Select(x => new { Name = x.Key, Count = x.Count() }).ToListAsync();
        Modules = modules.Select(x => new ModuleItem(x.Name, x.Count, Icon(x.Name))).ToList();
        if (!string.IsNullOrWhiteSpace(Module) && Module != "Penomoran")
            query = query.Where(x => x.Module == Module);
        if (Module == "Penomoran") query = query.Where(_ => false);
        Settings = await query.OrderBy(x => x.Module).ThenBy(x => x.Label).ToListAsync();
        CodeSequences = await db.CodeSequences.AsNoTracking()
            .OrderBy(x => x.EntityType).ToListAsync();
        TransactionSequences = await db.TransactionSequences.AsNoTracking()
            .OrderBy(x => x.DocumentType).ToListAsync();
        if (TransactionSequences.SingleOrDefault(x => x.DocumentType == "LEAD") is { } lead)
            LeadNumberPreview = await numbers.PeekAsync(lead.DocumentType, lead.Prefix, lead.NumericLength);
        var options = await workspace.OptionsAsync(User, HttpContext.RequestAborted);
        var companyId = options.CompanyId.HasValue && options.Companies.Any(x => x.Id == options.CompanyId)
            ? options.CompanyId : options.Companies.Count == 1 ? options.Companies[0].Id : (Guid?)null;
        var company = companyId.HasValue
            ? await db.Companies.AsNoTracking().Where(x => !x.IsDeleted && x.Id == companyId)
                .Select(x => new { x.DisplayName, x.Timezone, x.DefaultLanguage }).SingleOrDefaultAsync()
            : null;
        CompanyName = company?.DisplayName ?? SOP.Localization.UiText.Get(
            options.Companies.Count == 0 ? "No available company" : "All permitted companies");
        Timezone = company?.Timezone ?? "—";
        Language = company?.DefaultLanguage ?? "—";
    }

    private static bool ValidateValue(string dataType, string? value, out string? error) => SettingValueRules.Validate(dataType, value, out error);

    private static string Icon(string module) => module switch { "General" => "▦", "Security" => "◇", "Audit" => "≡", "Session" => "◷", _ => "⚙" };
    private void SoftDelete(SystemSetting setting)
    {
        setting.CustomData = SoftDeletedMarker;
        setting.UpdatedAt = DateTime.UtcNow;
        setting.UpdatedBy = Guid.TryParse(
            User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value,
            out var actorId)
            ? actorId
            : null;
        setting.Version++;
    }

    private const string SoftDeletedMarker = "{\"isDeleted\":true}";

    public sealed record ModuleItem(string Name, int Count, string Icon);
}
