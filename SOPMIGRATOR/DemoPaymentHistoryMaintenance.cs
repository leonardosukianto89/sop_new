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

namespace SOPMIGRATOR;

/// <summary>
/// Explicit recovery of imported demo receipts whose allocations already reduced
/// AR before the posting/event model existed. This imports history, not cash.
/// Posting still requires normal permission, open periods and cleared instruments.
/// Never run during startup or seeding.
/// Does not settle an item again or change an allocation, invoice or stock record.
/// </summary>
public static class DemoPaymentHistoryMaintenance
{
    public sealed record Receipt(Guid Id, string Number, long Version, DateOnly Date, decimal Amount);
    public sealed record Settlement(Guid Id, Guid PaymentId, Guid OpenItemId, decimal Amount, DateOnly Date);
    public sealed record Plan(string Hash, Guid CompanyId, Receipt[] Receipts, Settlement[] Settlements)
    {
        public bool HasChanges => Receipts.Length != 0;
    }
    public sealed record Result(bool Changed, string PlanHash, Guid[] PaymentIds, int SettlementEvents);
    private sealed record State(Company Company, Branch[] Branches, OpenItem[] Items, OpenItemSettlementEvent[] Events,
        Payment[] Payments, PaymentAllocation[] Allocations, PaymentMethod[] Methods, PaymentInstrument[] Instruments,
        JournalEntry[] Journals, JournalEntryLine[] JournalLines, OperationalAccountMapping[] Mappings,
        FinanceAccount[] Accounts, FinanceAccountType[] Types, FinanceAccountSubtype[] Subtypes,
        FiscalPeriod[] Periods, FiscalYear[] Years, FiscalPeriodModuleLock[] Locks);

    public static async Task<Plan> PreviewAsync(ApplicationDbContext db, Guid actor, Guid company, CancellationToken token = default)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, token);
        await AdministratorAsync(db, actor, token);
        var plan = Build(await ReadAsync(db, company, token));
        await transaction.CommitAsync(token);
        return plan;
    }

    public static async Task<Result> ApplyAsync(ApplicationDbContext db, Guid actor, Guid company,
        string expectedHash, string reason, bool confirmed, CancellationToken token = default)
    {
        if (!confirmed || string.IsNullOrWhiteSpace(reason) || reason.Trim().Length is < 8 or > 400 ||
            !Regex.IsMatch(expectedHash, "^[A-F0-9]{64}$"))
            throw new InvalidOperationException("A preview hash, an 8–400 character reason and explicit confirmation are required.");
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, token);
        var principal = await AdministratorAsync(db, actor, token);
        var key = "demo-payment-history:" + expectedHash;
        var replay = await db.IdempotencyKeys.AsNoTracking().SingleOrDefaultAsync(x => x.OwnerType == IntegrationOwnerTypes.User &&
            x.OwnerId == actor.ToString() && x.Key == key, token);
        if (replay is not null)
        {
            if (replay.RequestHash != Hash(new { Company = company, Preview = expectedHash }))
                throw new InvalidOperationException("Recovery parameters differ from the recorded request.");
            var previous = JsonSerializer.Deserialize<Result>(replay.ResponseBodyJson!) ?? throw new InvalidOperationException("Recovery result unavailable.");
            await transaction.CommitAsync(token); return previous with { Changed = false };
        }
        var before = await ReadAsync(db, company, token);
        var plan = Build(before);
        if (plan.Hash != expectedHash) throw new InvalidOperationException("VERSION_CONFLICT: Payment recovery preview is stale. Create a fresh preview.");
        if (!plan.HasChanges) { await transaction.CommitAsync(token); return new(false, plan.Hash, [], 0); }
        var now = DateTime.UtcNow;
        foreach (var receipt in plan.Receipts)
        {
            var payment = await db.Payments.IgnoreQueryFilters().SingleAsync(x => x.Id == receipt.Id, token);
            if (payment.Version != receipt.Version || payment.Status != PaymentStatuses.Approved)
                throw new InvalidOperationException("VERSION_CONFLICT: Imported receipt changed during recovery.");
            db.AuditLogs.Add(new AuditLog { ActorUserId = actor, ActorName = principal.Identity!.Name!,
                Action = "IMPORT_PAYMENT_SETTLEMENT", Resource = "PAYMENT", EntityId = payment.Id.ToString(),
                Summary = "Imported existing settlement history; no cash posting. " + reason.Trim(),
                BeforeJson = JsonSerializer.Serialize(receipt),
                AfterJson = JsonSerializer.Serialize(new { plan.Hash, Settlements = plan.Settlements.Where(x => x.PaymentId == receipt.Id) }) });
        }
        foreach (var settlement in plan.Settlements)
        {
            var receipt = plan.Receipts.Single(x => x.Id == settlement.PaymentId);
            db.OpenItemSettlementEvents.Add(new() { Id = settlement.Id, OpenItemId = settlement.OpenItemId,
                SourceType = "Payment", SourceId = receipt.Id, SourceNumber = receipt.Number,
                EffectiveDate = settlement.Date, Amount = settlement.Amount, CreatedAt = now, CreatedBy = actor });
        }
        // Existing AR reductions are not applied again. In particular, a received
        // cheque remains Approved until the user clears it and posts normally.
        await db.SaveChangesAsync(token);
        var ids = plan.Receipts.Select(x => x.Id).ToArray();
        var after = await ReadAsync(db, company, token);
        if (Hash(before.Items) != Hash(after.Items) || Hash(before.Allocations) != Hash(after.Allocations) ||
            Hash(before.Payments) != Hash(after.Payments) || Hash(before.Instruments) != Hash(after.Instruments) ||
            Hash(before.Journals) != Hash(after.Journals) || Hash(before.JournalLines) != Hash(after.JournalLines))
            throw new InvalidOperationException("History recovery must preserve items, allocations, payments, instruments and journals.");
        if (after.Items.Where(x => x.Status != OpenItemStatuses.Cancelled).Any(item =>
            after.Events.Where(x => x.OpenItemId == item.Id).Sum(x => x.Amount) != item.SettledAmount))
            throw new InvalidOperationException("Recovered event history does not reconcile with recorded settlements.");
        var result = new Result(true, plan.Hash, ids, plan.Settlements.Length);
        db.IdempotencyKeys.Add(new() { OwnerType = IntegrationOwnerTypes.User, OwnerId = actor.ToString(), Key = key,
            Method = "POST", RequestPath = "/maintenance/demo-payment-history", RequestHash = Hash(new { Company = company, Preview = expectedHash }),
            Resource = "PAYMENT", EntityId = company.ToString(), Status = IdempotencyKeyStatuses.Completed,
            ResponseStatusCode = 200, ResponseBodyJson = JsonSerializer.Serialize(result), CreatedAt = now, LastSeenAt = now,
            CompletedAt = now, ExpiresAt = now.AddYears(10) });
        await new AuditService(db).WriteAsync(principal, "RECOVER_DEMO_PAYMENT_HISTORY", "PAYMENT", company.ToString(),
            "Explicit imported receipt recovery; existing AR settlements and allocations preserved. " + reason.Trim(),
            new { Plan = plan, Payments = before.Payments.Where(x => ids.Contains(x.Id)) }, result, cancellationToken: token);
        await transaction.CommitAsync(token); return result;
    }

    private static Plan Build(State state)
    {
        if (state.Items.Length > 1000 || state.Payments.Length > 1000 || state.Allocations.Length > 5000)
            throw new InvalidOperationException("Recovery is bounded to the imported demo dataset.");
        var deficits = new Dictionary<Guid, decimal>();
        foreach (var item in state.Items.Where(x => x.Status != OpenItemStatuses.Cancelled))
        {
            var recorded = state.Events.Where(x => x.OpenItemId == item.Id).Sum(x => x.Amount);
            if (recorded == item.SettledAmount) continue;
            if (recorded != 0 || item.SettledAmount <= 0 || item.NonCashSettledAmount != 0 || item.SourceId.HasValue ||
                item.SourceType != "SalesInvoice" || item.ItemType != OpenItemTypes.Receivable ||
                !Regex.IsMatch(item.SourceNumber, "^INV-DEMO-[0-9]{4}$") || item.CurrencyId != state.Company.BaseCurrencyId ||
                item.SettledAmount > item.OriginalAmount || state.Events.Any(x => x.OpenItemId == item.Id))
                throw new InvalidOperationException("Incomplete history lacks an unambiguous imported receipt source: " + item.Number);
            deficits[item.Id] = item.SettledAmount;
        }
        var receipts = new List<Receipt>(); var settlements = new List<Settlement>();
        foreach (var payment in state.Payments.Where(x => x.Status == PaymentStatuses.Approved))
        {
            var allocations = state.Allocations.Where(x => x.PaymentId == payment.Id && !x.IsDeleted).ToArray();
            if (!allocations.Any(x => deficits.ContainsKey(x.OpenItemId))) continue;
            if (!Regex.IsMatch(payment.Number, "^PAY[0-9]{5}$") || payment.Direction != PaymentDirections.Inbound ||
                payment.Amount <= 0 || payment.Amount != payment.AppliedAmount || payment.FeeAmount != 0 ||
                payment.ExchangeRateSnapshot != 1 || payment.CurrencyId != state.Company.BaseCurrencyId ||
                payment.ReversalOfPaymentId.HasValue || payment.ReversalPaymentId.HasValue ||
                payment.PostedAt.HasValue || !payment.ApprovedAt.HasValue || !payment.ApprovedBy.HasValue ||
                state.Journals.Any(x => x.SourceId == payment.Id || x.IdempotencyKey == "payment:" + payment.Id.ToString("N")) ||
                state.Events.Any(x => x.SourceType == "Payment" && x.SourceId == payment.Id) ||
                allocations.Sum(x => x.Amount) != payment.Amount || allocations.Select(x => x.OpenItemId).Distinct().Count() != allocations.Length)
                throw new InvalidOperationException("Imported receipt cannot be recovered without changing its financial meaning: " + payment.Number);
            foreach (var allocation in allocations)
            {
                var item = state.Items.SingleOrDefault(x => x.Id == allocation.OpenItemId);
                if (item is null || !deficits.ContainsKey(item.Id) || allocation.Amount <= 0 || allocation.FeeAmount != 0 ||
                    allocation.DiscountAmount != 0 || allocation.WriteOffAmount != 0 || allocation.RealizedFxGainLoss != 0 || allocation.ExchangeRateSnapshot != 1 ||
                    item.BranchId != payment.BranchId || item.BusinessPartnerId != payment.BusinessPartnerId || item.CurrencyId != payment.CurrencyId ||
                    item.DocumentDate > payment.TransactionDate || payment.TransactionDate > DateOnly.FromDateTime(DateTime.UtcNow))
                    throw new InvalidOperationException("Imported receipt allocation does not exactly match its historical AR source.");
                settlements.Add(new(Id("event:" + allocation.Id.ToString("N")), payment.Id, item.Id, allocation.Amount, payment.TransactionDate));
            }
            receipts.Add(new(payment.Id, payment.Number, payment.Version, payment.TransactionDate, payment.Amount));
        }
        foreach (var deficit in deficits)
            if (settlements.Where(x => x.OpenItemId == deficit.Key).Sum(x => x.Amount) != deficit.Value)
                throw new InvalidOperationException("Imported settlement cannot be fully explained by approved receipt allocations.");
        if (receipts.Count > 0 && !state.Mappings.Any(x => x.Role == "AR")) throw new InvalidOperationException("AR mapping is required.");
        return new(Hash(state), state.Company.Id, receipts.ToArray(), settlements.ToArray());
    }

    private static async Task<ClaimsPrincipal> AdministratorAsync(ApplicationDbContext db, Guid actor, CancellationToken token)
    {
        if (!db.Database.IsRelational() || !await db.SystemSettings.AnyAsync(x => x.SettingKey == "setup.mode" && x.Value == "Demo", token))
            throw new InvalidOperationException("An explicitly configured relational demo database is required.");
        var user = await db.Users.AsNoTracking().SingleOrDefaultAsync(x => x.Id == actor && x.IsBuiltinAdmin && !x.IsDeleted && x.Status == "Active", token)
            ?? throw new UnauthorizedAccessException("An active built-in administrator is required.");
        return new(new ClaimsIdentity([new(ClaimTypes.NameIdentifier, actor.ToString()), new(ClaimTypes.Name, user.UserName ?? user.FullName)], "DemoPaymentHistoryMaintenance"));
    }

    private static async Task<State> ReadAsync(ApplicationDbContext db, Guid company, CancellationToken token)
    {
        var owner = await db.Companies.IgnoreQueryFilters().AsNoTracking().SingleOrDefaultAsync(x => x.Id == company && x.IsActive && !x.IsDeleted, token)
            ?? throw new InvalidOperationException("An active demo company is required.");
        var branches = await db.Branches.IgnoreQueryFilters().AsNoTracking().Where(x => x.CompanyId == company).OrderBy(x => x.Id).ToArrayAsync(token);
        var branchIds = branches.Select(x => x.Id).ToArray();
        var items = await db.OpenItems.IgnoreQueryFilters().AsNoTracking().Where(x => branchIds.Contains(x.BranchId)).OrderBy(x => x.Id).ToArrayAsync(token);
        var itemIds = items.Select(x => x.Id).ToArray();
        var payments = await db.Payments.IgnoreQueryFilters().AsNoTracking().Where(x => branchIds.Contains(x.BranchId)).OrderBy(x => x.Id).ToArrayAsync(token);
        var paymentIds = payments.Select(x => x.Id).ToArray();
        var journals = await db.JournalEntries.IgnoreQueryFilters().AsNoTracking().Where(x => branchIds.Contains(x.BranchId)).OrderBy(x => x.Id).ToArrayAsync(token);
        var journalIds = journals.Select(x => x.Id).ToArray();
        return new(owner, branches, items,
            await db.OpenItemSettlementEvents.AsNoTracking().Where(x => itemIds.Contains(x.OpenItemId)).OrderBy(x => x.Id).ToArrayAsync(token), payments,
            await db.PaymentAllocations.IgnoreQueryFilters().AsNoTracking().Where(x => paymentIds.Contains(x.PaymentId) || itemIds.Contains(x.OpenItemId)).OrderBy(x => x.Id).ToArrayAsync(token),
            await db.PaymentMethods.IgnoreQueryFilters().AsNoTracking().OrderBy(x => x.Id).ToArrayAsync(token),
            await db.PaymentInstruments.IgnoreQueryFilters().AsNoTracking().Where(x => paymentIds.Contains(x.PaymentId)).OrderBy(x => x.Id).ToArrayAsync(token), journals,
            await db.JournalEntryLines.IgnoreQueryFilters().AsNoTracking().Where(x => journalIds.Contains(x.JournalEntryId)).OrderBy(x => x.Id).ToArrayAsync(token),
            await db.OperationalAccountMappings.AsNoTracking().OrderBy(x => x.Id).ToArrayAsync(token),
            await db.FinanceAccounts.IgnoreQueryFilters().AsNoTracking().OrderBy(x => x.Id).ToArrayAsync(token),
            await db.FinanceAccountTypes.AsNoTracking().OrderBy(x => x.Id).ToArrayAsync(token),
            await db.FinanceAccountSubtypes.AsNoTracking().OrderBy(x => x.Id).ToArrayAsync(token),
            await db.FiscalPeriods.IgnoreQueryFilters().AsNoTracking().OrderBy(x => x.Id).ToArrayAsync(token),
            await db.FiscalYears.IgnoreQueryFilters().AsNoTracking().OrderBy(x => x.Id).ToArrayAsync(token),
            await db.FiscalPeriodModuleLocks.IgnoreQueryFilters().AsNoTracking().OrderBy(x => x.Id).ToArrayAsync(token));
    }

    private static string Hash(object value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(value))));
    private static Guid Id(string value) => new(SHA256.HashData(Encoding.UTF8.GetBytes("demo-payment-history:" + value)).AsSpan(0, 16));
}
