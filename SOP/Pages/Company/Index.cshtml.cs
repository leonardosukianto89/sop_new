using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;

namespace SOP.Pages.Company;

[Authorize(Policy = PermissionPolicies.CompanyView)]
public sealed class IndexModel(
    ApplicationDbContext db,
    IPermissionChecker permissionChecker,
    AuditService audit) : PageModel
{
    [BindProperty]
    public InputModel Input { get; set; } = new();
    [BindProperty(SupportsGet = true)] public Guid? Id { get; set; }

    public int UserCount { get; private set; }
    public DateTime LastUpdated { get; private set; }
    public long Version { get; private set; }
    public IReadOnlyList<CurrencyOption> CurrencyOptions { get; private set; } = [];
    public string LastUpdatedLabel => LastUpdated == default
        ? "-"
        : LastUpdated.ToLocalTime().ToString("dd MMM yyyy, HH:mm");

    public sealed class InputModel
    {
        public Guid Id { get; set; }
        public string Code { get; set; } = string.Empty;
        [MaxLength(100)] public string? ReferenceCode { get; set; }
        [Required(ErrorMessage = "Nama legal wajib diisi.")] [MaxLength(200)] public string LegalName { get; set; } = string.Empty;
        [Required(ErrorMessage = "Nama tampilan wajib diisi.")] [MaxLength(200)] public string DisplayName { get; set; } = string.Empty;
        [MaxLength(30)] public string? TaxId { get; set; }
        [MaxLength(100)] public string? RegistrationNo { get; set; }
        public bool IsPkp { get; set; }
        public bool IsActive { get; set; } = true;
        [MaxLength(100)] public string? PkpNumber { get; set; }
        [MaxLength(50)] public string? BusinessEntityType { get; set; }
        public Guid BaseCurrencyId { get; set; }
        [Required] public string Timezone { get; set; } = "Asia/Jakarta";
        [Required] public string DefaultLanguage { get; set; } = "id-ID";
        [Range(1, 12)] public int FiscalYearStartMonth { get; set; } = 1;
        public string? Address { get; set; }
        [MaxLength(50)] public string? Phone { get; set; }
        [EmailAddress(ErrorMessage = "Format email tidak valid.")] public string? Email { get; set; }
        [Url(ErrorMessage = "Website harus berupa URL lengkap, misalnya https://...")] public string? Website { get; set; }
        [MaxLength(1000)] public string? InternalNote { get; set; }
    }

    public async Task OnGetAsync() => await LoadAsync();

    public async Task<IActionResult> OnPostAsync()
    {
        if (!await permissionChecker.HasPermissionAsync(User, PermissionResources.Company, PermissionActions.Edit))
        {
            return Forbid();
        }

        await LoadCurrencyOptionsAsync();
        if (!CurrencyOptions.Any(x => x.Id == Input.BaseCurrencyId))
        {
            ModelState.AddModelError(
                "Input.BaseCurrencyId",
                "Base Currency harus memilih Currency aktif.");
        }
        if (Input.IsPkp && string.IsNullOrWhiteSpace(Input.PkpNumber))
        {
            ModelState.AddModelError("Input.PkpNumber", "Nomor pengukuhan wajib diisi untuk perusahaan PKP.");
        }

        if (!ModelState.IsValid)
        {
            UserCount = await db.Users.CountAsync(x => !x.IsDeleted);
            return Page();
        }

        var company = await db.Companies.SingleOrDefaultAsync(x => x.Id == Input.Id && !x.IsDeleted);
        if (company is null)
        {
            return NotFound();
        }

        company.ReferenceCode = Input.ReferenceCode?.Trim();
        company.LegalName = Input.LegalName.Trim();
        company.DisplayName = Input.DisplayName.Trim();
        company.TaxId = NormalizeNumber(Input.TaxId);
        company.RegistrationNo = Input.RegistrationNo?.Trim();
        company.IsPkp = Input.IsPkp;
        company.IsActive = Input.IsActive;
        company.PkpNumber = Input.IsPkp ? Input.PkpNumber?.Trim() : null;
        company.BusinessEntityType = Input.BusinessEntityType;
        company.BaseCurrencyId = Input.BaseCurrencyId;
        company.Timezone = Input.Timezone;
        company.DefaultLanguage = Input.DefaultLanguage;
        company.FiscalYearStartMonth = Input.FiscalYearStartMonth;
        company.Address = Input.Address?.Trim();
        company.Phone = Input.Phone?.Trim();
        company.Email = Input.Email?.Trim();
        company.Website = Input.Website?.Trim();
        company.InternalNote = Input.InternalNote?.Trim();
        company.UpdatedAt = DateTime.UtcNow;
        company.UpdatedBy = GetCurrentUserId();

        await db.SaveChangesAsync();
        await audit.WriteAsync(User, "UPDATE", PermissionResources.Company, company.Id.ToString(), $"memperbarui company {company.DisplayName}.");
        TempData["Success"] = "Company berhasil diperbarui.";
        return RedirectToPage(new { id = company.Id });
    }

    private async Task LoadAsync()
    {
        var company = Id.HasValue
            ? await db.Companies.AsNoTracking().SingleAsync(x => x.Id == Id.Value && !x.IsDeleted)
            : await db.Companies.AsNoTracking().OrderBy(x => x.Code).FirstAsync(x => !x.IsDeleted);
        Id = company.Id;
        Input = new InputModel
        {
            Id = company.Id,
            Code = company.Code,
            ReferenceCode = company.ReferenceCode,
            LegalName = company.LegalName,
            DisplayName = company.DisplayName,
            TaxId = company.TaxId,
            RegistrationNo = company.RegistrationNo,
            IsPkp = company.IsPkp,
            IsActive = company.IsActive,
            PkpNumber = company.PkpNumber,
            BusinessEntityType = company.BusinessEntityType,
            BaseCurrencyId = company.BaseCurrencyId,
            Timezone = company.Timezone,
            DefaultLanguage = company.DefaultLanguage,
            FiscalYearStartMonth = company.FiscalYearStartMonth,
            Address = company.Address,
            Phone = company.Phone,
            Email = company.Email,
            Website = company.Website,
            InternalNote = company.InternalNote
        };
        LastUpdated = company.UpdatedAt;
        Version = company.Version;
        UserCount = await db.Users.CountAsync(x => !x.IsDeleted);
        await LoadCurrencyOptionsAsync();
    }

    private async Task LoadCurrencyOptionsAsync()
    {
        CurrencyOptions = await db.Currencies.AsNoTracking()
            .Where(x =>
                x.IsActive &&
                !x.IsDeleted)
            .OrderBy(x => x.CurrencyCode)
            .Select(x => new CurrencyOption(
                x.Id,
                x.CurrencyCode,
                x.Name))
            .ToListAsync();
    }

    private Guid? GetCurrentUserId()
        => Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var value) ? value : null;

    private static string? NormalizeNumber(string? value)
        => string.IsNullOrWhiteSpace(value) ? null : new string(value.Where(char.IsDigit).ToArray());

    public sealed record CurrencyOption(
        Guid Id,
        string Code,
        string Name);
}
