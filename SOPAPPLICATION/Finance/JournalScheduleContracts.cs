using System.Security.Claims;

namespace SOPAPPLICATION.Finance;

public sealed record JournalScheduleLineInput(Guid FinanceAccountId, Guid? DepartmentId, decimal DebitAmount,
    decimal CreditAmount, decimal ExchangeRateSnapshot, string? Description);
public sealed record CreateJournalScheduleCommand(Guid BranchId, Guid CurrencyId, string Name, string Kind,
    string Frequency, DateOnly StartDate, DateOnly EndDate, int ReversalOffsetDays, string Description,
    IReadOnlyList<JournalScheduleLineInput> Lines, Guid RequestId, Guid? PreviousRevisionId = null);
public sealed record PublishJournalScheduleCommand(Guid JournalScheduleId, long BaseVersion, Guid RequestId);
public sealed record UpdateJournalScheduleCommand(Guid JournalScheduleId, long BaseVersion, Guid CurrencyId, string Name,
    string Kind, string Frequency, DateOnly StartDate, DateOnly EndDate, int ReversalOffsetDays, string Description,
    IReadOnlyList<JournalScheduleLineInput> Lines);
public sealed record GenerateScheduledJournalCommand(Guid JournalScheduleId, long BaseVersion, DateOnly DueDate, Guid RequestId);
public sealed record ReverseScheduledAccrualCommand(Guid OccurrenceId, long BaseVersion, string Reason, Guid RequestId, DateOnly? ReversalDate = null);
public sealed record RetireJournalScheduleCommand(Guid JournalScheduleId, long BaseVersion, string Reason);
public sealed record JournalScheduleResult(bool Succeeded, Guid? Id = null, Guid? JournalId = null, string? Error = null)
{
    public static JournalScheduleResult Success(Guid id, Guid? journalId = null) => new(true, id, journalId);
    public static JournalScheduleResult Failure(string message) => new(false, Error: message);
}
public sealed record JournalScheduleSummary(Guid Id, string Code, string Name, int RevisionNo, string Kind,
    string Frequency, string Status, string Branch, DateOnly StartDate, DateOnly EndDate, long Version);
public sealed record ScheduledJournalView(Guid Id, DateOnly DueDate, DateOnly? ReversalDueDate, Guid JournalId,
    string JournalNumber, string JournalStatus, Guid? ReversalJournalId, long Version);
public sealed record JournalScheduleView(JournalScheduleSummary Header, Guid BranchId, Guid CurrencyId, string Currency,
    string Description, decimal TotalDebit, decimal TotalCredit, bool CanConfigure, bool CanGenerate,
    IReadOnlyList<JournalScheduleLineView> Lines, IReadOnlyList<ScheduledJournalView> Occurrences,
    IReadOnlyList<DateOnly> DueDates);
public sealed record JournalScheduleLineView(int LineNumber, Guid FinanceAccountId, Guid? DepartmentId, string Account, string? Department, decimal Debit,
    decimal Credit, decimal ExchangeRate, string? Description);
public interface IJournalScheduleService
{
    Task<IReadOnlyList<JournalScheduleSummary>> ListAsync(ClaimsPrincipal user, CancellationToken token = default);
    Task<JournalScheduleView?> GetAsync(Guid id, ClaimsPrincipal user, CancellationToken token = default);
    Task<JournalScheduleResult> CreateAsync(CreateJournalScheduleCommand command, ClaimsPrincipal user, CancellationToken token = default);
    Task<JournalScheduleResult> UpdateAsync(UpdateJournalScheduleCommand command, ClaimsPrincipal user, CancellationToken token = default);
    Task<JournalScheduleResult> PublishAsync(PublishJournalScheduleCommand command, ClaimsPrincipal user, CancellationToken token = default);
    Task<JournalScheduleResult> GenerateAsync(GenerateScheduledJournalCommand command, ClaimsPrincipal user, CancellationToken token = default);
    Task<JournalScheduleResult> ReverseAccrualAsync(ReverseScheduledAccrualCommand command, ClaimsPrincipal user, CancellationToken token = default);
    Task<JournalScheduleResult> RetireAsync(RetireJournalScheduleCommand command, ClaimsPrincipal user, CancellationToken token = default);
}
