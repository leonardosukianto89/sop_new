namespace SOPMODEL.Entities;

public sealed class RoleFieldAccess
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid RoleId { get; set; }
    public Guid FieldDefinitionId { get; set; }
    public bool TableVisible { get; set; }
    public int TableOrder { get; set; }
    public bool FormVisible { get; set; }
    public int FormOrder { get; set; }
    public bool IsReadOnly { get; set; }
    public bool CanViewUnmasked { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public long Version { get; set; } = 1;
}
