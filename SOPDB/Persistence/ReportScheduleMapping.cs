using Microsoft.EntityFrameworkCore;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Reporting;

namespace SOPDB.Persistence;

public partial class ApplicationDbContext
{
    public DbSet<ReportScheduleRun> ReportScheduleRuns => Set<ReportScheduleRun>();
    public DbSet<ReportScheduleOutput> ReportScheduleOutputs => Set<ReportScheduleOutput>();
    public DbSet<ReportScheduleDelivery> ReportScheduleDeliveries => Set<ReportScheduleDelivery>();

    private static void ConfigureReportScheduler(ModelBuilder builder)
    {
        builder.Entity<ReportScheduleRun>(e =>
        {
            e.HasIndex(x => new { x.ScheduleId, x.ScheduledFor }).IsUnique();
            e.HasIndex(x => new { x.Status, x.NextAttemptAt });
            e.Property(x => x.Version).IsConcurrencyToken();
            e.HasOne<ReportSchedule>().WithMany().HasForeignKey(x => x.ScheduleId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<ReportScheduleOutput>(e =>
        {
            e.HasIndex(x => new { x.RunId, x.RecipientUserId, x.Format }).IsUnique();
            e.HasOne<ReportScheduleRun>().WithMany().HasForeignKey(x => x.RunId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.RecipientUserId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<ReportExecution>().WithMany().HasForeignKey(x => x.ExecutionId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<ReportExport>().WithMany().HasForeignKey(x => x.ExportId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<ReportScheduleDelivery>(e =>
        {
            e.HasIndex(x => new { x.RunId, x.RecipientUserId }).IsUnique();
            e.HasOne<ReportScheduleRun>().WithMany().HasForeignKey(x => x.RunId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.RecipientUserId).OnDelete(DeleteBehavior.Restrict);
        });
    }
}
