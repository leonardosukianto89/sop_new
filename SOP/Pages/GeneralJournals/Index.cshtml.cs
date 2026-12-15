using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;

namespace SOP.Pages.GeneralJournals;

public sealed class IndexModel(
    ApplicationDbContext db,
    IPermissionChecker permissionChecker,
    UiPreferenceService preferences) : PageModel
{
    public int PageSize { get; private set; }
    public IReadOnlyList<JournalRow> Items { get; private set; } = [];

    public async Task<IActionResult> OnGetAsync()
    {
        if (!await permissionChecker.HasPermissionAsync(
                User,
                PermissionResources.GeneralJournal,
                PermissionActions.View))
        {
            return Forbid();
        }

        PageSize = await preferences.GetListPageSizeAsync();
        Items = await (
            from journal in db.JournalEntries.AsNoTracking()
            join branch in db.Branches.AsNoTracking()
                on journal.BranchId equals branch.Id
            join period in db.FiscalPeriods.AsNoTracking()
                on journal.FiscalPeriodId equals period.Id
            join fiscalYear in db.FiscalYears.AsNoTracking()
                on period.FiscalYearId equals fiscalYear.Id
            join currency in db.Currencies.AsNoTracking()
                on journal.CurrencyId equals currency.Id into currencies
            from currency in currencies.DefaultIfEmpty()
            where journal.Status != "Cancelled"
            orderby journal.PostingDate descending, journal.Number
            select new JournalRow(
                journal.Id,
                journal.Number,
                branch.Code + " · " + branch.Name,
                $"{fiscalYear.Code}-P{period.PeriodNo:00}",
                currency == null ? "-" : currency.CurrencyCode,
                journal.PostingDate,
                journal.Status,
                journal.TotalDebit,
                journal.TotalCredit,
                journal.Description))
            .ToListAsync();
        return Page();
    }

    public Task<bool> CanCreateAsync()
        => permissionChecker.HasPermissionAsync(
            User,
            PermissionResources.GeneralJournal,
            PermissionActions.Create);

    public sealed record JournalRow(
        Guid Id,
        string Number,
        string Branch,
        string Period,
        string Currency,
        DateOnly PostingDate,
        string Status,
        decimal TotalDebit,
        decimal TotalCredit,
        string Description);
}
