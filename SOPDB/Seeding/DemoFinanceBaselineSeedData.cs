using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SOPDB.Finance;
using SOPDB.Persistence;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Finance;
using SOPMODEL.Entities.MasterData;
using SOPMODEL.Setup;

namespace SOPDB.Seeding;

/// <summary>Creates the control-account side of a new demo baseline only. Existing demos use explicit administrator maintenance.</summary>
public static class DemoFinanceBaselineSeedData
{
    public static async Task CreateAsync(ApplicationDbContext db, Company company, ApplicationUser admin, CancellationToken token = default)
    {
        if (await db.AuditLogs.AnyAsync(x => x.Action == "DEMO_SEED", token) ||
            await db.SystemSettings.AnyAsync(x => x.SettingKey == SetupWizardSettingKeys.DemoSeeded && x.Value == "true", token))
            return;
        if (!admin.IsBuiltinAdmin || company.BaseCurrencyId == Guid.Empty ||
            !await db.Currencies.AnyAsync(x => x.Id == company.BaseCurrencyId && x.CurrencyCode == "IDR", token))
            throw new InvalidOperationException("Initial demo finance baseline requires its administrator and IDR base currency.");
        await using var transaction = db.Database.IsRelational() && db.Database.CurrentTransaction is null
            ? await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, token) : null;
        var branches = await db.Branches.Where(x => x.CompanyId == company.Id).ToArrayAsync(token);
        var branchIds = branches.Select(x => x.Id).ToArray();
        var items = await db.OpenItems.AsNoTracking().Where(x => branchIds.Contains(x.BranchId)).ToArrayAsync(token);
        if (items.Length != 25 || items.Any(x => x.SettledAmount != 0 || x.NonCashSettledAmount != 0 || x.Status != OpenItemStatuses.Open ||
            x.CurrencyId != company.BaseCurrencyId || x.OriginalAmount <= 0 || x.DocumentDate.Year != 2026))
            throw new InvalidOperationException("Only the untouched 25-item initial demo baseline can be created. Existing data requires explicit maintenance.");
        var itemIds = items.Select(x => x.Id).ToArray();
        if (await db.OpenItemSettlementEvents.AnyAsync(x => itemIds.Contains(x.OpenItemId), token))
            throw new InvalidOperationException("Initial demo payments must reserve allocations without settlement history.");
        var mappings = await db.OperationalAccountMappings.ToDictionaryAsync(x => x.Role, x => x.FinanceAccountId, token);
        var equity = await db.FinanceAccounts.SingleAsync(x => x.SystemAccountKey == "RETAINED_EARNINGS" && x.IsPostable && !x.IsDeleted, token);
        var sales = await db.SalesInvoices.AsNoTracking().Where(x => branchIds.Contains(x.BranchId)).ToDictionaryAsync(x => x.Id, token);
        var purchases = await db.SupplierInvoices.AsNoTracking().Where(x => branchIds.Contains(x.BranchId)).ToDictionaryAsync(x => x.Id, token);
        var periods = await db.FiscalPeriods.AsNoTracking().Where(x => !x.IsDeleted).ToArrayAsync(token);
        var years = await db.FiscalYears.AsNoTracking().Where(x => !x.IsDeleted && x.Status == FiscalYearStatuses.Open).Select(x => x.Id).ToArrayAsync(token);
        var now = DateTime.UtcNow;
        foreach (var item in items)
        {
            var ar = item.ItemType == OpenItemTypes.Receivable;
            if (!ar && item.ItemType != OpenItemTypes.Payable) throw new InvalidOperationException("Unexpected initial demo item type.");
            decimal tax = 0;
            if (item.SourceId is { } source)
            {
                if (ar)
                {
                    if (!sales.TryGetValue(source, out var invoice) || invoice.Status != "Approved" || invoice.OpenItemId != item.Id ||
                        invoice.Number != item.SourceNumber || invoice.TotalAmount != item.OriginalAmount || invoice.InvoiceDate != item.DocumentDate ||
                        invoice.BranchId != item.BranchId || invoice.CustomerId != item.BusinessPartnerId || invoice.CurrencyId != item.CurrencyId)
                        throw new InvalidOperationException("Initial demo sales opening does not match its invoice.");
                    tax = invoice.TaxAmount;
                }
                else
                {
                    if (!purchases.TryGetValue(source, out var invoice) || invoice.Status != "Approved" || invoice.OpenItemId != item.Id ||
                        invoice.Number != item.SourceNumber || invoice.TotalAmount != item.OriginalAmount || invoice.InvoiceDate != item.DocumentDate ||
                        invoice.BranchId != item.BranchId || invoice.SupplierId != item.BusinessPartnerId || invoice.CurrencyId != item.CurrencyId)
                        throw new InvalidOperationException("Initial demo payable opening does not match its invoice.");
                    tax = invoice.TaxAmount;
                }
            }
            else if (item.SourceType != (ar ? "SalesInvoice" : "SupplierInvoice") ||
                !System.Text.RegularExpressions.Regex.IsMatch(item.SourceNumber, ar ? "^INV-DEMO-[0-9]{4}$" : "^BILL-DEMO-[0-9]{4}$"))
                throw new InvalidOperationException("Unexpected initial demo opening reference.");
            if (tax < 0 || tax >= item.OriginalAmount) throw new InvalidOperationException("Initial recorded tax must fit its invoice total.");
            var key = item.SourceId.HasValue ? ControlBalanceReconciliation.OpeningInvoiceKey(item.SourceId.Value) : ControlBalanceReconciliation.OpeningItemKey(item.Id);
            if (await db.JournalEntries.AnyAsync(x => x.IdempotencyKey == key, token)) continue;
            var period = periods.SingleOrDefault(x => x.StartDate <= item.DocumentDate && x.EndDate >= item.DocumentDate && years.Contains(x.FiscalYearId));
            if (period is null || period.Status != FiscalPeriodStatuses.Open) throw new InvalidOperationException("Initial opening needs an open finance period.");
            var header = new JournalEntry { Number = "FINBASE-" + item.Id.ToString("N")[..20].ToUpperInvariant(), BranchId = item.BranchId,
                CurrencyId = company.BaseCurrencyId, FiscalPeriodId = period.Id, DocumentDate = item.DocumentDate, PostingDate = item.DocumentDate,
                SourceType = JournalEntrySources.Opening, SourceId = item.SourceId ?? item.Id, SourceNumber = item.SourceNumber, IdempotencyKey = key,
                Status = JournalEntryStatuses.Posted, TotalDebit = item.OriginalAmount, TotalCredit = item.OriginalAmount,
                Description = "Initial demo AR/AP opening " + item.SourceNumber,
                CustomData = JsonSerializer.Serialize(new { Baseline = "InitialDemoFinance", item.OriginalAmount, RecordedTax = tax,
                    Recognition = "Opening equity and recorded tax; no new income, cash, receipt or inventory movement" }),
                CreatedAt = now, UpdatedAt = now, CreatedBy = admin.Id, UpdatedBy = admin.Id, ApprovedAt = now, ApprovedBy = admin.Id, PostedAt = now, PostedBy = admin.Id };
            db.JournalEntries.Add(header);
            var rows = new List<(Guid Account, decimal Debit, decimal Credit)>
            {
                (mappings[ar ? "AR" : "AP"], ar ? item.OriginalAmount : 0, ar ? 0 : item.OriginalAmount),
                (equity.Id, ar ? 0 : item.OriginalAmount - tax, ar ? item.OriginalAmount - tax : 0)
            };
            if (tax > 0) rows.Add((mappings[ar ? "OUTPUT_TAX" : "INPUT_TAX"], ar ? 0 : tax, ar ? tax : 0));
            var sequence = 0;
            foreach (var row in rows)
                db.JournalEntryLines.Add(new() { JournalEntryId = header.Id, LineNumber = ++sequence, FinanceAccountId = row.Account,
                    CurrencyId = company.BaseCurrencyId, BusinessPartnerId = item.BusinessPartnerId, DebitAmount = row.Debit, CreditAmount = row.Credit,
                    BaseDebitAmount = row.Debit, BaseCreditAmount = row.Credit, ExchangeRateSnapshot = 1, CreatedAt = now, CreatedBy = admin.Id });
        }
        await db.SaveChangesAsync(token);
        var journals = await db.JournalEntries.AsNoTracking().Where(x => branchIds.Contains(x.BranchId)).ToArrayAsync(token);
        var ids = journals.Select(x => x.Id).ToArray();
        var lines = await db.JournalEntryLines.AsNoTracking().Where(x => ids.Contains(x.JournalEntryId)).ToArrayAsync(token);
        var cutoff = items.Max(x => x.DocumentDate);
        if (branches.SelectMany(branch => new[] { "AR", "AP" }.Select(side => ControlBalanceReconciliation.Calculate(
            branch.Id, company.BaseCurrencyId, side, mappings[side], cutoff, items, [], journals, lines))).Any(x => !x.Reconciled))
            throw new InvalidOperationException("Initial demo AR/AP baseline must reconcile before it is marked ready.");
        var usedAccounts = lines.Select(line => line.FinanceAccountId).Distinct().ToArray();
        foreach (var account in await db.FinanceAccounts.Where(x => usedAccounts.Contains(x.Id) && !x.HasPostedActivity).ToListAsync(token))
        { account.HasPostedActivity = true; account.FirstPostedAt = now; account.Version++; }
        db.AuditLogs.Add(new() { ActorUserId = admin.Id, ActorName = admin.FullName, Action = "CREATE_DEMO_FINANCE_BASELINE", Resource = "GENERAL_JOURNAL",
            EntityId = company.Id.ToString(), Summary = "Created 25 source-supported opening journals; Approved payments reserve allocations until posting.",
            AfterJson = JsonSerializer.Serialize(new { Items = items.Length, OpeningKeys = journals.Where(x => x.SourceType == JournalEntrySources.Opening).Select(x => x.IdempotencyKey) }) });
        await db.SaveChangesAsync(token);
        if (transaction is not null) await transaction.CommitAsync(token);
    }
}
