using System.Security.Claims;

namespace SOPAPPLICATION.MasterData;

public sealed record FinanceAccountDraftData(
    string? ReferenceCode,
    string AccountNumber,
    string Name,
    Guid? ParentAccountId,
    Guid AccountTypeId,
    Guid AccountSubtypeId,
    bool IsPostable,
    bool IsControlAccount,
    bool AllowManualJournal,
    bool RequiresReconciliation,
    Guid? CurrencyId,
    string? SystemAccountKey,
    string Status,
    string? InternalNote);

public sealed record CreateFinanceAccountDraftCommand(
    string? ReferenceCode,
    string AccountNumber,
    string Name,
    Guid? ParentAccountId,
    Guid AccountTypeId,
    Guid AccountSubtypeId,
    bool IsPostable,
    bool IsControlAccount,
    bool AllowManualJournal,
    bool RequiresReconciliation,
    Guid? CurrencyId,
    string? SystemAccountKey,
    string? InternalNote);

public sealed record StartFinanceAccountRevisionCommand(
    Guid FinanceAccountId,
    long ExpectedVersion);

public sealed record CreateFinanceAccountSubtypeCommand(
    string Code,
    string Name,
    Guid AccountTypeId,
    string SystemBehaviorKey);

public sealed record SubmitFinanceAccountChangeCommand(
    Guid FinanceAccountId,
    Guid? ChangeRequestId,
    long ExpectedVersion);

public sealed record DecideFinanceAccountChangeCommand(
    Guid ChangeRequestId,
    long ExpectedVersion,
    string? DecisionNote);

public interface IFinanceAccountService
{
    Task<MasterMutationResult> CreateDraftAsync(
        ClaimsPrincipal principal,
        CreateFinanceAccountDraftCommand command,
        CancellationToken cancellationToken = default);

    Task<MasterMutationResult> StartRevisionAsync(
        ClaimsPrincipal principal,
        StartFinanceAccountRevisionCommand command,
        CancellationToken cancellationToken = default);

    Task<MasterMutationResult> SubmitAsync(
        ClaimsPrincipal principal,
        SubmitFinanceAccountChangeCommand command,
        CancellationToken cancellationToken = default);

    Task<MasterMutationResult> ApproveAsync(
        ClaimsPrincipal principal,
        DecideFinanceAccountChangeCommand command,
        CancellationToken cancellationToken = default);

    Task<MasterMutationResult> RejectAsync(
        ClaimsPrincipal principal,
        DecideFinanceAccountChangeCommand command,
        CancellationToken cancellationToken = default);

    Task<MasterMutationResult> RequestDeleteAsync(
        ClaimsPrincipal principal,
        StartFinanceAccountRevisionCommand command,
        CancellationToken cancellationToken = default);

    Task<MasterMutationResult> CreateSubtypeAsync(
        ClaimsPrincipal principal,
        CreateFinanceAccountSubtypeCommand command,
        CancellationToken cancellationToken = default);
}
