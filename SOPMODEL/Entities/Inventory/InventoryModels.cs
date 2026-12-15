using System.ComponentModel.DataAnnotations;

namespace SOPMODEL.Entities.Inventory;

public static class InventoryAdjustmentStatuses
{
    public const string Draft = "Draft";
    public const string PendingApproval = "PendingApproval";
    public const string Approved = "Approved";
    public const string Posted = "Posted";
    public const string Cancelled = "Cancelled";

    public static readonly string[] All =
    [
        Draft, PendingApproval, Approved, Posted, Cancelled
    ];
}

public static class InventoryAdjustmentTypes
{
    public const string Increase = "Increase";
    public const string Decrease = "Decrease";
    public const string StatusChange = "StatusChange";
    public const string Revaluation = "Revaluation";
    public const string Disposal = "Disposal";
    public const string InitialBalance = "InitialBalance";

    public static readonly string[] All =
    [
        Increase, Decrease, StatusChange, Revaluation, Disposal, InitialBalance
    ];

    public static bool IsQuantityIncrease(string value) =>
        value is Increase or InitialBalance;

    public static bool IsQuantityDecrease(string value) =>
        value is Decrease or Disposal;

    public static bool IsQuantityPostingSupported(string value) =>
        IsQuantityIncrease(value) || IsQuantityDecrease(value);
}

public sealed class WarehouseProductLocation
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid WarehouseId { get; set; }
    public Guid ProductId { get; set; }

    [MaxLength(100)]
    public string Shelf { get; set; } = string.Empty;

    public bool IsDefaultReceipt { get; set; } = true;
    public bool IsDefaultIssue { get; set; } = true;
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public Guid? UpdatedBy { get; set; }
    public long Version { get; set; } = 1;
}

public sealed class StockBalance
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ProductId { get; set; }
    public Guid WarehouseId { get; set; }

    [MaxLength(100)]
    public string? Shelf { get; set; }

    public decimal OnHandQuantity { get; set; }
    public decimal ReservedQuantity { get; set; }
    public decimal InTransitQuantity { get; set; }
    public decimal QuarantineQuantity { get; set; }
    public decimal BlockedQuantity { get; set; }
    public decimal AvailableQuantity =>
        OnHandQuantity - ReservedQuantity - QuarantineQuantity - BlockedQuantity;
    public string CustomData { get; set; } = "{}";
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public long Version { get; set; } = 1;
}

public sealed class StockLotSerial
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ProductId { get; set; }
    public Guid WarehouseId { get; set; }

    [MaxLength(20)]
    public string TrackingType { get; set; } = "Lot";

    [MaxLength(100)]
    public string Number { get; set; } = string.Empty;

    public DateOnly? ManufactureDate { get; set; }
    public DateOnly? ExpiryDate { get; set; }
    public decimal Quantity { get; set; }
    public Guid? ConditionId { get; set; }
    [MaxLength(30)] public string Condition { get; set; } = "BAIK";
    [MaxLength(100)] public string? EngineNumber { get; set; }
    [MaxLength(100)] public string? Shelf { get; set; }
    [MaxLength(500)] public string? Note { get; set; }
    public Guid? SupplierId { get; set; }
    public Guid? PurchaseReceiptLineId { get; set; }
    public DateTime? ReceivedAt { get; set; }
    public decimal UnitCost { get; set; }
    public long Version { get; set; } = 1;

    [MaxLength(20)]
    public string Status { get; set; } = "Available";

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public sealed class StockSerialIdentifier
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid StockLotSerialId { get; set; }

    [MaxLength(20)]
    public string IdentifierType { get; set; } = "Serial";

    public int? SlotNo { get; set; }

    [MaxLength(100)]
    public string Value { get; set; } = string.Empty;

    public bool IsPrimary { get; set; }
}

public static class StockLedgerEntryStatuses
{
    public const string Posted = "Posted";
}

public sealed class StockLedgerEntry : ICompanyTransaction
{
    public Guid? CompanyId { get; set; }
    public Guid? BranchId { get; set; }
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ProductId { get; set; }
    public Guid WarehouseId { get; set; }
    public Guid? StockLotSerialId { get; set; }

    [MaxLength(100)]
    public string? Shelf { get; set; }

    [MaxLength(30)]
    public string MovementType { get; set; } = string.Empty;

    [MaxLength(30)]
    public string SourceType { get; set; } = string.Empty;

    [MaxLength(50)]
    public string SourceNumber { get; set; } = string.Empty;

    [MaxLength(30)]
    public string Status { get; set; } = StockLedgerEntryStatuses.Posted;

    public decimal Quantity { get; set; }
    public decimal UnitCost { get; set; }
    public DateTime PostedAt { get; set; } = DateTime.UtcNow;

    [MaxLength(100)]
    public string IdempotencyKey { get; set; } = Guid.NewGuid().ToString("N");
}

public sealed class InventoryReservation : ICompanyTransaction
{
    public Guid? CompanyId { get; set; }
    public Guid? BranchId { get; set; }
    public Guid Id { get; set; } = Guid.NewGuid();

    [MaxLength(30)]
    public string Number { get; set; } = string.Empty;

    public Guid ProductId { get; set; }
    public Guid WarehouseId { get; set; }
    public Guid? StockLotSerialId { get; set; }

    [MaxLength(30)]
    public string SourceType { get; set; } = "Manual";

    [MaxLength(50)]
    public string SourceNumber { get; set; } = string.Empty;

    public decimal RequestedQuantity { get; set; }
    public decimal ReservedQuantity { get; set; }
    public decimal ConsumedQuantity { get; set; }
    public decimal ReleasedQuantity { get; set; }

    [MaxLength(30)]
    public string Status { get; set; } = "Active";

    public DateTime? ExpiresAt { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public long Version { get; set; } = 1;
}

public static class InventoryReservationStatuses
{
    public const string Active = "Active";
    public const string PartiallyConsumed = "PartiallyConsumed";
    public const string PartiallyReleased = "PartiallyReleased";
    public const string Consumed = "Consumed";
    public const string Released = "Released";
    public const string Expired = "Expired";
    public static readonly string[] Open = [Active, PartiallyConsumed, PartiallyReleased];
    public static readonly string[] All = [Active, PartiallyConsumed, PartiallyReleased, Consumed, Released, Expired];
}

public static class InventoryTransferStatuses
{
    public const string Draft = "Draft";
    public const string InTransit = "InTransit";
    public const string PartiallyReceived = "PartiallyReceived";
    public const string Received = "Received";
    public const string Cancelled = "Cancelled";

    public static readonly string[] All =
    [
        Draft, InTransit, PartiallyReceived, Received, Cancelled
    ];
}

public sealed class InventoryTransfer : ICompanyTransaction
{
    public Guid? CompanyId { get; set; }
    public Guid? BranchId { get; set; }
    public Guid Id { get; set; } = Guid.NewGuid();

    [MaxLength(30)]
    public string Number { get; set; } = string.Empty;

    public Guid SourceWarehouseId { get; set; }
    public Guid DestinationWarehouseId { get; set; }
    public DateOnly TransferDate { get; set; } = DateOnly.FromDateTime(DateTime.UtcNow);

    [MaxLength(30)]
    public string Status { get; set; } = InventoryTransferStatuses.Draft;

    [MaxLength(1000)]
    public string? Note { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public long Version { get; set; } = 1;
}

public sealed class InventoryTransferLine
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid InventoryTransferId { get; set; }
    public int LineNumber { get; set; }
    public Guid ProductId { get; set; }

    [MaxLength(30)]
    public string Uom { get; set; } = "PCS";

    public decimal RequestedQuantity { get; set; }
    public decimal ShippedQuantity { get; set; }
    public decimal ReceivedQuantity { get; set; }
}

public sealed class InventoryAdjustmentReason
{
    public Guid Id { get; set; } = Guid.NewGuid();

    [MaxLength(30)]
    public string Code { get; set; } = string.Empty;

    [MaxLength(200)]
    public string Name { get; set; } = string.Empty;

    [MaxLength(30)]
    public string AllowedType { get; set; } = "Increase";

    public bool RequiresAttachment { get; set; }
    public bool RequiresApproval { get; set; } = true;
    public bool IsActive { get; set; } = true;
    public long Version { get; set; } = 1;
}

public sealed class InventoryAdjustment : ICompanyTransaction
{
    public Guid? CompanyId { get; set; }
    public Guid? BranchId { get; set; }
    public Guid Id { get; set; } = Guid.NewGuid();

    [MaxLength(30)]
    public string Number { get; set; } = string.Empty;

    public Guid WarehouseId { get; set; }
    public Guid ReasonId { get; set; }
    public DateOnly AdjustmentDate { get; set; } = DateOnly.FromDateTime(DateTime.UtcNow);

    [MaxLength(30)]
    public string AdjustmentType { get; set; } = "Increase";

    [MaxLength(30)]
    public string Status { get; set; } = InventoryAdjustmentStatuses.Draft;

    [MaxLength(1000)]
    public string? Note { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public long Version { get; set; } = 1;
}

public sealed class InventoryAdjustmentLine
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid InventoryAdjustmentId { get; set; }
    public int LineNumber { get; set; }
    public Guid ProductId { get; set; }
    public Guid? StockLotSerialId { get; set; }
    public decimal SystemQuantity { get; set; }
    public decimal AdjustedQuantity { get; set; }
    public decimal VarianceQuantity => AdjustedQuantity - SystemQuantity;
    public decimal UnitCost { get; set; }
}

public static class InventoryStockCountStatuses
{
    public const string Draft = "Draft";
    public const string Posted = "Posted";
    public const string Cancelled = "Cancelled";

    public static readonly string[] All =
    [
        Draft, Posted, Cancelled
    ];
}

public sealed class InventoryStockCount : ICompanyTransaction
{
    public Guid? CompanyId { get; set; }
    public Guid? BranchId { get; set; }
    public Guid Id { get; set; } = Guid.NewGuid();

    [MaxLength(30)]
    public string Number { get; set; } = string.Empty;

    public Guid WarehouseId { get; set; }
    public DateOnly CountDate { get; set; } = DateOnly.FromDateTime(DateTime.UtcNow);

    [MaxLength(20)]
    public string CountType { get; set; } = "Cycle";

    [MaxLength(20)]
    public string FreezePolicy { get; set; } = "Snapshot";

    public bool IsBlindCount { get; set; } = true;

    [MaxLength(30)]
    public string Status { get; set; } = InventoryStockCountStatuses.Draft;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public long Version { get; set; } = 1;
}

public sealed class InventoryStockCountLine
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid InventoryStockCountId { get; set; }
    public int LineNumber { get; set; }
    public Guid ProductId { get; set; }
    public Guid? StockLotSerialId { get; set; }
    public decimal SystemQuantity { get; set; }
    public decimal CountedQuantity { get; set; }
    public decimal VarianceQuantity => CountedQuantity - SystemQuantity;
    public int RecountNo { get; set; }
}

public sealed class ReorderPolicy
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ProductId { get; set; }
    public Guid WarehouseId { get; set; }

    [MaxLength(30)]
    public string Method { get; set; } = "MinMax";

    public decimal MinimumQuantity { get; set; }
    public decimal MaximumQuantity { get; set; }
    public decimal ReorderPoint { get; set; }
    public decimal SafetyStock { get; set; }
    public decimal OrderMultiple { get; set; } = 1;
    public int LeadTimeDays { get; set; }

    [MaxLength(30)]
    public string SourceType { get; set; } = "Purchase";

    public Guid? SourceWarehouseId { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public long Version { get; set; } = 1;
}
