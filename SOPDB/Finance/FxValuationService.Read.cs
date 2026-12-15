using System.Data;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Finance;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;
using SOPMODEL.Entities.Finance;
using SOPMODEL.Entities.MasterData;

namespace SOPDB.Finance;

public sealed partial class FxValuationService
{
    public static IReadOnlyList<string> RequiredFieldKeys { get; } = Array.AsReadOnly(new[] { "fx.definition", "number", "branchId", "currencyId",
        "documentDate", "postingDate", "sourceType", "sourceNumber", "description", "line.financeAccountId", "line.businessPartnerId",
        "line.currencyId", "line.debitAmount", "line.creditAmount", "line.exchangeRateSnapshot" });

    public async Task<IReadOnlyList<FxValuationSummary>> ListAsync(ClaimsPrincipal user, CancellationToken token = default)
    {
        await AccessAsync(user, PermissionActions.View, false, token);
        return await Summaries().Take(200).ToArrayAsync(token);
    }
    private IQueryable<FxValuationSummary> Summaries(Guid? id = null) =>
        from r in db.FxValuationRuns.AsNoTracking() join b in db.Branches.AsNoTracking() on r.BranchId equals b.Id
        join c in db.Currencies.AsNoTracking() on r.CurrencyId equals c.Id join bc in db.Currencies.AsNoTracking() on r.BaseCurrencyId equals bc.Id
        join j in db.JournalEntries.AsNoTracking() on r.JournalEntryId equals j.Id into journals
        from j in journals.DefaultIfEmpty() where (!id.HasValue || r.Id == id) && (!r.JournalEntryId.HasValue || j != null)
        orderby r.ValuationDate descending, r.CreatedAt descending, r.Id
        select new FxValuationSummary(r.Id, r.Number, r.BranchId, b.Code + " · " + b.Name, c.CurrencyCode, bc.CurrencyCode,
            r.ValuationDate, r.ClosingRate, r.RateRevisionNo, j == null ? "Preview" : j.Status, r.JournalEntryId,
            j == null ? null : j.Number, r.ReversalJournalEntryId, r.Version);

    public async Task<FxValuationView?> GetAsync(Guid id, ClaimsPrincipal user, CancellationToken token = default)
    {
        await using var transaction = db.Database.IsRelational() && db.Database.CurrentTransaction is null ? await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, token) : null;
        await AccessAsync(user, PermissionActions.View, false, token);
        var header = await Summaries(id).SingleOrDefaultAsync(token); if (header is null) return null;
        await CompleteScopeAsync(header.BranchId, token);
        var rows = await (from l in db.FxValuationLines.AsNoTracking() join i in db.OpenItems.AsNoTracking() on l.OpenItemId equals i.Id
            join p in db.BusinessPartners.AsNoTracking() on l.BusinessPartnerId equals p.Id
            where l.FxValuationRunId == id orderby l.LineNumber
            select new FxValuationLineView(l.Id, i.Id, i.SourceNumber, p.Code + " · " + p.Name, l.Side,
                l.SourceJournalEntryId, l.ForeignOutstanding, l.BaseCarryingBefore, l.TranslatedBase, l.BaseDelta)).ToArrayAsync(token);
        if (rows.Length != await db.FxValuationLines.IgnoreQueryFilters().CountAsync(x => x.FxValuationRunId == id, token)) throw new UnauthorizedAccessException();
        return new(header, rows);
    }

    public async Task<IReadOnlyList<ForeignCurrencyOpeningView>> ListOpeningsAsync(ClaimsPrincipal user, CancellationToken token = default)
    {
        await AccessAsync(user, PermissionActions.View, false, token);
        return await OpeningViews().Take(200).ToArrayAsync(token);
    }
    public async Task<ForeignCurrencyOpeningView?> GetOpeningAsync(Guid id, ClaimsPrincipal user, CancellationToken token = default)
    {
        await AccessAsync(user, PermissionActions.View, false, token);
        return await OpeningViews(id).SingleOrDefaultAsync(token);
    }
    private IQueryable<ForeignCurrencyOpeningView> OpeningViews(Guid? id = null) =>
        from o in db.ForeignCurrencyOpenings.AsNoTracking() join j in db.JournalEntries.AsNoTracking() on o.JournalEntryId equals j.Id
            join b in db.Branches.AsNoTracking() on o.BranchId equals b.Id join p in db.BusinessPartners.AsNoTracking() on o.BusinessPartnerId equals p.Id
            join c in db.Currencies.AsNoTracking() on o.CurrencyId equals c.Id join bc in db.Currencies.AsNoTracking() on o.BaseCurrencyId equals bc.Id
            where !id.HasValue || o.Id == id orderby o.CreatedAt descending, o.Id
            select new ForeignCurrencyOpeningView(o.Id, o.Number, o.BranchId, b.Code + " · " + b.Name, p.Id, p.Code + " · " + p.Name,
                o.Side, o.CurrencyId, c.CurrencyCode, bc.CurrencyCode, o.DocumentDate, o.DueDate, o.ForeignAmount, o.RateSnapshot,
                o.OriginalBaseAmount, j.Id, j.Number, j.Status, j.Status == JournalEntryStatuses.Posted || j.Status == JournalEntryStatuses.Reversed ? o.OpenItemId : null,
                o.ReversalJournalEntryId, o.Version);

    public async Task<FxFinanceConfigurationView?> GetConfigurationAsync(Guid branchId, ClaimsPrincipal user, CancellationToken token = default)
    {
        await AccessAsync(user, PermissionActions.View, false, token);
        var branch = await BranchAsync(branchId, user, PermissionActions.View, token);
        var config = await db.FxFinanceConfigurations.AsNoTracking().SingleOrDefaultAsync(x => x.CompanyId == branch.CompanyId, token);
        if (config is null) return null;
        foreach(var account in new[] { config.GainAccountId, config.LossAccountId, config.OpeningEquityAccountId })
            if (!await db.FinanceAccounts.AnyAsync(x => x.Id == account, token)) throw new UnauthorizedAccessException();
        return new(config.CompanyId, config.BaseCurrencyId, config.GainAccountId, config.LossAccountId, config.OpeningEquityAccountId, config.Version);
    }

    internal async Task AccessAsync(ClaimsPrincipal user, string action, bool configuring, CancellationToken token)
    {
        foreach(var resource in new[] { PermissionResources.GeneralJournal, PermissionResources.Payment, PermissionResources.Branch,
            PermissionResources.FinanceAccount, PermissionResources.Currency, PermissionResources.ExchangeRate, PermissionResources.BusinessPartner })
            if (!await permissions.HasPermissionAsync(user, resource, PermissionActions.View)) throw new UnauthorizedAccessException("FX operations require access to monetary sources, journals, accounts and dated rates.");
        if (!await permissions.HasPermissionAsync(user, PermissionResources.GeneralJournal, action) ||
            configuring && !await permissions.HasPermissionAsync(user, PermissionResources.Setting, PermissionActions.Edit)) throw new UnauthorizedAccessException();
        await db.ConfigureRecordScopeAsync(user, token); db.ScopeCommandResource = PermissionResources.GeneralJournal; db.ScopeCommandAction = action;
        await FieldsAsync(user, PermissionResources.GeneralJournal, RequiredFieldKeys, configuring, token);
        await FieldsAsync(user, PermissionResources.Payment, ["openItem.number", "openItem.type", "openItem.date", "openItem.currency", "openItem.amount", "openItem.settled", "openItem.outstanding"], false, token);
        await FieldsAsync(user, PermissionResources.FinanceAccount, ["accountNumber", "name"], false, token);
        await FieldsAsync(user, PermissionResources.BusinessPartner, ["code", "name"], false, token);
        await FieldsAsync(user, PermissionResources.Currency, ["currencyCode"], false, token);
        await FieldsAsync(user, PermissionResources.Branch, ["code", "name"], false, token);
        await FieldsAsync(user, PermissionResources.ExchangeRate, ["currencyId", "baseCurrencyId", "rateDate", "rate"], false, token);
    }
    private async Task FieldsAsync(ClaimsPrincipal user, string resource, IReadOnlyList<string> keys, bool editing, CancellationToken token)
    {
        if (!await db.FieldDefinitions.AnyAsync(x => x.Resource == resource, token)) return;
        var policy = await new FieldAccessService(db).GetPolicyAsync(user, resource, cancellationToken: token);
        if (keys.Any(key => !policy.Rules.TryGetValue(key, out var field) || !field.FormVisible || !field.TableVisible ||
            field.IsSensitive && !field.CanViewUnmasked || editing && !policy.CanEdit(key))) throw new UnauthorizedAccessException("FX operations require unmasked access to source amounts, currencies, rates and their posting definition.");
    }
    private async Task<SOPMODEL.Entities.Core.Branch> BranchAsync(Guid id, ClaimsPrincipal user, string action, CancellationToken token)
    {
        var branch = await db.Branches.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id && x.IsActive, token);
        if (branch is null || !await RecordScopeGuard.AllowsAsync(db, user, PermissionResources.GeneralJournal, action, id, ownerId: Actor(user), token: token)) throw new UnauthorizedAccessException();
        return branch;
    }
    internal async Task CompleteScopeAsync(Guid branch, CancellationToken token, string action = PermissionActions.View)
    {
        using var scope = new RecordCommandScope(db, PermissionResources.GeneralJournal, action);
        var visibleItems = await db.OpenItems.Where(x => x.BranchId == branch).OrderBy(x => x.Id).Select(x => x.Id).Take(10001).ToArrayAsync(token);
        var visibleJournals = await db.JournalEntries.Where(x => x.BranchId == branch).OrderBy(x => x.Id).Select(x => x.Id).Take(100001).ToArrayAsync(token);
        var visibleLines = await db.JournalEntryLines.Where(x => visibleJournals.Contains(x.JournalEntryId)).OrderBy(x => x.Id).Select(x => x.Id).Take(100001).ToArrayAsync(token);
        if (visibleItems.Length > 10000 || visibleJournals.Length > 100000 || visibleLines.Length > 100000) throw new OperationalPostingException("Narrow the monetary branch history before FX processing.");
        if (await db.OpenItems.IgnoreQueryFilters().AnyAsync(x => x.BranchId == branch && !visibleItems.Contains(x.Id), token) ||
            await db.JournalEntries.IgnoreQueryFilters().AnyAsync(x => x.BranchId == branch && !visibleJournals.Contains(x.Id), token) ||
            await db.JournalEntryLines.IgnoreQueryFilters().AnyAsync(x => db.JournalEntries.IgnoreQueryFilters().Any(j => j.Id == x.JournalEntryId && j.BranchId == branch) && !visibleLines.Contains(x.Id), token))
            throw new UnauthorizedAccessException("FX preview requires complete branch access to monetary items and journals. Ask an administrator to align your scope.");
    }
    private static Guid Actor(ClaimsPrincipal user) => Guid.TryParse(user.FindFirstValue(ClaimTypes.NameIdentifier), out var id) && id != Guid.Empty ? id : throw new UnauthorizedAccessException();

    internal async Task ValidateSourceAccessAsync(JournalEntry journal, ClaimsPrincipal user, string action, CancellationToken token)
    {
        var originalId=journal.ReversalOfJournalEntryId??journal.Id;
        var typed=await db.ForeignCurrencyOpenings.IgnoreQueryFilters().AnyAsync(x => x.JournalEntryId == originalId, token) ||
            await db.FxValuationRuns.IgnoreQueryFilters().AnyAsync(x => x.JournalEntryId == originalId, token);
        if(!typed)
        {
            var source=originalId==journal.Id?journal:await db.JournalEntries.IgnoreQueryFilters().AsNoTracking().SingleOrDefaultAsync(x=>x.Id==originalId,token);
            typed=source?.SourceId is {} paymentId && await(from p in db.Payments.IgnoreQueryFilters() join b in db.Branches.IgnoreQueryFilters() on p.BranchId equals b.Id
                join c in db.Companies.IgnoreQueryFilters() on b.CompanyId equals c.Id where p.Id==paymentId&&p.CurrencyId!=c.BaseCurrencyId select p.Id).AnyAsync(token);
        }
        if(!typed)return;
        await AccessAsync(user, action, false, token);
        await CompleteScopeAsync(journal.BranchId, token);
    }
}
