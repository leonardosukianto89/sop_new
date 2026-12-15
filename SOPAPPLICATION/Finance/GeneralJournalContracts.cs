using System.Security.Claims;

namespace SOPAPPLICATION.Finance;

public sealed record CreateJournalEntryCommand(
    Guid BranchId,
    DateOnly DocumentDate,
    DateOnly PostingDate,
    Guid? CurrencyId,
    string? ReferenceNumber,
    string Description,
    string? IdempotencyKey);

public sealed record UpdateJournalEntryHeaderCommand(
    Guid JournalEntryId,
    long BaseVersion,
    Guid BranchId,
    DateOnly DocumentDate,
    DateOnly PostingDate,
    Guid? CurrencyId,
    string? ReferenceNumber,
    string Description);

public sealed record AddJournalEntryLineCommand(
    Guid JournalEntryId,
    Guid FinanceAccountId,
    Guid? DepartmentId,
    Guid? BusinessPartnerId,
    Guid? ProductId,
    Guid? CurrencyId,
    decimal DebitAmount,
    decimal CreditAmount,
    decimal ExchangeRateSnapshot,
    string? Description);

public sealed record ReverseJournalEntryCommand(
    Guid JournalEntryId,
    long BaseVersion,
    DateOnly ReversalDate,
    string Reason);

public sealed record JournalEntryResult(
    bool Succeeded,
    Guid? Id = null,
    string? Number = null,
    IReadOnlyList<string>? Errors = null)
{
    public static JournalEntryResult Success(Guid id, string number) =>
        new(true, id, number, Array.Empty<string>());

    public static JournalEntryResult Failure(params string[] errors) =>
        new(false, null, null, errors);

    public static JournalEntryResult Failure(IEnumerable<string> errors) =>
        new(false, null, null, errors.ToArray());
}

public interface IGeneralJournalService
{
    Task<JournalEntryResult> CreateAsync(
        CreateJournalEntryCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default);

    Task<JournalEntryResult> AddLineAsync(
        AddJournalEntryLineCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default);

    Task<JournalEntryResult> UpdateHeaderAsync(
        UpdateJournalEntryHeaderCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default);

    Task<JournalEntryResult> SubmitAsync(
        Guid journalEntryId,
        long baseVersion,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default);

    Task<JournalEntryResult> ApproveAsync(
        Guid journalEntryId,
        long baseVersion,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default);

    Task<JournalEntryResult> PostAsync(
        Guid journalEntryId,
        long baseVersion,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default);

    Task<JournalEntryResult> CancelAsync(
        Guid journalEntryId,
        long baseVersion,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default);

    Task<JournalEntryResult> ReverseAsync(
        ReverseJournalEntryCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default);
}
