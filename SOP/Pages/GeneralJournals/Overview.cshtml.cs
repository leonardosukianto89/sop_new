using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Finance;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;
using SOPMODEL.Entities.Finance;

namespace SOP.Pages.GeneralJournals;

public sealed class OverviewModel(
    ApplicationDbContext db,
    IPermissionChecker permissionChecker,
    IGeneralJournalService journalService,
    UiPreferenceService preferences) : PageModel
{
    [BindProperty] public long BaseVersion { get; set; }
    [BindProperty] public DateOnly ReversalDate { get; set; } =
        DateOnly.FromDateTime(DateTime.UtcNow);
    [BindProperty] public string? ReversalReason { get; set; }
    [BindProperty] public Guid EditBranchId { get; set; }
    [BindProperty] public Guid? EditCurrencyId { get; set; }
    [BindProperty] public DateOnly EditDocumentDate { get; set; }
    [BindProperty] public DateOnly EditPostingDate { get; set; }
    [BindProperty] public string? EditReferenceNumber { get; set; }
    [BindProperty] public string EditDescription { get; set; } = string.Empty;
    public Guid Id { get; private set; }
    public string Number { get; private set; } = string.Empty;
    public string Title { get; private set; } = string.Empty;
    public string Status { get; private set; } = string.Empty;
    public int PageSize { get; private set; }
    public bool CanAddLine { get; private set; }
    public bool CanEdit { get; private set; }
    public bool CanEditHeader { get; private set; }
    public bool CanSubmit { get; private set; }
    public bool CanApprove { get; private set; }
    public bool CanPost { get; private set; }
    public bool CanCancel { get; private set; }
    public bool CanReverse { get; private set; }
    public IReadOnlyList<Field> Fields { get; private set; } = [];
    public IReadOnlyList<Relation> Relations { get; private set; } = [];
    public IReadOnlyList<Option> Branches { get; private set; } = [];
    public IReadOnlyList<Option> Currencies { get; private set; } = [];

    public async Task<IActionResult> OnGetAsync(Guid id)
    {
        if (!await CanViewAsync())
        {
            return Forbid();
        }
        Id = id;
        PageSize = await preferences.GetListPageSizeAsync();
        CanEdit = await permissionChecker.HasPermissionAsync(
            User,
            PermissionResources.GeneralJournal,
            PermissionActions.Edit);
        return await LoadAsync(id) ? Page() : NotFound();
    }

    public async Task<IActionResult> OnPostSubmitAsync(Guid id)
    {
        var result = await journalService.SubmitAsync(id, BaseVersion, User);
        return HandleMutation(result, id);
    }

    public async Task<IActionResult> OnPostEditAsync(Guid id)
    {
        var result = await journalService.UpdateHeaderAsync(
            new UpdateJournalEntryHeaderCommand(
                id, BaseVersion, EditBranchId, EditDocumentDate, EditPostingDate,
                EditCurrencyId, EditReferenceNumber, EditDescription),
            User);
        return HandleMutation(result, id);
    }

    public async Task<IActionResult> OnPostApproveAsync(Guid id)
    {
        var result = await journalService.ApproveAsync(id, BaseVersion, User);
        return HandleMutation(result, id);
    }

    public async Task<IActionResult> OnPostPostAsync(Guid id)
    {
        var result = await journalService.PostAsync(id, BaseVersion, User);
        return HandleMutation(result, id);
    }

    public async Task<IActionResult> OnPostCancelAsync(Guid id)
    {
        var result = await journalService.CancelAsync(id, BaseVersion, User);
        return HandleMutation(result, id);
    }

    public async Task<IActionResult> OnPostReverseAsync(Guid id)
    {
        var result = await journalService.ReverseAsync(
            new ReverseJournalEntryCommand(
                id,
                BaseVersion,
                ReversalDate,
                ReversalReason ?? string.Empty),
            User);
        return HandleMutation(result, id);
    }

    private IActionResult HandleMutation(
        JournalEntryResult result,
        Guid id)
    {
        if (!result.Succeeded)
        {
            TempData["Error"] = SOP.Localization.UiText.Messages(result.Errors ?? []);
            return RedirectToPage(
                "/GeneralJournals/Overview",
                new { id });
        }

        TempData["Success"] =
            $"General Journal {result.Number} berhasil diproses.";
        return RedirectToPage(
            "/GeneralJournals/Overview",
            new { id = result.Id ?? id });
    }

    private async Task<bool> LoadAsync(Guid id)
    {
        var item = await (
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
            where journal.Id == id
            select new
            {
                Journal = journal,
                Branch = branch,
                Period = period,
                FiscalYear = fiscalYear,
                Currency = currency
            }).SingleOrDefaultAsync();
        if (item is null)
        {
            return false;
        }

        Id = item.Journal.Id;
        Number = item.Journal.Number;
        Title = item.Journal.Description;
        Status = item.Journal.Status;
        BaseVersion = item.Journal.Version;
        ReversalDate = item.Journal.PostingDate;
        EditBranchId = item.Journal.BranchId;
        EditCurrencyId = item.Journal.CurrencyId;
        EditDocumentDate = item.Journal.DocumentDate;
        EditPostingDate = item.Journal.PostingDate;
        EditReferenceNumber = item.Journal.ReferenceNumber;
        EditDescription = item.Journal.Description;
        Branches = await db.Branches.AsNoTracking()
            .Where(x => x.IsActive).OrderBy(x => x.Code)
            .Select(x => new Option(x.Id, x.Code, x.Name)).ToListAsync();
        Currencies = await db.Currencies.AsNoTracking()
            .Where(x => x.IsActive && !x.IsDeleted).OrderBy(x => x.CurrencyCode)
            .Select(x => new Option(x.Id, x.CurrencyCode, x.Name)).ToListAsync();
        Fields =
        [
            RF("Branch", item.Branch.Code + " · " + item.Branch.Name,
                "/MasterData/Overview", "branch", item.Branch.Id),
            RF("Fiscal Period",
                $"{item.FiscalYear.Code}-P{item.Period.PeriodNo:00} · {item.Period.Name}",
                "/FiscalCalendar/Period", null, item.Period.Id),
            item.Currency is null
                ? F("Currency", "-")
                : RF("Currency",
                    item.Currency.CurrencyCode + " · " + item.Currency.Name,
                    "/MasterData/Overview", "currency", item.Currency.Id),
            F("Document Date", item.Journal.DocumentDate.ToString("dd/MM/yyyy")),
            F("Posting Date", item.Journal.PostingDate.ToString("dd/MM/yyyy")),
            F("Source", item.Journal.SourceType + " · " + (item.Journal.SourceNumber ?? "-")),
            F("Reference", item.Journal.ReferenceNumber),
            F("Description", item.Journal.Description),
            F("Total Debit", item.Journal.TotalDebit.ToString("N2")),
            F("Total Credit", item.Journal.TotalCredit.ToString("N2")),
            item.Journal.ReversalOfJournalEntryId is Guid reversalOfId
                ? RF("Reversal Of", item.Journal.SourceNumber ?? "Original Journal",
                    "/GeneralJournals/Overview", null, reversalOfId)
                : F("Reversal Of", "-"),
            item.Journal.ReversalJournalEntryId is Guid reversalId
                ? RF("Reversal Journal", "Buka reversal",
                    "/GeneralJournals/Overview", null, reversalId)
                : F("Reversal Journal", "-"),
            F("Submitted At", item.Journal.SubmittedAt?.ToString("dd/MM/yyyy HH:mm")),
            F("Approved At", item.Journal.ApprovedAt?.ToString("dd/MM/yyyy HH:mm")),
            F("Posted At", item.Journal.PostedAt?.ToString("dd/MM/yyyy HH:mm")),
            F("Cancelled At", item.Journal.CancelledAt?.ToString("dd/MM/yyyy HH:mm")),
            F("Reversed At", item.Journal.ReversedAt?.ToString("dd/MM/yyyy HH:mm")),
            F("Version", item.Journal.Version)
        ];

        var lines = await (
            from line in db.JournalEntryLines.AsNoTracking()
            join account in db.FinanceAccounts.AsNoTracking()
                on line.FinanceAccountId equals account.Id
            join department in db.Departments.AsNoTracking()
                on line.DepartmentId equals department.Id into departments
            from department in departments.DefaultIfEmpty()
            join partner in db.BusinessPartners.AsNoTracking()
                on line.BusinessPartnerId equals partner.Id into partners
            from partner in partners.DefaultIfEmpty()
            join product in db.Products.AsNoTracking()
                on line.ProductId equals product.Id into products
            from product in products.DefaultIfEmpty()
            join currency in db.Currencies.AsNoTracking()
                on line.CurrencyId equals currency.Id into currencies
            from currency in currencies.DefaultIfEmpty()
            where line.JournalEntryId == id
            orderby line.LineNumber
            select new LineRow(
                line.Id,
                line.LineNumber.ToString("00"),
                account.Id,
                account.AccountNumber + " · " + account.Name,
                department == null ? null : department.Id,
                department == null ? "-" : department.Code + " · " + department.Name,
                partner == null ? null : partner.Id,
                partner == null ? "-" : partner.Code + " · " + partner.Name,
                product == null ? null : product.Id,
                product == null ? "-" : product.Code + " · " + product.Name,
                currency == null ? "-" : currency.CurrencyCode,
                line.DebitAmount,
                line.CreditAmount,
                line.BaseDebitAmount,
                line.BaseCreditAmount,
                line.Description))
            .ToListAsync();
        var reversalRows = await db.JournalEntries.AsNoTracking()
            .Where(x => x.Id == item.Journal.ReversalOfJournalEntryId ||
                        x.Id == item.Journal.ReversalJournalEntryId)
            .OrderBy(x => x.Number)
            .Select(x => new SimpleRow(
                x.Id,
                x.Number,
                x.SourceType,
                x.Status,
                $"{x.PostingDate:dd/MM/yyyy} · Debit {x.TotalDebit:N2} · Credit {x.TotalCredit:N2}",
                "/GeneralJournals/Overview",
                null))
            .ToListAsync();

        Relations =
        [
            new("line", "Line", lines),
            new("reversal", "Reversal", reversalRows)
        ];
        CanAddLine = item.Journal.Status == JournalEntryStatuses.Draft && item.Journal.SourceType == JournalEntrySources.Manual &&
            await permissionChecker.HasPermissionAsync(
                User,
                PermissionResources.GeneralJournal,
                PermissionActions.Edit);
        CanEditHeader = CanAddLine;
        CanSubmit = item.Journal.Status == JournalEntryStatuses.Draft &&
            await permissionChecker.HasPermissionAsync(
                User,
                PermissionResources.GeneralJournal,
                PermissionActions.Submit);
        CanApprove = item.Journal.Status == JournalEntryStatuses.PendingApproval &&
            !await db.WorkflowInstances.AnyAsync(x => x.Resource == PermissionResources.GeneralJournal &&
                x.EntityId == id && x.EventCode == "SUBMIT" && x.Status == "Running" &&
                x.StartIdempotencyKey.StartsWith("document:")) &&
            await permissionChecker.HasPermissionAsync(
                User,
                PermissionResources.GeneralJournal,
                PermissionActions.Approve);
        CanPost = item.Journal.Status == JournalEntryStatuses.Approved &&
            await permissionChecker.HasPermissionAsync(
                User,
                PermissionResources.GeneralJournal,
                PermissionActions.Post);
        CanCancel = (item.Journal.Status is JournalEntryStatuses.Draft or
                JournalEntryStatuses.PendingApproval or
                JournalEntryStatuses.Approved) &&
            await permissionChecker.HasPermissionAsync(
                User,
                PermissionResources.GeneralJournal,
                PermissionActions.Cancel);
        CanReverse = item.Journal.Status == JournalEntryStatuses.Posted &&
            item.Journal.SourceType is not JournalEntrySources.Operational and not JournalEntrySources.Opening && !item.Journal.ReversalOfJournalEntryId.HasValue &&
            !item.Journal.ReversalJournalEntryId.HasValue &&
            await permissionChecker.HasPermissionAsync(
                User,
                PermissionResources.GeneralJournal,
                PermissionActions.Reverse);
        return true;
    }

    private Task<bool> CanViewAsync()
        => permissionChecker.HasPermissionAsync(
            User,
            PermissionResources.GeneralJournal,
            PermissionActions.View);

    private static Field F(string label, object? value)
        => new(label, value?.ToString() ?? "-");

    private static Field RF(
        string label,
        object? value,
        string targetPage,
        string? targetType,
        Guid targetId)
        => new(
            label,
            value?.ToString() ?? "-",
            targetPage,
            targetType,
            targetId);

    public sealed record Field(
        string Label,
        string Value,
        string? TargetPage = null,
        string? TargetType = null,
        Guid? TargetId = null);

    public sealed record Relation(
        string Key,
        string Label,
        IReadOnlyList<object> Items);

    public sealed record Option(Guid Id, string Code, string Name);

    public sealed record SimpleRow(
        Guid Id,
        string Code,
        string Name,
        string Category,
        string Summary,
        string? TargetPage,
        string? TargetType);

    public sealed record LineRow(
        Guid Id,
        string Code,
        Guid AccountId,
        string Account,
        Guid? DepartmentId,
        string Department,
        Guid? PartnerId,
        string Partner,
        Guid? ProductId,
        string Product,
        string Currency,
        decimal Debit,
        decimal Credit,
        decimal BaseDebit,
        decimal BaseCredit,
        string? Description);
}
