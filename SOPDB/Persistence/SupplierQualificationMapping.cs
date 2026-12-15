using Microsoft.EntityFrameworkCore;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Core;
using SOPMODEL.Entities.MasterData;
using SOPMODEL.Entities.Purchasing;
using SOPMODEL.Entities.Workflow;

namespace SOPDB.Persistence;

public partial class ApplicationDbContext
{
    public DbSet<SupplierQualification> SupplierQualifications => Set<SupplierQualification>();
    public DbSet<SupplierQualificationReview> SupplierQualificationReviews => Set<SupplierQualificationReview>();
    public DbSet<SupplierQualificationDecision> SupplierQualificationDecisions => Set<SupplierQualificationDecision>();

    private static void ConfigureSupplierQualifications(ModelBuilder builder)
    {
        builder.Entity<SupplierQualification>(e =>
        {
            e.HasKey(x => x.SupplierId);e.Property(x => x.Version).IsConcurrencyToken();
            e.HasOne<BusinessPartner>().WithMany().HasForeignKey(x => x.SupplierId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<SupplierQualificationReview>().WithMany().HasForeignKey(x => x.CurrentReviewId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<SupplierQualificationReview>().WithMany().HasForeignKey(x => x.ApprovedReviewId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.UpdatedBy).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.SuspendedBy).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<SupplierQualificationReview>(e =>
        {
            e.HasIndex(x => x.Number).IsUnique();e.HasIndex(x => new { x.SupplierId, x.RevisionNumber }).IsUnique();
            e.HasIndex(x => new { x.CreatedBy, x.IdempotencyKey }).IsUnique();e.Property(x => x.Version).IsConcurrencyToken();
            e.HasOne<BusinessPartner>().WithMany().HasForeignKey(x => x.SupplierId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Branch>().WithMany().HasForeignKey(x => x.BranchId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<SupplierQualificationReview>().WithMany().HasForeignKey(x => x.PreviousReviewId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.CreatedBy).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.UpdatedBy).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.SubmittedBy).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.DecidedBy).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<SupplierQualificationDecision>(e =>
        {
            e.HasIndex(x => new { x.ActorId, x.IdempotencyKey }).IsUnique();
            e.HasIndex(x => new { x.SupplierId, x.OccurredAt });
            e.HasOne<BusinessPartner>().WithMany().HasForeignKey(x => x.SupplierId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<SupplierQualificationReview>().WithMany().HasForeignKey(x => x.ReviewId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.ActorId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<WorkflowInstance>().WithMany().HasForeignKey(x => x.WorkflowInstanceId).OnDelete(DeleteBehavior.Restrict);
        });
    }
}
