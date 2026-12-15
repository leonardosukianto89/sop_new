using System.Security.Claims;

namespace SOPAPPLICATION.Finance;

public interface IPartnerAdvanceService
{
    Task<PaymentResult> ApplyAsync(Guid creditOpenItemId, long creditVersion, Guid targetOpenItemId, DateOnly date, decimal amount, string? note, ClaimsPrincipal user, CancellationToken token = default);
    Task<PaymentResult> CancelAsync(Guid applicationId, long version, string reason, ClaimsPrincipal user, CancellationToken token = default);
}
