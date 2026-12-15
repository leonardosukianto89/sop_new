using System.ComponentModel.DataAnnotations;

namespace SOPMODEL.Entities.Distribution;

public sealed class AdvanceApplication : ICompanyTransaction
{
    public Guid? CompanyId { get; set; }
    public Guid? BranchId { get; set; }
    public Guid Id { get; set; } = Guid.NewGuid();
    [MaxLength(40)] public string Number { get; set; } = "";
    public Guid CreditOpenItemId { get; set; }
    public Guid TargetOpenItemId { get; set; }
    public DateOnly ApplicationDate { get; set; }
    public decimal Amount { get; set; }
    [MaxLength(30)] public string Status { get; set; } = "Posted";
    [MaxLength(500)] public string? Note { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public Guid CreatedBy { get; set; }
    public DateTime? CancelledAt { get; set; }
    public DateOnly? CancellationDate { get; set; }
    public Guid? CancelledBy { get; set; }
    [MaxLength(500)] public string? CancellationReason { get; set; }
    public long Version { get; set; } = 1;
}
