using System.ComponentModel.DataAnnotations;

namespace SOPMODEL.Entities;

public sealed class SystemSetting
{
    public Guid Id { get; set; } = Guid.NewGuid();

    [MaxLength(50)]
    public string Module { get; set; } = string.Empty;

    [MaxLength(100)]
    public string SettingKey { get; set; } = string.Empty;

    [MaxLength(150)]
    public string Label { get; set; } = string.Empty;

    [MaxLength(500)]
    public string? Description { get; set; }

    [MaxLength(30)]
    public string DataType { get; set; } = "Text";

    [MaxLength(30)]
    public string Scope { get; set; } = "Company";

    public string? Value { get; set; }
    public string CustomData { get; set; } = "{}";
    public bool IsSystem { get; set; } = true;
    public bool IsCritical { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public Guid? UpdatedBy { get; set; }
    public long Version { get; set; } = 1;
}
