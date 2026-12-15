using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Finance;
using SOPAPPLICATION.Security;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;
using SOPMODEL.Entities.Finance;
using SOPMODEL.Entities.MasterData;

namespace SOP.Pages.Payments;

public sealed class OverviewModel(
    ApplicationDbContext db,
    IPermissionChecker permissionChecker,
    IPaymentService paymentService,
    UiPreferenceService preferences,
    IFieldAccessService fieldAccess) : PageModel
{
    [BindProperty(SupportsGet = true)] public string Type { get; set; } = "payment";
    [BindProperty] public long BaseVersion { get; set; }
    [BindProperty] public DateOnly ReversalDate { get; set; }
    [BindProperty] public string? ReversalReason { get; set; }
    public bool CanReverse { get; private set; }
    public string? CorrectionDate { get; private set; }
    public string? CorrectionReason { get; private set; }
    public Guid? CorrectionJournalId { get; private set; }
    public Guid Id { get; private set; }
    public string TypeLabel { get; private set; } = string.Empty;
    public string Code { get; private set; } = string.Empty;
    public string Title { get; private set; } = string.Empty;
    public string Status { get; private set; } = string.Empty;
    public int PageSize { get; private set; }
    public bool CanAddAllocation { get; private set; }
    public bool CanEdit { get; private set; }
    public bool CanEditPaymentDraft { get; private set; }
    public bool CanSubmit { get; private set; }
    public bool CanApprove { get; private set; }
    public bool CanPost { get; private set; }
    public bool CanCancel { get; private set; }
    public PaymentDraft? Draft { get; private set; }
    public IReadOnlyList<string> Directions { get; } = PaymentDirections.All;
    public IReadOnlyList<Option> Branches { get; private set; } = [];
    public IReadOnlyList<Option> Partners { get; private set; } = [];
    public IReadOnlyList<Option> Currencies { get; private set; } = [];
    public IReadOnlyList<Option> Methods { get; private set; } = [];
    public IReadOnlyList<Option> CashBankAccounts { get; private set; } = [];
    public IReadOnlyList<Option> PartnerBankAccounts { get; private set; } = [];
    public IReadOnlyList<Field> Fields { get; private set; } = [];
    public IReadOnlyList<Relation> Relations { get; private set; } = [];

    public async Task<IActionResult> OnGetAsync(Guid id)
    {
        if (!await CanViewAsync())
        {
            return Forbid();
        }
        Id = id;
        Type = Normalize(Type);
        PageSize = await preferences.GetListPageSizeAsync();
        CanEdit = await permissionChecker.HasPermissionAsync(
            User,
            PermissionResources.Payment,
            PermissionActions.Edit);
        var loaded = Type == "open-item"
            ? await LoadOpenItemAsync(id)
            : await LoadPaymentAsync(id);
        return loaded ? Page() : NotFound();
    }

    public async Task<IActionResult> OnPostSubmitAsync(Guid id)
    {
        var result = await paymentService.SubmitAsync(
            id,
            BaseVersion,
            User);
        return HandleMutation(result, id);
    }

    public async Task<IActionResult> OnPostApproveAsync(Guid id)
    {
        var result = await paymentService.ApproveAsync(
            id,
            BaseVersion,
            User);
        return HandleMutation(result, id);
    }

    public async Task<IActionResult> OnPostPostAsync(Guid id)
    {
        return HandleMutation(await paymentService.PostAsync(id, BaseVersion, User), id);
    }

    public async Task<IActionResult> OnPostCancelAsync(Guid id)
    {
        var result = await paymentService.CancelAsync(
            id,
            BaseVersion,
            User);
        return HandleMutation(result, id);
    }

    public async Task<IActionResult> OnPostReverseAsync(Guid id)
    {
        if (new[] { nameof(BaseVersion), nameof(ReversalDate), nameof(ReversalReason) }
            .Any(key => ModelState.TryGetValue(key, out var entry) && entry.Errors.Count > 0))
            return HandleMutation(PaymentResult.Failure("Tanggal atau alasan reversal tidak valid."), id);
        return HandleMutation(await paymentService.ReverseAsync(new(id, BaseVersion, ReversalDate, ReversalReason ?? ""), User), id);
    }

    private IActionResult HandleMutation(
        PaymentResult result,
        Guid id)
    {
        if (!result.Succeeded)
        {
            TempData["Error"] = SOP.Localization.UiText.Messages(result.Errors ?? []);
            return RedirectToPage(
                "/Payments/Overview",
                new { type = "payment", id });
        }

        TempData["Success"] = $"Payment {result.Number} berhasil diproses.";
        return RedirectToPage(
            "/Payments/Overview",
            new { type = "payment", id = result.Id ?? id });
    }

    private async Task<bool> LoadPaymentAsync(Guid id)
    {
        var item = await (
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
            where payment.Id == id
            select new
            {
                Payment = payment,
                Branch = branch,
                Currency = currency,
                Method = method,
                Partner = partner
            }).SingleOrDefaultAsync();
        if (item is null)
        {
            return false;
        }

        TypeLabel = "Payment";
        Code = item.Payment.Number;
        Title = item.Partner is null
            ? item.Payment.Direction
            : item.Partner.Code + " - " + item.Partner.Name;
        Status = item.Payment.Status;
        CanPost = Status == PaymentStatuses.Approved && await permissionChecker.HasPermissionAsync(User, PermissionResources.Payment, PermissionActions.Post);
        BaseVersion = item.Payment.Version;
        ReversalDate = await BusinessDateClock.TodayAsync(db, item.Payment.BranchId);
        if (ReversalDate < item.Payment.ValueDate) ReversalDate = item.Payment.ValueDate;
        CanReverse = Status == PaymentStatuses.Posted && !item.Payment.ReversalOfPaymentId.HasValue &&
            await permissionChecker.HasPermissionAsync(User, PermissionResources.Payment, PermissionActions.Reverse);
        var paymentPolicy = await fieldAccess.GetPolicyAsync(User, PermissionResources.Payment);
        CanReverse = CanReverse && paymentPolicy.CanEdit("reversalDate") && paymentPolicy.CanEdit("reversalReason");
        if (item.Payment.Status == PaymentStatuses.Reversed)
        {
            var policy = paymentPolicy;
            CorrectionDate = policy.Protect("reversalDate", item.Payment.ReversalDate?.ToString("dd/MM/yyyy"));
            CorrectionReason = policy.Protect("reversalReason", item.Payment.ReversalReason);
            if (policy.Rules.TryGetValue("reversalJournalEntryId", out var journalRule) && journalRule.FormVisible &&
                (!journalRule.IsSensitive || journalRule.CanViewUnmasked) &&
                await permissionChecker.HasPermissionAsync(User, PermissionResources.GeneralJournal, PermissionActions.View) &&
                await db.JournalEntries.AnyAsync(x => x.Id == item.Payment.ReversalJournalEntryId))
                CorrectionJournalId = item.Payment.ReversalJournalEntryId;
        }
        var fields = new List<Field>
        {
            RF("Branch", item.Branch.Code + " - " + item.Branch.Name,
                "/MasterData/Overview", "branch", item.Branch.Id),
            RF("Currency", item.Currency.CurrencyCode + " - " + item.Currency.Name,
                "/MasterData/Overview", "currency", item.Currency.Id),
            RF("Payment Method", item.Method.Code + " - " + item.Method.Name,
                "/MasterData/Overview", "payment-method", item.Method.Id),
            F("Direction", item.Payment.Direction),
            F("Transaction Date", item.Payment.TransactionDate.ToString("dd/MM/yyyy")),
            F("Value Date", item.Payment.ValueDate.ToString("dd/MM/yyyy")),
            F("Amount", item.Payment.Amount.ToString("N2")),
            F("Applied", item.Payment.AppliedAmount.ToString("N2")),
            F("Unapplied", item.Payment.UnappliedAmount.ToString("N2")),
            F("Rate Snapshot", item.Payment.ExchangeRateSnapshot),
            F("Reference", item.Payment.ReferenceNumber),
            F("Catatan", item.Payment.Note),
            F("Version", item.Payment.Version)
        };
        if (item.Partner is not null)
        {
            fields.Insert(1, RF(
                "Business Partner",
                item.Partner.Code + " - " + item.Partner.Name,
                "/MasterData/Overview",
                "business-partner",
                item.Partner.Id));
        }
        if (item.Payment.CashBankAccountId is Guid accountId)
        {
            var account = await db.FinanceAccounts.AsNoTracking()
                .Where(x => x.Id == accountId)
                .Select(x => new { x.Id, x.AccountNumber, x.Name })
                .SingleOrDefaultAsync();
            if (account is not null)
            {
                fields.Add(RF(
                    "Cash/Bank Account",
                    account.AccountNumber + " - " + account.Name,
                    "/MasterData/Overview",
                    "finance-account",
                    account.Id));
            }
        }
        Fields = fields;

        var allocations = await (
            from allocation in db.PaymentAllocations.AsNoTracking()
            join openItem in db.OpenItems.AsNoTracking()
                on allocation.OpenItemId equals openItem.Id
            where allocation.PaymentId == id
            orderby allocation.LineNumber
            select new Row(
                openItem.Id,
                allocation.LineNumber.ToString("00"),
                openItem.SourceNumber,
                openItem.ItemType,
                $"{allocation.Amount:N2} - Discount {allocation.DiscountAmount:N2} - Write-off {allocation.WriteOffAmount:N2}",
                "/Payments/Overview",
                "open-item"))
            .ToListAsync();
        var instruments = await db.PaymentInstruments.AsNoTracking()
            .Where(x => x.PaymentId == id)
            .OrderBy(x => x.InstrumentNumber)
            .Select(x => new Row(
                x.Id,
                x.InstrumentNumber,
                x.InstrumentType,
                x.Status,
                $"{x.Amount:N2} - Due {x.DueDate:dd/MM/yyyy}",
                null,
                null))
            .ToListAsync();
        Relations =
        [
            new("allocation", "Allocation", allocations),
            new("instrument", "Instrument", instruments)
        ];

        var canEdit = await permissionChecker.HasPermissionAsync(
            User,
            PermissionResources.Payment,
            PermissionActions.Edit);
        CanEditPaymentDraft = item.Payment.Status == PaymentStatuses.Draft &&
            canEdit;
        CanAddAllocation = item.Payment.Status == PaymentStatuses.Draft &&
            canEdit;
        if (CanEditPaymentDraft)
        {
            Draft = new PaymentDraft(
                item.Payment.Direction,
                item.Payment.BranchId,
                item.Payment.BusinessPartnerId,
                item.Payment.CurrencyId,
                item.Payment.PaymentMethodId,
                item.Payment.CashBankAccountId,
                item.Payment.PartnerBankAccountId,
                item.Payment.TransactionDate,
                item.Payment.ValueDate,
                item.Payment.Amount,
                item.Payment.ExchangeRateSnapshot,
                item.Payment.ReferenceNumber,
                item.Payment.Note);
            await LoadDraftOptionsAsync();
        }
        CanSubmit = item.Payment.Status == PaymentStatuses.Draft &&
            await permissionChecker.HasPermissionAsync(
                User,
                PermissionResources.Payment,
                PermissionActions.Submit);
        CanApprove = item.Payment.Status == PaymentStatuses.PendingApproval &&
            !await db.WorkflowInstances.AnyAsync(x => x.Resource == PermissionResources.Payment && x.EntityId == item.Payment.Id && x.Status == "Running" && x.StartIdempotencyKey.StartsWith("document:")) &&
            await permissionChecker.HasPermissionAsync(
                User,
                PermissionResources.Payment,
                PermissionActions.Approve);
        CanCancel = item.Payment.Status is not PaymentStatuses.Cancelled and
                not PaymentStatuses.Reversed and not PaymentStatuses.Posted &&
            await permissionChecker.HasPermissionAsync(
                User,
                PermissionResources.Payment,
                PermissionActions.Cancel);
        return true;
    }

    private async Task<bool> LoadOpenItemAsync(Guid id)
    {
        var item = await (
            from openItem in db.OpenItems.AsNoTracking()
            join branch in db.Branches.AsNoTracking()
                on openItem.BranchId equals branch.Id
            join partner in db.BusinessPartners.AsNoTracking()
                on openItem.BusinessPartnerId equals partner.Id
            join currency in db.Currencies.AsNoTracking()
                on openItem.CurrencyId equals currency.Id
            where openItem.Id == id
            select new
            {
                OpenItem = openItem,
                Branch = branch,
                Partner = partner,
                Currency = currency
            }).SingleOrDefaultAsync();
        if (item is null)
        {
            return false;
        }

        TypeLabel = "Open Item";
        Code = item.OpenItem.Number;
        var source = F("Source", item.OpenItem.SourceType + " - " + item.OpenItem.SourceNumber);
        if (item.OpenItem.SourceType == "ForeignCurrencyOpening" && item.OpenItem.SourceId is { } openingId &&
            await permissionChecker.HasPermissionAsync(User, PermissionResources.GeneralJournal, PermissionActions.View))
        {
            var journalId = await (from opening in db.ForeignCurrencyOpenings.AsNoTracking()
                                   join journal in db.JournalEntries.AsNoTracking() on opening.JournalEntryId equals journal.Id
                                   where opening.Id == openingId
                                   select (Guid?)journal.Id).SingleOrDefaultAsync();
            if (journalId.HasValue)
            {
                OpeningSourceId = openingId;
                source = new Field(source.Label, source.Value, "/GeneralJournals/Overview", TargetId: journalId);
            }
        }
        Title = item.OpenItem.SourceNumber;
        Status = item.OpenItem.Status;
        BaseVersion = item.OpenItem.Version;
        Fields =
        [
            RF("Branch", item.Branch.Code + " - " + item.Branch.Name,
                "/MasterData/Overview", "branch", item.Branch.Id),
            RF("Business Partner", item.Partner.Code + " - " + item.Partner.Name,
                "/MasterData/Overview", "business-partner", item.Partner.Id),
            RF("Currency", item.Currency.CurrencyCode + " - " + item.Currency.Name,
                "/MasterData/Overview", "currency", item.Currency.Id),
            F("Tipe", item.OpenItem.ItemType),
            source,
            F("Document Date", item.OpenItem.DocumentDate.ToString("dd/MM/yyyy")),
            F("Due Date", item.OpenItem.DueDate.ToString("dd/MM/yyyy")),
            F("Original", item.OpenItem.OriginalAmount.ToString("N2")),
            F("Settled", item.OpenItem.SettledAmount.ToString("N2")),
            F("Outstanding", item.OpenItem.OutstandingAmount.ToString("N2")),
            F("Catatan", item.OpenItem.Note),
            F("Version", item.OpenItem.Version)
        ];

        var payments = await (
            from allocation in db.PaymentAllocations.AsNoTracking()
            join payment in db.Payments.AsNoTracking()
                on allocation.PaymentId equals payment.Id
            where allocation.OpenItemId == id
            orderby payment.Number, allocation.LineNumber
            select new Row(
                payment.Id,
                payment.Number,
                payment.Direction,
                payment.Status,
                $"{allocation.Amount:N2} - {payment.TransactionDate:dd/MM/yyyy}",
                "/Payments/Overview",
                "payment"))
            .ToListAsync();
        Relations = [new("payment", "Payment", payments)];
        return true;
    }

    private async Task LoadDraftOptionsAsync()
    {
        Branches = await db.Branches.AsNoTracking()
            .Where(x => x.IsActive)
            .OrderBy(x => x.Code)
            .Select(x => new Option(x.Id, x.Code, x.Name))
            .ToListAsync();
        Partners = await db.BusinessPartners.AsNoTracking()
            .Where(x => x.IsActive)
            .OrderBy(x => x.Code)
            .Select(x => new Option(x.Id, x.Code, x.Name))
            .ToListAsync();
        Currencies = await db.Currencies.AsNoTracking()
            .Where(x => x.IsActive && !x.IsDeleted)
            .OrderBy(x => x.CurrencyCode)
            .Select(x => new Option(x.Id, x.CurrencyCode, x.Name))
            .ToListAsync();
        Methods = await db.PaymentMethods.AsNoTracking()
            .Where(x => x.IsActive && !x.IsDeleted)
            .OrderBy(x => x.Code)
            .Select(x => new Option(x.Id, x.Code, x.Name))
            .ToListAsync();
        CashBankAccounts = await SOPDB.Finance.CashBankAccountPolicy.Eligible(db, Draft?.CurrencyId)
            .OrderBy(x => x.AccountNumber)
            .Select(x => new Option(x.Id, x.AccountNumber, x.Name))
            .ToListAsync();
        PartnerBankAccounts = await db.PartnerBankAccounts.AsNoTracking()
            .Where(x => x.IsActive && !x.IsDeleted)
            .OrderBy(x => x.Code)
            .Select(x => new Option(
                x.Id,
                x.Code,
                x.AccountHolderName + " - " + x.AccountNumberLast4))
            .ToListAsync();
    }

    private Task<bool> CanViewAsync()
        => permissionChecker.HasPermissionAsync(
            User,
            PermissionResources.Payment,
            PermissionActions.View);

    private static string Normalize(string? type) =>
        type?.Trim().ToLowerInvariant() == "open-item"
            ? "open-item"
            : "payment";

    private static Field F(string label, object? value)
        => new(label, value?.ToString() ?? "-");

    private static Field RF(
        string label,
        object? value,
        string targetPage,
        string targetType,
        Guid targetId)
        => new(
            label,
            value?.ToString() ?? "-",
            targetPage,
            targetType,
            targetId);

    public Guid? OpeningSourceId { get; private set; }

    public sealed record Field(
        string Label,
        string Value,
        string? TargetPage = null,
        string? TargetType = null,
        Guid? TargetId = null);

    public sealed record PaymentDraft(
        string Direction,
        Guid BranchId,
        Guid? BusinessPartnerId,
        Guid CurrencyId,
        Guid PaymentMethodId,
        Guid? CashBankAccountId,
        Guid? PartnerBankAccountId,
        DateOnly TransactionDate,
        DateOnly ValueDate,
        decimal Amount,
        decimal ExchangeRateSnapshot,
        string? ReferenceNumber,
        string? Note);

    public sealed record Relation(
        string Key,
        string Label,
        IReadOnlyList<Row> Items);

    public sealed record Row(
        Guid Id,
        string Code,
        string Name,
        string Category,
        string Summary,
        string? TargetPage,
        string? TargetType);

    public sealed record Option(Guid Id, string Code, string Name);
}
