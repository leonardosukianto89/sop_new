using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Finance;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPMODEL.Entities.Finance;
using SOPMODEL.Entities.MasterData;

namespace SOP.Pages.GeneralJournals;

public sealed class AddLineModel(
    ApplicationDbContext db,
    IGeneralJournalService journalService,
    IPermissionChecker permissionChecker) : PageModel
{
    [BindProperty(SupportsGet = true)] public Guid JournalEntryId { get; set; }
    [BindProperty] public LineInput Input { get; set; } = new();
    public string JournalNumber { get; private set; } = string.Empty;
    public IReadOnlyList<Option> Accounts { get; private set; } = [];
    public IReadOnlyList<Option> Departments { get; private set; } = [];
    public IReadOnlyList<Option> Partners { get; private set; } = [];
    public IReadOnlyList<Option> Products { get; private set; } = [];
    public IReadOnlyList<Option> Currencies { get; private set; } = [];

    public async Task<IActionResult> OnGetAsync(Guid journalEntryId)
    {
        JournalEntryId = journalEntryId;
        if (!await CanEditAsync())
        {
            return Forbid();
        }
        if (!await LoadAsync())
        {
            return NotFound();
        }
        Input.ExchangeRateSnapshot = 1m;
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(Guid journalEntryId)
    {
        JournalEntryId = journalEntryId;
        if (!await CanEditAsync())
        {
            return Forbid();
        }
        if (!await LoadAsync())
        {
            return NotFound();
        }
        if (!ModelState.IsValid)
        {
            return Page();
        }

        var result = await journalService.AddLineAsync(
            new AddJournalEntryLineCommand(
                JournalEntryId,
                Input.FinanceAccountId,
                Input.DepartmentId,
                Input.BusinessPartnerId,
                Input.ProductId,
                Input.CurrencyId,
                Input.DebitAmount,
                Input.CreditAmount,
                Input.ExchangeRateSnapshot,
                Input.Description),
            User);
        if (!result.Succeeded)
        {
            foreach (var error in result.Errors ?? [])
            {
                ModelState.AddModelError(string.Empty, error);
            }
            return Page();
        }

        TempData["Success"] = $"Line General Journal {result.Number} berhasil ditambahkan.";
        return RedirectToPage(
            "/GeneralJournals/Overview",
            null,
            new { id = JournalEntryId },
            "line");
    }

    private Task<bool> CanEditAsync()
        => permissionChecker.HasPermissionAsync(
            User,
            PermissionResources.GeneralJournal,
            PermissionActions.Edit);

    private async Task<bool> LoadAsync()
    {
        var journal = await db.JournalEntries.AsNoTracking()
            .Where(x => x.Id == JournalEntryId)
            .Select(x => new { x.Number, x.Status })
            .SingleOrDefaultAsync();
        if (journal is null)
        {
            return false;
        }
        if (journal.Status != JournalEntryStatuses.Draft)
        {
            ModelState.AddModelError(
                string.Empty,
                "Line hanya dapat ditambahkan saat General Journal masih Draft.");
        }
        JournalNumber = journal.Number;
        Accounts = await db.FinanceAccounts.AsNoTracking()
            .Where(x =>
                x.Status == FinanceAccountStatuses.Active &&
                x.IsPostable &&
                x.AllowManualJournal &&
                !x.IsDeleted)
            .OrderBy(x => x.AccountNumber)
            .Select(x => new Option(x.Id, x.AccountNumber, x.Name))
            .ToListAsync();
        Departments = await db.Departments.AsNoTracking()
            .Where(x => x.IsActive)
            .OrderBy(x => x.Code)
            .Select(x => new Option(x.Id, x.Code, x.Name))
            .ToListAsync();
        Partners = await db.BusinessPartners.AsNoTracking()
            .Where(x => x.IsActive)
            .OrderBy(x => x.Code)
            .Select(x => new Option(x.Id, x.Code, x.Name))
            .ToListAsync();
        Products = await db.Products.AsNoTracking()
            .Where(x => x.IsActive)
            .OrderBy(x => x.Code)
            .Select(x => new Option(x.Id, x.Code, x.Name))
            .ToListAsync();
        Currencies = await db.Currencies.AsNoTracking()
            .Where(x => x.IsActive && !x.IsDeleted)
            .OrderBy(x => x.CurrencyCode)
            .Select(x => new Option(x.Id, x.CurrencyCode, x.Name))
            .ToListAsync();
        return true;
    }

    public sealed class LineInput
    {
        public Guid FinanceAccountId { get; set; }
        public Guid? DepartmentId { get; set; }
        public Guid? BusinessPartnerId { get; set; }
        public Guid? ProductId { get; set; }
        public Guid? CurrencyId { get; set; }
        [Range(typeof(decimal), "0", "999999999999999")]
        public decimal DebitAmount { get; set; }
        [Range(typeof(decimal), "0", "999999999999999")]
        public decimal CreditAmount { get; set; }
        [Range(typeof(decimal), "0.000000000001", "999999999999999")]
        public decimal ExchangeRateSnapshot { get; set; } = 1m;
        [MaxLength(500)] public string? Description { get; set; }
    }

    public sealed record Option(Guid Id, string Code, string Name);
}
