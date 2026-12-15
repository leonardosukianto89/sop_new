using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;
using SOPMODEL.Entities;

namespace SOP.Pages.MasterData;

[Authorize]
public sealed class CreateCompanyModel(
    ApplicationDbContext db,
    IPermissionChecker permissionChecker,
    MasterCodeService codeService,
    AuditService audit) : PageModel
{
    [BindProperty] public InputModel Input { get; set; } = new();
    public string GeneratedCode { get; private set; } = string.Empty;
    public IReadOnlyList<CurrencyOption> CurrencyOptions { get; private set; } = [];

    public async Task<IActionResult> OnGetAsync()
    {
        if (!await CanCreateAsync()) return Forbid();
        await LoadOptionsAsync();
        if (Input.BaseCurrencyId == Guid.Empty && CurrencyOptions.Count > 0)
            Input.BaseCurrencyId = CurrencyOptions[0].Id;
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken cancellationToken)
    {
        if (!await CanCreateAsync()) return Forbid();
        await LoadOptionsAsync();
        if (!CurrencyOptions.Any(x => x.Id == Input.BaseCurrencyId))
            ModelState.AddModelError("Input.BaseCurrencyId", "Base Currency harus memilih Currency aktif.");
        if (Input.IsPkp && string.IsNullOrWhiteSpace(Input.PkpNumber))
            ModelState.AddModelError("Input.PkpNumber", "Nomor pengukuhan wajib diisi untuk perusahaan PKP.");

        var taxId = NormalizeNumber(Input.TaxId);
        if (!string.IsNullOrWhiteSpace(taxId) && await db.Companies.AsNoTracking()
                .AnyAsync(x => !x.IsDeleted && x.TaxId == taxId, cancellationToken))
            ModelState.AddModelError("Input.TaxId", "NPWP sudah digunakan Company lain.");
        if (!ModelState.IsValid) return Page();

        var actorId = Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var parsed)
            ? parsed
            : (Guid?)null;
        var now = DateTime.UtcNow;
        var company = new SOPMODEL.Entities.Company
        {
            Code = await codeService.NextCodeAsync("COMPANY", "CMP", 4),
            ReferenceCode = Clean(Input.ReferenceCode),
            LegalName = Input.LegalName.Trim(),
            DisplayName = Input.DisplayName.Trim(),
            TaxId = taxId,
            RegistrationNo = Clean(Input.RegistrationNo),
            IsPkp = Input.IsPkp,
            PkpNumber = Input.IsPkp ? Clean(Input.PkpNumber) : null,
            BusinessEntityType = Clean(Input.BusinessEntityType),
            BaseCurrencyId = Input.BaseCurrencyId,
            Timezone = Input.Timezone,
            DefaultLanguage = Input.DefaultLanguage,
            FiscalYearStartMonth = Input.FiscalYearStartMonth,
            Address = Clean(Input.Address),
            Phone = Clean(Input.Phone),
            Email = Clean(Input.Email),
            Website = Clean(Input.Website),
            InternalNote = Clean(Input.InternalNote),
            IsActive = Input.IsActive,
            CreatedAt = now,
            CreatedBy = actorId,
            UpdatedAt = now,
            UpdatedBy = actorId
        };
        db.Companies.Add(company);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            ModelState.AddModelError(string.Empty, "Company gagal disimpan karena kode atau identitas unik sudah digunakan.");
            return Page();
        }

        await audit.WriteAsync(
            User,
            "CREATE",
            PermissionResources.Company,
            company.Id.ToString(),
            $"membuat Company {company.Code}.",
            after: new { company.Code, company.DisplayName, company.LegalName, company.BaseCurrencyId },
            cancellationToken: cancellationToken);
        if (db.ActiveCompanyId is { } activeCompanyId && activeCompanyId != company.Id)
        {
            TempData["Success"] = $"Company {company.Code} berhasil dibuat. Pilih Semua company yang diizinkan untuk melihatnya.";
            return RedirectToPage("/MasterData/Index", new { type = "company" });
        }

        TempData["Success"] = $"Company {company.Code} berhasil dibuat.";
        return RedirectToPage("/MasterData/Overview", new { type = "company", id = company.Id });
    }

    private Task<bool> CanCreateAsync() => permissionChecker.HasPermissionAsync(
        User,
        PermissionResources.Company,
        PermissionActions.Create);

    private async Task LoadOptionsAsync()
    {
        GeneratedCode = await codeService.PeekCodeAsync("COMPANY", "CMP", 4);
        CurrencyOptions = await db.Currencies.AsNoTracking()
            .Where(x => x.IsActive && !x.IsDeleted)
            .OrderBy(x => x.CurrencyCode)
            .Select(x => new CurrencyOption(x.Id, x.CurrencyCode, x.Name))
            .ToListAsync();
    }

    private static string? Clean(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static string? NormalizeNumber(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : new string(value.Where(char.IsDigit).ToArray());

    public sealed record CurrencyOption(Guid Id, string Code, string Name);

    public sealed class InputModel
    {
        [MaxLength(100)] public string? ReferenceCode { get; set; }
        [Required, MaxLength(200)] public string LegalName { get; set; } = string.Empty;
        [Required, MaxLength(200)] public string DisplayName { get; set; } = string.Empty;
        [MaxLength(30)] public string? TaxId { get; set; }
        [MaxLength(100)] public string? RegistrationNo { get; set; }
        public bool IsPkp { get; set; }
        [MaxLength(100)] public string? PkpNumber { get; set; }
        [MaxLength(50)] public string? BusinessEntityType { get; set; }
        [Required] public Guid BaseCurrencyId { get; set; }
        [Required, MaxLength(100)] public string Timezone { get; set; } = "Asia/Jakarta";
        [Required, MaxLength(20)] public string DefaultLanguage { get; set; } = "id-ID";
        [Range(1, 12)] public int FiscalYearStartMonth { get; set; } = 1;
        [MaxLength(1000)] public string? Address { get; set; }
        [MaxLength(50)] public string? Phone { get; set; }
        [EmailAddress, MaxLength(320)] public string? Email { get; set; }
        [Url, MaxLength(500)] public string? Website { get; set; }
        [MaxLength(1000)] public string? InternalNote { get; set; }
        public bool IsActive { get; set; } = true;
    }
}
