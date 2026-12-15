using Microsoft.EntityFrameworkCore;
using SOPMODEL.Entities.Distribution;
using SOPMODEL.Entities.MasterData;
using SOPMODEL.Entities.Core;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Inventory;

namespace SOPDB.Persistence;

public partial class ApplicationDbContext
{
    public DbSet<DistributionReference> DistributionReferences => Set<DistributionReference>();
    public DbSet<StockUnitEvent> StockUnitEvents => Set<StockUnitEvent>();
    public DbSet<StockUnitSale> StockUnitSales => Set<StockUnitSale>();
    public DbSet<TradeReturn> TradeReturns => Set<TradeReturn>();
    public DbSet<TradeReturnLine> TradeReturnLines => Set<TradeReturnLine>();
    public DbSet<TradeReturnUnit> TradeReturnUnits => Set<TradeReturnUnit>();
    public DbSet<ReturnOffset> ReturnOffsets => Set<ReturnOffset>();
    public DbSet<OpenItemSettlementEvent> OpenItemSettlementEvents => Set<OpenItemSettlementEvent>();
    public DbSet<AdvanceApplication> AdvanceApplications => Set<AdvanceApplication>();

    private void ConfigureDistribution(ModelBuilder builder)
    {
        builder.Entity<AdvanceApplication>(e =>
        {
            e.HasIndex(x => x.Number).IsUnique(); e.Property(x => x.Version).IsConcurrencyToken(); e.Property(x => x.Amount).HasPrecision(19, 4);
            e.HasOne<SOPMODEL.Entities.Finance.OpenItem>().WithMany().HasForeignKey(x => x.CreditOpenItemId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<SOPMODEL.Entities.Finance.OpenItem>().WithMany().HasForeignKey(x => x.TargetOpenItemId).OnDelete(DeleteBehavior.Restrict);
            e.HasQueryFilter(x => !EnforceRecordScope || OpenItems.Any(i => i.Id == x.CreditOpenItemId) && OpenItems.Any(i => i.Id == x.TargetOpenItemId));
        });
        builder.Entity<OpenItemSettlementEvent>(e => { e.HasIndex(x => new { x.OpenItemId, x.EffectiveDate }); e.Property(x => x.Amount).HasPrecision(19, 4); e.HasOne<SOPMODEL.Entities.Finance.OpenItem>().WithMany().HasForeignKey(x => x.OpenItemId).OnDelete(DeleteBehavior.Restrict); e.HasQueryFilter(x => !EnforceRecordScope || OpenItems.Any(i => i.Id == x.OpenItemId)); });
        builder.Entity<TradeReturn>(e =>
        {
            e.HasIndex(x => x.Number).IsUnique(); e.Property(x => x.Version).IsConcurrencyToken();
            e.HasOne<BusinessPartner>().WithMany().HasForeignKey(x => x.BusinessPartnerId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Branch>().WithMany().HasForeignKey(x => x.BranchId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Warehouse>().WithMany().HasForeignKey(x => x.WarehouseId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Currency>().WithMany().HasForeignKey(x => x.CurrencyId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<SOPMODEL.Entities.Finance.OpenItem>().WithMany().HasForeignKey(x => x.CreditOpenItemId).OnDelete(DeleteBehavior.Restrict);
            e.HasQueryFilter(x => !EnforceRecordScope || !x.SourceInvoiceId.HasValue || (x.Direction == "Sales" ? SalesInvoices.Any(i => i.Id == x.SourceInvoiceId) : SupplierInvoices.Any(i => i.Id == x.SourceInvoiceId)));
        });
        builder.Entity<TradeReturnLine>(e => { e.Property(x => x.DirectUnitCost).HasPrecision(19, 4); e.HasOne<TradeReturn>().WithMany().HasForeignKey(x => x.TradeReturnId).OnDelete(DeleteBehavior.Restrict); e.HasOne<Product>().WithMany().HasForeignKey(x => x.ProductId).OnDelete(DeleteBehavior.Restrict); e.HasOne<DistributionReference>().WithMany().HasForeignKey(x => x.ConditionId).OnDelete(DeleteBehavior.Restrict); });
        builder.Entity<TradeReturnUnit>(e => { e.HasIndex(x => new { x.TradeReturnLineId, x.StockLotSerialId }).IsUnique(); e.HasOne<TradeReturnLine>().WithMany().HasForeignKey(x => x.TradeReturnLineId).OnDelete(DeleteBehavior.Restrict); e.HasOne<StockLotSerial>().WithMany().HasForeignKey(x => x.StockLotSerialId).OnDelete(DeleteBehavior.Restrict); });
        builder.Entity<ReturnOffset>(e => { e.HasIndex(x => x.Number).IsUnique(); e.Property(x => x.Version).IsConcurrencyToken(); e.HasOne<TradeReturn>().WithMany().HasForeignKey(x => x.TradeReturnId).OnDelete(DeleteBehavior.Restrict); e.HasOne<SOPMODEL.Entities.Finance.OpenItem>().WithMany().HasForeignKey(x => x.TargetOpenItemId).OnDelete(DeleteBehavior.Restrict); });
        foreach (var type in new[] { typeof(TradeReturn), typeof(TradeReturnLine), typeof(ReturnOffset) })
            foreach (var property in type.GetProperties().Where(x => x.PropertyType == typeof(decimal))) builder.Entity(type).Property(property.Name).HasPrecision(19, 4);
        builder.Entity<TradeReturnLine>().Property(x => x.Quantity).HasPrecision(19, 6);
        builder.Entity<SOPMODEL.Entities.Finance.OpenItem>().Property(x => x.NonCashSettledAmount).HasPrecision(19, 4);
        builder.Entity<StockLotSerial>(e =>
        {
            e.Property(x => x.Version).IsConcurrencyToken();
            e.Property(x => x.UnitCost).HasPrecision(19, 6);
            e.HasOne<DistributionReference>().WithMany().HasForeignKey(x => x.ConditionId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<BusinessPartner>().WithMany().HasForeignKey(x => x.SupplierId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<SOPMODEL.Entities.Purchasing.PurchaseReceiptLine>().WithMany().HasForeignKey(x => x.PurchaseReceiptLineId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<StockUnitSale>(e =>
        {
            e.HasIndex(x => new { x.SalesGoodsIssueLineId, x.StockLotSerialId });
            e.HasOne<StockLotSerial>().WithMany().HasForeignKey(x => x.StockLotSerialId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<SOPMODEL.Entities.Sales.SalesGoodsIssueLine>().WithMany().HasForeignKey(x => x.SalesGoodsIssueLineId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<SOPMODEL.Entities.Sales.SalesOrderLine>().WithMany().HasForeignKey(x => x.SalesOrderLineId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<SOPMODEL.Entities.Sales.SalesInvoiceLine>().WithMany().HasForeignKey(x => x.SalesInvoiceLineId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<SOPMODEL.Entities.Finance.Payment>().Property(x => x.FeeAmount).HasPrecision(19, 4);
        builder.Entity<SOPMODEL.Entities.Finance.PaymentAllocation>().Property(x => x.FeeAmount).HasPrecision(19, 4);
        builder.Entity<SOPMODEL.Entities.Sales.SalesInvoice>(e =>
        {
            e.HasOne<SOPMODEL.Entities.MasterData.SalesPriceList>().WithMany().HasForeignKey(x => x.SalesPriceListId).OnDelete(DeleteBehavior.Restrict);
            e.Property(x => x.CreditLimitSnapshot).HasPrecision(19, 6);
            e.Property(x => x.CreditExposureBeforeSnapshot).HasPrecision(19, 6);
            e.Property(x => x.CreditExposureAfterSnapshot).HasPrecision(19, 6);
            e.HasOne<DistributionReference>().WithMany().HasForeignKey(x => x.SalespersonId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<DistributionReference>(e =>
        {
            e.HasIndex(x => new { x.Kind, x.Code }).IsUnique();
            e.Property(x => x.Version).IsConcurrencyToken();
            e.HasOne<DistributionReference>().WithMany().HasForeignKey(x => x.ParentId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Branch>().WithMany().HasForeignKey(x => x.BranchId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<ProductBrand>().WithMany().HasForeignKey(x => x.BrandId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<BusinessPartner>(e =>
        {
            e.Property(x => x.CreditLimit).HasPrecision(19, 6);
            e.Property(x => x.DefaultDiscountPercent).HasPrecision(9, 6);
            e.HasOne<Branch>().WithMany().HasForeignKey(x => x.BranchId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Currency>().WithMany().HasForeignKey(x => x.CreditLimitCurrencyId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<PaymentTerm>().WithMany().HasForeignKey(x => x.DefaultPaymentTermId).OnDelete(DeleteBehavior.Restrict);
            foreach (var field in new[] { "ProvinceId", "CityId", "AreaId", "SalespersonId", "CustomerTypeId", "CustomerClassId" })
                e.HasOne<DistributionReference>().WithMany().HasForeignKey(field).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<Product>(e =>
        {
            e.Property(x => x.MinimumSellingPrice).HasPrecision(19, 6);
            foreach (var field in new[] { "ColorId", "ConditionId", "ModelId", "DistributionGroupId" })
                e.HasOne<DistributionReference>().WithMany().HasForeignKey(field).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<StockUnitEvent>(e =>
        {
            e.HasIndex(x => new { x.StockLotSerialId, x.EffectiveAt });
            e.HasOne<StockLotSerial>().WithMany().HasForeignKey(x => x.StockLotSerialId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Product>().WithMany().HasForeignKey(x => x.ProductId).OnDelete(DeleteBehavior.Restrict);
        });
    }
}
