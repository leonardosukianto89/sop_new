using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Finance;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;
using SOPMODEL.Entities.Finance;
using SOPMODEL.Entities.MasterData;

namespace SOPDB.Finance;

public sealed partial class FxValuationService(ApplicationDbContext db, IPermissionChecker permissions,
    TransactionNumberService numbers, AuditService audit) : IFxValuationService
{
    public async Task<FxValuationResult> ConfigureAsync(ConfigureFxFinanceCommand command, ClaimsPrincipal user, CancellationToken token = default)
    {
        await AccessAsync(user, PermissionActions.Edit, true, token);
        var branch = await BranchAsync(command.BranchId, user, PermissionActions.Edit, token);
        var currency = await db.Companies.Where(x => x.Id == branch.CompanyId).Select(x => x.BaseCurrencyId).SingleAsync(token);
        var hash = MonetaryOpenItemReader.Hash(new { Actor = Actor(user), Command = command });
        if (command.RequestId == Guid.Empty) return FxValuationResult.Failure("An FX configuration request identifier is required.");
        var row = await db.FxFinanceConfigurations.SingleOrDefaultAsync(x => x.CompanyId == branch.CompanyId, token);
        if (row?.LastRequestId == command.RequestId) return row.LastRequestHash == hash ? FxValuationResult.Success(row.Id) : FxValuationResult.Failure("This FX configuration request was already used with different values.");
        if ((row?.Version ?? 0) != command.BaseVersion) return FxValuationResult.Failure("FX configuration has changed. Reload its current version.");
        if (!await AccountAsync(command.GainAccountId, currency, FinanceAccountSystemTypes.Revenue, false, token) ||
            !await AccountAsync(command.LossAccountId, currency, FinanceAccountSystemTypes.Expense, false, token) ||
            !await AccountAsync(command.OpeningEquityAccountId, currency, FinanceAccountSystemTypes.Equity, false, token))
            return FxValuationResult.Failure("Select active, postable, non-control Revenue, Expense and Equity accounts in company base currency.");
        var before = row is null ? null : new { row.CompanyId, row.BaseCurrencyId, row.GainAccountId, row.LossAccountId, row.OpeningEquityAccountId, row.Version };
        if (row is null) { row = new() { CompanyId = branch.CompanyId }; db.FxFinanceConfigurations.Add(row); }
        else row.Version++;
        row.BaseCurrencyId = currency; row.GainAccountId = command.GainAccountId; row.LossAccountId = command.LossAccountId;
        row.OpeningEquityAccountId = command.OpeningEquityAccountId; row.LastRequestId = command.RequestId; row.LastRequestHash = hash;
        row.UpdatedBy = Actor(user); row.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(token);
        await audit.WriteAsync(user, "CONFIGURE_FX", PermissionResources.Setting, row.Id.ToString(), "Configured company FX accounts without financial posting.",
            before, new { row.CompanyId, row.BaseCurrencyId, row.GainAccountId, row.LossAccountId, row.OpeningEquityAccountId, row.Version }, cancellationToken: token);
        return FxValuationResult.Success(row.Id);
    }

    public async Task<FxValuationResult> CreateOpeningAsync(CreateForeignCurrencyOpeningCommand command, ClaimsPrincipal user, CancellationToken token = default)
    {
        await AccessAsync(user, PermissionActions.Create, true, token);
        using var entry = db.BeginTransactionEntry();
        var entryBranch = await db.ResolveTransactionEntryBranchAsync(command.BranchId, user, PermissionResources.GeneralJournal, token);
        if (entryBranch == Guid.Empty)
            return FxValuationResult.Failure("Pilih Branch yang diizinkan atau atur Default Branch pada profil User.");
        command = command with { BranchId = entryBranch };
        var actor = Actor(user); var hash = MonetaryOpenItemReader.Hash(new { Actor = actor, Command = command });
        if (command.RequestId == Guid.Empty) return FxValuationResult.Failure("A foreign opening request identifier is required.");
        var replay = await db.ForeignCurrencyOpenings.SingleOrDefaultAsync(x => x.RequestId == command.RequestId, token);
        if (replay is not null) return replay.RequestHash == hash ? FxValuationResult.Success(replay.Id, replay.JournalEntryId) : FxValuationResult.Failure("This foreign opening request was already used with different values.");
        var branch = await BranchAsync(command.BranchId, user, PermissionActions.Create, token);
        var config = await ConfigurationAsync(branch.CompanyId, token);
        if (command.Side is not ("AR" or "AP") || command.ForeignAmount <= 0 || command.ForeignAmount != decimal.Round(command.ForeignAmount, 2) ||
            command.ForeignAmount > 999999999999m || string.IsNullOrWhiteSpace(command.Description) || command.Description.Trim().Length > 500 || command.DueDate < command.DocumentDate)
            return FxValuationResult.Failure("Choose AR or AP, a positive foreign amount with at most two decimals, a due date and a description.");
        var partner = await db.BusinessPartners.AsNoTracking().SingleOrDefaultAsync(x => x.Id == command.BusinessPartnerId && x.IsActive, token);
        if (partner is null || command.Side == "AR" && partner.PartnerType is not ("Customer" or "Both") || command.Side == "AP" && partner.PartnerType is not ("Supplier" or "Both"))
            return FxValuationResult.Failure("Select an accessible active customer for AR or supplier for AP.");
        var period = await PeriodAsync(branch.Id, command.DocumentDate, token);
        var useBaseCurrency = command.ExchangeRateId == Guid.Empty &&
            (command.CurrencyId == Guid.Empty || command.CurrencyId == config.BaseCurrencyId);
        var rate = useBaseCurrency ? null
            : await RateAsync(command.ExchangeRateId, command.CurrencyId, config.BaseCurrencyId, command.DocumentDate, token);
        var currencyId = rate?.CurrencyId ?? config.BaseCurrencyId;
        var rateSnapshot = rate?.Rate ?? 1m;
        var control = await db.OperationalAccountMappings.Where(x => x.Role == command.Side).Select(x => x.FinanceAccountId).SingleOrDefaultAsync(token);
        if (!await AccountAsync(control, config.BaseCurrencyId, command.Side == "AR" ? FinanceAccountSystemTypes.Asset : FinanceAccountSystemTypes.Liability, true, token))
            return FxValuationResult.Failure("The mapped AR/AP control account must be active and postable in company base currency.");
        var baseAmount = MonetaryItemCarryingValue.Money(command.ForeignAmount * rateSnapshot);
        if (baseAmount <= 0 || baseAmount > 999999999999999m) return FxValuationResult.Failure("The translated opening amount is outside the supported monetary range.");
        var number = await numbers.NextAsync("FOREIGN_CURRENCY_OPENING", "FOP", 5);
        var journalNumber = await numbers.NextAsync(GeneralJournalService.JournalEntryDocumentType, "GL", 5);
        var opening = new ForeignCurrencyOpening { Number = number, BranchId = branch.Id, BusinessPartnerId = partner.Id, CurrencyId = currencyId,
            BaseCurrencyId = config.BaseCurrencyId, Side = command.Side, DocumentDate = command.DocumentDate, DueDate = command.DueDate,
            ForeignAmount = command.ForeignAmount, ExchangeRateId = rate?.Id, ExchangeRateVersion = rate?.Version ?? 0, RateSnapshot = rateSnapshot,
            OriginalBaseAmount = baseAmount, ControlAccountId = control, EquityAccountId = config.OpeningEquityAccountId,
            RequestId = command.RequestId, RequestHash = hash, Description = command.Description.Trim(), CreatedBy = actor };
        var journal = NewJournal(journalNumber, branch.Id, period.Id, config.BaseCurrencyId, command.DocumentDate,
            JournalEntrySources.Opening, opening.Id, number, MonetaryOpenItemReader.OpeningKey(opening.Id), opening.Description, actor);
        opening.JournalEntryId = journal.Id;
        var controlDebit = command.Side == "AR";
        var lines = new[] { BaseLine(journal, 1, control, controlDebit ? baseAmount : 0, controlDebit ? 0 : baseAmount, partner.Id, opening.Id, actor),
            BaseLine(journal, 2, opening.EquityAccountId, controlDebit ? 0 : baseAmount, controlDebit ? baseAmount : 0, partner.Id, opening.Id, actor) };
        journal.TotalDebit = journal.TotalCredit = baseAmount;
        db.AddRange(opening, journal); db.JournalEntryLines.AddRange(lines); await db.SaveChangesAsync(token);
        await audit.WriteAsync(user, "CREATE_FOREIGN_OPENING_DRAFT", PermissionResources.GeneralJournal, journal.Id.ToString(),
            "Created a source-backed foreign monetary opening Draft; no open item or financial balance is posted yet.",
            after: new { opening.Id, opening.Number, opening.ForeignAmount, opening.RateSnapshot, opening.OriginalBaseAmount, JournalId = journal.Id, RateId = rate?.Id }, cancellationToken: token);
        return FxValuationResult.Success(opening.Id, journal.Id);
    }
}
