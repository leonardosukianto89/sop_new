using System.ComponentModel.DataAnnotations;

namespace SOPMODEL.Entities.Sales;

public static class OrderDeliveryStatuses
{
    public const string Draft = "Draft";
    public const string Ready = "Ready";
    public const string PartiallyIssued = "PartiallyIssued";
    public const string Issued = "Issued";
    public const string Cancelled = "Cancelled";

    public static readonly string[] All =
    [
        Draft, Ready, PartiallyIssued, Issued, Cancelled
    ];
}

public sealed class OrderDelivery : ICompanyTransaction
{
    public Guid? CompanyId { get; set; }
    public Guid? BranchId { get; set; }
    public Guid Id { get; set; } = Guid.NewGuid();

    [MaxLength(30)]
    public string Number { get; set; } = string.Empty;

    public Guid CustomerId { get; set; }
    public DateOnly DeliveryDate { get; set; } =
        DateOnly.FromDateTime(DateTime.UtcNow);

    [MaxLength(20)]
    public string Status { get; set; } = OrderDeliveryStatuses.Draft;

    [MaxLength(100)]
    public string? IdempotencyKey { get; set; }

    [MaxLength(1000)]
    public string? Note { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public Guid CreatedBy { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public Guid UpdatedBy { get; set; }
    public long Version { get; set; } = 1;
}

public sealed class OrderDeliveryLine
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid OrderDeliveryId { get; set; }
    public Guid? SalesOrderLineId { get; set; }
    public Guid ProductId { get; set; }
    public int LineNumber { get; set; }
    public decimal Quantity { get; set; }
    public decimal IssuedQuantity { get; set; }
    [MaxLength(30)]
    public string? StandaloneUom { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
