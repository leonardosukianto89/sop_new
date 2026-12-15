using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;
using SOPMODEL.Entities.MasterData;
using SOPAPPLICATION.MasterData;
using SOPDB.Configuration;

namespace SOP.Pages.MasterData;

[Authorize]
public sealed class CreateBusinessPartnerModel(
    IPermissionChecker permissionChecker,
    MasterCodeService codeService,
    IOperationalMasterService service,
    RuntimeFormFields fields) : PageModel
{
    [BindProperty] public BusinessPartnerInput Input { get; set; } = new();
    [BindProperty] public Guid RequestId { get; set; }
    [BindProperty(Name = "CustomFields")]
    public Dictionary<string, string[]> CustomFields { get; set; } = new();
    public RuntimeFieldPanel FormFields { get; private set; } = new("Create", null, []);

    public async Task<IActionResult> OnGetAsync()
    {
        if (!await CanCreateAsync()) return Forbid();
        RequestId = Guid.NewGuid();
        Input.Code = await codeService.PeekCodeAsync("BUSINESS_PARTNER", "BP", 4);
        await LoadFieldsAsync();
        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        if (!await CanCreateAsync()) return Forbid();
        Input.Code = await codeService.PeekCodeAsync("BUSINESS_PARTNER", "BP", 4);
        await LoadFieldsAsync();
        var custom = await fields.BindAsync(User, PermissionResources.BusinessPartner, CustomFields);
        foreach (var error in custom.Errors) ModelState.AddModelError("", error);
        if (!ModelState.IsValid) return Page();
        var result = await service.CreateBusinessPartnerAsync(new(RequestId, Input.Name, Input.PartnerType,
            Input.TaxId, Input.Phone, Input.Email, Input.Address, Input.IsActive, custom.Json), User);
        if (!result.Succeeded)
        {
            foreach (var error in result.Errors ?? []) ModelState.AddModelError("", error);
            return Page();
        }
        TempData["Success"] = $"Business Partner {result.Code} berhasil ditambahkan.";
        return RedirectToPage("/MasterData/Overview", new { type = "business-partner", id = result.Id });
    }

    private async Task LoadFieldsAsync() => FormFields = await fields.BuildBusinessPartnerAsync(User, "Create",
        new Dictionary<string, string?> { ["code"] = Input.Code, ["name"] = Input.Name, ["partnerType"] = Input.PartnerType,
            ["taxId"] = Input.TaxId, ["phone"] = Input.Phone, ["email"] = Input.Email, ["address"] = Input.Address,
            ["isActive"] = Input.IsActive ? "true" : "false" }, "{}", RequestId, CustomFields);

    private Task<bool> CanCreateAsync()
        => permissionChecker.HasPermissionAsync(
            User, PermissionResources.BusinessPartner, PermissionActions.Create);

    private static string? Clean(string? value)
        => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    public sealed class BusinessPartnerInput
    {
        public string Code { get; set; } = string.Empty;

        [Required(ErrorMessage = "Nama business partner wajib diisi.")]
        [MaxLength(200)]
        public string Name { get; set; } = string.Empty;

        [Required]
        [RegularExpression(
            "^(Customer|Supplier|Both)$",
            ErrorMessage = "Tipe partner tidak valid.")]
        public string PartnerType { get; set; } = "Customer";

        [MaxLength(30)]
        public string? TaxId { get; set; }

        [MaxLength(50)]
        public string? Phone { get; set; }

        [EmailAddress(ErrorMessage = "Format email tidak valid.")]
        [MaxLength(254)]
        public string? Email { get; set; }

        [MaxLength(500)]
        public string? Address { get; set; }
        public bool IsActive { get; set; } = true;
    }
}
