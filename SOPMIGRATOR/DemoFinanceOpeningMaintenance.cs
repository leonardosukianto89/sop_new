using System.Data;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using SOPDB.Finance;
using SOPDB.Persistence;
using SOPDB.Services;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Core;
using SOPMODEL.Entities.Distribution;
using SOPMODEL.Entities.Finance;
using SOPMODEL.Entities.Integration;
using SOPMODEL.Entities.MasterData;
using SOPMODEL.Entities.Purchasing;
using SOPMODEL.Entities.Sales;

namespace SOPMIGRATOR;

/// <summary>Explicit, bounded import of the legacy demo control-account opening. Never a startup hook.</summary>
public static class DemoFinanceOpeningMaintenance
{
    public const string RecognitionAction = "CORRECT_DEMO_PAYMENT_RECOGNITION";
    public sealed record OpeningLine(Guid AccountId, string Role, decimal Debit, decimal Credit);
    public sealed record Opening(Guid Id, string Key, Guid SourceId, string SourceType, string Number, Guid BranchId,
        Guid PartnerId, Guid PeriodId, DateOnly Date, decimal OriginalAmount, decimal RecordedTax, OpeningLine[] Lines);
    public sealed record RecognitionCorrection(Guid EventId, Guid PaymentId, Guid OpenItemId, string PaymentNumber,
        DateOnly Date, decimal Amount, long ItemVersion);
    public sealed record Plan(string Hash, Guid CompanyId, Guid CurrencyId, Guid EquityId, DateOnly AsOf,
        Opening[] Openings, RecognitionCorrection[] Corrections, ControlBalanceRow[] Before, ControlBalanceRow[] Predicted)
    {
        public bool HasChanges => Openings.Length + Corrections.Length > 0;
    }
    public sealed record Result(bool Changed, string PlanHash, Guid[] JournalIds, int RecognitionCorrections, ControlBalanceRow[] Balances);
    private sealed record State(Company Company, Branch[] Branches, OpenItem[] Items, OpenItemSettlementEvent[] Events,
        Payment[] Payments, PaymentAllocation[] Allocations, PaymentInstrument[] Instruments, SalesInvoice[] Sales, SupplierInvoice[] Purchases,
        JournalEntry[] Journals, JournalEntryLine[] JournalLines, OperationalAccountMapping[] Mappings,
        FinanceAccount[] Accounts, FinanceAccountType[] Types, FiscalPeriod[] Periods, FiscalYear[] Years,
        FiscalPeriodModuleLock[] Locks, AuditLog[] ImportAudits);

    public static async Task<Plan> PreviewAsync(ApplicationDbContext db, Guid actor, Guid company, Guid equity, DateOnly asOf,
        CancellationToken token = default)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, token);
        await AdministratorAsync(db, actor, token);
        var plan = Build(await ReadAsync(db, company, token), equity, asOf);
        await transaction.CommitAsync(token); return plan;
    }

    public static async Task<Result> ApplyAsync(ApplicationDbContext db, Guid actor, Guid company, Guid equity, DateOnly asOf,
        string expectedHash, string reason, bool confirmed, CancellationToken token = default)
    {
        if (!confirmed || string.IsNullOrWhiteSpace(reason) || reason.Trim().Length is < 8 or > 400 || !Regex.IsMatch(expectedHash, "^[A-F0-9]{64}$"))
            throw new InvalidOperationException("A preview hash, an 8–400 character reason and explicit confirmation are required.");
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, token);
        var principal = await AdministratorAsync(db, actor, token);
        var key = "demo-finance-opening:" + expectedHash;
        var requestHash = Hash(new { Company = company, Equity = equity, AsOf = asOf, Preview = expectedHash });
        var replay = await db.IdempotencyKeys.AsNoTracking().SingleOrDefaultAsync(x => x.OwnerType == IntegrationOwnerTypes.User && x.OwnerId == actor.ToString() && x.Key == key, token);
        if (replay is not null)
        {
            if (replay.RequestHash != requestHash) throw new InvalidOperationException("Opening parameters differ from the recorded request.");
            var previous = JsonSerializer.Deserialize<Result>(replay.ResponseBodyJson!) ?? throw new InvalidOperationException("Opening result unavailable.");
            await transaction.CommitAsync(token); return previous with { Changed = false };
        }
        var state = await ReadAsync(db, company, token); var plan = Build(state, equity, asOf);
        if (plan.Hash != expectedHash) throw new InvalidOperationException("VERSION_CONFLICT: Finance opening preview is stale. Create a fresh preview.");
        if (!plan.HasChanges) { await transaction.CommitAsync(token); return new(false, plan.Hash, [], 0, plan.Before); }
        var now = DateTime.UtcNow;
        foreach (var group in plan.Corrections.GroupBy(x => x.OpenItemId))
        {
            var item = await db.OpenItems.IgnoreQueryFilters().SingleAsync(x => x.Id == group.Key, token);
            if (group.Any(x => x.ItemVersion != item.Version)) throw new InvalidOperationException("VERSION_CONFLICT: Opening item changed.");
            item.SettledAmount -= group.Sum(x => x.Amount);
            if (item.SettledAmount < item.NonCashSettledAmount) throw new InvalidOperationException("A cash recognition correction cannot consume noncash settlement.");
            item.Status = item.SettledAmount == 0 ? OpenItemStatuses.Open : item.SettledAmount == item.OriginalAmount ? OpenItemStatuses.Settled : OpenItemStatuses.PartiallySettled;
            item.UpdatedAt = now; item.UpdatedBy = actor; item.Version++;
        }
        foreach (var correction in plan.Corrections)
            db.OpenItemSettlementEvents.Add(new() { Id = correction.EventId, OpenItemId = correction.OpenItemId, SourceType = "Payment",
                SourceId = correction.PaymentId, SourceNumber = correction.PaymentNumber, EffectiveDate = correction.Date,
                Amount = -correction.Amount, CreatedAt = now, CreatedBy = actor });
        foreach (var group in plan.Corrections.GroupBy(x => x.PaymentId))
            db.AuditLogs.Add(new() { ActorUserId = actor, ActorName = principal.Identity!.Name!, Action = RecognitionAction,
                Resource = "PAYMENT", EntityId = group.Key.ToString(),
                Summary = "Corrected imported AR reduction before cash posting; payment and instruments preserved. " + reason.Trim(),
                BeforeJson = JsonSerializer.Serialize(new { Payment = state.Payments.Single(x => x.Id == group.Key), Allocations = state.Allocations.Where(x => x.PaymentId == group.Key) }),
                AfterJson = JsonSerializer.Serialize(new { plan.Hash, Corrections = group.ToArray(), Recognition = "Settlement remains reserved until normal payment posting" }) });
        foreach (var opening in plan.Openings)
        {
            var total = opening.Lines.Sum(x => x.Debit);
            var header = new JournalEntry { Id = opening.Id, Number = "FINOPEN-" + opening.Id.ToString("N")[..20].ToUpperInvariant(),
                BranchId = opening.BranchId, FiscalPeriodId = opening.PeriodId, CurrencyId = plan.CurrencyId,
                DocumentDate = opening.Date, PostingDate = opening.Date, SourceType = JournalEntrySources.Opening,
                SourceId = opening.SourceId, SourceNumber = opening.Number, IdempotencyKey = opening.Key,
                Description = "Imported demo control-account opening " + opening.Number + ": " + reason.Trim(),
                TotalDebit = total, TotalCredit = total, Status = JournalEntryStatuses.Posted,
                CreatedBy = actor, UpdatedBy = actor, CreatedAt = now, UpdatedAt = now, ApprovedAt = now, ApprovedBy = actor, PostedAt = now, PostedBy = actor,
                CustomData = JsonSerializer.Serialize(new { Import = "DemoFinanceOpening", plan.Hash, opening.SourceType,
                    opening.OriginalAmount, opening.RecordedTax, Recognition = "Historical opening; no new revenue, cash, receipt or inventory movement" }) };
            db.JournalEntries.Add(header);
            var sequence = 0;
            foreach (var line in opening.Lines)
                db.JournalEntryLines.Add(new() { JournalEntryId = header.Id, LineNumber = ++sequence, FinanceAccountId = line.AccountId,
                    BusinessPartnerId = opening.PartnerId, CurrencyId = plan.CurrencyId, DebitAmount = line.Debit, CreditAmount = line.Credit,
                    BaseDebitAmount = line.Debit, BaseCreditAmount = line.Credit, ExchangeRateSnapshot = 1,
                    CreatedBy = actor, CreatedAt = now, Description = line.Role });
        }
        foreach (var id in plan.Openings.SelectMany(x => x.Lines).Select(x => x.AccountId).Distinct())
        {
            var account = await db.FinanceAccounts.SingleAsync(x => x.Id == id, token);
            if (!account.HasPostedActivity) { account.HasPostedActivity = true; account.FirstPostedAt = now; account.Version++; }
        }
        await db.SaveChangesAsync(token);
        var after = await ReadAsync(db, company, token);
        foreach (var original in state.Items)
        {
            var current = after.Items.Single(x => x.Id == original.Id);
            var corrected = plan.Corrections.Where(x => x.OpenItemId == original.Id).Sum(x => x.Amount);
            var expected = JsonSerializer.Deserialize<OpenItem>(JsonSerializer.Serialize(original))!;
            if (corrected != 0)
            {
                expected.SettledAmount -= corrected;
                expected.Status = expected.SettledAmount == 0 ? OpenItemStatuses.Open : expected.SettledAmount == expected.OriginalAmount ? OpenItemStatuses.Settled : OpenItemStatuses.PartiallySettled;
                expected.Version++; expected.UpdatedBy = actor; expected.UpdatedAt = current.UpdatedAt;
                if (current.UpdatedAt < now.AddSeconds(-1) || current.UpdatedAt > DateTime.UtcNow.AddSeconds(1))
                    throw new InvalidOperationException("Recognition correction must retain its actual update time.");
            }
            Preserve(expected, current, "opening item identity, original amounts, dates and uncorrected settlements");
        }
        Preserve(state.Payments, after.Payments, "payments"); Preserve(state.Allocations, after.Allocations, "allocations");
        Preserve(state.Instruments, after.Instruments, "instruments"); Preserve(state.Sales, after.Sales, "sales invoices"); Preserve(state.Purchases, after.Purchases, "supplier invoices");
        var oldJournalIds = state.Journals.Select(x => x.Id).ToHashSet(); var oldEventIds = state.Events.Select(x => x.Id).ToHashSet();
        Preserve(state.Journals, after.Journals.Where(x => oldJournalIds.Contains(x.Id)).ToArray(), "existing journals");
        Preserve(state.JournalLines, after.JournalLines.Where(x => oldJournalIds.Contains(x.JournalEntryId)).ToArray(), "existing journal lines");
        Preserve(state.Events, after.Events.Where(x => oldEventIds.Contains(x.Id)).ToArray(), "existing settlement events");
        var balances = Balances(after, asOf);
        if (balances.Any(x => !x.Reconciled)) throw new InvalidOperationException("Opening import left an unexplained control-account variance.");
        var result = new Result(true, plan.Hash, plan.Openings.Select(x => x.Id).ToArray(), plan.Corrections.Length, balances);
        db.IdempotencyKeys.Add(new() { OwnerType = IntegrationOwnerTypes.User, OwnerId = actor.ToString(), Key = key, Method = "POST",
            RequestPath = "/maintenance/demo-finance-opening", RequestHash = requestHash, Resource = "GENERAL_JOURNAL", EntityId = company.ToString(),
            Status = IdempotencyKeyStatuses.Completed, ResponseStatusCode = 200, ResponseBodyJson = JsonSerializer.Serialize(result),
            CreatedAt = now, LastSeenAt = now, CompletedAt = now, ExpiresAt = now.AddYears(10) });
        await new AuditService(db).WriteAsync(principal, "IMPORT_DEMO_FINANCE_OPENING", "GENERAL_JOURNAL", company.ToString(),
            "Imported documented AR/AP opening and corrected premature demo receipt recognition. " + reason.Trim(), new { plan.Hash, plan.Before },
            new { Plan = plan, Result = result }, cancellationToken: token, retainFullPayload: true);
        await transaction.CommitAsync(token); return result;
    }

    private static Plan Build(State state, Guid equity, DateOnly asOf)
    {
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, TimeZoneInfo.FindSystemTimeZoneById(state.Company.Timezone)));
        if (asOf == default || asOf > today || state.Items.Length > 1000 || state.Journals.Length > 5000 || state.Events.Length > 10000)
            throw new InvalidOperationException("Finance opening import is bounded to the current or historical demo baseline.");
        Account(state, equity, "Equity");
        var mapping = state.Mappings.ToDictionary(x => x.Role, x => x.FinanceAccountId);
        foreach (var role in new[] { "AR", "AP" })
        {
            if (!mapping.TryGetValue(role, out var id)) throw new InvalidOperationException("Missing opening account mapping: " + role);
            Account(state, id, role == "AR" ? "Asset" : "Liability");
            if (id == equity) throw new InvalidOperationException("Control and equity accounts must differ.");
        }
        var before = Balances(state, asOf);
        if (before.Any(x => x.IncompleteHistories > 0 || x.ForeignCurrencyItems > 0))
            throw new InvalidOperationException("Reconcile immutable event history and foreign-currency carrying values before this IDR demo import.");
        var corrections = new List<RecognitionCorrection>();
        foreach (var payment in state.Payments.Where(x => x.Status == PaymentStatuses.Approved && x.TransactionDate <= asOf))
        {
            var events = state.Events.Where(x => x.SourceType == "Payment" && x.SourceId == payment.Id).ToArray();
            if (events.Sum(x => x.Amount) == 0) continue;
            var allocations = state.Allocations.Where(x => x.PaymentId == payment.Id && !x.IsDeleted).ToArray();
            if (!Regex.IsMatch(payment.Number, "^PAY[0-9]{5}$") || payment.Direction != PaymentDirections.Inbound ||
                payment.CurrencyId != state.Company.BaseCurrencyId || payment.ExchangeRateSnapshot != 1 || payment.FeeAmount != 0 ||
                payment.Amount != payment.AppliedAmount || allocations.Sum(x => x.Amount) != payment.Amount || events.Length != allocations.Length ||
                !state.ImportAudits.Any(x => x.Action == "IMPORT_PAYMENT_SETTLEMENT" && x.EntityId == payment.Id.ToString()) ||
                state.Journals.Any(x => x.SourceId == payment.Id) || payment.PostedAt.HasValue || payment.ReversalDate.HasValue)
                throw new InvalidOperationException("Premature settlement cannot be unambiguously corrected: " + payment.Number);
            foreach (var allocation in allocations)
            {
                var item = state.Items.Single(x => x.Id == allocation.OpenItemId);
                if (item.SourceId.HasValue || !Regex.IsMatch(item.SourceNumber, "^INV-DEMO-[0-9]{4}$") || item.ItemType != OpenItemTypes.Receivable ||
                    item.SourceType != "SalesInvoice" || item.CurrencyId != payment.CurrencyId || item.BranchId != payment.BranchId || item.BusinessPartnerId != payment.BusinessPartnerId ||
                    item.NonCashSettledAmount != 0 || item.SettledAmount < allocation.Amount || allocation.Amount <= 0 || allocation.FeeAmount != 0 ||
                    allocation.DiscountAmount != 0 || allocation.WriteOffAmount != 0 || allocation.RealizedFxGainLoss != 0 || allocation.ExchangeRateSnapshot != 1 ||
                    events.Count(x => x.OpenItemId == item.Id && x.Amount == allocation.Amount && x.EffectiveDate == payment.TransactionDate && x.SourceNumber == payment.Number) != 1)
                    throw new InvalidOperationException("Imported receipt recognition differs from its allocation evidence.");
                corrections.Add(new(Id("recognition:" + allocation.Id.ToString("N")), payment.Id, item.Id, payment.Number, payment.TransactionDate, allocation.Amount, item.Version));
            }
            Period(state, payment.TransactionDate);
        }
        var openings = new List<Opening>();
        var posted = state.Journals.Where(x => x.Status is JournalEntryStatuses.Posted or JournalEntryStatuses.Reversed).ToArray();
        foreach (var item in state.Items.Where(x => x.Status != OpenItemStatuses.Cancelled && x.DocumentDate <= asOf &&
                     x.ItemType is OpenItemTypes.Receivable or OpenItemTypes.Payable))
        {
            var side = item.ItemType == OpenItemTypes.Receivable ? "AR" : "AP";
            var source = item.SourceId ?? item.Id;
            var key = item.SourceId.HasValue ? ControlBalanceReconciliation.OpeningInvoiceKey(source) : ControlBalanceReconciliation.OpeningItemKey(item.Id);
            if (posted.Any(x => x.IdempotencyKey == key || item.SourceId.HasValue && x.SourceId == item.SourceId)) continue;
            if (state.Journals.Any(x => x.IdempotencyKey == key || x.SourceId == source))
                throw new InvalidOperationException("An existing unposted or conflicting journal requires explicit source correction: " + item.Number);
            if (item.CurrencyId != state.Company.BaseCurrencyId || item.OriginalAmount <= 0 || item.DueDate < item.DocumentDate ||
                !state.Branches.Any(x => x.Id == item.BranchId)) throw new InvalidOperationException("Opening item does not match the base-currency demo source.");
            decimal tax = 0;
            if (item.SourceId is { } sourceId)
            {
                if (side == "AR")
                {
                    var invoice = state.Sales.SingleOrDefault(x => x.Id == sourceId && x.Status == SalesInvoiceStatuses.Approved && Regex.IsMatch(x.Number, "^SI-2026-000[1-5]$"));
                    if (invoice is null || invoice.OpenItemId != item.Id || invoice.Number != item.SourceNumber || item.SourceType != "SalesInvoice" ||
                        invoice.InvoiceDate != item.DocumentDate || invoice.BranchId != item.BranchId || invoice.CustomerId != item.BusinessPartnerId || invoice.CurrencyId != item.CurrencyId ||
                        invoice.TotalAmount != item.OriginalAmount || invoice.ExchangeRateSnapshot != 1 || invoice.TotalAmount != invoice.SubtotalAmount - invoice.DiscountAmount + invoice.FreightAmount + invoice.TaxAmount ||
                        !string.IsNullOrEmpty(invoice.TaxCalculationSnapshotJson)) throw new InvalidOperationException("Sales invoice is not a supported imported opening source: " + item.Number);
                    tax = invoice.TaxAmount;
                }
                else
                {
                    var invoice = state.Purchases.SingleOrDefault(x => x.Id == sourceId && x.Status == SupplierInvoiceStatuses.Approved && Regex.IsMatch(x.Number, "^API0000[1-5]$"));
                    if (invoice is null || invoice.OpenItemId != item.Id || invoice.Number != item.SourceNumber || item.SourceType != "SupplierInvoice" ||
                        invoice.InvoiceDate != item.DocumentDate || invoice.BranchId != item.BranchId || invoice.SupplierId != item.BusinessPartnerId || invoice.CurrencyId != item.CurrencyId ||
                        invoice.TotalAmount != item.OriginalAmount || invoice.TotalAmount != invoice.SubtotalAmount + invoice.FreightAmount + invoice.TaxAmount ||
                        !string.IsNullOrEmpty(invoice.TaxCalculationSnapshotJson)) throw new InvalidOperationException("Supplier invoice is not a supported imported opening source: " + item.Number);
                    tax = invoice.TaxAmount;
                }
            }
            else if (item.SourceType != (side == "AR" ? "SalesInvoice" : "SupplierInvoice") ||
                     !Regex.IsMatch(item.SourceNumber, side == "AR" ? "^INV-DEMO-[0-9]{4}$" : "^BILL-DEMO-[0-9]{4}$"))
                throw new InvalidOperationException("Unlinked item lacks a recognized imported opening reference: " + item.Number);
            if (tax < 0 || tax >= item.OriginalAmount) throw new InvalidOperationException("Recorded opening tax must reconcile with its invoice total.");
            var lines = new List<OpeningLine>();
            if (side == "AR") { lines.Add(new(mapping[side], side, item.OriginalAmount, 0)); lines.Add(new(equity, "OPENING_EQUITY", 0, item.OriginalAmount - tax)); }
            else { lines.Add(new(equity, "OPENING_EQUITY", item.OriginalAmount - tax, 0)); lines.Add(new(mapping[side], side, 0, item.OriginalAmount)); }
            if (tax != 0)
            {
                var role = side == "AR" ? "OUTPUT_TAX" : "INPUT_TAX";
                if (!mapping.TryGetValue(role, out var account)) throw new InvalidOperationException("Missing recorded opening tax mapping: " + role);
                Account(state, account, side == "AR" ? "Liability" : "Asset");
                if (account == equity || account == mapping[side]) throw new InvalidOperationException("Opening tax, equity and control mappings must differ.");
                lines.Add(new(account, role, side == "AP" ? tax : 0, side == "AR" ? tax : 0));
            }
            openings.Add(new(Id(key), key, source, item.SourceType, item.SourceNumber, item.BranchId, item.BusinessPartnerId,
                Period(state, item.DocumentDate), item.DocumentDate, item.OriginalAmount, tax, lines.ToArray()));
        }
        var predictedItems = JsonSerializer.Deserialize<OpenItem[]>(JsonSerializer.Serialize(state.Items))!;
        foreach (var item in predictedItems)
        {
            item.SettledAmount -= corrections.Where(x => x.OpenItemId == item.Id).Sum(x => x.Amount);
            if (item.Status == OpenItemStatuses.Settled && item.SettledAmount < item.OriginalAmount) item.Status = item.SettledAmount == 0 ? OpenItemStatuses.Open : OpenItemStatuses.PartiallySettled;
        }
        var predictedEvents = state.Events.Concat(corrections.Select(x => new OpenItemSettlementEvent { Id = x.EventId, OpenItemId = x.OpenItemId,
            SourceType = "Payment", SourceId = x.PaymentId, SourceNumber = x.PaymentNumber, EffectiveDate = x.Date, Amount = -x.Amount })).ToArray();
        var predictedJournals = state.Journals.Concat(openings.Select(x => new JournalEntry { Id = x.Id, BranchId = x.BranchId, PostingDate = x.Date,
            SourceType = JournalEntrySources.Opening, SourceId = x.SourceId, IdempotencyKey = x.Key, Status = JournalEntryStatuses.Posted })).ToArray();
        var predictedLines = state.JournalLines.Concat(openings.SelectMany(x => x.Lines.Select(line => new JournalEntryLine {
            JournalEntryId = x.Id, FinanceAccountId = line.AccountId, BaseDebitAmount = line.Debit, BaseCreditAmount = line.Credit }))).ToArray();
        var predicted = Balances(state with { Items = predictedItems, Events = predictedEvents, Journals = predictedJournals, JournalLines = predictedLines }, asOf);
        if (predicted.Any(x => !x.Reconciled)) throw new InvalidOperationException("Source-supported openings do not explain every AR/AP variance; no balancing plug will be created.");
        return new(Hash(new { State = state, Equity = equity, AsOf = asOf }), state.Company.Id, state.Company.BaseCurrencyId, equity, asOf,
            openings.ToArray(), corrections.ToArray(), before, predicted);
    }

    private static ControlBalanceRow[] Balances(State state, DateOnly asOf)
    {
        var mappings = state.Mappings.ToDictionary(x => x.Role, x => x.FinanceAccountId);
        if (!mappings.ContainsKey("AR") || !mappings.ContainsKey("AP")) throw new InvalidOperationException("AR/AP mappings are required.");
        return state.Branches.SelectMany(branch => new[] { "AR", "AP" }.Select(side =>
            ControlBalanceReconciliation.Calculate(branch.Id, state.Company.BaseCurrencyId, side, mappings[side], asOf,
                state.Items, state.Events, state.Journals, state.JournalLines))).ToArray();
    }

    private static void Account(State state, Guid id, string type)
    {
        var account = state.Accounts.SingleOrDefault(x => x.Id == id && !x.IsDeleted && x.Status == FinanceAccountStatuses.Active && x.IsPostable);
        if (account is null || account.CurrencyId.HasValue && account.CurrencyId != state.Company.BaseCurrencyId ||
            !state.Types.Any(x => x.Id == account.AccountTypeId && x.IsActive && x.SystemType == type))
            throw new InvalidOperationException("Opening requires an active postable " + type + " account in the company base currency.");
    }

    private static Guid Period(State state, DateOnly date)
    {
        var period = state.Periods.SingleOrDefault(x => !x.IsDeleted && x.StartDate <= date && x.EndDate >= date);
        if (period is null || period.Status != FiscalPeriodStatuses.Open ||
            !state.Years.Any(x => x.Id == period.FiscalYearId && !x.IsDeleted && x.Status == FiscalYearStatuses.Open) ||
            state.Locks.Any(x => !x.IsDeleted && x.FiscalPeriodId == period.Id && x.Module == FiscalModules.Finance && x.Status != FiscalPeriodStatuses.Open))
            throw new InvalidOperationException("Opening date requires an open finance year, period and module.");
        return period.Id;
    }

    private static async Task<ClaimsPrincipal> AdministratorAsync(ApplicationDbContext db, Guid actor, CancellationToken token)
    {
        if (!db.Database.IsRelational() || !await db.SystemSettings.AnyAsync(x => x.SettingKey == "setup.mode" && x.Value == "Demo", token))
            throw new InvalidOperationException("An explicitly configured relational demo database is required.");
        var user = await db.Users.AsNoTracking().SingleOrDefaultAsync(x => x.Id == actor && x.IsBuiltinAdmin && !x.IsDeleted && x.Status == "Active", token)
            ?? throw new UnauthorizedAccessException("An active built-in administrator is required.");
        return new(new ClaimsIdentity([new(ClaimTypes.NameIdentifier, actor.ToString()), new(ClaimTypes.Name, user.UserName ?? user.FullName)], "DemoFinanceOpeningMaintenance"));
    }

    private static async Task<State> ReadAsync(ApplicationDbContext db, Guid companyId, CancellationToken token)
    {
        var company = await db.Companies.IgnoreQueryFilters().AsNoTracking().SingleOrDefaultAsync(x => x.Id == companyId && x.IsActive && !x.IsDeleted, token)
            ?? throw new InvalidOperationException("An active demo company is required.");
        if (!await db.Currencies.AnyAsync(x => x.Id == company.BaseCurrencyId && x.CurrencyCode == "IDR", token))
            throw new InvalidOperationException("This bounded demo opening import requires IDR base currency.");
        var branches = await db.Branches.IgnoreQueryFilters().AsNoTracking().Where(x => x.CompanyId == companyId).OrderBy(x => x.Id).ToArrayAsync(token);
        var ids = branches.Select(x => x.Id).ToArray();
        var items = await db.OpenItems.IgnoreQueryFilters().AsNoTracking().Where(x => ids.Contains(x.BranchId)).OrderBy(x => x.Id).ToArrayAsync(token);
        var itemIds = items.Select(x => x.Id).ToArray();
        var payments = await db.Payments.IgnoreQueryFilters().AsNoTracking().Where(x => ids.Contains(x.BranchId)).OrderBy(x => x.Id).ToArrayAsync(token);
        var paymentIds = payments.Select(x => x.Id).ToArray();
        var journals = await db.JournalEntries.IgnoreQueryFilters().AsNoTracking().Where(x => ids.Contains(x.BranchId)).OrderBy(x => x.Id).ToArrayAsync(token);
        var journalIds = journals.Select(x => x.Id).ToArray();
        return new(company, branches, items,
            await db.OpenItemSettlementEvents.IgnoreQueryFilters().AsNoTracking().Where(x => itemIds.Contains(x.OpenItemId)).OrderBy(x => x.Id).ToArrayAsync(token), payments,
            await db.PaymentAllocations.IgnoreQueryFilters().AsNoTracking().Where(x => paymentIds.Contains(x.PaymentId) || itemIds.Contains(x.OpenItemId)).OrderBy(x => x.Id).ToArrayAsync(token),
            await db.PaymentInstruments.IgnoreQueryFilters().AsNoTracking().Where(x => paymentIds.Contains(x.PaymentId)).OrderBy(x => x.Id).ToArrayAsync(token),
            await db.SalesInvoices.IgnoreQueryFilters().AsNoTracking().Where(x => ids.Contains(x.BranchId)).OrderBy(x => x.Id).ToArrayAsync(token),
            await db.SupplierInvoices.IgnoreQueryFilters().AsNoTracking().Where(x => ids.Contains(x.BranchId)).OrderBy(x => x.Id).ToArrayAsync(token), journals,
            await db.JournalEntryLines.IgnoreQueryFilters().AsNoTracking().Where(x => journalIds.Contains(x.JournalEntryId)).OrderBy(x => x.Id).ToArrayAsync(token),
            await db.OperationalAccountMappings.AsNoTracking().OrderBy(x => x.Id).ToArrayAsync(token),
            await db.FinanceAccounts.IgnoreQueryFilters().AsNoTracking().OrderBy(x => x.Id).ToArrayAsync(token),
            await db.FinanceAccountTypes.AsNoTracking().OrderBy(x => x.Id).ToArrayAsync(token),
            await db.FiscalPeriods.IgnoreQueryFilters().AsNoTracking().OrderBy(x => x.Id).ToArrayAsync(token),
            await db.FiscalYears.IgnoreQueryFilters().AsNoTracking().OrderBy(x => x.Id).ToArrayAsync(token),
            await db.FiscalPeriodModuleLocks.IgnoreQueryFilters().AsNoTracking().OrderBy(x => x.Id).ToArrayAsync(token),
            await db.AuditLogs.AsNoTracking().Where(x => x.Resource == "PAYMENT" && (x.Action == "IMPORT_PAYMENT_SETTLEMENT" || x.Action == RecognitionAction)).OrderBy(x => x.Id).ToArrayAsync(token));
    }

    private static void Preserve<T>(T before, T after, string description)
    { if (Hash(before) != Hash(after)) throw new InvalidOperationException("Opening import must preserve " + description + "."); }
    private static string Hash(object? value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(value))));
    private static Guid Id(string key) => new(SHA256.HashData(Encoding.UTF8.GetBytes("demo-finance-opening:" + key)).AsSpan(0, 16));
}
