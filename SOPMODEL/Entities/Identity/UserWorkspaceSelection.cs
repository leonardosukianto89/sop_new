namespace SOPMODEL.Entities.Identity;

public sealed class UserWorkspaceSelection
{
    public Guid UserId { get; set; }
    public Guid? CompanyId { get; set; }
    public Guid? BranchId { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public long Version { get; set; } = 1;
}
