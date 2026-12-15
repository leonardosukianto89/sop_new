using Microsoft.EntityFrameworkCore;
using SOPDB.Persistence;
using SOPDB.Services;
using SOPMODEL.Entities.Finance;
using SOPMODEL.Entities.MasterData;

namespace SOPDB.Finance;

public sealed partial class FxValuationService
{
    private async Task<bool> AccountAsync(Guid id, Guid currency, string type, bool control, CancellationToken token) =>
        await (from a in db.FinanceAccounts join t in db.FinanceAccountTypes on a.AccountTypeId equals t.Id
            where a.Id == id && !a.IsDeleted && a.IsPostable && a.Status == FinanceAccountStatuses.Active &&
                a.IsControlAccount == control && (!a.CurrencyId.HasValue || a.CurrencyId == currency) && t.SystemType == type && t.IsActive
            select a.Id).AnyAsync(token);

    private async Task<FxFinanceConfiguration> ConfigurationAsync(Guid companyId, CancellationToken token)
    {
        var config = await db.FxFinanceConfigurations.AsNoTracking().SingleOrDefaultAsync(x => x.CompanyId == companyId, token);
        if (config is null || !await db.Companies.AnyAsync(x => x.Id == companyId && x.BaseCurrencyId == config.BaseCurrencyId && x.IsActive && !x.IsDeleted, token) ||
            !await AccountAsync(config.GainAccountId, config.BaseCurrencyId, FinanceAccountSystemTypes.Revenue, false, token) ||
            !await AccountAsync(config.LossAccountId, config.BaseCurrencyId, FinanceAccountSystemTypes.Expense, false, token) ||
            !await AccountAsync(config.OpeningEquityAccountId, config.BaseCurrencyId, FinanceAccountSystemTypes.Equity, false, token))
            throw new OperationalPostingException("Ask an administrator to configure active FX gain, loss and opening-equity accounts for this company's base currency.");
        return config;
    }

    private async Task<ExchangeRate> RateAsync(Guid id, Guid currency, Guid baseCurrency, DateOnly date, CancellationToken token)
    {
        var rate = await db.ExchangeRates.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id && x.CurrencyId == currency &&
            x.BaseCurrencyId == baseCurrency && x.RateDate == date && x.IsCurrent && x.Rate > 0, token);
        if (rate is null || currency == baseCurrency || !await db.Currencies.AnyAsync(x => x.Id == currency && x.IsActive && !x.IsDeleted, token) ||
            !await db.Currencies.AnyAsync(x => x.Id == baseCurrency && x.IsActive && !x.IsDeleted, token))
            throw new OperationalPostingException("Select the current dated foreign-to-base rate revision for this exact transaction or valuation date.");
        return rate;
    }

    private async Task<FiscalPeriod> PeriodAsync(Guid branchId, DateOnly date, CancellationToken token)
    {
        if (date == default || date > await BusinessDateClock.TodayAsync(db, branchId, token))
            throw new OperationalPostingException("Choose a transaction date through today in an open Finance period.");
        return await OpenPeriodAsync(db, date, token);
    }
    internal static async Task<FiscalPeriod> OpenPeriodAsync(ApplicationDbContext database, DateOnly date, CancellationToken token)
    {
        var period = await database.FiscalPeriods.AsNoTracking().SingleOrDefaultAsync(x => x.StartDate <= date && x.EndDate >= date && !x.IsDeleted, token);
        if (period is null || period.Status != FiscalPeriodStatuses.Open ||
            !await database.FiscalYears.AnyAsync(x => x.Id == period.FiscalYearId && x.Status == FiscalYearStatuses.Open && !x.IsDeleted, token) ||
            await database.FiscalPeriodModuleLocks.AnyAsync(x => x.FiscalPeriodId == period.Id && x.Module == FiscalModules.Finance && x.Status != FiscalPeriodStatuses.Open, token))
            throw new OperationalPostingException("Select a date in an open Finance period and fiscal year.");
        return period;
    }

    internal static JournalEntry NewJournal(string number, Guid branch, Guid period, Guid currency, DateOnly date,
        string sourceType, Guid sourceId, string sourceNumber, string key, string description, Guid actor) => new()
    {
        Number = number, BranchId = branch, FiscalPeriodId = period, CurrencyId = currency, DocumentDate = date, PostingDate = date,
        SourceType = sourceType, SourceId = sourceId, SourceNumber = sourceNumber, ReferenceNumber = sourceNumber, IdempotencyKey = key,
        Description = description, CreatedBy = actor, UpdatedBy = actor
    };
    internal static JournalEntryLine BaseLine(JournalEntry journal, int number, Guid account, decimal debit, decimal credit,
        Guid partner, Guid sourceLine, Guid actor) => new()
    {
        JournalEntryId = journal.Id, LineNumber = number, FinanceAccountId = account, CurrencyId = journal.CurrencyId,
        DebitAmount = debit, CreditAmount = credit, BaseDebitAmount = debit, BaseCreditAmount = credit, ExchangeRateSnapshot = 1,
        BusinessPartnerId = partner, SourceLineId = sourceLine, Description = journal.Description, CreatedBy = actor
    };

    internal static string SnapshotHash(FxValuationRun run, IEnumerable<FxValuationLine> lines) => MonetaryOpenItemReader.Hash(new
    {
        run.Id, run.Number, run.BranchId, run.CurrencyId, run.BaseCurrencyId, run.ValuationDate, run.ExchangeRateId, run.ExchangeRateVersion,
        run.RateRevisionNo, run.ClosingRate, run.GainAccountId, run.LossAccountId,
        Lines = lines.OrderBy(x => x.LineNumber).Select(x => new { x.Id, x.LineNumber, x.OpenItemId, x.OpenItemVersion, x.BusinessPartnerId,
            x.SourceJournalEntryId, x.ControlAccountId, x.Side, x.ControlSign, x.ForeignOutstanding, x.BaseCarryingBefore,
            x.TranslatedBase, x.BaseDelta, x.SettlementHistoryHash, x.CarryingHistoryHash }).ToArray()
    });

    internal static async Task RecheckSnapshotAsync(ApplicationDbContext database, FxValuationRun run,
        IReadOnlyCollection<FxValuationLine> lines, CancellationToken token)
    {
        if (SnapshotHash(run, lines) != run.SnapshotHash) throw new OperationalPostingException("The immutable FX preview does not reconcile. Create a new preview.");
        if (!await database.ExchangeRates.AnyAsync(x => x.Id == run.ExchangeRateId && x.Version == run.ExchangeRateVersion && x.IsCurrent &&
            x.VersionNo == run.RateRevisionNo && x.Rate == run.ClosingRate && x.RateDate == run.ValuationDate &&
            x.CurrencyId == run.CurrencyId && x.BaseCurrencyId == run.BaseCurrencyId, token))
            throw new OperationalPostingException("The selected dated rate revision has changed. Create a new FX preview before posting.");
        foreach(var line in lines.OrderBy(x => x.OpenItemId))
        {
            var item = await MonetaryOpenItemReader.LockAsync(database, line.OpenItemId, token);
            if (item is null) throw new OperationalPostingException("An FX source is no longer accessible. Review its scope and create a new preview.");
            var verified = await new MonetaryOpenItemReader(database).ReadAsync(item, run.ValuationDate, token);
            if (item.Version != line.OpenItemVersion || item.BranchId != run.BranchId || item.CurrencyId != run.CurrencyId ||
                verified.BaseCurrencyId != run.BaseCurrencyId || verified.LatestHistoryDate > run.ValuationDate || verified.SourceJournalId != line.SourceJournalEntryId ||
                verified.ControlAccountId != line.ControlAccountId || verified.ControlSign != line.ControlSign || verified.Side != line.Side ||
                verified.Balance.ForeignOutstanding != line.ForeignOutstanding || verified.Balance.BaseCarrying != line.BaseCarryingBefore ||
                verified.SettlementHistoryHash != line.SettlementHistoryHash || verified.CarryingHistoryHash != line.CarryingHistoryHash ||
                MonetaryItemCarryingValue.Money(line.ForeignOutstanding * run.ClosingRate) != line.TranslatedBase || line.TranslatedBase - line.BaseCarryingBefore != line.BaseDelta)
                throw new OperationalPostingException("Monetary exposure or carrying history changed after the FX preview. Refresh it before posting; backdated valuation cannot precede later source history.");
        }
    }
}
