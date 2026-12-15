using System.ComponentModel.DataAnnotations;

namespace SOPMODEL.Entities;

public sealed class FieldDefinition
{
    public Guid Id { get; set; } = Guid.NewGuid();

    [MaxLength(50)]
    public string Resource { get; set; } = string.Empty;

    [MaxLength(150)]
    public string FieldKey { get; set; } = string.Empty;

    [MaxLength(150)]
    public string Name { get; set; } = string.Empty;

    [MaxLength(30)]
    public string DataType { get; set; } = "Text";

    public int? NumberPrecision { get; set; }
    public int? NumberScale { get; set; }
    public string? DefaultValue { get; set; }

    [MaxLength(300)]
    public string? DefaultExpression { get; set; }

    public Guid? CustomFieldDefinitionId { get; set; }
    public bool IsSystem { get; set; } = true;
    public bool SupportsTable { get; set; } = true;
    public bool SupportsForm { get; set; } = true;
    public bool IsRequiredSystem { get; set; }
    public bool IsSortable { get; set; } = true;
    public bool IsFilterable { get; set; } = true;
    public bool IsSearchable { get; set; } = true;
    public bool IsExportable { get; set; } = true;
    public bool IsSensitive { get; set; }
    public bool IsActive { get; set; } = true;
    public bool DefaultTableVisible { get; set; } = true;
    public int DefaultTableOrder { get; set; }
    public bool DefaultFormVisible { get; set; } = true;
    public int DefaultFormOrder { get; set; }
    public bool DefaultReadOnly { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public Guid? CreatedBy { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public Guid? UpdatedBy { get; set; }
    public long Version { get; set; } = 1;
}
