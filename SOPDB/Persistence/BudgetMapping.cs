using Microsoft.EntityFrameworkCore;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Core;
using SOPMODEL.Entities.Finance;
using SOPMODEL.Entities.MasterData;

namespace SOPDB.Persistence;

public partial class ApplicationDbContext
{
    public DbSet<BudgetVersion> BudgetVersions => Set<BudgetVersion>();
    public DbSet<BudgetLine> BudgetLines => Set<BudgetLine>();
    public DbSet<BudgetCommitment> BudgetCommitments => Set<BudgetCommitment>();
    public DbSet<BudgetCommitmentEvent> BudgetCommitmentEvents => Set<BudgetCommitmentEvent>();
    public DbSet<BudgetJournalApplication> BudgetJournalApplications => Set<BudgetJournalApplication>();
    public DbSet<BudgetPostingCheck> BudgetPostingChecks => Set<BudgetPostingCheck>();

    private void ConfigureBudgets(ModelBuilder builder)
    {
        builder.Entity<BudgetVersion>(e =>
        {
            e.ToTable("BudgetVersions");
            e.HasIndex(x => new { x.FamilyId, x.RevisionNo }).IsUnique();
            e.HasIndex(x => new { x.Code, x.RevisionNo }).IsUnique();
            // Only one active plan for a branch/fiscal-year, including different families.
            e.HasIndex(x => new { x.BranchId, x.FiscalYearId, x.PublishedKey }).IsUnique();
            e.HasIndex(x => x.CreateRequestId).IsUnique(); e.HasIndex(x => x.PublishRequestId).IsUnique();
            e.Property(x => x.Version).IsConcurrencyToken();
            e.HasOne<Branch>().WithMany().HasForeignKey(x => x.BranchId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<FiscalYear>().WithMany().HasForeignKey(x => x.FiscalYearId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Currency>().WithMany().HasForeignKey(x => x.CurrencyId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.CreatedBy).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.UpdatedBy).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.PublishedBy).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<BudgetLine>(e =>
        {
            e.ToTable("BudgetLines");
            e.HasIndex(x => new { x.BudgetVersionId, x.LineNumber }).IsUnique();
            e.HasIndex(x => new { x.BudgetVersionId, x.FiscalPeriodId, x.FinanceAccountId, x.DepartmentKey }).IsUnique();
            e.Property(x => x.PlannedAmount).HasPrecision(19, 4);
            e.HasOne<BudgetVersion>().WithMany().HasForeignKey(x => x.BudgetVersionId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<FiscalPeriod>().WithMany().HasForeignKey(x => x.FiscalPeriodId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<FinanceAccount>().WithMany().HasForeignKey(x => x.FinanceAccountId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Department>().WithMany().HasForeignKey(x => x.DepartmentId).OnDelete(DeleteBehavior.Restrict);
            e.HasQueryFilter(x => BudgetVersions.Any(v => v.Id == x.BudgetVersionId));
        });
        builder.Entity<BudgetCommitment>(e =>
        {
            e.ToTable("BudgetCommitments"); e.HasIndex(x => x.Number).IsUnique(); e.HasIndex(x => x.RequestId).IsUnique();
            e.Property(x => x.Amount).HasPrecision(19, 4); e.Property(x => x.Version).IsConcurrencyToken();
            e.HasOne<BudgetLine>().WithMany().HasForeignKey(x => x.BudgetLineId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.CreatedBy).OnDelete(DeleteBehavior.Restrict);
            e.HasQueryFilter(x => BudgetLines.Any(l => l.Id == x.BudgetLineId));
        });
        builder.Entity<BudgetJournalApplication>(e =>
        {
            e.ToTable("BudgetJournalApplications"); e.HasIndex(x => x.JournalEntryId).IsUnique(); e.HasIndex(x => x.RequestId).IsUnique();
            e.Property(x => x.Amount).HasPrecision(19, 4);
            e.HasOne<BudgetCommitment>().WithMany().HasForeignKey(x => x.BudgetCommitmentId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<JournalEntry>().WithMany().HasForeignKey(x => x.JournalEntryId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.CreatedBy).OnDelete(DeleteBehavior.Restrict);
            e.HasQueryFilter(x => BudgetCommitments.Any(c => c.Id == x.BudgetCommitmentId) && JournalEntries.Any(j => j.Id == x.JournalEntryId));
        });
        builder.Entity<BudgetCommitmentEvent>(e =>
        {
            e.ToTable("BudgetCommitmentEvents"); e.HasIndex(x => x.RequestId).IsUnique();
            e.HasIndex(x => new { x.BudgetCommitmentId, x.EffectiveDate });
            e.HasIndex(x => new { x.BudgetApplicationId, x.Kind }).IsUnique();
            e.Property(x => x.ReservedDelta).HasPrecision(19, 4);
            e.HasOne<BudgetCommitment>().WithMany().HasForeignKey(x => x.BudgetCommitmentId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<BudgetJournalApplication>().WithMany().HasForeignKey(x => x.BudgetApplicationId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<JournalEntry>().WithMany().HasForeignKey(x => x.JournalEntryId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.CreatedBy).OnDelete(DeleteBehavior.Restrict);
            e.HasQueryFilter(x => BudgetCommitments.Any(c => c.Id == x.BudgetCommitmentId));
        });
        builder.Entity<BudgetPostingCheck>(e =>
        {
            e.ToTable("BudgetPostingChecks"); e.HasIndex(x => new { x.BudgetLineId, x.JournalEntryId }).IsUnique();
            foreach (var name in new[] { nameof(BudgetPostingCheck.Planned), nameof(BudgetPostingCheck.ActualAfter), nameof(BudgetPostingCheck.ReservedAfter), nameof(BudgetPostingCheck.AvailableAfter) }) e.Property<decimal>(name).HasPrecision(19, 4);
            e.HasOne<BudgetLine>().WithMany().HasForeignKey(x => x.BudgetLineId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<JournalEntry>().WithMany().HasForeignKey(x => x.JournalEntryId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.CreatedBy).OnDelete(DeleteBehavior.Restrict);
            e.HasQueryFilter(x => BudgetLines.Any(l => l.Id == x.BudgetLineId) && JournalEntries.Any(j => j.Id == x.JournalEntryId));
        });
    }
}
