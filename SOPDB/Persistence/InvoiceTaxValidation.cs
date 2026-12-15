using SOPDB.Finance;

namespace SOPDB.Persistence;

public partial class ApplicationDbContext
{
    private static void ValidateInvoiceTaxSnapshot(string? json, DateOnly date, decimal net, decimal tax)
    {
        var snapshot = InvoiceTaxSnapshotService.Read(json);
        if (snapshot is null) return;
        if (snapshot.TaxDate != date || snapshot.NetAmount != net || snapshot.TaxAmount != tax ||
            snapshot.Components.Sum(x => x.Amount) != tax || snapshot.WithholdingAmount != 0 ||
            snapshot.Lines.Select(x => x.LineId).Distinct().Count() != snapshot.Lines.Count ||
            snapshot.Components.Any(x => x.Rule.Withholding || !snapshot.Lines.Any(line => line.LineId == x.LineId)) ||
            snapshot.Lines.Any(x => x.NetAmount < 0 || x.AdditiveTax < 0 || x.Withholding != 0 || x.Total != x.NetAmount + x.AdditiveTax))
            throw new InvalidOperationException("Invoice date, amounts and tax snapshot must reconcile.");
    }
}
