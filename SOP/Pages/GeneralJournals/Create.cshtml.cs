using SOP.Services;
using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Finance;
using SOPDB.Persistence;
using SOPDB.Security;

namespace SOP.Pages.GeneralJournals;

public sealed class CreateModel(
    ApplicationDbContext db,
    IGeneralJournalService journalService,
    IPermissionChecker permissionChecker) : PageModel
{
    [BindProperty] public JournalInput Input { get; set; } = new();
    public IReadOnlyList<Option> Branches { get; private set; } = [];
    public IReadOnlyList<Option> Currencies { get; private set; } = [];

    public async Task<IActionResult> OnGetAsync()
    {
        if (!await CanCreateAsync())
        {
            return Forbid();
        }
        await LoadAsync();
        var defaults = await db.ReadTransactionDefaultsAsync(User, HttpContext.RequestAborted);
        Input.BranchId = defaults?.BranchId ?? Guid.Empty;
        Input.DocumentDate = DateOnly.FromDateTime(defaults is null ? DateTime.UtcNow :
            SOPDB.Services.BusinessDateClock.ToCompanyLocal(DateTime.UtcNow, defaults.Timezone));
        Input.PostingDate = Input.DocumentDate;
        Input.CurrencyId = defaults?.CurrencyId;
        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        if (!await CanCreateAsync())
        {
            return Forbid();
        }
        await LoadAsync();
        if (!ModelState.IsValid)
        {
            return Page();
        }

        var result = await journalService.CreateAsync(
            new CreateJournalEntryCommand(
                Input.BranchId,
                Input.DocumentDate,
                Input.PostingDate,
                Input.CurrencyId,
                Input.ReferenceNumber,
                Input.Description,
                null),
            User);
        if (!result.Succeeded)
        {
            foreach (var error in result.Errors ?? [])
            {
                ModelState.AddModelError(string.Empty, error);
            }
            return Page();
        }

        TempData["Success"] =
            $"General Journal {result.Number} berhasil dibuat. Tambahkan line dari tab Line.";
        return await this.ToTransactionAsync<SOPMODEL.Entities.Finance.JournalEntry>(db, result.Id, "/GeneralJournals/Overview", "/GeneralJournals/Index");
    }

    private Task<bool> CanCreateAsync()
        => permissionChecker.HasPermissionAsync(
            User,
            PermissionResources.GeneralJournal,
            PermissionActions.Create);

    private async Task LoadAsync()
    {
        using var entry = db.BeginTransactionEntry();
        Branches = await db.Branches.AsNoTracking()
            .Where(x => x.IsActive)
            .OrderBy(x => x.Code)
            .Select(x => new Option(x.Id, x.Code, x.Name))
            .ToListAsync();
        Currencies = await db.Currencies.AsNoTracking()
            .Where(x => x.IsActive && !x.IsDeleted)
            .OrderBy(x => x.CurrencyCode)
            .Select(x => new Option(x.Id, x.CurrencyCode, x.Name))
            .ToListAsync();
    }

    public sealed class JournalInput
    {
        public Guid BranchId { get; set; }
        public Guid? CurrencyId { get; set; }
        public DateOnly DocumentDate { get; set; } =
            DateOnly.FromDateTime(DateTime.UtcNow);
        public DateOnly PostingDate { get; set; } =
            DateOnly.FromDateTime(DateTime.UtcNow);
        [MaxLength(70)] public string? ReferenceNumber { get; set; }
        [Required, MaxLength(500)] public string Description { get; set; } = string.Empty;
    }

    public sealed record Option(Guid Id, string Code, string Name);
}
