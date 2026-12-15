using System.Globalization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.MasterData;
using SOPAPPLICATION.Security;
using SOPDB.Persistence;
using SOPDB.Security;

namespace SOP.Pages.Distribution;

[Authorize]
public sealed class ProfileModel(ApplicationDbContext db, IPermissionChecker permissions, IFieldAccessService fields, IDistributionMasterService service) : PageModel
{
    [BindProperty(SupportsGet = true)] public string Type { get; set; } = "business-partner";
    [BindProperty(SupportsGet = true)] public Guid Id { get; set; }
    [BindProperty] public long Version { get; set; }
    [BindProperty] public Dictionary<string, string?> Values { get; set; } = [];
    public string Title { get; private set; } = "";
    public string Resource => Type == "product" ? PermissionResources.Product : Type == "sales-invoice" ? PermissionResources.SalesInvoice : PermissionResources.BusinessPartner;
    public string ReturnPage => Type == "sales-invoice" ? "/SalesInvoices/Overview" : "/MasterData/Overview";
    public FieldAccessPolicy Policy { get; private set; } = new(new Dictionary<string, FieldAccessRule>());
    public IReadOnlyList<DistributionField> Specs => DistributionFields.For(Type);
    public Dictionary<string, List<Option>> Options { get; } = [];
    public bool CanEdit { get; private set; }
    public string? Message { get; private set; }

    public async Task<IActionResult> OnGetAsync()
    {
        if (Type is "product" or "business-partner")
            return RedirectToPage("/MasterData/Overview", new { type = Type, id = Id });
        return await LoadAsync() ? Page() : NotFound();
    }
    public async Task<IActionResult> OnPostAsync()
    {
        if (!await permissions.HasPermissionAsync(User, Resource, PermissionActions.Edit)) return Forbid();
        if (!ModelState.IsValid) { await LoadAsync(preservePosted: true); return Page(); }
        var result = await service.UpdateProfileAsync(Type, Id, Version, Values, User);
        if (!result.Succeeded) ModelState.AddModelError("", SOP.Localization.UiText.Messages(result.Errors ?? []));
        else
        {
            if (Type is "product" or "business-partner") return RedirectToPage("/MasterData/Overview", new { type = Type, id = Id });
            Message = "Profil tersimpan."; ModelState.Clear();
        }
        if (!await LoadAsync(preservePosted: !result.Succeeded)) return NotFound();
        return Page();
    }
    private async Task<bool> LoadAsync(bool preservePosted = false)
    {
        if (Type is not "product" and not "business-partner" and not "sales-invoice" || !await permissions.HasPermissionAsync(User, Resource, PermissionActions.View)) return false;
        object? item = Type switch { "product" => await db.Products.AsNoTracking().SingleOrDefaultAsync(x => x.Id == Id), "sales-invoice" => await db.SalesInvoices.AsNoTracking().SingleOrDefaultAsync(x => x.Id == Id), _ => await db.BusinessPartners.AsNoTracking().SingleOrDefaultAsync(x => x.Id == Id) };
        if (item is null) return false;
        Title = (item.GetType().GetProperty("Name") ?? item.GetType().GetProperty("Number"))!.GetValue(item)!.ToString()!;
        Version = (long)item.GetType().GetProperty("Version")!.GetValue(item)!;
        CanEdit = await permissions.HasPermissionAsync(User, Resource, PermissionActions.Edit);
        if (item is SOPMODEL.Entities.Sales.SalesInvoice invoice && invoice.Status != "Draft") CanEdit = false;
        Policy = await fields.GetPolicyAsync(User, Resource, auditUnmasked: true, contextEntityId: Id.ToString());
        foreach (var spec in Specs)
        {
            var raw = item.GetType().GetProperty(spec.Name)!.GetValue(item);
            if (!(preservePosted && CanEdit && Policy.CanEdit(spec.Key) && (!spec.Sensitive || Policy.Rules[spec.Key].CanViewUnmasked) && Values.ContainsKey(spec.Name)))
                Values[spec.Name] = Policy.Protect(spec.Key, raw is DateOnly date ? date.ToString("yyyy-MM-dd") : Convert.ToString(raw, CultureInfo.InvariantCulture));
            if (spec.ReferenceKind is null) continue;
            Options[spec.Name] = spec.ReferenceKind switch
            {
                "Branch" => await db.Branches.AsNoTracking().Where(x => x.IsActive).OrderBy(x => x.Code).Select(x => new Option(x.Id, x.Code + " · " + x.Name)).ToListAsync(),
                "Currency" => await db.Currencies.AsNoTracking().Where(x => x.IsActive && !x.IsDeleted).OrderBy(x => x.Code).Select(x => new Option(x.Id, x.CurrencyCode + " · " + x.Name)).ToListAsync(),
                "PaymentTerm" => await db.PaymentTerms.AsNoTracking().Where(x => x.IsActive && !x.IsDeleted).OrderBy(x => x.Code).Select(x => new Option(x.Id, x.Code + " · " + x.Name)).ToListAsync(),
                _ => await db.DistributionReferences.AsNoTracking().Where(x => x.Kind == spec.ReferenceKind && x.IsActive).OrderBy(x => x.Code).Select(x => new Option(x.Id, x.Code + " · " + x.Name)).ToListAsync()
            };
        }
        return true;
    }
    public sealed record Option(Guid Id, string Label);
}
