using System.ComponentModel.DataAnnotations;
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
public sealed class CreateModel(
    ApplicationDbContext db,
    IPermissionChecker permissionChecker,
    AuditService audit) : PageModel
{
    [BindProperty] public InputModel Input { get; set; } = new();

    public sealed class InputModel
    {
        [Required(ErrorMessage = "Modul wajib diisi.")] [MaxLength(50)] public string Module { get; set; } = string.Empty;
        [Required(ErrorMessage = "Setting key wajib diisi.")] [RegularExpression("^[a-z0-9_]+$", ErrorMessage = "Gunakan huruf kecil, angka, dan underscore.")] [MaxLength(90)] public string SettingKey { get; set; } = string.Empty;
        [Required(ErrorMessage = "Label wajib diisi.")] [MaxLength(150)] public string Label { get; set; } = string.Empty;
        [MaxLength(500)] public string? Description { get; set; }
        public string DataType { get; set; } = "Text";
        public string Scope { get; set; } = "Company";
        [Required(ErrorMessage = "Nilai awal wajib diisi.")] public string Value { get; set; } = string.Empty;
        public bool IsCritical { get; set; }
    }

    public async Task<IActionResult> OnGetAsync()
        => await permissionChecker.HasPermissionAsync(User, PermissionResources.Setting, PermissionActions.Create) ? Page() : Forbid();

    public async Task<IActionResult> OnPostAsync()
    {
        if (!await permissionChecker.HasPermissionAsync(User, PermissionResources.Setting, PermissionActions.Create)) return Forbid();
        if (!SettingValueRules.Validate(Input.DataType, Input.Value, out var valueError))
            ModelState.AddModelError("Input.Value", valueError!);
        if (!new[] { "Company", "Branch", "Warehouse", "User" }.Contains(Input.Scope))
            ModelState.AddModelError("Input.Scope", "Scope setting tidak valid.");
        var fullKey = $"custom.{Input.SettingKey.Trim()}";
        if (await db.SystemSettings.AnyAsync(x => x.SettingKey == fullKey)) ModelState.AddModelError("Input.SettingKey", "Setting key sudah digunakan.");
        if (!ModelState.IsValid) return Page();

        var setting = new SystemSetting
        {
            Module = Input.Module.Trim(), SettingKey = fullKey, Label = Input.Label.Trim(),
            Description = Input.Description?.Trim(), DataType = Input.DataType, Scope = Input.Scope,
            Value = Input.Value.Trim(), IsCritical = Input.IsCritical, IsSystem = false,
            UpdatedBy = Guid.TryParse(User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value, out var id) ? id : null
        };
        db.SystemSettings.Add(setting);
        await db.SaveChangesAsync();
        await audit.WriteAsync(User, "CREATE", PermissionResources.Setting, setting.Id.ToString(), $"membuat custom setting {setting.SettingKey}.");
        TempData["Success"] = "Custom setting berhasil dibuat.";
        return RedirectToPage("/Settings/Index", new { module = setting.Module });
    }
}
