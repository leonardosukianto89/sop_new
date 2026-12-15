using System.Security.Claims;

namespace SOPAPPLICATION.Purchasing;

public sealed record SupplierQualificationCriterion(string Code, string Name, bool Required, string Result, string? Evidence);
public sealed record CreateSupplierQualificationReviewCommand(Guid SupplierId, DateOnly ValidFrom, DateOnly ValidTo,
    long ExpectedQualificationVersion, string IdempotencyKey, string? Summary = null);
public sealed record UpdateSupplierQualificationReviewCommand(Guid ReviewId, long ExpectedVersion, DateOnly ValidFrom,
    DateOnly ValidTo, IReadOnlyList<SupplierQualificationCriterion> Criteria, string? Summary, string IdempotencyKey);
public sealed record SubmitSupplierQualificationReviewCommand(Guid ReviewId, long ExpectedVersion, string IdempotencyKey);
public sealed record DecideSupplierQualificationCommand(Guid ReviewId, long ExpectedVersion, string Action, string? Comment, string IdempotencyKey,
    long? ExpectedWorkflowVersion = null);
public sealed record SuspendSupplierQualificationCommand(Guid SupplierId, long ExpectedVersion, string Reason, string IdempotencyKey);

public sealed record SupplierQualificationResult(bool Succeeded, Guid? Id = null, string? Number = null, IReadOnlyList<string>? Errors = null)
{
    public static SupplierQualificationResult Success(Guid id, string number) => new(true, id, number);
    public static SupplierQualificationResult Failure(params string[] errors) => new(false, Errors: errors);
}

public sealed record SupplierEligibility(bool Eligible, string Status, string Message, Guid? ApprovedReviewId = null,
    DateOnly? ValidFrom = null, DateOnly? ValidTo = null);

public interface ISupplierQualificationService
{
    Task<SupplierQualificationResult> CreateReviewAsync(CreateSupplierQualificationReviewCommand command, ClaimsPrincipal principal, CancellationToken token = default);
    Task<SupplierQualificationResult> UpdateReviewAsync(UpdateSupplierQualificationReviewCommand command, ClaimsPrincipal principal, CancellationToken token = default);
    Task<SupplierQualificationResult> SubmitAsync(SubmitSupplierQualificationReviewCommand command, ClaimsPrincipal principal, CancellationToken token = default);
    Task<SupplierQualificationResult> DecideAsync(DecideSupplierQualificationCommand command, ClaimsPrincipal principal, CancellationToken token = default);
    Task<SupplierQualificationResult> SuspendAsync(SuspendSupplierQualificationCommand command, ClaimsPrincipal principal, CancellationToken token = default);
    Task<SupplierQualificationResult> CancelReviewAsync(DecideSupplierQualificationCommand command, ClaimsPrincipal principal, CancellationToken token = default);
}
