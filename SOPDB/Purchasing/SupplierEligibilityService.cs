using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Purchasing;
using SOPDB.Persistence;
using SOPDB.Services;
using SOPMODEL.Entities.Purchasing;

namespace SOPDB.Purchasing;

public sealed class SupplierEligibilityService(ApplicationDbContext db)
{
    // The caller configures its normal record scope. A hidden supplier is never disclosed.
    public async Task<SupplierEligibility> CheckAsync(Guid supplierId, DateOnly? orderDate = null, CancellationToken token = default)
    {
        var supplier = await db.BusinessPartners.AsNoTracking().SingleOrDefaultAsync(x => x.Id == supplierId, token);
        if (supplier is null || supplier.PartnerType is not ("Supplier" or "Both"))
            return new(false, "Unavailable", "Supplier is unavailable or outside your access scope.");
        if (!supplier.IsActive) return new(false, "Inactive", "Supplier is inactive. Ask the master-data administrator to review it.");
        if (supplier.IsBlacklisted) return new(false, "Blocked", "Supplier is blocked. Ask the procurement administrator to review the supplier profile.");
        var state = await db.SupplierQualifications.AsNoTracking().SingleOrDefaultAsync(x => x.SupplierId == supplierId, token);
        if (state?.IsSuspended == true) return new(false, "Suspended", "Supplier qualification is suspended. Reopen the review and obtain a new approval.", state.ApprovedReviewId);
        // Eligibility reveals no assessment/evidence. Visibility has already been checked on the supplier.
        var review = state?.ApprovedReviewId is Guid id ? await db.SupplierQualificationReviews.IgnoreQueryFilters().AsNoTracking().SingleOrDefaultAsync(x => x.Id == id && x.SupplierId == supplierId, token) : null;
        if (review?.Status != SupplierQualificationStatuses.Approved)
            return new(false, "Unqualified", "Supplier qualification is required before creating or approving a purchase order.");
        var verified = await (from decision in db.SupplierQualificationDecisions
            join workflow in db.WorkflowInstances on decision.WorkflowInstanceId equals workflow.Id
            where decision.ReviewId == review.Id && decision.Action == "APPROVE" &&
                workflow.EntityId == review.Id && workflow.Resource == "SUPPLIER_QUALIFICATION" && workflow.Status == "Approved"
            select decision.Id).AnyAsync(token);
        if (!verified) return new(false, "IncompleteHistory", "Qualification approval history is incomplete. Ask the administrator to reconcile the supplier review.", review.Id);
        var today = await SupplierQualificationRules.TodayAsync(db, supplier.BranchId, token);
        if (today < review.ValidFrom || orderDate.HasValue && orderDate.Value < review.ValidFrom)
            return new(false, "NotYetValid", "Qualification is not yet valid for this order. Review its validity dates.", review.Id, review.ValidFrom, review.ValidTo);
        if (today > review.ValidTo || orderDate.HasValue && orderDate.Value > review.ValidTo)
            return new(false, "Expired", "Qualification has expired for this order. Create a renewal review and obtain approval.", review.Id, review.ValidFrom, review.ValidTo);
        return new(true, "Qualified", "Supplier is qualified for new purchasing commitments.", review.Id, review.ValidFrom, review.ValidTo);
    }
}
