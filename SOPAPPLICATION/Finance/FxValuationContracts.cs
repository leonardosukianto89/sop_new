using System.Security.Claims;

namespace SOPAPPLICATION.Finance;

public sealed record ConfigureFxFinanceCommand(Guid BranchId, long BaseVersion, Guid GainAccountId,
    Guid LossAccountId, Guid OpeningEquityAccountId, Guid RequestId);
public sealed record FxFinanceConfigurationView(Guid CompanyId, Guid BaseCurrencyId, Guid GainAccountId,
    Guid LossAccountId, Guid OpeningEquityAccountId, long Version);
public sealed record CreateForeignCurrencyOpeningCommand(Guid BranchId, Guid BusinessPartnerId, string Side,
    Guid CurrencyId, DateOnly DocumentDate, DateOnly DueDate, decimal ForeignAmount, Guid ExchangeRateId,
    string Description, Guid RequestId);
public sealed record PreviewFxValuationCommand(Guid BranchId, Guid CurrencyId, DateOnly ValuationDate, Guid ExchangeRateId, Guid RequestId);
public sealed record GenerateFxValuationJournalCommand(Guid RunId, long BaseVersion, Guid RequestId);
public sealed record ReverseFxValuationCommand(Guid RunId, long BaseVersion, DateOnly ReversalDate, string Reason, Guid RequestId);
public sealed record ReverseForeignCurrencyOpeningCommand(Guid OpeningId, long BaseVersion, DateOnly ReversalDate, string Reason, Guid RequestId);
public sealed record FxValuationResult(bool Succeeded, Guid? Id = null, Guid? JournalId = null, string? Error = null)
{
    public static FxValuationResult Success(Guid id, Guid? journalId = null) => new(true, id, journalId);
    public static FxValuationResult Failure(string error) => new(false, Error: error);
}
public sealed record ForeignCurrencyOpeningView(Guid Id, string Number, Guid BranchId, string Branch, Guid BusinessPartnerId,
    string BusinessPartner, string Side, Guid CurrencyId, string Currency, string BaseCurrency, DateOnly Date,
    DateOnly DueDate, decimal ForeignAmount, decimal Rate, decimal OriginalBase, Guid JournalId, string JournalNumber,
    string JournalStatus, Guid? OpenItemId, Guid? ReversalJournalId, long Version);
public sealed record FxValuationSummary(Guid Id, string Number, Guid BranchId, string Branch, string Currency,
    string BaseCurrency, DateOnly Date, decimal Rate, int RateRevision, string Status, Guid? JournalId,
    string? JournalNumber, Guid? ReversalJournalId, long Version);
public sealed record FxValuationLineView(Guid Id, Guid OpenItemId, string SourceNumber, string BusinessPartner, string Side,
    Guid SourceJournalId, decimal ForeignOutstanding, decimal BaseCarrying, decimal TranslatedBase, decimal BaseDelta);
public sealed record FxValuationView(FxValuationSummary Header, IReadOnlyList<FxValuationLineView> Lines);
public interface IFxValuationService
{
    Task<FxFinanceConfigurationView?> GetConfigurationAsync(Guid branchId, ClaimsPrincipal user, CancellationToken token = default);
    Task<FxValuationResult> ConfigureAsync(ConfigureFxFinanceCommand command, ClaimsPrincipal user, CancellationToken token = default);
    Task<IReadOnlyList<FxValuationSummary>> ListAsync(ClaimsPrincipal user, CancellationToken token = default);
    Task<FxValuationView?> GetAsync(Guid id, ClaimsPrincipal user, CancellationToken token = default);
    Task<IReadOnlyList<ForeignCurrencyOpeningView>> ListOpeningsAsync(ClaimsPrincipal user, CancellationToken token = default);
    Task<ForeignCurrencyOpeningView?> GetOpeningAsync(Guid id, ClaimsPrincipal user, CancellationToken token = default);
    Task<FxValuationResult> CreateOpeningAsync(CreateForeignCurrencyOpeningCommand command, ClaimsPrincipal user, CancellationToken token = default);
    Task<FxValuationResult> PreviewAsync(PreviewFxValuationCommand command, ClaimsPrincipal user, CancellationToken token = default);
    Task<FxValuationResult> GenerateJournalAsync(GenerateFxValuationJournalCommand command, ClaimsPrincipal user, CancellationToken token = default);
    Task<FxValuationResult> ReverseAsync(ReverseFxValuationCommand command, ClaimsPrincipal user, CancellationToken token = default);
    Task<FxValuationResult> ReverseOpeningAsync(ReverseForeignCurrencyOpeningCommand command, ClaimsPrincipal user, CancellationToken token = default);
}
