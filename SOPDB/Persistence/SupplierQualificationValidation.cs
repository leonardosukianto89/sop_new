using Microsoft.EntityFrameworkCore;
using SOPDB.Purchasing;
using SOPMODEL.Entities.Purchasing;

namespace SOPDB.Persistence;

public partial class ApplicationDbContext
{
    private async Task ValidateSupplierQualificationsAsync(CancellationToken token)
    {
        foreach (var entry in ChangeTracker.Entries<SupplierQualificationDecision>())
        {
            if (entry.State is EntityState.Modified or EntityState.Deleted)
                throw new InvalidOperationException("Supplier qualification decisions are append-only.");
            if (entry.State == EntityState.Added && (entry.Entity.ActorId == Guid.Empty || entry.Entity.DocumentVersion < 1 ||
                entry.Entity.RequestHash.Length != 64 || string.IsNullOrWhiteSpace(entry.Entity.IdempotencyKey)))
                throw new InvalidOperationException("Qualification decision identity and request snapshot are required.");
        }
        foreach (var entry in ChangeTracker.Entries<SupplierQualificationReview>())
        {
            if (entry.State == EntityState.Deleted) throw new InvalidOperationException("Qualification reviews cannot be deleted. Cancel or reopen the review.");
            if (entry.State is not (EntityState.Added or EntityState.Modified)) continue;
            var review = entry.Entity;
            SupplierQualificationRules.Dates(review.ValidFrom, review.ValidTo);
            try { SupplierQualificationRules.Criteria(System.Text.Json.JsonSerializer.Deserialize<SOPAPPLICATION.Purchasing.SupplierQualificationCriterion[]>(review.CriteriaJson) ?? []); }
            catch (System.Text.Json.JsonException) { throw new InvalidOperationException("Qualification assessment snapshot is invalid."); }
            if (!SupplierQualificationStatuses.All.Contains(review.Status) || review.Version < 1 || review.RevisionNumber < 1 ||
                review.CreatedBy == Guid.Empty || review.CreateRequestHash.Length != 64 || string.IsNullOrWhiteSpace(review.Number) || string.IsNullOrWhiteSpace(review.IdempotencyKey))
                throw new InvalidOperationException("Qualification review metadata is invalid.");
            if (entry.State == EntityState.Added && review.Status != SupplierQualificationStatuses.Draft)
                throw new InvalidOperationException("A qualification review must begin as a draft.");
            if (entry.State == EntityState.Modified)
            {
                var identity = new[] { nameof(review.SupplierId), nameof(review.Number), nameof(review.RevisionNumber), nameof(review.PreviousReviewId),
                    nameof(review.IdempotencyKey), nameof(review.CreateRequestHash), nameof(review.CreatedAt), nameof(review.CreatedBy), nameof(review.BranchId) };
                if (identity.Any(x => entry.Property(x).IsModified)) throw new InvalidOperationException("Qualification review identity is immutable.");
                var previous = entry.OriginalValues.GetValue<string>(nameof(review.Status));
                if (previous != SupplierQualificationStatuses.Draft && new[] { nameof(review.ValidFrom), nameof(review.ValidTo), nameof(review.CriteriaJson), nameof(review.Summary) }.Any(x => entry.Property(x).IsModified))
                    throw new InvalidOperationException("Submitted qualification assessment and validity are immutable. Create a new revision.");
                if (entry.Property(x => x.Status).IsModified && (previous switch {
                    SupplierQualificationStatuses.Draft => review.Status is not ("PendingApproval" or "Cancelled"),
                    SupplierQualificationStatuses.PendingApproval => review.Status is not ("Approved" or "Rejected" or "RevisionRequested" or "Cancelled"),
                    _ => true })) throw new InvalidOperationException("The qualification status transition is invalid.");
            }
            if (review.Status == SupplierQualificationStatuses.PendingApproval && (!review.SubmittedAt.HasValue || !review.SubmittedBy.HasValue))
                throw new InvalidOperationException("Submitted qualification metadata is required.");
            if (review.Status is "Approved" or "Rejected" or "RevisionRequested" or "Cancelled" && (!review.DecidedAt.HasValue || !review.DecidedBy.HasValue))
                throw new InvalidOperationException("Qualification decision metadata is required.");
        }
        foreach (var entry in ChangeTracker.Entries<SupplierQualification>())
        {
            if (entry.State == EntityState.Deleted) throw new InvalidOperationException("Supplier qualification history cannot be deleted.");
            if (entry.State is not (EntityState.Added or EntityState.Modified)) continue;
            var state = entry.Entity;
            if (state.Version < 1 || state.LastRevisionNumber < 1 || state.IsSuspended &&
                (string.IsNullOrWhiteSpace(state.SuspensionReason) || !state.SuspendedAt.HasValue || !state.SuspendedBy.HasValue))
                throw new InvalidOperationException("Supplier qualification state is invalid.");
            if (entry.State == EntityState.Modified && (entry.Property(x => x.SupplierId).IsModified || entry.Property(x => x.CreatedAt).IsModified))
                throw new InvalidOperationException("Supplier qualification identity is immutable.");
            async Task<SupplierQualificationReview?> Review(Guid id) => ChangeTracker.Entries<SupplierQualificationReview>()
                .Where(x => x.State != EntityState.Deleted).Select(x => x.Entity).SingleOrDefault(x => x.Id == id) ??
                await SupplierQualificationReviews.IgnoreQueryFilters().AsNoTracking().SingleOrDefaultAsync(x => x.Id == id, token);
            if (state.CurrentReviewId.HasValue && (await Review(state.CurrentReviewId.Value))?.SupplierId != state.SupplierId)
                throw new InvalidOperationException("The current qualification review belongs to another supplier.");
            if (state.ApprovedReviewId.HasValue)
            {
                var approved = await Review(state.ApprovedReviewId.Value);
                if (approved?.SupplierId != state.SupplierId || approved.Status != SupplierQualificationStatuses.Approved)
                    throw new InvalidOperationException("The active qualification must reference an approved review for this supplier.");
            }
        }
    }
}
