using System.ComponentModel.DataAnnotations;

namespace SOPMODEL.Entities.Sales;

public static class SalesGoodsIssueStatuses
{
    public const string Posted = "Posted";
}

public sealed class SalesGoodsIssue : ICompanyTransaction
{
    [MaxLength(64)] public string? StandaloneHash { get; set; }

    public Guid? CompanyId { get; set; }
    public Guid? BranchId { get; set; }
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid? SalesOrderId { get; set; }
    public Guid CustomerId { get; set; }

    [MaxLength(30)]
    public string Number { get; set; } = string.Empty;

    public DateOnly IssueDate { get; set; } =
        DateOnly.FromDateTime(DateTime.UtcNow);

    [MaxLength(20)]
    public string Status { get; set; } = SalesGoodsIssueStatuses.Posted;

    [MaxLength(100)]
    public string? IdempotencyKey { get; set; }

    [MaxLength(1000)]
    public string? Note { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public Guid CreatedBy { get; set; }
    public DateTime PostedAt { get; set; } = DateTime.UtcNow;
    public Guid PostedBy { get; set; }
    public long Version { get; set; } = 1;
}

public sealed class SalesGoodsIssueLine
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid SalesGoodsIssueId { get; set; }
    public Guid? SalesOrderLineId { get; set; }
    public Guid ProductId { get; set; }
    public Guid WarehouseId { get; set; }
    public int LineNumber { get; set; }

    [MaxLength(30)]
    public string Uom { get; set; } = "PCS";

    [MaxLength(100)]
    public string Shelf { get; set; } = string.Empty;

    public decimal Quantity { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
