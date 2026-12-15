using Microsoft.EntityFrameworkCore;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Core;
using SOPMODEL.Entities.Finance;
using SOPMODEL.Entities.MasterData;

namespace SOPDB.Persistence;

public partial class ApplicationDbContext
{
    public DbSet<FxFinanceConfiguration> FxFinanceConfigurations => Set<FxFinanceConfiguration>();
    public DbSet<ForeignCurrencyOpening> ForeignCurrencyOpenings => Set<ForeignCurrencyOpening>();
    public DbSet<FxValuationRun> FxValuationRuns => Set<FxValuationRun>();
    public DbSet<FxValuationLine> FxValuationLines => Set<FxValuationLine>();

    private void ConfigureFxValuations(ModelBuilder builder)
    {
        builder.Entity<FxFinanceConfiguration>(e =>
        {
            e.ToTable("FxFinanceConfigurations"); e.HasIndex(x => x.CompanyId).IsUnique(); e.HasIndex(x => x.LastRequestId).IsUnique();
            e.Property(x => x.Version).IsConcurrencyToken();
            e.HasOne<Company>().WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Currency>().WithMany().HasForeignKey(x => x.BaseCurrencyId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<FinanceAccount>().WithMany().HasForeignKey(x => x.GainAccountId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<FinanceAccount>().WithMany().HasForeignKey(x => x.LossAccountId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<FinanceAccount>().WithMany().HasForeignKey(x => x.OpeningEquityAccountId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.UpdatedBy).OnDelete(DeleteBehavior.Restrict);
            e.HasQueryFilter(x => Companies.Any(c => c.Id == x.CompanyId));
        });
        builder.Entity<SOPMODEL.Entities.Distribution.OpenItemSettlementEvent>().Property(x => x.BaseAmount).HasPrecision(19, 4);
        builder.Entity<ForeignCurrencyOpening>(e =>
        {
            e.ToTable("ForeignCurrencyOpenings"); e.HasIndex(x => x.Number).IsUnique(); e.HasIndex(x => x.RequestId).IsUnique();
            e.HasIndex(x => x.JournalEntryId).IsUnique(); e.HasIndex(x => x.OpenItemId).IsUnique(); e.HasIndex(x => x.ReversalRequestId).IsUnique();
            e.Property(x => x.Version).IsConcurrencyToken(); e.Property(x => x.ForeignAmount).HasPrecision(19, 4);
            e.Property(x => x.OriginalBaseAmount).HasPrecision(19, 4); e.Property(x => x.RateSnapshot).HasPrecision(19, 8);
            e.HasOne<Branch>().WithMany().HasForeignKey(x => x.BranchId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<BusinessPartner>().WithMany().HasForeignKey(x => x.BusinessPartnerId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Currency>().WithMany().HasForeignKey(x => x.CurrencyId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Currency>().WithMany().HasForeignKey(x => x.BaseCurrencyId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<ExchangeRate>().WithMany().HasForeignKey(x => x.ExchangeRateId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<FinanceAccount>().WithMany().HasForeignKey(x => x.ControlAccountId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<FinanceAccount>().WithMany().HasForeignKey(x => x.EquityAccountId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<JournalEntry>().WithMany().HasForeignKey(x => x.JournalEntryId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<JournalEntry>().WithMany().HasForeignKey(x => x.ReversalJournalEntryId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.CreatedBy).OnDelete(DeleteBehavior.Restrict);
            e.HasQueryFilter(x => JournalEntries.Any(j => j.Id == x.JournalEntryId));
        });
        builder.Entity<FxValuationRun>(e =>
        {
            e.ToTable("FxValuationRuns"); e.HasIndex(x => x.Number).IsUnique(); e.HasIndex(x => x.PreviewRequestId).IsUnique();
            e.HasIndex(x => x.GenerateRequestId).IsUnique(); e.HasIndex(x => x.ReversalRequestId).IsUnique();
            e.HasIndex(x => x.JournalEntryId).IsUnique(); e.HasIndex(x => new { x.BranchId, x.CurrencyId, x.ValuationDate });
            e.Property(x => x.Version).IsConcurrencyToken(); e.Property(x => x.ClosingRate).HasPrecision(19, 8);
            e.HasOne<Branch>().WithMany().HasForeignKey(x => x.BranchId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Currency>().WithMany().HasForeignKey(x => x.CurrencyId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Currency>().WithMany().HasForeignKey(x => x.BaseCurrencyId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<ExchangeRate>().WithMany().HasForeignKey(x => x.ExchangeRateId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<FinanceAccount>().WithMany().HasForeignKey(x => x.GainAccountId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<FinanceAccount>().WithMany().HasForeignKey(x => x.LossAccountId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<JournalEntry>().WithMany().HasForeignKey(x => x.JournalEntryId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<JournalEntry>().WithMany().HasForeignKey(x => x.ReversalJournalEntryId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.CreatedBy).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<FxValuationLine>(e =>
        {
            e.ToTable("FxValuationLines"); e.HasIndex(x => new { x.FxValuationRunId, x.LineNumber }).IsUnique();
            e.HasIndex(x => new { x.FxValuationRunId, x.OpenItemId }).IsUnique();
            foreach(var name in new[] { nameof(FxValuationLine.ForeignOutstanding), nameof(FxValuationLine.BaseCarryingBefore), nameof(FxValuationLine.TranslatedBase), nameof(FxValuationLine.BaseDelta) }) e.Property<decimal>(name).HasPrecision(19,4);
            e.HasOne<FxValuationRun>().WithMany().HasForeignKey(x => x.FxValuationRunId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<OpenItem>().WithMany().HasForeignKey(x => x.OpenItemId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<BusinessPartner>().WithMany().HasForeignKey(x => x.BusinessPartnerId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<JournalEntry>().WithMany().HasForeignKey(x => x.SourceJournalEntryId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<FinanceAccount>().WithMany().HasForeignKey(x => x.ControlAccountId).OnDelete(DeleteBehavior.Restrict);
            e.HasQueryFilter(x => FxValuationRuns.Any(r => r.Id == x.FxValuationRunId) && OpenItems.Any(i => i.Id == x.OpenItemId));
        });
    }
}
