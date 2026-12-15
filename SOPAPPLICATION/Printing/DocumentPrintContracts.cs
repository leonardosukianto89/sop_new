using System.Security.Claims;

namespace SOPAPPLICATION.Printing;

public sealed record PrintField(string Label, string Value);
public sealed record PrintColumn(string Label, bool Numeric = false);
public sealed record PrintParty(string Name, string? Address, string? Phone, string? Email, string? TaxId);

public sealed class PrintDocument
{
    public required string Kind { get; init; }
    public required Guid Id { get; init; }
    public required string Title { get; init; }
    public required string Number { get; set; }
    public required string Status { get; set; }
    public required string Date { get; set; }
    public PrintParty? Company { get; set; }
    public PrintParty? Partner { get; set; }
    public string PartnerLabel { get; set; } = "Customer / Supplier";
    public string? Notes { get; set; }
    public string? Terms { get; set; }
    public string? Currency { get; set; }
    public List<PrintField> Fields { get; } = [];
    public List<PrintColumn> Columns { get; } = [];
    public List<IReadOnlyList<string>> Rows { get; } = [];
    public List<PrintField> Totals { get; } = [];
    public string[] Signatures { get; set; } = ["Dibuat oleh", "Disetujui oleh", "Diterima oleh"];
}

public enum DocumentPrintStatus { Found, NotFound, Forbidden, Unsupported }
public sealed record DocumentPrintResult(DocumentPrintStatus Status, PrintDocument? Document = null);

public interface IDocumentPrintService
{
    Task<DocumentPrintResult> GetAsync(
        ClaimsPrincipal user, string kind, Guid id,
        CancellationToken cancellationToken = default);
}
