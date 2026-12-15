using System.ComponentModel.DataAnnotations;

namespace SOPMODEL.Entities.Distribution;

public static class DistributionReferenceKinds
{
    public static readonly string[] All = ["Province", "City", "Area", "Color", "Condition", "Salesperson", "Model", "ProductGroup", "CustomerType", "CustomerClass", "Reason"];
    public static string Label(string kind) => kind switch
    {
        "Province" => "Provinsi", "City" => "Kota", "Area" => "Area", "Color" => "Warna",
        "Condition" => "Kondisi Barang", "Salesperson" => "Salesman", "Model" => "Model Barang",
        "ProductGroup" => "Kelompok Barang", "CustomerType" => "Tipe Customer", "CustomerClass" => "Golongan Customer",
        "Reason" => "Alasan Transaksi", _ => kind
    };
}

public sealed class DistributionReference
{
    public Guid Id { get; set; } = Guid.NewGuid();
    [MaxLength(30)] public string Kind { get; set; } = "Province";
    [MaxLength(50)] public string Code { get; set; } = "";
    [MaxLength(200)] public string Name { get; set; } = "";
    public Guid? ParentId { get; set; }
    public Guid? BranchId { get; set; }
    public Guid? UserId { get; set; }
    public Guid? BrandId { get; set; }
    public bool CanSell { get; set; } = true;
    public bool CanTransfer { get; set; } = true;
    public bool IsActive { get; set; } = true;
    [MaxLength(1000)] public string? Note { get; set; }
    public long Version { get; set; } = 1;
}

public sealed class StockUnitEvent : ICompanyTransaction
{
    public Guid? CompanyId { get; set; }
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid StockLotSerialId { get; set; }
    public Guid ProductId { get; set; }
    public Guid? BranchId { get; set; }
    public Guid? FromWarehouseId { get; set; }
    public Guid? ToWarehouseId { get; set; }
    [MaxLength(30)] public string EventType { get; set; } = "Receipt";
    [MaxLength(30)] public string SourceType { get; set; } = "";
    public Guid SourceId { get; set; }
    public Guid? SourceLineId { get; set; }
    [MaxLength(50)] public string SourceNumber { get; set; } = "";
    public Guid? BusinessPartnerId { get; set; }
    [MaxLength(30)] public string? PreviousCondition { get; set; }
    [MaxLength(30)] public string? Condition { get; set; }
    [MaxLength(500)] public string? Note { get; set; }
    public DateTime EffectiveAt { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public Guid? CreatedBy { get; set; }
}

public sealed class StockUnitSale
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid StockLotSerialId { get; set; }
    public Guid? SalesGoodsIssueLineId { get; set; }
    public Guid? SalesOrderLineId { get; set; }
    public Guid? SalesInvoiceLineId { get; set; }
    [MaxLength(100)] public string Number { get; set; } = "";
    [MaxLength(100)] public string? Imei1 { get; set; }
    [MaxLength(100)] public string? Imei2 { get; set; }
    [MaxLength(100)] public string? EngineNumber { get; set; }
    [MaxLength(30)] public string Condition { get; set; } = "";
    [MaxLength(500)] public string? Note { get; set; }
    public bool IsReturned { get; set; }
}
