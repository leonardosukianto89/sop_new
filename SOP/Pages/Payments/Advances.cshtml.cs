using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Finance;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPMODEL.Entities.Distribution;
using SOPMODEL.Entities.Finance;

namespace SOP.Pages.Payments;

public sealed class AdvancesModel(ApplicationDbContext db, IPartnerAdvanceService service, IPermissionChecker permissions) : PageModel
{
    [BindProperty(SupportsGet = true)] public Guid? CreditId { get; set; }
    [BindProperty] public Guid TargetId { get; set; }
    [BindProperty] public long Version { get; set; }
    [BindProperty] public DateOnly Date { get; set; } = DateOnly.FromDateTime(DateTime.UtcNow);
    [BindProperty] public decimal Amount { get; set; }
    [BindProperty] public string? Note { get; set; }
    public OpenItem? Credit { get; private set; }
    public IReadOnlyList<CreditRow> Credits { get; private set; } = [];
    public IReadOnlyList<OpenItem> Targets { get; private set; } = [];
    public IReadOnlyList<AdvanceApplication> Applications { get; private set; } = [];
    public bool CanPost { get; private set; }
    public bool CanCancel { get; private set; }
    public async Task<IActionResult> OnGetAsync() => await LoadAsync() ? Page() : Forbid();
    public async Task<IActionResult> OnPostApplyAsync()
    {
        if (!ModelState.IsValid) return await LoadAsync() ? Page() : Forbid();
        return await FinishAsync(await service.ApplyAsync(CreditId ?? Guid.Empty, Version, TargetId, Date, Amount, Note, User));
    }
    public async Task<IActionResult> OnPostCancelAsync(Guid applicationId, long applicationVersion)
    {
        if (!await db.AdvanceApplications.AnyAsync(x => x.Id == applicationId && x.CreditOpenItemId == CreditId)) return NotFound();
        return await FinishAsync(await service.CancelAsync(applicationId, applicationVersion, Note ?? "", User));
    }
    private async Task<IActionResult> FinishAsync(PaymentResult result)
    {
        if (result.Succeeded) return RedirectToPage(new { creditId = result.Id });
        ModelState.AddModelError("", SOP.Localization.UiText.Messages(result.Errors ?? []));
        return await LoadAsync() ? Page() : Forbid();
    }
    private async Task<bool> LoadAsync()
    {
        if (!await permissions.HasPermissionAsync(User, PermissionResources.Payment, PermissionActions.View)) return false;
        var policy = await new FieldAccessService(db).GetPolicyAsync(User, PermissionResources.Payment);
        if (new[] { "openItem.number", "openItem.type", "openItem.amount", "openItem.settled", "openItem.outstanding", "openItem.currency" }.Any(x => !policy.IsTableVisible(x))) return false;
        CanPost = await permissions.HasPermissionAsync(User, PermissionResources.Payment, PermissionActions.Post);
        CanCancel = await permissions.HasPermissionAsync(User, PermissionResources.Payment, PermissionActions.Cancel);
        Credits = await (from item in db.OpenItems.AsNoTracking() join currency in db.Currencies on item.CurrencyId equals currency.Id
            where item.SourceType == "PaymentAdvance" && item.Status != "Cancelled" orderby item.DocumentDate descending, item.Number
            select new CreditRow(item.Id, item.SourceNumber, item.ItemType, currency.CurrencyCode, item.DocumentDate, item.OriginalAmount, item.SettledAmount, item.OriginalAmount - item.SettledAmount)).Take(1000).ToListAsync();
        if (!CreditId.HasValue) return true;
        Credit = await db.OpenItems.AsNoTracking().SingleOrDefaultAsync(x => x.Id == CreditId && x.SourceType == "PaymentAdvance" && x.Status != "Cancelled");
        if (Credit is null) return false;
        Version = Credit.Version;
        var targetType = Credit.ItemType == OpenItemTypes.CustomerAdvance ? OpenItemTypes.Receivable : OpenItemTypes.Payable;
        Targets = await db.OpenItems.AsNoTracking().Where(x => x.BusinessPartnerId == Credit.BusinessPartnerId && x.BranchId == Credit.BranchId && x.CurrencyId == Credit.CurrencyId && x.ItemType == targetType && x.Status != "Cancelled" && x.Status != "OnHold" && x.OriginalAmount > x.SettledAmount).OrderBy(x => x.DueDate).ToListAsync();
        Applications = await db.AdvanceApplications.AsNoTracking().Where(x => x.CreditOpenItemId == CreditId).OrderBy(x => x.ApplicationDate).ThenBy(x => x.CreatedAt).ToListAsync();
        return true;
    }
    public sealed record CreditRow(Guid Id, string Number, string Type, string Currency, DateOnly Date, decimal Original, decimal Used, decimal Remaining);
}
