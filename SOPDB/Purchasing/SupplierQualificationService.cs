using System.Security.Claims;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Purchasing;
using SOPAPPLICATION.Workflow;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;
using SOPDB.Workflow;
using SOPMODEL.Entities.MasterData;
using SOPMODEL.Entities.Purchasing;
using SOPMODEL.Entities.Workflow;

namespace SOPDB.Purchasing;

public sealed class SupplierQualificationService(ApplicationDbContext db, IPermissionChecker permissions,
    TransactionNumberService numbers, AuditService audit, DocumentWorkflowBridge workflows,
    IWorkflowRuntimeService runtime) : ISupplierQualificationService
{
    private const string Resource = PermissionResources.SupplierQualification;
    private static Guid Actor(ClaimsPrincipal user) => Guid.TryParse(user.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : Guid.Empty;
    private async Task<bool> CanAsync(ClaimsPrincipal user, string action) => Actor(user) != Guid.Empty &&
        await permissions.HasPermissionAsync(user, Resource, action) &&
        await permissions.HasPermissionAsync(user, PermissionResources.BusinessPartner, PermissionActions.View);
    private async Task<BusinessPartner?> PartnerAsync(Guid id, CancellationToken token) => await db.BusinessPartners.SingleOrDefaultAsync(x =>
        x.Id == id && (x.PartnerType == "Supplier" || x.PartnerType == "Both"), token);
    private async Task<bool> AssessmentAccessAsync(ClaimsPrincipal user, bool editing, CancellationToken token)
    {
        if (!await db.FieldDefinitions.AnyAsync(x => x.Resource == Resource, token))
            return await db.Users.AnyAsync(x => x.Id == Actor(user) && x.IsBuiltinAdmin && !x.IsDeleted && x.Status == "Active", token);
        var policy = await new FieldAccessService(db).GetPolicyAsync(user, Resource, cancellationToken: token);
        return new[] { "criteria", "summary", "validFrom", "validTo" }.All(key => policy.IsFormVisible(key) &&
            (!editing || policy.CanEdit(key)) && (!policy.Rules[key].IsSensitive || policy.Rules[key].CanViewUnmasked));
    }
    private static SupplierQualificationResult Fail(string message) => SupplierQualificationResult.Failure(message);
    private static void Touch(SupplierQualification state, Guid actor)
    { state.UpdatedAt = DateTime.UtcNow; state.UpdatedBy = actor; state.Version++; }
    private static void Touch(SupplierQualificationReview review, Guid actor)
    { review.UpdatedAt = DateTime.UtcNow; review.UpdatedBy = actor; review.Version++; }
    private static async Task<SupplierQualificationResult> Validated(Func<Task<SupplierQualificationResult>> work)
    {
        try { return await work(); }
        catch (InvalidOperationException e) when (!DatabaseFailure.IsRetryable(e) && !DatabaseFailure.IsUniqueViolation(e))
        { return Fail(e.Message); }
    }

    private async Task<SupplierQualificationResult?> RetryAsync(Guid actor, string key, string action, string hash, Guid supplierId, Guid? reviewId, CancellationToken token)
    {
        var previous = await db.SupplierQualificationDecisions.AsNoTracking().SingleOrDefaultAsync(x => x.ActorId == actor && x.IdempotencyKey == key, token);
        if (previous is null) return null;
        if (previous.Action != action || previous.RequestHash != hash || previous.SupplierId != supplierId || reviewId.HasValue && previous.ReviewId != reviewId)
            return Fail("IDEMPOTENCY_CONFLICT: this key was already used for a different qualification operation.");
        var review = previous.ReviewId.HasValue ? await db.SupplierQualificationReviews.AsNoTracking().SingleOrDefaultAsync(x => x.Id == previous.ReviewId, token) : null;
        return SupplierQualificationResult.Success(previous.ReviewId ?? supplierId, review?.Number ?? "Supplier qualification");
    }

    private async Task RecordAsync(ClaimsPrincipal user, SupplierQualification state, SupplierQualificationReview? review,
        string action, string? from, string to, string? comment, string key, string hash, CancellationToken token, Guid? workflowId = null)
    {
        db.SupplierQualificationDecisions.Add(new() { SupplierId = state.SupplierId, ReviewId = review?.Id, Action = action,
            FromStatus = from, ToStatus = to, Comment = comment, ActorId = Actor(user), DocumentVersion = review?.Version ?? state.Version,
            IdempotencyKey = key, RequestHash = hash, WorkflowInstanceId = workflowId });
        await audit.WriteAsync(user, action, Resource, (review?.Id ?? state.SupplierId).ToString(),
            $"{action} supplier qualification {review?.Number ?? state.SupplierId.ToString()}.", after: new {
                state.SupplierId, ReviewId = review?.Id, review?.Number, Status = to, ReviewVersion = review?.Version,
                QualificationVersion = state.Version, state.IsSuspended, review?.ValidFrom, review?.ValidTo }, isSensitive: true, cancellationToken: token);
    }

    public Task<SupplierQualificationResult> CreateReviewAsync(CreateSupplierQualificationReviewCommand command, ClaimsPrincipal principal, CancellationToken token = default) => Validated(async () =>
    {
        if (!await CanAsync(principal, PermissionActions.Create)) return Fail("Qualification create permission is required.");
        if (!await AssessmentAccessAsync(principal, true, token)) return Fail("Unmasked editable qualification fields are required.");
        var supplier = await PartnerAsync(command.SupplierId, token);if (supplier is null) return Fail("Supplier is unavailable or outside your access scope.");
        var key = SupplierQualificationRules.Key(command.IdempotencyKey);SupplierQualificationRules.Dates(command.ValidFrom, command.ValidTo);
        var normalized = command with { IdempotencyKey = key, Summary = SupplierQualificationRules.Text(command.Summary, 2000, "Summary") };
        var hash = SupplierQualificationRules.Hash(normalized);var actor = Actor(principal);
        var retry = await RetryAsync(actor, key, "CREATE_REVIEW", hash, supplier.Id, null, token);if (retry is not null) return retry;
        var state = await db.SupplierQualifications.SingleOrDefaultAsync(x => x.SupplierId == supplier.Id, token);
        if (command.ExpectedQualificationVersion != (state?.Version ?? 0)) return Fail("VERSION_CONFLICT: reload the supplier qualification.");
        var previous = state?.CurrentReviewId is Guid previousId ? await db.SupplierQualificationReviews.SingleAsync(x => x.Id == previousId, token) : null;
        if (previous?.Status is SupplierQualificationStatuses.Draft or SupplierQualificationStatuses.PendingApproval)
            return Fail("Finish or cancel the current review before creating another revision.");
        var number = await numbers.NextAsync(Resource, "SQ", 5);
        var review = new SupplierQualificationReview { Number = number, SupplierId = supplier.Id, BranchId = supplier.BranchId,
            RevisionNumber = (state?.LastRevisionNumber ?? 0) + 1, PreviousReviewId = previous?.Id,
            ValidFrom = command.ValidFrom, ValidTo = command.ValidTo, Summary = normalized.Summary,
            CriteriaJson = previous?.CriteriaJson ?? JsonSerializer.Serialize(SupplierQualificationRules.InitialCriteria()), IdempotencyKey = key,
            CreateRequestHash = hash, CreatedBy = actor, UpdatedBy = actor };
        db.SupplierQualificationReviews.Add(review);
        if (state is null) { state = new() { SupplierId = supplier.Id, UpdatedBy = actor };db.SupplierQualifications.Add(state); }
        else Touch(state, actor);
        state.CurrentReviewId = review.Id;state.LastRevisionNumber = review.RevisionNumber;
        await RecordAsync(principal, state, review, "CREATE_REVIEW", null, review.Status, normalized.Summary, key, hash, token);
        return SupplierQualificationResult.Success(review.Id, review.Number);
    });

    public Task<SupplierQualificationResult> UpdateReviewAsync(UpdateSupplierQualificationReviewCommand command, ClaimsPrincipal principal, CancellationToken token = default) => Validated(async () =>
    {
        if (!await CanAsync(principal, PermissionActions.Edit)) return Fail("Qualification edit permission is required.");
        if (!await AssessmentAccessAsync(principal, true, token)) return Fail("Unmasked editable qualification fields are required.");
        var review = await db.SupplierQualificationReviews.SingleOrDefaultAsync(x => x.Id == command.ReviewId, token);
        if (review is null || await PartnerAsync(review.SupplierId, token) is null) return Fail("Review is unavailable or outside your access scope.");
        var normalized = command with { IdempotencyKey = SupplierQualificationRules.Key(command.IdempotencyKey),
            Criteria = SupplierQualificationRules.Criteria(command.Criteria), Summary = SupplierQualificationRules.Text(command.Summary, 2000, "Summary") };
        var hash = SupplierQualificationRules.Hash(normalized);var actor = Actor(principal);
        var retry = await RetryAsync(actor, normalized.IdempotencyKey, "UPDATE_REVIEW", hash, review.SupplierId, review.Id, token);if (retry is not null) return retry;
        if (review.Version != command.ExpectedVersion || command.ExpectedVersion < 1) return Fail("VERSION_CONFLICT: reload the review.");
        if (review.Status != SupplierQualificationStatuses.Draft) return Fail("Submitted and decided reviews are immutable. Create a new revision.");
        SupplierQualificationRules.Dates(command.ValidFrom, command.ValidTo);
        var state = await db.SupplierQualifications.SingleAsync(x => x.SupplierId == review.SupplierId, token);
        review.ValidFrom = command.ValidFrom;review.ValidTo = command.ValidTo;review.CriteriaJson = JsonSerializer.Serialize(normalized.Criteria);review.Summary = normalized.Summary;
        Touch(review, actor);Touch(state, actor);
        await RecordAsync(principal, state, review, "UPDATE_REVIEW", review.Status, review.Status, normalized.Summary, normalized.IdempotencyKey, hash, token);
        return SupplierQualificationResult.Success(review.Id, review.Number);
    });

    public Task<SupplierQualificationResult> SubmitAsync(SubmitSupplierQualificationReviewCommand command, ClaimsPrincipal principal, CancellationToken token = default) => Validated(async () =>
    {
        if (!await CanAsync(principal, PermissionActions.Submit)) return Fail("Qualification submit permission is required.");
        if (!await AssessmentAccessAsync(principal, false, token)) return Fail("Unmasked assessment access is required before submitting.");
        var review = await db.SupplierQualificationReviews.SingleOrDefaultAsync(x => x.Id == command.ReviewId, token);
        if (review is null || await PartnerAsync(review.SupplierId, token) is null) return Fail("Review is unavailable or outside your access scope.");
        var normalized = command with { IdempotencyKey = SupplierQualificationRules.Key(command.IdempotencyKey) };
        var hash = SupplierQualificationRules.Hash(normalized);var actor = Actor(principal);
        var retry = await RetryAsync(actor, normalized.IdempotencyKey, "SUBMIT", hash, review.SupplierId, review.Id, token);if (retry is not null) return retry;
        if (review.Version != command.ExpectedVersion || command.ExpectedVersion < 1) return Fail("VERSION_CONFLICT: reload the review.");
        if (review.Status != SupplierQualificationStatuses.Draft) return Fail("Only a draft review can be submitted.");
        var error = SupplierQualificationRules.SubmissionError(review.CriteriaJson);if (error is not null) return Fail(error);
        if (review.ValidTo < await ReviewTodayAsync(review, token)) return Fail("Review validity has expired. Update its dates before submitting.");
        if (!await workflows.HasConfigurationAsync(Resource, token)) return Fail("Ask the administrator to publish a Supplier Qualification approval workflow.");
        var state = await db.SupplierQualifications.SingleAsync(x => x.SupplierId == review.SupplierId, token);
        review.Status = SupplierQualificationStatuses.PendingApproval;review.SubmittedAt = DateTime.UtcNow;review.SubmittedBy = actor;Touch(review, actor);Touch(state, actor);
        error = await workflows.StartAsync(Resource, review.Id, "supplier-qualification", review.Version, review.Number, 0, review.CreatedBy, principal, token);
        if (error is not null) return Fail(error);
        await RecordAsync(principal, state, review, "SUBMIT", SupplierQualificationStatuses.Draft, review.Status, null, normalized.IdempotencyKey, hash, token);
        return SupplierQualificationResult.Success(review.Id, review.Number);
    });

    public Task<SupplierQualificationResult> DecideAsync(DecideSupplierQualificationCommand command, ClaimsPrincipal principal, CancellationToken token = default) => Validated(async () =>
    {
        var permission = command.Action switch { WorkflowActions.Approved => PermissionActions.Approve,
            WorkflowActions.Rejected => PermissionActions.Reject, WorkflowActions.RevisionRequested => PermissionActions.RequestRevision, _ => "" };
        if (permission.Length == 0 || !await CanAsync(principal, permission)) return Fail("The requested qualification decision is not permitted.");
        if (!await AssessmentAccessAsync(principal, false, token)) return Fail("Unmasked assessment access is required before making a decision.");
        var review = await db.SupplierQualificationReviews.SingleOrDefaultAsync(x => x.Id == command.ReviewId, token);
        if (review is null || await PartnerAsync(review.SupplierId, token) is null) return Fail("Review is unavailable or outside your access scope.");
        var normalized = command with { IdempotencyKey = SupplierQualificationRules.Key(command.IdempotencyKey), Comment = SupplierQualificationRules.Text(command.Comment, 2000, "Decision reason") };
        if (command.Action != WorkflowActions.Approved && normalized.Comment is null) return Fail("A decision reason is required.");
        var action = ActionCode(command.Action);var hash = SupplierQualificationRules.Hash(normalized);
        var retry = await RetryAsync(Actor(principal), normalized.IdempotencyKey, action, hash, review.SupplierId, review.Id, token);if (retry is not null) return retry;
        var acted = await db.ApprovalActions.AsNoTracking().SingleOrDefaultAsync(x => x.ActedBy == Actor(principal) && x.IdempotencyKey == normalized.IdempotencyKey, token);
        if (acted is not null && (acted.Action != normalized.Action || acted.Comment != normalized.Comment ||
            !await db.WorkflowInstances.AnyAsync(x => x.Id == acted.WorkflowInstanceId && x.Resource == Resource && x.EntityId == review.Id, token)))
            return Fail("IDEMPOTENCY_CONFLICT: this approval key was used for a different decision.");
        if (review.Version != command.ExpectedVersion || command.ExpectedVersion < 1) return Fail("VERSION_CONFLICT: reload the review.");
        if (review.Status != SupplierQualificationStatuses.PendingApproval) return Fail("Only a submitted review can receive an approval decision.");
        var instance = await db.WorkflowInstances.Where(x => x.Resource == Resource && x.EntityId == review.Id && x.Status == WorkflowInstanceStatuses.Running)
            .OrderByDescending(x => x.DocumentRevisionNo).FirstOrDefaultAsync(token);
        if (instance is null) return Fail("The approval instance is unavailable. Ask the administrator to inspect the workflow.");
        if (command.ExpectedWorkflowVersion is null or < 1 || command.ExpectedWorkflowVersion != instance.Version)
            return Fail("VERSION_CONFLICT: the approval step changed. Reload the review before deciding.");
        var result = await runtime.ActAsync(principal, new(instance.Id, normalized.Action, normalized.Comment, normalized.IdempotencyKey, instance.Version), token);
        if (result.Succeeded && instance.Status == WorkflowInstanceStatuses.Running)
            await RecordAsync(principal, await db.SupplierQualifications.SingleAsync(x => x.SupplierId == review.SupplierId, token), review,
                action, review.Status, review.Status, normalized.Comment, normalized.IdempotencyKey, hash, token, instance.Id);
        return result.Succeeded ? SupplierQualificationResult.Success(review.Id, review.Number) : Fail(result.Error ?? "Approval decision failed.");
    });

    // Only the workflow bridge can invoke this callback; the caller owns its atomic transaction.
    internal async Task<string?> ApplyWorkflowDecisionAsync(WorkflowInstance instance, ClaimsPrincipal principal, string? comment, CancellationToken token)
    {
        if (!workflows.ApplyingDecision || instance.Resource != Resource) return "A bound qualification workflow is required.";
        var permission = instance.Status switch { "Approved" => PermissionActions.Approve, "Rejected" => PermissionActions.Reject,
            "RevisionRequested" => PermissionActions.RequestRevision, "Cancelled" => PermissionActions.Cancel, _ => "" };
        if (permission.Length == 0 || !await CanAsync(principal, permission)) return "Qualification decision permission is required.";
        if (!await AssessmentAccessAsync(principal, false, token)) return "Unmasked assessment access is required before making a decision.";
        var review = await db.SupplierQualificationReviews.SingleOrDefaultAsync(x => x.Id == instance.EntityId, token);
        if (review is null || await PartnerAsync(review.SupplierId, token) is null) return "Review is unavailable or outside your access scope.";
        var state = await db.SupplierQualifications.SingleAsync(x => x.SupplierId == review.SupplierId, token);
        if (state.CurrentReviewId != review.Id || review.Status != "PendingApproval") return "The current submitted review has changed.";
        var actor = Actor(principal);var clean = SupplierQualificationRules.Text(comment, 2000, "Decision reason");
        if (instance.Status != "Approved" && clean is null) return "A decision reason is required.";
        if (instance.Status == "Approved")
        {
            var error = SupplierQualificationRules.SubmissionError(review.CriteriaJson);if (error is not null) return error;
            if (review.ValidTo < await ReviewTodayAsync(review, token)) return "Qualification validity has expired. Request a revision.";
            state.ApprovedReviewId = review.Id;state.IsSuspended = false;state.SuspensionReason = null;state.SuspendedAt = null;state.SuspendedBy = null;
        }
        var assignment = db.ChangeTracker.Entries<ApprovalAction>().Where(x => x.State == EntityState.Added).Select(x => x.Entity)
            .SingleOrDefault(x => x.WorkflowInstanceId == instance.Id && x.ActedBy == actor && x.Action == instance.Status);
        if (assignment is null) return "The immutable approval action is missing.";
        var command = new DecideSupplierQualificationCommand(review.Id, review.Version, instance.Status, clean, assignment.IdempotencyKey, instance.Version);
        var from = review.Status;review.Status = instance.Status;review.DecidedAt = DateTime.UtcNow;review.DecidedBy = actor;Touch(review, actor);Touch(state, actor);
        await RecordAsync(principal, state, review, ActionCode(instance.Status), from, review.Status, clean, command.IdempotencyKey,
            SupplierQualificationRules.Hash(command), token, instance.Id);
        return null;
    }

    public Task<SupplierQualificationResult> SuspendAsync(SuspendSupplierQualificationCommand command, ClaimsPrincipal principal, CancellationToken token = default) => Validated(async () =>
    {
        if (!await CanAsync(principal, PermissionActions.Cancel)) return Fail("Qualification suspension permission is required.");
        if (await PartnerAsync(command.SupplierId, token) is null) return Fail("Supplier is unavailable or outside your access scope.");
        var normalized = command with { IdempotencyKey = SupplierQualificationRules.Key(command.IdempotencyKey), Reason = SupplierQualificationRules.Text(command.Reason, 1000, "Suspension reason") ?? "" };
        if (normalized.Reason.Length == 0) return Fail("A suspension reason is required.");
        var hash = SupplierQualificationRules.Hash(normalized);var actor = Actor(principal);
        var retry = await RetryAsync(actor, normalized.IdempotencyKey, "SUSPEND", hash, command.SupplierId, null, token);if (retry is not null) return retry;
        var state = await db.SupplierQualifications.SingleOrDefaultAsync(x => x.SupplierId == command.SupplierId, token);
        if (state is null || state.Version != command.ExpectedVersion || command.ExpectedVersion < 1) return Fail("VERSION_CONFLICT: reload the supplier qualification.");
        if (state.IsSuspended) return Fail("Supplier qualification is already suspended.");
        state.IsSuspended = true;state.SuspensionReason = normalized.Reason;state.SuspendedAt = DateTime.UtcNow;state.SuspendedBy = actor;Touch(state, actor);
        await RecordAsync(principal, state, null, "SUSPEND", "Qualified", "Suspended", normalized.Reason, normalized.IdempotencyKey, hash, token);
        return SupplierQualificationResult.Success(state.SupplierId, "Supplier qualification suspended");
    });

    public Task<SupplierQualificationResult> CancelReviewAsync(DecideSupplierQualificationCommand command, ClaimsPrincipal principal, CancellationToken token = default) => Validated(async () =>
    {
        if (!await CanAsync(principal, PermissionActions.Cancel)) return Fail("Qualification cancellation permission is required.");
        var review = await db.SupplierQualificationReviews.SingleOrDefaultAsync(x => x.Id == command.ReviewId, token);
        if (review is null || await PartnerAsync(review.SupplierId, token) is null) return Fail("Review is unavailable or outside your access scope.");
        var key = SupplierQualificationRules.Key(command.IdempotencyKey);var comment = SupplierQualificationRules.Text(command.Comment, 2000, "Cancellation reason");
        if (comment is null) return Fail("A cancellation reason is required.");
        var normalized = command with { IdempotencyKey = key, Action = "Cancelled", Comment = comment };var hash = SupplierQualificationRules.Hash(normalized);
        var retry = await RetryAsync(Actor(principal), key, "CANCEL", hash, review.SupplierId, review.Id, token);if (retry is not null) return retry;
        if (review.Version != command.ExpectedVersion || command.ExpectedVersion < 1) return Fail("VERSION_CONFLICT: reload the review.");
        if (review.Status is not ("Draft" or "PendingApproval")) return Fail("Decided reviews cannot be cancelled. Create a new revision.");
        var state = await db.SupplierQualifications.SingleAsync(x => x.SupplierId == review.SupplierId, token);
        await workflows.CancelForDocumentAsync(Resource, review.Id, principal, token);
        var from = review.Status;review.Status = "Cancelled";review.DecidedAt = DateTime.UtcNow;review.DecidedBy = Actor(principal);Touch(review, Actor(principal));Touch(state, Actor(principal));
        await RecordAsync(principal, state, review, "CANCEL", from, review.Status, comment, key, hash, token);
        return SupplierQualificationResult.Success(review.Id, review.Number);
    });

    private static string ActionCode(string action) => action switch { "Approved" => "APPROVE", "Rejected" => "REJECT", "RevisionRequested" => "REQUEST_REVISION", "Cancelled" => "CANCEL", _ => action };
    private Task<DateOnly> ReviewTodayAsync(SupplierQualificationReview review, CancellationToken token) => SupplierQualificationRules.TodayAsync(db, review.BranchId, token);
}
