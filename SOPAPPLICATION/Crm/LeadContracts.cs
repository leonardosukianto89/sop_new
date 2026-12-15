using System.Security.Claims;

namespace SOPAPPLICATION.Crm;

public sealed record CreateLeadCommand(
    Guid OwnerUserId,
    Guid CurrencyId,
    string Name,
    string? CompanyName,
    string? Email,
    string? Phone,
    string Source,
    int Score,
    decimal EstimatedValue,
    DateTime ExpectedCloseDate,
    string? CustomData);

public sealed record ConvertLeadToOpportunityCommand(
    Guid LeadId,
    Guid? BusinessPartnerId,
    string OpportunityTitle,
    int Probability,
    long BaseVersion);

public sealed record UpdateLeadCommand(
    Guid LeadId, Guid OwnerUserId, Guid CurrencyId, string Name,
    string? CompanyName, string? Email, string? Phone, string Source,
    int Score, decimal EstimatedValue, DateTime ExpectedCloseDate, long BaseVersion);

public sealed record LeadResult(
    bool Succeeded,
    Guid? Id = null,
    string? Number = null,
    long? Version = null,
    Guid? BusinessPartnerId = null,
    Guid? OpportunityId = null,
    IReadOnlyList<string>? Errors = null)
{
    public static LeadResult Success(
        Guid id,
        string number,
        long version,
        Guid? businessPartnerId = null,
        Guid? opportunityId = null) =>
        new(true, id, number, version, businessPartnerId, opportunityId);

    public static LeadResult Failure(params string[] errors) =>
        new(false, Errors: errors);
}

public interface ILeadService
{
    Task<LeadResult> UpdateAsync(UpdateLeadCommand command, ClaimsPrincipal principal,
        CancellationToken cancellationToken = default);

    Task<LeadResult> CreateAsync(
        CreateLeadCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default);

    Task<LeadResult> ConvertToOpportunityAsync(
        ConvertLeadToOpportunityCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default);
}
