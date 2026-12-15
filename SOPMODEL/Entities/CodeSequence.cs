using System.ComponentModel.DataAnnotations;

namespace SOPMODEL.Entities;

public sealed class CodeSequence
{
    public Guid Id { get; set; } = Guid.NewGuid();

    [MaxLength(50)]
    public string EntityType { get; set; } = string.Empty;

    [MaxLength(20)]
    public string Prefix { get; set; } = string.Empty;

    public int NumericLength { get; set; } = 4;
    public long NextNumber { get; set; } = 1;
    public DateTime? LastGeneratedAt { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public long Version { get; set; } = 1;
}
