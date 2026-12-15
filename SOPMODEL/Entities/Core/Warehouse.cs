using System.ComponentModel.DataAnnotations;

namespace SOPMODEL.Entities.Core;

public sealed class Warehouse
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid BranchId { get; set; }

    [MaxLength(30)]
    public string Code { get; set; } = string.Empty;

    [MaxLength(200)]
    public string Name { get; set; } = string.Empty;

    [MaxLength(30)]
    public string WarehouseType { get; set; } = "Physical";

    [MaxLength(500)]
    public string Address { get; set; } = string.Empty;

    public bool AllowNegativeStock { get; set; }
    public bool IsDefaultReceipt { get; set; }
    public bool IsDefaultIssue { get; set; }
    public string CustomData { get; set; } = "{}";
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public long Version { get; set; } = 1;
}
