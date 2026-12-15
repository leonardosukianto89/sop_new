using System.Globalization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.MasterData;
using SOPDB.MasterData;
using SOPDB.Security;
using SOPDB.Services;

namespace SOP.Pages.MasterData;

public sealed partial class OverviewModel
{
    [BindProperty] public long ProfileVersion { get; set; }
    [BindProperty] public Dictionary<string, string?> ProfileValues { get; set; } = [];
    [TempData] public string? ProfileMessage { get; set; }
    [TempData] public bool ProfileError { get; set; }
    public IReadOnlyList<ProfileField> ProfileFields { get; private set; } = [];

    public async Task<IActionResult> OnPostProfileAsync(Guid id)
    {
        if (Type is not ("product" or "business-partner")) return BadRequest();
        var resource = Type == "product" ? PermissionResources.Product : PermissionResources.BusinessPartner;
        if (!await permissionChecker.HasPermissionAsync(User, resource, PermissionActions.Edit)) return Forbid();
        if (ProfileVersion <= 0 || !ModelState.IsValid) return BadRequest();
        var access = fieldAccessService ?? new FieldAccessService(db);
        var service = distributionService ?? new DistributionMasterService(db, permissionChecker, access, new AuditService(db));
        var result = await service.UpdateProfileAsync(Type, id, ProfileVersion, ProfileValues, User);
        ProfileError = !result.Succeeded;
        ProfileMessage = result.Succeeded ? "Data berhasil disimpan." : SOP.Localization.UiText.Messages(result.Errors ?? []);
        return RedirectToPage("/MasterData/Overview", null, new { id, type = Type }, "overview");
    }

    private async Task LoadProfileAsync(Guid id)
    {
        object? item = Type == "product"
            ? await db.Products.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id)
            : await db.BusinessPartners.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id);
        if (item is null) return;
        ProfileVersion = (long)item.GetType().GetProperty("Version")!.GetValue(item)!;
        var access = fieldAccessService ?? new FieldAccessService(db);
        var policy = await access.GetPolicyAsync(User, Resource, contextEntityId: id.ToString());
        var canEdit = await permissionChecker.HasPermissionAsync(User, Resource, PermissionActions.Edit);
        var rows = new List<ProfileField>();
        foreach (var spec in DistributionFields.For(Type).Where(x => policy.IsFormVisible(x.Key)))
        {
            var raw = item.GetType().GetProperty(spec.Name)!.GetValue(item);
            var value = raw is DateOnly date ? date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
                : Convert.ToString(raw, CultureInfo.InvariantCulture);
            var rule = policy.Rules[spec.Key];
            var masked = (spec.Sensitive || rule.IsSensitive) && !rule.CanViewUnmasked;
            var editable = canEdit && policy.CanEdit(spec.Key) && !masked;
            var options = new List<ProfileOption>();
            if (spec.ReferenceKind is not null && !masked)
            {
                var selected = raw as Guid?;
                options = spec.ReferenceKind switch
                {
                    "Branch" => await db.Branches.AsNoTracking().Where(x => x.IsActive || x.Id == selected).OrderBy(x => x.Code)
                        .Select(x => new ProfileOption(x.Id, x.Code + " · " + x.Name)).ToListAsync(),
                    "Currency" => await db.Currencies.AsNoTracking().Where(x => x.IsActive && !x.IsDeleted || x.Id == selected).OrderBy(x => x.Code)
                        .Select(x => new ProfileOption(x.Id, x.CurrencyCode + " · " + x.Name)).ToListAsync(),
                    "PaymentTerm" => await db.PaymentTerms.AsNoTracking().Where(x => x.IsActive && !x.IsDeleted || x.Id == selected).OrderBy(x => x.Code)
                        .Select(x => new ProfileOption(x.Id, x.Code + " · " + x.Name)).ToListAsync(),
                    _ => await db.DistributionReferences.AsNoTracking().Where(x => x.Kind == spec.ReferenceKind && (x.IsActive || x.Id == selected)).OrderBy(x => x.Code)
                        .Select(x => new ProfileOption(x.Id, x.Code + " · " + x.Name)).ToListAsync()
                };
            }
            var display = masked ? "••••" : spec.ReferenceKind is not null
                ? options.FirstOrDefault(x => x.Id.ToString() == value)?.Label ?? "—"
                : spec.Type == "checkbox" ? string.Equals(value, "true", StringComparison.OrdinalIgnoreCase) ? "Ya" : "Tidak" : value;
            rows.Add(new(spec, masked ? null : value, display, editable, options));
        }
        ProfileFields = rows;
    }

    public sealed record ProfileOption(Guid Id, string Label);
    public sealed record ProfileField(DistributionField Spec, string? Value, string? Display, bool Editable, IReadOnlyList<ProfileOption> Options);
}
