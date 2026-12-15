using System.ComponentModel.DataAnnotations;

namespace SOPMODEL.Entities.Configuration;

public sealed class CustomFieldDefinition
{
    public Guid Id { get; set; } = Guid.NewGuid();

    [MaxLength(50)]
    public string Resource { get; set; } = string.Empty;

    [MaxLength(150)]
    public string FieldKey { get; set; } = string.Empty;

    [MaxLength(150)]
    public string NormalizedFieldKey { get; set; } = string.Empty;

    [MaxLength(30)]
    public string DataType { get; set; } = CustomFieldDataTypes.Text;

    public bool HasEverBeenPublished { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public Guid CreatedBy { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public Guid UpdatedBy { get; set; }
    public long Version { get; set; } = 1;
}

public sealed class CustomFieldVersion
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid CustomFieldDefinitionId { get; set; }
    public int VersionNumber { get; set; }

    [MaxLength(20)]
    public string Status { get; set; } = CustomFieldVersionStatuses.Draft;

    [MaxLength(150)]
    public string Label { get; set; } = string.Empty;

    [MaxLength(1000)]
    public string? Description { get; set; }

    public int? NumberPrecision { get; set; }
    public int? NumberScale { get; set; }

    [MaxLength(30)]
    public string DefaultKind { get; set; } = CustomFieldDefaultKinds.None;

    public string? DefaultValueJson { get; set; }
    public string OptionsJson { get; set; } = "[]";

    [MaxLength(50)]
    public string? ReferenceResource { get; set; }

    public bool AllowMultiple { get; set; }
    public bool IsRequired { get; set; }
    public bool IsSortable { get; set; }
    public bool IsFilterable { get; set; }
    public bool IsSearchable { get; set; }
    public bool IsExportable { get; set; }
    public bool IsSensitive { get; set; }
    public bool IsUnique { get; set; }

    [MaxLength(20)]
    public string IndexState { get; set; } = CustomFieldIndexStates.NotRequired;

    public DateTime? IndexRequestedAt { get; set; }
    public DateTime? IndexCompletedAt { get; set; }
    public int IndexedRecordCount { get; set; }

    [MaxLength(2000)]
    public string? IndexError { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public Guid CreatedBy { get; set; }
    public DateTime? TestedAt { get; set; }
    public Guid? TestedBy { get; set; }
    public string? TestResultJson { get; set; }
    public DateTime? PublishedAt { get; set; }
    public Guid? PublishedBy { get; set; }
    public DateTime? InactivatedAt { get; set; }
    public Guid? InactivatedBy { get; set; }
    public long Version { get; set; } = 1;
}

public sealed class CustomFieldIndex
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid CustomFieldDefinitionId { get; set; }
    public Guid CustomFieldVersionId { get; set; }

    [MaxLength(50)]
    public string Resource { get; set; } = string.Empty;

    public Guid EntityId { get; set; }

    [MaxLength(500)]
    public string? TextValueNormalized { get; set; }

    public decimal? NumberValue { get; set; }
    public DateTime? DateValue { get; set; }
    public DateTime? DateTimeValue { get; set; }
    public bool? BooleanValue { get; set; }
    public Guid? ReferenceValueId { get; set; }

    [MaxLength(2000)]
    public string? SearchValue { get; set; }

    [MaxLength(64)]
    public string? UniqueValueHash { get; set; }

    public bool IsRecordActive { get; set; } = true;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}

public static class CustomFieldDataTypes
{
    public const string Text = "Text";
    public const string Number = "Number";
    public const string Date = "Date";
    public const string DateTime = "DateTime";
    public const string Boolean = "Boolean";
    public const string Select = "Select";
    public const string Reference = "Reference";
    public const string Attachment = "Attachment";

    public static readonly string[] All =
    [
        Text, Number, Date, DateTime, Boolean, Select, Reference, Attachment
    ];
}

public static class CustomFieldVersionStatuses
{
    public const string Draft = "Draft";
    public const string Published = "Published";
    public const string Inactive = "Inactive";
    public static readonly string[] All = [Draft, Published, Inactive];
}

public static class CustomFieldDefaultKinds
{
    public const string None = "None";
    public const string Literal = "Literal";
    public const string CurrentDate = "CurrentDate";
    public const string CurrentDateTime = "CurrentDateTime";
    public const string CurrentUser = "CurrentUser";
    public const string Branch = "Branch";
    public const string Warehouse = "Warehouse";

    public static readonly string[] All =
    [
        None, Literal, CurrentDate, CurrentDateTime,
        CurrentUser, Branch, Warehouse
    ];
}

public static class CustomFieldIndexStates
{
    public const string NotRequired = "NotRequired";
    public const string Pending = "Pending";
    public const string Running = "Running";
    public const string Completed = "Completed";
    public const string Failed = "Failed";
}
