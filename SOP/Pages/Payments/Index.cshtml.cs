using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;

namespace SOP.Pages.Payments;

public sealed class IndexModel(
    ApplicationDbContext db,
    IPermissionChecker permissionChecker,
    UiPreferenceService preferences) : PageModel
{
    [BindProperty(SupportsGet = true)] public string Type { get; set; } = "payment";
    public string Title { get; private set; } = "Payment";
    public string Description { get; private set; } = string.Empty;
    public string? CreateLabel { get; private set; }
    public int PageSize { get; private set; }
    public IReadOnlyList<PaymentRow> Items { get; private set; } = [];

    public async Task<IActionResult> OnGetAsync()
    {
        if (!await permissionChecker.HasPermissionAsync(
                User,
                PermissionResources.Payment,
                PermissionActions.View))
        {
            return Forbid();
        }

        Type = Normalize(Type);
        PageSize = await preferences.GetListPageSizeAsync();
        (Title, Description, CreateLabel) = Definition(Type);
        Items = Type == "open-item"
            ? await LoadOpenItemsAsync()
            : await LoadPaymentsAsync();
        return Page();
    }

    public Task<bool> CanCreateAsync()
        => permissionChecker.HasPermissionAsync(
            User,
            PermissionResources.Payment,
            PermissionActions.Create);

    private async Task<IReadOnlyList<PaymentRow>> LoadPaymentsAsync()
        => await (
            from payment in db.Payments.AsNoTracking()
            join branch in db.Branches.AsNoTracking()
                on payment.BranchId equals branch.Id
            join currency in db.Currencies.AsNoTracking()
                on payment.CurrencyId equals currency.Id
            join method in db.PaymentMethods.AsNoTracking()
                on payment.PaymentMethodId equals method.Id
            join partner in db.BusinessPartners.AsNoTracking()
                on payment.BusinessPartnerId equals partner.Id into partners
            from partner in partners.DefaultIfEmpty()
            where payment.Status != "Cancelled"
            orderby payment.TransactionDate descending, payment.Number
            select new PaymentRow(
                payment.Id,
                payment.Number,
                partner == null ? "-" : partner.Code + " \u00B7 " + partner.Name,
                payment.Direction,
                payment.Status,
                $"{payment.TransactionDate:dd/MM/yyyy} \u00B7 {currency.CurrencyCode} {payment.Amount:N2} \u00B7 Applied {payment.AppliedAmount:N2} \u00B7 {branch.Code} \u00B7 {method.Name}"))
            .ToListAsync();

    private async Task<IReadOnlyList<PaymentRow>> LoadOpenItemsAsync()
        => await (
            from item in db.OpenItems.AsNoTracking()
            join branch in db.Branches.AsNoTracking()
                on item.BranchId equals branch.Id
            join partner in db.BusinessPartners.AsNoTracking()
                on item.BusinessPartnerId equals partner.Id
            join currency in db.Currencies.AsNoTracking()
                on item.CurrencyId equals currency.Id
            orderby item.DueDate, item.Number
            select new PaymentRow(
                item.Id,
                item.Number,
                partner.Code + " \u00B7 " + partner.Name,
                item.ItemType,
                item.Status,
                $"{item.SourceNumber} \u00B7 Due {item.DueDate:dd/MM/yyyy} \u00B7 {currency.CurrencyCode} {(item.OriginalAmount - item.SettledAmount):N2} \u00B7 {branch.Code}"))
            .ToListAsync();

    private static (string Title, string Description, string? CreateLabel) Definition(
        string type) => type switch
    {
        "open-item" => (
            "Open Item",
            "Saldo terbuka AR/AP/advance yang menjadi dasar allocation Payment.",
            "Tambah Open Item dari Invoice"),
        _ => (
            "Payment",
            "Penerimaan/pembayaran kas-bank dengan allocation ke Open Item.",
            "Tambah Payment")
    };

    private static string Normalize(string? type) =>
        type?.Trim().ToLowerInvariant() == "open-item"
            ? "open-item"
            : "payment";

    public sealed record PaymentRow(
        Guid Id,
        string Code,
        string Name,
        string Category,
        string Status,
        string Summary);
}
