using Microsoft.AspNetCore.Identity;
using System.ComponentModel.DataAnnotations;

namespace SOPMODEL.Entities;

public sealed class ApplicationUser : IdentityUser<Guid>
{
    [MaxLength(200)]
    public string FullName { get; set; } = string.Empty;

    [MaxLength(254)]
    public string EmailCanonical { get; set; } = string.Empty;

    [MaxLength(10)]
    public string? PreferredLanguage { get; set; }

    [MaxLength(50)]
    public string? PreferredTimezone { get; set; }

    [MaxLength(20)]
    public string Status { get; set; } = UserStatuses.Invited;

    public bool IsBuiltinAdmin { get; set; }
    public bool MustChangePassword { get; set; }
    public bool IsDeleted { get; set; }
    public Guid? PrimaryRoleId { get; set; }
    public Guid? DefaultCompanyId { get; set; }
    public Guid? DefaultBranchId { get; set; }
    public Guid? DefaultWarehouseId { get; set; }
    public Guid? LastActingPositionId { get; set; }

    [MaxLength(500)]
    public string? InternalNote { get; set; }

    public string CustomData { get; set; } = "{}";
    public DateTime? LastLoginAt { get; set; }
    public DateTime? PasswordChangedAt { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public long Version { get; set; } = 1;
}

public static class UserStatuses
{
    public const string Invited = "Invited";
    public const string Active = "Active";
    public const string Locked = "Locked";
    public const string Disabled = "Disabled";

    public static readonly string[] All = [Invited, Active, Locked, Disabled];
}
