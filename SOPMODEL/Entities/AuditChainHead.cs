using System.ComponentModel.DataAnnotations;

namespace SOPMODEL.Entities;

// Internal transaction coordination, not an administrator-editable setting.
public sealed class AuditChainHead
{
    public int Id { get; set; } = 1;
    [MaxLength(64)] public string? LastHash { get; set; }
    public long Version { get; set; }
}
