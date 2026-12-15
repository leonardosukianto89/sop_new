using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Finance;
using SOPDB.Persistence;
using SOPDB.Security;

namespace SOP.Pages.TaxCodes;

public sealed class CalculatorModel(ApplicationDbContext db, ITaxCalculationService calculator, IPermissionChecker permissions) : PageModel
{
    [BindProperty] public InputModel Input { get; set; } = new();
    public IReadOnlyList<SelectListItem> Currencies { get; private set; } = [];
    public IReadOnlyList<SelectListItem> Taxes { get; private set; } = [];
    public TaxCalculationSnapshot? Result { get; private set; }
    public async Task<IActionResult> OnGetAsync(CancellationToken token)
    {
        if (!await permissions.HasPermissionAsync(User, "TAX_CODE", "VIEW")) return Forbid();
        Input.Date = await SOPDB.Services.BusinessDateClock.CompanyTodayAsync(db, token);
        Input.CurrencyId = await db.Companies.Where(x => !x.IsDeleted).Select(x => x.BaseCurrencyId).FirstOrDefaultAsync(token);
        await LoadAsync(token);
        return Page();
    }
    public async Task<IActionResult> OnPostAsync(CancellationToken token)
    {
        if (!await permissions.HasPermissionAsync(User, "TAX_CODE", "VIEW")) return Forbid();
        if (ModelState.IsValid)
        {
            try { Result = await calculator.CalculateAsync(new(Input.CurrencyId, Input.Date, Input.Direction, Input.TaxCodeIds,
                [new(Guid.NewGuid(), Input.Amount)], Input.Inclusive), User, token); }
            catch (UnauthorizedAccessException) { return Forbid(); }
            catch (InvalidOperationException exception) { ModelState.AddModelError("", exception.Message); }
        }
        await LoadAsync(token);
        return Page();
    }
    private async Task LoadAsync(CancellationToken token)
    {
        Currencies = await db.Currencies.AsNoTracking().Where(x => !x.IsDeleted && x.IsActive).OrderBy(x => x.CurrencyCode)
            .Select(x => new SelectListItem(x.CurrencyCode, x.Id.ToString())).ToListAsync(token);
        Taxes = await db.TaxCodes.AsNoTracking().Where(x => !x.IsDeleted && x.IsActive).OrderBy(x => x.CalculationSequence).ThenBy(x => x.Code)
            .Select(x => new SelectListItem(x.Code + " · " + x.Name, x.Id.ToString())).ToListAsync(token);
    }
    public sealed class InputModel
    {
        public Guid CurrencyId { get; set; }
        public DateOnly Date { get; set; } = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7));
        [Required] public string Direction { get; set; } = "Sales";
        [Range(typeof(decimal), "0", "1000000000000000000")] public decimal Amount { get; set; } = 1000000m;
        [MinLength(1), MaxLength(20)] public List<Guid> TaxCodeIds { get; set; } = [];
        public bool Inclusive { get; set; }
    }
}
