using System.ComponentModel.DataAnnotations;

namespace SOPMODEL.Entities.Distribution;

public sealed class OpenItemSettlementEvent
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid OpenItemId { get; set; }
    [MaxLength(30)] public string SourceType { get; set; } = "";
    public Guid SourceId { get; set; }
    [MaxLength(50)] public string SourceNumber { get; set; } = "";
    public DateOnly EffectiveDate { get; set; }
    public decimal Amount { get; set; }
    // Signed carrying value removed from the monetary control balance. Legacy
    // base-currency events can use their exact Amount; foreign history may not.
    public decimal? BaseAmount { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public Guid? CreatedBy { get; set; }
}
