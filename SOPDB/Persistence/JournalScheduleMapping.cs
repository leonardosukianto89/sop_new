using Microsoft.EntityFrameworkCore;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Core;
using SOPMODEL.Entities.Finance;
using SOPMODEL.Entities.MasterData;

namespace SOPDB.Persistence;

public partial class ApplicationDbContext
{
    public DbSet<JournalSchedule> JournalSchedules => Set<JournalSchedule>();
    public DbSet<JournalScheduleLine> JournalScheduleLines => Set<JournalScheduleLine>();
    public DbSet<JournalScheduleOccurrence> JournalScheduleOccurrences => Set<JournalScheduleOccurrence>();

    private void ConfigureJournalSchedules(ModelBuilder builder)
    {
        builder.Entity<JournalSchedule>(e =>
        {
            e.ToTable("JournalSchedules");
            e.HasIndex(x => new { x.FamilyId, x.RevisionNo }).IsUnique();
            e.HasIndex(x => new { x.FamilyId, x.PublishedKey }).IsUnique();
            e.HasIndex(x => new { x.Code, x.RevisionNo }).IsUnique();
            e.HasIndex(x => x.CreateRequestId).IsUnique();
            e.HasIndex(x => x.PublishRequestId).IsUnique();
            e.Property(x => x.Version).IsConcurrencyToken();
            e.HasOne<Branch>().WithMany().HasForeignKey(x => x.BranchId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Currency>().WithMany().HasForeignKey(x => x.CurrencyId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.CreatedBy).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.UpdatedBy).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.PublishedBy).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<JournalScheduleLine>(e =>
        {
            e.ToTable("JournalScheduleLines");
            e.HasIndex(x => new { x.JournalScheduleId, x.LineNumber, x.ArchiveKey }).IsUnique();
            e.Property(x => x.DebitAmount).HasPrecision(19, 4);
            e.Property(x => x.CreditAmount).HasPrecision(19, 4);
            e.Property(x => x.ExchangeRateSnapshot).HasPrecision(19, 8);
            e.HasOne<JournalSchedule>().WithMany().HasForeignKey(x => x.JournalScheduleId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<FinanceAccount>().WithMany().HasForeignKey(x => x.FinanceAccountId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Department>().WithMany().HasForeignKey(x => x.DepartmentId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.DeletedBy).OnDelete(DeleteBehavior.Restrict);
            e.HasQueryFilter(x => JournalSchedules.Any(s => s.Id == x.JournalScheduleId));
        });
        builder.Entity<JournalScheduleOccurrence>(e =>
        {
            e.ToTable("JournalScheduleOccurrences");
            // A revised template cannot generate the same economic occurrence again.
            e.HasIndex(x => new { x.FamilyId, x.DueDate }).IsUnique();
            e.HasIndex(x => x.JournalEntryId).IsUnique();
            e.HasIndex(x => x.GenerateRequestId).IsUnique();
            e.HasIndex(x => x.ReversalRequestId).IsUnique();
            e.Property(x => x.Version).IsConcurrencyToken();
            e.HasOne<JournalSchedule>().WithMany().HasForeignKey(x => x.JournalScheduleId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<JournalEntry>().WithMany().HasForeignKey(x => x.JournalEntryId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.CreatedBy).OnDelete(DeleteBehavior.Restrict);
            e.HasQueryFilter(x => JournalSchedules.Any(s => s.Id == x.JournalScheduleId) && JournalEntries.Any(j => j.Id == x.JournalEntryId));
        });
    }
}
