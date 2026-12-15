using System.ComponentModel.DataAnnotations;

namespace SOPMODEL.Entities;

public sealed class UserRoleScopePolicy
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid UserId { get; set; }
    public Guid RoleId { get; set; }

    [MaxLength(30)]
    public string DimensionType { get; set; } = ScopeDimensions.Branch;

    [MaxLength(20)]
    public string ScopeMode { get; set; } = ScopeModes.None;

    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public long Version { get; set; } = 1;
}

public static class ScopeDimensions
{
    public const string Branch = "BRANCH";
    public const string Warehouse = "WAREHOUSE";
    public const string Department = "DEPARTMENT";
    public const string Ownership = "OWNERSHIP";

    public static readonly string[] All = [Branch, Warehouse, Department, Ownership];
}

public static class ScopeModes
{
    public const string None = "NONE";
    public const string All = "ALL";
    public const string Selected = "SELECTED";
    public const string Own = "OWN";
    public const string Team = "TEAM";

    public static readonly string[] Values = [None, All, Selected, Own, Team];
}
