using System.Security.Claims;

namespace SOPAPPLICATION.Finance;

public sealed record CreateFiscalYearCommand(
    string? ReferenceCode,
    string Name,
    string CalendarType,
    DateOnly StartDate,
    DateOnly EndDate);

public sealed record ChangeFiscalModuleLockCommand(
    Guid LockId,
    long ExpectedVersion,
    string TargetStatus,
    string Reason);

public sealed record CreateFiscalPeriodCommand(
    Guid FiscalYearId,
    long ExpectedFiscalYearVersion,
    string Name,
    DateOnly StartDate,
    DateOnly EndDate);

public sealed record UpdateFiscalPeriodCommand(
    Guid FiscalPeriodId,
    long ExpectedVersion,
    string Name,
    DateOnly StartDate,
    DateOnly EndDate);

public sealed record DeleteFiscalPeriodCommand(
    Guid FiscalPeriodId,
    long ExpectedVersion);

public sealed record CloseFiscalYearCommand(
    Guid FiscalYearId,
    long ExpectedVersion,
    string Reason);

public sealed record FiscalPostingCheckRequest(
    DateOnly PostingDate,
    string Module,
    bool HasSoftCloseOverride,
    string? OverrideReason,
    string? Resource = null,
    Guid? EntityId = null);

public sealed record FiscalPostingCheckResult(
    bool Allowed,
    Guid? FiscalPeriodId,
    string? PeriodName,
    string? EffectiveStatus,
    bool RequiresExceptionAudit,
    string? Error);

public sealed record FiscalClosingChecklistIssue(
    string Module,
    string ChecklistKey,
    string Title,
    int IssueCount,
    string Details);

public sealed record FiscalClosingChecklistResult(
    bool Succeeded,
    IReadOnlyList<FiscalClosingChecklistIssue> Issues);

public interface IFiscalCalendarService
{
    Task<MasterData.MasterMutationResult> CreateYearAsync(
        ClaimsPrincipal principal,
        CreateFiscalYearCommand command,
        CancellationToken cancellationToken = default);
    Task<MasterData.MasterMutationResult> OpenYearAsync(
        ClaimsPrincipal principal,
        Guid fiscalYearId,
        long expectedVersion,
        CancellationToken cancellationToken = default);
    Task<MasterData.MasterMutationResult> CloseYearAsync(
        ClaimsPrincipal principal,
        CloseFiscalYearCommand command,
        CancellationToken cancellationToken = default);
    Task<MasterData.MasterMutationResult> SoftDeleteYearAsync(
        ClaimsPrincipal principal,
        Guid fiscalYearId,
        long expectedVersion,
        CancellationToken cancellationToken = default);
    Task<MasterData.MasterMutationResult> CreatePeriodAsync(
        ClaimsPrincipal principal,
        CreateFiscalPeriodCommand command,
        CancellationToken cancellationToken = default);
    Task<MasterData.MasterMutationResult> UpdatePeriodAsync(
        ClaimsPrincipal principal,
        UpdateFiscalPeriodCommand command,
        CancellationToken cancellationToken = default);
    Task<MasterData.MasterMutationResult> DeletePeriodAsync(
        ClaimsPrincipal principal,
        DeleteFiscalPeriodCommand command,
        CancellationToken cancellationToken = default);
    Task<MasterData.MasterMutationResult> ChangeModuleLockAsync(
        ClaimsPrincipal principal,
        ChangeFiscalModuleLockCommand command,
        CancellationToken cancellationToken = default);
    Task<MasterData.MasterMutationResult> RequestReopenAsync(
        ClaimsPrincipal principal,
        Guid lockId,
        long expectedVersion,
        string reason,
        CancellationToken cancellationToken = default);
    Task<MasterData.MasterMutationResult> DecideReopenAsync(
        ClaimsPrincipal principal,
        Guid requestId,
        long expectedVersion,
        bool approve,
        string? note,
        CancellationToken cancellationToken = default);
    Task<FiscalClosingChecklistResult> ValidateClosingChecklistAsync(
        Guid fiscalPeriodId,
        string module,
        CancellationToken cancellationToken = default);
    Task<FiscalPostingCheckResult> CheckPostingAsync(
        ClaimsPrincipal principal,
        FiscalPostingCheckRequest request,
        CancellationToken cancellationToken = default);
}
