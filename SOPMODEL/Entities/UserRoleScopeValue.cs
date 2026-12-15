namespace SOPMODEL.Entities;

public sealed class UserRoleScopeValue
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ScopePolicyId { get; set; }
    public Guid ScopeId { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
