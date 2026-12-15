using Microsoft.AspNetCore.Identity;
using System.ComponentModel.DataAnnotations;

namespace SOPMODEL.Entities;

public sealed class ApplicationRole : IdentityRole<Guid>
{
    [MaxLength(50)]
    public string Code { get; set; } = string.Empty;

    [MaxLength(100)]
    public string? ReferenceCode { get; set; }

    [MaxLength(500)]
    public string? Description { get; set; }

    public bool IsSystem { get; set; }
    public bool IsDefault { get; set; }
    public int Priority { get; set; }

    [MaxLength(500)]
    public string? InternalNote { get; set; }

    public string CustomData { get; set; } = "{}";
    public bool IsDeleted { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public long Version { get; set; } = 1;
}
