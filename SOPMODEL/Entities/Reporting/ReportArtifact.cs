using System.ComponentModel.DataAnnotations;
namespace SOPMODEL.Entities.Reporting;

public sealed class ReportArtifact
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ReportExportId { get; set; }
    [MaxLength(20)] public string Status { get; set; } = "Queued";
    [MaxLength(1000)] public string? Error { get; set; }
    [MaxLength(64)] public string? Sha256 { get; set; }
    public long SizeBytes { get; set; }
    public DateTime? CompletedAt { get; set; }
    public long Version { get; set; } = 1;
}
