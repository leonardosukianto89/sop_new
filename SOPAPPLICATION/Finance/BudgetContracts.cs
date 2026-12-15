using System.Security.Claims;

namespace SOPAPPLICATION.Finance;

public sealed record BudgetLineInput(Guid FiscalPeriodId, Guid FinanceAccountId, Guid? DepartmentId, decimal PlannedAmount);
public sealed record CreateBudgetCommand(Guid BranchId, Guid FiscalYearId, string Name, string ControlMode,
    IReadOnlyList<BudgetLineInput> Lines, Guid RequestId, Guid? PreviousRevisionId = null);
public sealed record PublishBudgetCommand(Guid BudgetVersionId, long BaseVersion, Guid RequestId);
public sealed record ReserveBudgetCommand(Guid BudgetLineId, DateOnly Date, decimal Amount, string Purpose, Guid RequestId);
public sealed record ReleaseBudgetCommand(Guid CommitmentId, long BaseVersion, DateOnly Date, decimal Amount, string Reason, Guid RequestId);
public sealed record GenerateBudgetJournalCommand(Guid CommitmentId, long BaseVersion, DateOnly Date, decimal Amount,
    Guid CounterAccountId, string Description, Guid RequestId);
public sealed record BudgetResult(bool Succeeded, Guid? Id = null, Guid? JournalId = null, string? Error = null, string? Warning = null)
{
    public static BudgetResult Success(Guid id, Guid? journalId = null, string? warning = null) => new(true, id, journalId, Warning: warning);
    public static BudgetResult Failure(string message) => new(false, Error: message);
}
public sealed record BudgetSummary(Guid Id, string Code, string Name, int RevisionNo, Guid BranchId, string Branch,
    string FiscalYear, string Currency, string Status, string ControlMode, long Version);
public sealed record BudgetLineBalance(Guid Id, int LineNumber, Guid FiscalPeriodId, string Period, DateOnly From, DateOnly To,
    Guid FinanceAccountId, string Account, Guid? DepartmentId, string? Department, decimal Planned, decimal Actual, decimal Reserved, decimal Available);
public sealed record BudgetCommitmentView(Guid Id, Guid BudgetLineId, string Number, string Purpose, DateOnly Date,
    decimal Amount, decimal Reserved, decimal PendingDraftAmount, long Version);
public sealed record BudgetJournalView(Guid Id, Guid CommitmentId, string CommitmentNumber, Guid JournalId, string JournalNumber,
    string Status, DateOnly Date, decimal Amount);
public sealed record BudgetEventView(Guid Id, Guid CommitmentId, string CommitmentNumber, string Kind, DateOnly Date,
    decimal ReservedDelta, Guid? JournalId, string Reason);
public sealed record BudgetView(BudgetSummary Header, DateOnly AsOf, bool CanConfigure, bool CanReserve,
    IReadOnlyList<BudgetLineBalance> Lines, IReadOnlyList<BudgetCommitmentView> Commitments,
    IReadOnlyList<BudgetJournalView> Journals, IReadOnlyList<BudgetEventView> Events);
public interface IBudgetService
{
    Task<IReadOnlyList<BudgetSummary>> ListAsync(ClaimsPrincipal user, CancellationToken token = default);
    Task<BudgetView?> GetAsync(Guid id, DateOnly asOf, ClaimsPrincipal user, CancellationToken token = default);
    Task<BudgetResult> CreateAsync(CreateBudgetCommand command, ClaimsPrincipal user, CancellationToken token = default);
    Task<BudgetResult> PublishAsync(PublishBudgetCommand command, ClaimsPrincipal user, CancellationToken token = default);
    Task<BudgetResult> ReserveAsync(ReserveBudgetCommand command, ClaimsPrincipal user, CancellationToken token = default);
    Task<BudgetResult> ReleaseAsync(ReleaseBudgetCommand command, ClaimsPrincipal user, CancellationToken token = default);
    Task<BudgetResult> GenerateJournalAsync(GenerateBudgetJournalCommand command, ClaimsPrincipal user, CancellationToken token = default);
}
