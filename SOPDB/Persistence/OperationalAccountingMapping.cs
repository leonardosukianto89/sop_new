using Microsoft.EntityFrameworkCore;
using SOPMODEL.Entities.Finance;

namespace SOPDB.Persistence;

public partial class ApplicationDbContext
{
    public DbSet<OperationalAccountMapping> OperationalAccountMappings => Set<OperationalAccountMapping>();
    public DbSet<InventoryCostLayer> InventoryCostLayers => Set<InventoryCostLayer>();
    public DbSet<InventoryCostAllocation> InventoryCostAllocations => Set<InventoryCostAllocation>();
    public DbSet<SOPMODEL.Entities.Reporting.ReportArtifact> ReportArtifacts => Set<SOPMODEL.Entities.Reporting.ReportArtifact>();
    private void ConfigureOperationalAccounting(ModelBuilder builder)
    {
        builder.Entity<Payment>().HasOne<JournalEntry>().WithMany().HasForeignKey(x => x.ReversalJournalEntryId).OnDelete(DeleteBehavior.Restrict);
        builder.Entity<Payment>().HasOne<SOPMODEL.Entities.ApplicationUser>().WithMany().HasForeignKey(x => x.ReversedBy).OnDelete(DeleteBehavior.Restrict);
        builder.Entity<SOPMODEL.Entities.MasterData.TaxRateVersion>().Property(x => x.TaxableBaseNumerator).HasPrecision(18, 8).HasDefaultValue(1m);
        builder.Entity<SOPMODEL.Entities.MasterData.TaxRateVersion>().Property(x => x.TaxableBaseDenominator).HasPrecision(18, 8).HasDefaultValue(1m);
        builder.Entity<SOPMODEL.Entities.Reporting.ReportArtifact>(e => { e.HasIndex(x => x.ReportExportId).IsUnique(); e.Property(x => x.Version).IsConcurrencyToken(); e.HasOne<SOPMODEL.Entities.Reporting.ReportExport>().WithMany().HasForeignKey(x => x.ReportExportId).OnDelete(DeleteBehavior.Restrict); });
        builder.Entity<OperationalAccountMapping>(e => { e.HasIndex(x => x.Role).IsUnique(); e.HasOne<SOPMODEL.Entities.MasterData.FinanceAccount>().WithMany().HasForeignKey(x => x.FinanceAccountId).OnDelete(DeleteBehavior.Restrict); e.Property(x => x.Version).IsConcurrencyToken(); });
        builder.Entity<InventoryCostLayer>(e => { e.HasIndex(x => x.SourceKey).IsUnique(); e.HasIndex(x => new { x.ProductId, x.WarehouseId, x.ReceivedAt }); e.Property(x => x.Version).IsConcurrencyToken(); });
        builder.Entity<InventoryCostAllocation>(e => { e.HasIndex(x => new { x.IssueLedgerId, x.CostLayerId }).IsUnique(); e.HasOne<InventoryCostLayer>().WithMany().HasForeignKey(x => x.CostLayerId).OnDelete(DeleteBehavior.Restrict); });
        foreach (var type in new[] { typeof(InventoryCostLayer), typeof(InventoryCostAllocation) })
            foreach (var property in type.GetProperties().Where(x => x.PropertyType == typeof(decimal))) builder.Entity(type).Property(property.Name).HasPrecision(24, 8);
    }
}
