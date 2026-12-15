using System.Security.Claims;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Finance;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPMODEL.Entities.Sales;
using SOPMODEL.Entities.Purchasing;

namespace SOPDB.Finance;

public sealed class InvoiceTaxSnapshotService(ApplicationDbContext db, IPermissionChecker permissions)
{
    public async Task ApplyAsync(SalesInvoice invoice, IReadOnlyList<SalesInvoiceLine> lines, IReadOnlyList<Guid> codeIds, ClaimsPrincipal user, CancellationToken token)
    {
        var snapshot = await CalculateAsync(invoice.CurrencyId, invoice.InvoiceDate, "Sales", codeIds,
            lines.Select(x => new TaxLineInput(x.Id, x.Quantity * x.UnitPrice - x.DiscountAmount)).ToArray(), user, token);
        foreach (var line in lines)
        {
            var calculated = snapshot.Lines.Single(x => x.LineId == line.Id);
            line.TaxAmount = calculated.AdditiveTax;
            line.TaxPercent = calculated.NetAmount == 0 ? 0 : calculated.AdditiveTax / calculated.NetAmount * 100;
            line.LineTotal = calculated.Total;
        }
        invoice.TaxAmount = snapshot.TaxAmount;
        invoice.SubtotalAmount = snapshot.NetAmount + invoice.DiscountAmount;
        invoice.TaxCalculationSnapshotJson = JsonSerializer.Serialize(snapshot);
    }

    public async Task ApplyAsync(SupplierInvoice invoice, IReadOnlyList<SupplierInvoiceLine> lines, IReadOnlyList<Guid> codeIds, ClaimsPrincipal user, CancellationToken token)
    {
        var snapshot = await CalculateAsync(invoice.CurrencyId, invoice.InvoiceDate, "Purchase", codeIds,
            lines.Select(x => new TaxLineInput(x.Id, x.Quantity * x.UnitPrice)).ToArray(), user, token);
        foreach (var line in lines)
        {
            var calculated = snapshot.Lines.Single(x => x.LineId == line.Id);
            line.TaxAmount = calculated.AdditiveTax;
            line.LineTotal = calculated.Total;
        }
        invoice.TaxAmount = snapshot.TaxAmount;
        invoice.SubtotalAmount = snapshot.NetAmount;
        invoice.TaxCalculationSnapshotJson = JsonSerializer.Serialize(snapshot);
    }

    private async Task<TaxCalculationSnapshot> CalculateAsync(Guid currency, DateOnly date, string direction,
        IReadOnlyList<Guid> codes, IReadOnlyList<TaxLineInput> lines, ClaimsPrincipal user, CancellationToken token)
    {
        var snapshot = await new TaxCalculationService(db, permissions).CalculateAsync(new(currency, date, direction, codes, lines), user, token);
        if (snapshot.Components.Any(x => x.Rule.Withholding))
            throw new InvalidOperationException("Select invoice taxes here. Record withholding with payment and its withholding certificate.");
        return snapshot;
    }

    public static TaxCalculationSnapshot? Read(string? json) => string.IsNullOrWhiteSpace(json) ? null :
        JsonSerializer.Deserialize<TaxCalculationSnapshot>(json) ?? throw new InvalidOperationException("Invoice tax snapshot is invalid.");
    public static IReadOnlyList<Guid> CodeIds(TaxCalculationSnapshot snapshot) => snapshot.Components.Select(x => x.Rule.TaxCodeId).Distinct().ToArray();
}
