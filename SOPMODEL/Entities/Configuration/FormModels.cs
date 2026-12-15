using System.ComponentModel.DataAnnotations;

namespace SOPMODEL.Entities.Configuration;

public sealed class FormDefinition
{
    public Guid Id { get; set; } = Guid.NewGuid();

    [MaxLength(50)]
    public string Code { get; set; } = string.Empty;

    [MaxLength(200)]
    public string Name { get; set; } = string.Empty;

    [MaxLength(50)]
    public string Resource { get; set; } = string.Empty;

    [MaxLength(20)]
    public string Context { get; set; } = FormContexts.All;

    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public Guid CreatedBy { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public Guid UpdatedBy { get; set; }
    public long Version { get; set; } = 1;
}

public sealed class FormVersion
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid FormDefinitionId { get; set; }
    public int VersionNumber { get; set; }

    [MaxLength(20)]
    public string Status { get; set; } = FormVersionStatuses.Draft;

    public string LayoutJson { get; set; } = """{"components":[]}""";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public Guid CreatedBy { get; set; }
    public DateTime? TestedAt { get; set; }
    public Guid? TestedBy { get; set; }
    public string? TestResultJson { get; set; }
    public DateTime? PublishedAt { get; set; }
    public Guid? PublishedBy { get; set; }
    public DateTime? RetiredAt { get; set; }
    public Guid? RetiredBy { get; set; }
    public long Version { get; set; } = 1;
}

public static class FormContexts
{
    public const string All = "All";
    public const string Create = "Create";
    public const string Edit = "Edit";
    public const string View = "View";
    public static readonly string[] Values = [All, Create, Edit, View];
}

public static class FormVersionStatuses
{
    public const string Draft = "Draft";
    public const string Test = "Test";
    public const string Published = "Published";
    public const string Retired = "Retired";
    public static readonly string[] All = [Draft, Test, Published, Retired];
}

public static class FormComponentTypes
{
    public const string Section = "Section";
    public const string Tab = "Tab";
    public const string Accordion = "Accordion";
    public const string Row = "Row";
    public const string Column = "Column";
    public const string Field = "Field";
    public const string ChildTable = "ChildTable";
    public const string ActionArea = "ActionArea";

    public static readonly string[] All =
    [
        Section, Tab, Accordion, Row, Column,
        Field, ChildTable, ActionArea
    ];
}
