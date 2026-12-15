using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using SOPDB.Persistence;
using SOPDB.Security;

namespace SOP.Pages.Leads;

public sealed class IndexModel(
    ApplicationDbContext db,
    IPermissionChecker permissionChecker) : PageModel
{
    [BindProperty(SupportsGet = true)] public string? Search { get; set; }
    public IReadOnlyList<LeadRow> Items { get; private set; } = [];
    public bool CanCreate { get; private set; }

    public async Task<IActionResult> OnGetAsync()
    {
        if (!await permissionChecker.HasPermissionAsync(
                User, PermissionResources.Lead, PermissionActions.View))
        {
            return Forbid();
        }
        CanCreate = await permissionChecker.HasPermissionAsync(
            User, PermissionResources.Lead, PermissionActions.Create);
        var query =
            from lead in db.Leads.AsNoTracking()
            join owner in db.Users.AsNoTracking()
                on lead.OwnerUserId equals owner.Id
            join currency in db.Currencies.AsNoTracking()
                on lead.CurrencyId equals currency.Id
            where !lead.IsDeleted
            orderby lead.CreatedAt descending
            select new LeadRow(
                lead.Id,
                lead.Number,
                lead.Name,
                lead.CompanyName,
                lead.Email,
                lead.Phone,
                owner.FullName,
                currency.CurrencyCode,
                lead.Status,
                lead.Source,
                lead.Score,
                lead.EstimatedValue,
                lead.ExpectedCloseDate);
        var rows = await query.ToListAsync();
        if (!string.IsNullOrWhiteSpace(Search))
        {
            var term = Search.Trim();
            rows = rows.Where(x =>
                    x.Number.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                    x.Name.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                    (x.CompanyName?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false) ||
                    (x.Email?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false) ||
                    (x.Phone?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false) ||
                    x.Owner.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                    x.Status.Contains(term, StringComparison.OrdinalIgnoreCase))
                .ToList();
        }
        Items = rows;
        return Page();
    }

    public sealed record LeadRow(
        Guid Id,
        string Number,
        string Name,
        string? CompanyName,
        string? Email,
        string? Phone,
        string Owner,
        string CurrencyCode,
        string Status,
        string Source,
        int Score,
        decimal EstimatedValue,
        DateTime ExpectedCloseDate);
}
