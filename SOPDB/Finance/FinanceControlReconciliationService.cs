using System.Data;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Integration;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Core;
using SOPMODEL.Entities.Finance;

namespace SOPDB.Finance;

public sealed record FinanceControlReportLine(string BranchCode, string BranchName, string Currency, ControlBalanceRow Balance);
public sealed record FinanceControlSourceLine(Guid OpenItemId, Guid BranchId, string BranchCode, string Side, string Currency, string Document, DateOnly Date,
    decimal OriginalAmount, decimal? SourceJournalAmount, decimal? SourceDifference, decimal? Settled, decimal? Outstanding, string Status,
    string? ForeignCurrency = null, decimal? ForeignOriginal = null, decimal? ForeignSettled = null, decimal? ForeignOutstanding = null, decimal? ValuationDelta = null);
public sealed record FinanceControlReport(DateOnly AsOf, IReadOnlyList<FinanceControlReportLine> Rows, IReadOnlyList<FinanceControlSourceLine> Sources)
{
    public bool Reconciled => Rows.Count > 0 && Rows.All(x => x.Balance.Reconciled);
}

public sealed class FinanceControlReconciliationService(ApplicationDbContext db, IPermissionChecker permissions)
{
    public async Task<FinanceControlReport> ReadAsync(DateOnly asOf, ClaimsPrincipal user, Guid? branchId = null,
        bool export = false, CancellationToken token = default)
    {
        if (asOf == default) throw new ArgumentException("A reconciliation cutoff date is required.");
        await using var transaction = db.Database.IsRelational() && db.Database.CurrentTransaction is null
            ? await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, token) : null;
        foreach (var resource in new[] { PermissionResources.Reporting, PermissionResources.Payment, PermissionResources.GeneralJournal,
                     PermissionResources.FinanceAccount, PermissionResources.Branch })
            if (!await permissions.HasPermissionAsync(user, resource, PermissionActions.View)) throw new UnauthorizedAccessException();
        if (export)
            foreach (var resource in new[] { PermissionResources.Reporting, PermissionResources.Payment, PermissionResources.GeneralJournal })
                if (!await permissions.HasPermissionAsync(user, resource, PermissionActions.Export)) throw new UnauthorizedAccessException();
        await db.ConfigureRecordScopeAsync(user, token);
        await FieldsAsync(user, PermissionResources.Payment, ["openItem.number", "openItem.type", "openItem.date", "openItem.currency", "openItem.amount", "openItem.settled", "openItem.outstanding"], export, token);
        await FieldsAsync(user, PermissionResources.GeneralJournal, ["postingDate", "branchId", "sourceNumber", "line.financeAccountId", "line.debitAmount", "line.creditAmount", "line.exchangeRateSnapshot"], export, token);
        await FieldsAsync(user, PermissionResources.Branch, ["code", "name"], export, token);
        var allowed = db.Branches.AsNoTracking();
        if (branchId.HasValue) allowed = allowed.Where(x => x.Id == branchId);
        // A control account is a complete branch balance. Owner-only access cannot
        // produce a reliable comparison with a differently scoped subledger.
        if (!db.ScopeUserIsBuiltin || user.HasClaim(x => x.Type == IntegrationClaimTypes.ApiClientId))
        {
            var payment = CompleteBranches(PermissionResources.Payment, PermissionActions.View);
            var journals = CompleteBranches(PermissionResources.GeneralJournal, PermissionActions.View);
            allowed = allowed.Where(x => payment.Contains(x.Id) && journals.Contains(x.Id));
            if (export)
            {
                var paymentExport = CompleteBranches(PermissionResources.Payment, PermissionActions.Export);
                var journalExport = CompleteBranches(PermissionResources.GeneralJournal, PermissionActions.Export);
                allowed = allowed.Where(x => paymentExport.Contains(x.Id) && journalExport.Contains(x.Id));
            }
        }
        var branches = await allowed.OrderBy(x => x.Code).Take(501).ToArrayAsync(token);
        if (branches.Length > 500) throw new InvalidOperationException("Narrow the reconciliation branch scope.");
        if (branchId.HasValue && branches.Length == 0) throw new UnauthorizedAccessException();
        if (branches.Length == 0) throw new UnauthorizedAccessException("Reconciliation requires complete branch access to payments and journals.");
        var ids = branches.Select(x => x.Id).ToArray();
        var companyIds = branches.Select(x => x.CompanyId).Distinct().ToArray();
        var companies = await db.Companies.AsNoTracking().Where(x => companyIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, token);
        var currencies = await db.Currencies.AsNoTracking().ToDictionaryAsync(x => x.Id, x => x.CurrencyCode, token);
        var mappings = await db.OperationalAccountMappings.AsNoTracking().Where(x => x.Role == "AR" || x.Role == "AP").ToDictionaryAsync(x => x.Role, x => x.FinanceAccountId, token);
        if (!mappings.ContainsKey("AR") || !mappings.ContainsKey("AP")) throw new InvalidOperationException("AR and AP posting account mappings are required.");
        var items = await Bounded(db.OpenItems.AsNoTracking().Where(x => ids.Contains(x.BranchId)), token);
        var itemIds = items.Select(x => x.Id).ToArray();
        var events = await Bounded(db.OpenItemSettlementEvents.AsNoTracking().Where(x => itemIds.Contains(x.OpenItemId)), token);
        var headers = await Bounded(db.JournalEntries.AsNoTracking().Where(x => ids.Contains(x.BranchId) && x.PostingDate <= asOf &&
            (x.Status == JournalEntryStatuses.Posted || x.Status == JournalEntryStatuses.Reversed)), token);
        var headerIds = headers.Select(x => x.Id).ToArray();
        var accounts = mappings.Values.ToArray();
        var lines = await Bounded(db.JournalEntryLines.AsNoTracking().Where(x => headerIds.Contains(x.JournalEntryId) && accounts.Contains(x.FinanceAccountId)), token);
        var result = new List<FinanceControlReportLine>(); var sources = new List<FinanceControlSourceLine>();
        var foreignEvidence = new Dictionary<Guid, VerifiedMonetaryItem>();
        var verifiedControls = new Dictionary<Guid, VerifiedForeignControlBalance>();
        var foreignItems = items.Where(x => x.DocumentDate <= asOf && x.Status != OpenItemStatuses.Cancelled &&
            x.ItemType is OpenItemTypes.Receivable or OpenItemTypes.CreditNote or OpenItemTypes.Payable or OpenItemTypes.DebitNote &&
            companies.TryGetValue(branches.Single(b => b.Id == x.BranchId).CompanyId, out var company) && x.CurrencyId != company.BaseCurrencyId).ToArray();
        if (foreignItems.Length > 0)
        {
            if (!await permissions.HasPermissionAsync(user, PermissionResources.Currency, PermissionActions.View)) throw new UnauthorizedAccessException();
            await FieldsAsync(user, PermissionResources.GeneralJournal, FxValuationService.RequiredFieldKeys.ToArray(), export, token);
            await FieldsAsync(user, PermissionResources.Currency, ["currencyCode"], export, token);
            foreach(var item in foreignItems)
            {
                try
                {
                    var evidence = await new MonetaryOpenItemReader(db).ReadAsync(item, asOf, token);
                    if (evidence.ControlAccountId != mappings[evidence.Side]) continue;
                    foreignEvidence[item.Id] = evidence;
                    verifiedControls[item.Id] = new(evidence.BaseCurrencyId, evidence.ControlAccountId, evidence.OriginalBase,
                        evidence.Balance.BaseSettled, evidence.Balance.BaseCarrying);
                }
                catch(OperationalPostingException) { /* Report the unresolved source explicitly; never invent its base value. */ }
            }
        }
        foreach (var branch in branches)
        {
            if (!companies.TryGetValue(branch.CompanyId, out var company) || !currencies.TryGetValue(company.BaseCurrencyId, out var currency))
                throw new InvalidOperationException("The reconciliation branch requires a configured company base currency.");
            foreach (var side in new[] { "AR", "AP" }) result.Add(new(branch.Code, branch.Name, currency,
                ControlBalanceReconciliation.Calculate(branch.Id, company.BaseCurrencyId, side, mappings[side], asOf, items, events, headers, lines, verifiedControls)));
            foreach (var item in items.Where(x => x.BranchId == branch.Id && x.DocumentDate <= asOf && x.Status != OpenItemStatuses.Cancelled &&
                         x.ItemType is OpenItemTypes.Receivable or OpenItemTypes.CreditNote or OpenItemTypes.Payable or OpenItemTypes.DebitNote))
            {
                var side = item.ItemType is OpenItemTypes.Receivable or OpenItemTypes.CreditNote ? "AR" : "AP";
                var sign = item.ItemType is OpenItemTypes.CreditNote or OpenItemTypes.DebitNote ? -1 : 1;
                if (foreignEvidence.TryGetValue(item.Id, out var verified))
                {
                    sources.Add(new(item.Id, branch.Id, branch.Code, side, currency, item.SourceNumber, item.DocumentDate,
                        sign * verified.OriginalBase, sign * verified.OriginalBase, 0, sign * verified.Balance.BaseSettled,
                        sign * verified.Balance.BaseCarrying, "SourceMatches", currencies.GetValueOrDefault(item.CurrencyId), item.OriginalAmount,
                        verified.Balance.ForeignSettled, verified.Balance.ForeignOutstanding, sign * verified.Balance.ValuationDelta));
                    continue;
                }
                var sourceId = item.SourceId ?? item.Id;
                var openingKey = item.SourceId.HasValue ? ControlBalanceReconciliation.OpeningInvoiceKey(sourceId) : ControlBalanceReconciliation.OpeningItemKey(item.Id);
                var operational = item.SourceType switch { "SalesInvoice" => "sales-invoice:", "SupplierInvoice" => "supplier-invoice:", "TradeReturn" => "return:", _ => null };
                var matchingHeaders = headers.Where(x => x.BranchId == branch.Id && x.SourceId == sourceId &&
                    (x.SourceType == JournalEntrySources.Opening && x.IdempotencyKey == openingKey || x.SourceType == JournalEntrySources.Operational &&
                     operational is not null && x.IdempotencyKey == operational + sourceId.ToString("N"))).Select(x => x.Id).ToHashSet();
                var sourceLines = lines.Where(x => matchingHeaders.Contains(x.JournalEntryId) && x.FinanceAccountId == mappings[side]).ToArray();
                var itemEvents = events.Where(x => x.OpenItemId == item.Id).ToArray();
                var complete = itemEvents.Sum(x => x.Amount) == item.SettledAmount;
                var baseCurrency = item.CurrencyId == company.BaseCurrencyId;
                decimal? sourceAmount = baseCurrency ? sourceLines.Sum(x => x.BaseDebitAmount - x.BaseCreditAmount) * (side == "AR" ? 1 : -1) : null;
                var original = sign * item.OriginalAmount;
                decimal? settled = complete ? sign * itemEvents.Where(x => x.EffectiveDate <= asOf).Sum(x => x.Amount) : null;
                var status = !baseCurrency ? "ForeignCarryingValueRequired" : !complete ? "IncompleteHistory" : sourceLines.Length == 0 ? "MissingSourcePosting" : original != sourceAmount ? "SourceAmountMismatch" : "SourceMatches";
                sources.Add(new(item.Id, branch.Id, branch.Code, side, currencies.GetValueOrDefault(item.CurrencyId) ?? "", item.SourceNumber, item.DocumentDate,
                    original, sourceAmount, original - sourceAmount, settled, original - settled, status));
            }
        }
        if (transaction is not null) await transaction.CommitAsync(token);
        return new(asOf, result, sources.OrderBy(x => x.BranchCode).ThenBy(x => x.Date).ThenBy(x => x.Document).ToArray());
    }

    private IQueryable<Guid> CompleteBranches(string resource, string action)
    {
        var actor = db.ScopeUserId; var apiRole = db.ScopeApiRoleId;
        return db.Branches.Where(branch => db.UserRoles.Any(assignment => assignment.UserId == actor &&
            (!apiRole.HasValue || assignment.RoleId == apiRole) && db.Roles.Any(role => role.Id == assignment.RoleId && !role.IsDeleted) &&
            db.RolePermissions.Any(grant => grant.RoleId == assignment.RoleId && grant.Resource == resource && grant.Action == action && grant.IsAllowed) &&
            db.UserRoleScopePolicies.Any(policy => policy.UserId == actor && policy.RoleId == assignment.RoleId && policy.DimensionType == "OWNERSHIP" && policy.ScopeMode == "ALL") &&
            db.UserRoleScopePolicies.Any(policy => policy.UserId == actor && policy.RoleId == assignment.RoleId && policy.DimensionType == "BRANCH" &&
                (policy.ScopeMode == "ALL" || policy.ScopeMode == "SELECTED" && db.UserRoleScopeValues.Any(value => value.ScopePolicyId == policy.Id && value.ScopeId == branch.Id)))))
            .Select(x => x.Id);
    }

    private async Task FieldsAsync(ClaimsPrincipal user, string resource, string[] keys, bool export, CancellationToken token)
    {
        if (!await db.FieldDefinitions.AnyAsync(x => x.Resource == resource, token))
        {
            if (!db.ScopeUserIsBuiltin || user.HasClaim(x => x.Type == IntegrationClaimTypes.ApiClientId)) throw new UnauthorizedAccessException();
            return;
        }
        var policy = await new FieldAccessService(db).GetPolicyAsync(user, resource, cancellationToken: token);
        if (export && await db.FieldDefinitions.AnyAsync(x => x.Resource == resource && keys.Contains(x.FieldKey) && !x.IsExportable, token))
            throw new UnauthorizedAccessException("A required reconciliation source field cannot be exported.");
        foreach (var key in keys)
            if (!policy.Rules.TryGetValue(key, out var rule) || !rule.TableVisible || rule.IsSensitive && !rule.CanViewUnmasked)
                throw new UnauthorizedAccessException("Reconciliation requires access to unmasked source amounts and dimensions.");
    }

    private static async Task<T[]> Bounded<T>(IQueryable<T> query, CancellationToken token)
    {
        var result = await query.Take(50001).ToArrayAsync(token);
        if (result.Length > 50000) throw new InvalidOperationException("Narrow the reconciliation date or branch scope.");
        return result;
    }
}
