using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.MasterData;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPMODEL.Entities.MasterData;

namespace SOP.Pages.BusinessPartnerGroups;

[Authorize]
public sealed class AssignPartnerModel(
    ApplicationDbContext db,
    IBusinessPartnerGroupService service,
    IPermissionChecker permissionChecker) : PageModel
{
    [BindProperty(SupportsGet = true)] public string? ParentType { get; set; }
    [BindProperty(SupportsGet = true)] public Guid? ParentId { get; set; }
    [BindProperty(SupportsGet = true)] public string? Kind { get; set; }
    [BindProperty] public AssignmentInput Input { get; set; } = new();
    public IReadOnlyList<OptionItem> Partners { get; private set; } = [];
    public IReadOnlyList<OptionItem> CustomerGroups { get; private set; } = [];
    public IReadOnlyList<OptionItem> SupplierGroups { get; private set; } = [];
    public string Heading { get; private set; } = "Atur Business Partner Group";
    public string? FixedGroupLabel { get; private set; }
    public string? FixedPartnerLabel { get; private set; }

    public async Task<IActionResult> OnGetAsync()
    {
        if (!await CanAssignAsync()) return Forbid();
        ParentType = ParentType?.Trim().ToLowerInvariant();
        if (ParentType == "business-partner")
        {
            var partner = await db.BusinessPartners.AsNoTracking()
                .SingleOrDefaultAsync(x =>
                    x.Id == ParentId &&
                    x.IsActive);
            if (partner is null) return NotFound();
            Heading = SOP.Localization.UiText.Get("Configure Group {0}", partner.Code);
            FixedPartnerLabel = $"{partner.Code} · {partner.Name} · {partner.PartnerType}";
            Input = new AssignmentInput
            {
                BusinessPartnerId = partner.Id,
                ExpectedPartnerVersion = partner.Version,
                CustomerGroupId = partner.CustomerGroupId,
                SupplierGroupId = partner.SupplierGroupId,
                ReturnType = "business-partner",
                ReturnId = partner.Id
            };
            await LoadOptionsAsync(partner.PartnerType);
            return Page();
        }

        if (ParentType == "business-partner-group")
        {
            var group = await db.BusinessPartnerGroups.AsNoTracking()
                .SingleOrDefaultAsync(x =>
                    x.Id == ParentId &&
                    x.IsActive &&
                    !x.IsDeleted);
            if (group is null) return NotFound();
            Heading = SOP.Localization.UiText.Get("Add Partner to {0}", group.Code);
            FixedGroupLabel = $"{group.Code} · {group.Name} · {group.GroupKind}";
            Input = new AssignmentInput
            {
                FixedGroupId = group.Id,
                FixedGroupKind = group.GroupKind,
                ReturnType = "business-partner-group",
                ReturnId = group.Id
            };
            await LoadOptionsAsync(group.GroupKind);
            return Page();
        }

        return NotFound();
    }

    public async Task<IActionResult> OnPostAsync(
        CancellationToken cancellationToken)
    {
        if (!await CanAssignAsync()) return Forbid();
        if (!Input.BusinessPartnerId.HasValue)
        {
            ModelState.AddModelError(
                string.Empty,
                "Business Partner wajib dipilih.");
        }
        var partner = Input.BusinessPartnerId.HasValue
            ? await db.BusinessPartners.AsNoTracking()
                .SingleOrDefaultAsync(x =>
                    x.Id == Input.BusinessPartnerId.Value &&
                    x.IsActive,
                    cancellationToken)
            : null;
        if (partner is null)
        {
            ModelState.AddModelError(
                string.Empty,
                "Business Partner tidak ditemukan.");
        }
        if (!ModelState.IsValid)
        {
            await LoadOptionsAsync(Input.FixedGroupKind ?? partner?.PartnerType);
            return Page();
        }

        Guid? customerGroupId;
        Guid? supplierGroupId;
        if (Input.FixedGroupId.HasValue)
        {
            customerGroupId =
                Input.FixedGroupKind == BusinessPartnerGroupKinds.Customer
                    ? Input.FixedGroupId
                    : partner!.CustomerGroupId;
            supplierGroupId =
                Input.FixedGroupKind == BusinessPartnerGroupKinds.Supplier
                    ? Input.FixedGroupId
                    : partner!.SupplierGroupId;
        }
        else
        {
            customerGroupId = Input.CustomerGroupId;
            supplierGroupId = Input.SupplierGroupId;
        }

        var expectedVersion = Input.ExpectedPartnerVersion > 0
            ? Input.ExpectedPartnerVersion
            : partner!.Version;
        var result = await service.AssignToPartnerAsync(
            User,
            new AssignBusinessPartnerGroupCommand(
                partner!.Id,
                expectedVersion,
                customerGroupId,
                supplierGroupId),
            cancellationToken);
        if (!result.Succeeded)
        {
            ModelState.AddModelError(
                string.Empty,
                result.Error ?? "Assignment group gagal disimpan.");
            await LoadOptionsAsync(Input.FixedGroupKind ?? partner.PartnerType);
            return Page();
        }

        TempData["Success"] =
            $"Group assignment {partner.Code} berhasil diperbarui.";
        if (Input.ReturnType == "business-partner-group" &&
            Input.ReturnId.HasValue)
        {
            return RedirectToPage(
                "/MasterData/Overview",
                null,
                new
                {
                    type = "business-partner-group",
                    id = Input.ReturnId.Value
                },
                "relation-business-partner");
        }

        return RedirectToPage(
            "/MasterData/Overview",
            null,
            new
            {
                type = "business-partner",
                id = partner.Id
            },
            "relation-group-assignment");
    }

    private async Task LoadOptionsAsync(string? partnerOrGroupKind)
    {
        var normalized = partnerOrGroupKind?.Trim();
        var needsCustomers = normalized is null or "" or "Customer" or "Both";
        var needsSuppliers = normalized is null or "" or "Supplier" or "Both";
        Partners = await db.BusinessPartners.AsNoTracking()
            .Where(x =>
                x.IsActive &&
                (normalized == BusinessPartnerGroupKinds.Customer
                    ? x.PartnerType == "Customer" || x.PartnerType == "Both"
                    : normalized == BusinessPartnerGroupKinds.Supplier
                        ? x.PartnerType == "Supplier" || x.PartnerType == "Both"
                        : true))
            .OrderBy(x => x.Code)
            .Select(x => new OptionItem(x.Id, x.Code, $"{x.Name} · {x.PartnerType}"))
            .ToListAsync();
        CustomerGroups = needsCustomers
            ? await db.BusinessPartnerGroups.AsNoTracking()
                .Where(x =>
                    x.GroupKind == BusinessPartnerGroupKinds.Customer &&
                    x.IsActive &&
                    !x.IsDeleted)
                .OrderBy(x => x.Code)
                .Select(x => new OptionItem(x.Id, x.Code, x.Name))
                .ToListAsync()
            : [];
        SupplierGroups = needsSuppliers
            ? await db.BusinessPartnerGroups.AsNoTracking()
                .Where(x =>
                    x.GroupKind == BusinessPartnerGroupKinds.Supplier &&
                    x.IsActive &&
                    !x.IsDeleted)
                .OrderBy(x => x.Code)
                .Select(x => new OptionItem(x.Id, x.Code, x.Name))
                .ToListAsync()
            : [];
    }

    private async Task<bool> CanAssignAsync() =>
        await permissionChecker.HasPermissionAsync(
            User,
            PermissionResources.BusinessPartnerGroup,
            PermissionActions.Edit) &&
        await permissionChecker.HasPermissionAsync(
            User,
            PermissionResources.BusinessPartner,
            PermissionActions.Edit);

    public sealed class AssignmentInput
    {
        public Guid? BusinessPartnerId { get; set; }
        public long ExpectedPartnerVersion { get; set; }
        public Guid? CustomerGroupId { get; set; }
        public Guid? SupplierGroupId { get; set; }
        public Guid? FixedGroupId { get; set; }

        [MaxLength(20)]
        public string? FixedGroupKind { get; set; }

        [MaxLength(50)]
        public string? ReturnType { get; set; }

        public Guid? ReturnId { get; set; }
    }

    public sealed record OptionItem(Guid Id, string Code, string Name);
}
