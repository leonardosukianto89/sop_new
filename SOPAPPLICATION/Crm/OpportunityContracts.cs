using System.Security.Claims;

namespace SOPAPPLICATION.Crm;

public sealed record CreateOpportunityCommand(
    Guid BusinessPartnerId,
    Guid OwnerUserId,
    Guid CurrencyId,
    string Title,
    string Stage,
    int Probability,
    decimal EstimatedValue,
    DateTime ExpectedCloseDate,
    string Source,
    int LeadScore,
    string? CustomData);

public sealed record UpdateOpportunityStageCommand(
    Guid OpportunityId,
    string Stage,
    int Probability,
    DateTime ExpectedCloseDate,
    long BaseVersion);

public sealed record UpdateOpportunityDetailsCommand(
    Guid OpportunityId,
    Guid BusinessPartnerId,
    Guid CurrencyId,
    string Title,
    decimal EstimatedValue,
    string Source,
    int LeadScore,
    long BaseVersion);

public sealed record CloseOpportunityCommand(
    Guid OpportunityId,
    bool Won,
    string Reason,
    long BaseVersion);

public sealed record TransferOpportunityOwnerCommand(
    Guid OpportunityId,
    Guid NewOwnerUserId,
    string? Reason,
    long BaseVersion);

public sealed record AddOpportunityActivityCommand(
    Guid OpportunityId,
    string ActivityType,
    string Subject,
    string Status,
    DateTime DueAt,
    string? Note,
    long BaseVersion);

public sealed record UpdateOpportunityActivityCommand(
    Guid OpportunityId, Guid ActivityId, string ActivityType, string Subject,
    string Status, DateTime DueAt, string? Note, long BaseVersion);

public sealed record OpportunityResult(
    bool Succeeded,
    Guid? Id = null,
    string? Number = null,
    long? Version = null,
    IReadOnlyList<string>? Errors = null)
{
    public static OpportunityResult Success(
        Guid id,
        string number,
        long version) =>
        new(true, id, number, version);

    public static OpportunityResult Failure(params string[] errors) =>
        new(false, null, null, null, errors);
}

public interface IOpportunityService
{
    Task<OpportunityResult> UpdateActivityAsync(UpdateOpportunityActivityCommand command,
        ClaimsPrincipal principal, CancellationToken cancellationToken = default);

    Task<OpportunityResult> CreateAsync(
        CreateOpportunityCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default);

    Task<OpportunityResult> UpdateStageAsync(
        UpdateOpportunityStageCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default);

    Task<OpportunityResult> UpdateDetailsAsync(
        UpdateOpportunityDetailsCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default);

    Task<OpportunityResult> CloseAsync(
        CloseOpportunityCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default);

    Task<OpportunityResult> TransferOwnerAsync(
        TransferOpportunityOwnerCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default);

    Task<OpportunityResult> AddActivityAsync(
        AddOpportunityActivityCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default);
}
