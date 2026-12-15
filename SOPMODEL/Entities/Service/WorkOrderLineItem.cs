using System.ComponentModel.DataAnnotations;

namespace SOPMODEL.Entities.Service;

public static class WorkOrderLineItemTypes
{
    public const string Material = "Material";
    public const string Labor = "Labor";
    public const string Service = "Service";
    public const string Expense = "Expense";
    public const string Other = "Other";

    public static readonly string[] All =
    [
        Material, Labor, Service, Expense, Other
    ];
}

public static class WorkOrderLineItemStatuses
{
    public const string Planned = "Planned";
    public const string InProgress = "In Progress";
    public const string Completed = "Completed";
    public const string Cancelled = "Cancelled";

    public static readonly string[] All =
    [
        Planned, InProgress, Completed, Cancelled
    ];

    public static bool IsTerminal(string status) =>
        status is Completed or Cancelled;
}

public sealed class WorkOrderLineItem
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid WorkOrderId { get; set; }
    public Guid? ProductId { get; set; }
    public int LineNumber { get; set; }

    [MaxLength(20)]
    public string ItemType { get; set; } = WorkOrderLineItemTypes.Service;

    [MaxLength(20)]
    public string Status { get; set; } = WorkOrderLineItemStatuses.Planned;

    [MaxLength(500)]
    public string Description { get; set; } = string.Empty;

    [MaxLength(30)]
    public string Uom { get; set; } = "EA";

    public decimal PlannedQuantity { get; set; }
    public decimal ActualQuantity { get; set; }
    public decimal UnitCost { get; set; }
    public decimal PlannedCost { get; set; }
    public decimal ActualCost { get; set; }

    public Guid? MaterialWarehouseId { get; set; }
    public Guid? MaterialStockLotSerialId { get; set; }
    [MaxLength(100)] public string? MaterialShelf { get; set; }
    public Guid? MaterialLedgerId { get; set; }
    public DateOnly? MaterialPostingDate { get; set; }
    public decimal? MaterialActualUnitCost { get; set; }

    [MaxLength(2000)]
    public string? OutcomeNote { get; set; }

    public DateTime? ActualStart { get; set; }
    public DateTime? ActualEnd { get; set; }
    public bool IsDeleted { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public Guid CreatedBy { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public Guid UpdatedBy { get; set; }
    public long Version { get; set; } = 1;
}
