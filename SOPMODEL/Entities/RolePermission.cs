using System.ComponentModel.DataAnnotations;

namespace SOPMODEL.Entities;

public sealed class RolePermission
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid RoleId { get; set; }

    [MaxLength(50)]
    public string Resource { get; set; } = string.Empty;

    [MaxLength(50)]
    public string Action { get; set; } = string.Empty;

    public bool IsAllowed { get; set; }
}
