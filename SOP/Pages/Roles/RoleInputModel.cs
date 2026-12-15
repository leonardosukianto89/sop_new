using System.ComponentModel.DataAnnotations;
using SOPDB.Security;

namespace SOP.Pages.Roles;

public sealed class RoleInputModel
{
    public Guid Id { get; set; }
    public string Code { get; set; } = string.Empty;

    [Required(ErrorMessage = "Nama role wajib diisi.")]
    [MaxLength(150)]
    public string Name { get; set; } = string.Empty;

    [MaxLength(100)]
    public string? ReferenceCode { get; set; }

    [MaxLength(500)]
    public string? Description { get; set; }

    public bool IsSystem { get; set; }
    public bool IsDefault { get; set; }

    [Range(0, 999)]
    public int Priority { get; set; }

    [MaxLength(500)]
    public string? InternalNote { get; set; }

    public List<RolePermissionInput> Permissions { get; set; } = BuildPermissions();

    public static List<RolePermissionInput> BuildPermissions()
        => PermissionResources.All
            .SelectMany(resource => PermissionActions.All.Select(action => new RolePermissionInput
            {
                Resource = resource,
                Action = action
            }))
            .ToList();
}

public sealed class RolePermissionInput
{
    public string Resource { get; set; } = string.Empty;
    public string Action { get; set; } = string.Empty;
    public bool IsAllowed { get; set; }
}
