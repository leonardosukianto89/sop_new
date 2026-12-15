using System.Security.Claims;

namespace SOPAPPLICATION.MasterData;

public sealed record CreateHolidayCalendarEventCommand(
    Guid CompanyId,
    Guid? BranchId,
    DateOnly HolidayDate,
    string? ReferenceCode,
    string Name,
    string HolidayType,
    bool IsRecurringAnnual,
    string? Description);

public sealed record UpdateHolidayCalendarEventCommand(
    Guid EventId,
    long ExpectedVersion,
    Guid CompanyId,
    Guid? BranchId,
    DateOnly HolidayDate,
    string? ReferenceCode,
    string Name,
    string HolidayType,
    bool IsRecurringAnnual,
    bool IsActive,
    string? Description);

public sealed record HolidayCalendarRequest(
    Guid CompanyId,
    Guid? BranchId,
    DateOnly FromDate,
    DateOnly ToDate);

public sealed record HolidayCalendarResult(
    bool Succeeded,
    Guid CompanyId,
    Guid? BranchId,
    DateOnly FromDate,
    DateOnly ToDate,
    IReadOnlySet<DateOnly> NonBusinessDates,
    string? Error);

public interface IHolidayCalendarService
{
    Task<MasterMutationResult> CreateAsync(
        ClaimsPrincipal principal,
        CreateHolidayCalendarEventCommand command,
        CancellationToken cancellationToken = default);

    Task<MasterMutationResult> UpdateAsync(
        ClaimsPrincipal principal,
        UpdateHolidayCalendarEventCommand command,
        CancellationToken cancellationToken = default);

    Task<MasterMutationResult> SoftDeleteAsync(
        ClaimsPrincipal principal,
        Guid eventId,
        long expectedVersion,
        CancellationToken cancellationToken = default);

    Task<HolidayCalendarResult> GetNonBusinessDatesAsync(
        HolidayCalendarRequest request,
        CancellationToken cancellationToken = default);
}
