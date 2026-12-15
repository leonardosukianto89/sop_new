using System.ComponentModel.DataAnnotations;

namespace SOPMODEL.Entities.Core;

public sealed class Position
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid CompanyId { get; set; }
    public Guid? DepartmentId { get; set; }

    [MaxLength(30)]
    public string Code { get; set; } = string.Empty;

    [MaxLength(100)]
    public string? ReferenceCode { get; set; }

    [MaxLength(150)]
    public string Name { get; set; } = string.Empty;

    [MaxLength(1000)]
    public string? Description { get; set; }

    public int? Level { get; set; }
    public bool IsManagerial { get; set; }

    [MaxLength(1000)]
    public string? InternalNote { get; set; }

    public string CustomData { get; set; } = "{}";
    public bool IsActive { get; set; } = true;
    public bool IsDeleted { get; set; }
    public DateTime? DeletedAt { get; set; }
    public Guid? DeletedBy { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public Guid CreatedBy { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public Guid UpdatedBy { get; set; }
    public long Version { get; set; } = 1;
}

public sealed class UserPosition
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid UserId { get; set; }
    public Guid PositionId { get; set; }
    public Guid? DepartmentId { get; set; }
    public bool IsPrimary { get; set; }
    public DateOnly ValidFrom { get; set; } =
        DateOnly.FromDateTime(DateTime.UtcNow);
    public DateOnly ValidTo { get; set; } = new(9999, 12, 31);
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public Guid CreatedBy { get; set; }
}

public sealed class PositionParent
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ChildPositionId { get; set; }
    public Guid ParentPositionId { get; set; }
    public DateOnly ValidFrom { get; set; } =
        DateOnly.FromDateTime(DateTime.UtcNow);
    public DateOnly ValidTo { get; set; } = new(9999, 12, 31);
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public Guid CreatedBy { get; set; }
}
