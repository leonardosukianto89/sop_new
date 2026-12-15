using Microsoft.EntityFrameworkCore;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Presence;

namespace SOPDB.Persistence;

public partial class ApplicationDbContext
{
    public DbSet<DailyPresence> DailyPresences => Set<DailyPresence>();
    public DbSet<PresenceCapture> PresenceCaptures => Set<PresenceCapture>();
    public DbSet<PresenceCorrection> PresenceCorrections => Set<PresenceCorrection>();

    private static void ConfigurePresence(ModelBuilder builder)
    {
        builder.Entity<DailyPresence>(entity =>
        {
            entity.ToTable("DailyPresences");
            entity.HasIndex(x => new { x.CompanyId, x.Date, x.UserId }).IsUnique();
            entity.Property(x => x.Timezone).HasMaxLength(50);
            entity.Property(x => x.Version).IsConcurrencyToken();
            entity.HasOne<Company>().WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<PresenceCapture>(entity =>
        {
            entity.ToTable("PresenceCaptures");
            entity.Property(x => x.BranchName).HasMaxLength(240);
            entity.HasIndex(x => new { x.PresenceId, x.IsCheckIn, x.CapturedAtUtc });
            entity.HasOne<DailyPresence>().WithMany().HasForeignKey(x => x.PresenceId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<PresenceCorrection>(entity =>
        {
            entity.ToTable("PresenceCorrections");
            entity.HasIndex(x => new { x.CompanyId, x.Date, x.UserId, x.PendingSlot }).IsUnique();
            entity.Property(x => x.Status).IsConcurrencyToken();
            entity.Property(x => x.Timezone).HasMaxLength(50);
            entity.Property(x => x.Reason).HasMaxLength(1000);
            entity.Property(x => x.DecisionReason).HasMaxLength(1000);
            entity.HasOne<Company>().WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
        });
    }
}
