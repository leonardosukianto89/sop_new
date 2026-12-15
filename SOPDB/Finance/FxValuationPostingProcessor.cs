using Microsoft.EntityFrameworkCore;
using SOPDB.Persistence;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Finance;

namespace SOPDB.Finance;

internal sealed partial class FxValuationPostingProcessor(ApplicationDbContext db)
{
    public async Task ApplyAsync(CancellationToken token)
    {
        var journals = db.ChangeTracker.Entries<JournalEntry>().Where(x => x.Entity.Status == JournalEntryStatuses.Posted &&
            (x.State == EntityState.Added || x.State == EntityState.Modified && x.OriginalValues.GetValue<string>(nameof(JournalEntry.Status)) != JournalEntryStatuses.Posted))
            .Select(x => x.Entity).ToArray();
        foreach(var journal in journals)
        {
            var opening = await db.ForeignCurrencyOpenings.IgnoreQueryFilters().SingleOrDefaultAsync(x => x.JournalEntryId == journal.Id, token);
            if (opening is not null)
            {
                await PostingAccountsAsync(journal, opening.BaseCurrencyId, token);
                await FxValuationService.OpenPeriodAsync(db, journal.PostingDate, token);
                var rateValid = opening.ExchangeRateId.HasValue
                    ? await db.ExchangeRates.AnyAsync(x => x.Id == opening.ExchangeRateId && x.Version == opening.ExchangeRateVersion && x.IsCurrent &&
                        x.CurrencyId == opening.CurrencyId && x.BaseCurrencyId == opening.BaseCurrencyId && x.RateDate == opening.DocumentDate && x.Rate == opening.RateSnapshot, token)
                    : opening.CurrencyId == opening.BaseCurrencyId && opening.RateSnapshot == 1m &&
                        opening.OriginalBaseAmount == opening.ForeignAmount;
                if (!rateValid)
                    throw new OperationalPostingException("The opening's dated rate revision has changed. Cancel the unposted Draft and create a replacement from the current rate.");
                if (await db.OpenItems.IgnoreQueryFilters().AnyAsync(x => x.Id == opening.OpenItemId || x.SourceType == "ForeignCurrencyOpening" && x.SourceId == opening.Id, token))
                    throw new OperationalPostingException("A monetary opening may create its source balance only once.");
                var item = new OpenItem { Id = opening.OpenItemId, Number = opening.Number, ItemType = opening.Side == "AR" ? OpenItemTypes.Receivable : OpenItemTypes.Payable,
                    BranchId = opening.BranchId, BusinessPartnerId = opening.BusinessPartnerId, CurrencyId = opening.CurrencyId, SourceType = "ForeignCurrencyOpening",
                    SourceId = opening.Id, SourceNumber = opening.Number, DocumentDate = opening.DocumentDate, DueDate = opening.DueDate, OriginalAmount = opening.ForeignAmount,
                    CreatedBy = journal.PostedBy, UpdatedBy = journal.PostedBy, Note = opening.Description };
                db.OpenItems.Add(item); opening.Version++;
                Audit(journal.PostedBy ?? db.ScopeUserId, "POST_MONETARY_OPENING", journal.Id,
                    "Posted " + opening.Number + " and created its monetary open item in the same transaction.");
            }
            var run = await db.FxValuationRuns.IgnoreQueryFilters().SingleOrDefaultAsync(x => x.JournalEntryId == journal.Id, token);
            if (run is not null)
            {
                await PostingAccountsAsync(journal, run.BaseCurrencyId, token);
                var lines = await db.FxValuationLines.Where(x => x.FxValuationRunId == run.Id).OrderBy(x => x.LineNumber).ToArrayAsync(token);
                if (lines.Length != await db.FxValuationLines.IgnoreQueryFilters().CountAsync(x => x.FxValuationRunId == run.Id, token))
                    throw new OperationalPostingException("All FX monetary sources must remain accessible at posting.");
                await FxValuationService.OpenPeriodAsync(db, run.ValuationDate, token);
                await FxValuationService.RecheckSnapshotAsync(db, run, lines, token);
                foreach(var line in lines)
                {
                    var item = db.OpenItems.Local.Single(x => x.Id == line.OpenItemId); item.Version++;
                    item.UpdatedAt = DateTime.UtcNow; item.UpdatedBy = journal.PostedBy;
                }
                run.Version++;
                Audit(journal.PostedBy ?? db.ScopeUserId, "POST_FX_VALUATION", journal.Id,
                    "Posted " + run.Number + " after locking and rechecking its immutable rate/source snapshots; foreign outstanding is unchanged.");
            }
        }
        await ApplySettlementFactsAsync(token);
    }

    private async Task PostingAccountsAsync(JournalEntry journal, Guid currency, CancellationToken token)
    {
        var ids = await db.JournalEntryLines.IgnoreQueryFilters().Where(x => x.JournalEntryId == journal.Id).Select(x => x.FinanceAccountId).Distinct().ToArrayAsync(token);
        if (ids.Length == 0 || await db.FinanceAccounts.Where(x => ids.Contains(x.Id) && x.IsPostable && !x.IsDeleted && x.Status == "Active" &&
            (!x.CurrencyId.HasValue || x.CurrencyId == currency)).CountAsync(token) != ids.Length)
            throw new OperationalPostingException("Every generated FX account must remain accessible, active and postable in company base currency.");
    }

    private void Audit(Guid actor, string action, Guid journal, string summary) => db.AuditLogs.Add(new AuditLog
    {
        ActorUserId = actor == Guid.Empty ? null : actor, ActorName = "Monetary posting engine", Resource = "GENERAL_JOURNAL",
        EntityId = journal.ToString(), Action = action, Summary = summary
    });
}
