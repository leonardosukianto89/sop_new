using System.Globalization;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Printing;
using SOPAPPLICATION.Security;
using SOPDB.Persistence;
using SOPDB.Security;

namespace SOPDB.Printing;

public sealed partial class DocumentPrintService(
    ApplicationDbContext db, IPermissionChecker permissionChecker,
    IFieldAccessService? fieldAccess = null) : IDocumentPrintService
{
    private static CultureInfo PrintCulture => CultureInfo.GetCultureInfo(
        CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "en" ? "en-US" : "id-ID");

    public async Task<DocumentPrintResult> GetAsync(
        ClaimsPrincipal user, string kind, Guid id, CancellationToken cancellationToken = default)
    {
        kind = kind.Trim().ToLowerInvariant();
        var resource = ResourceFor(kind);
        if (resource is null) return new(DocumentPrintStatus.Unsupported);
        if (!await permissionChecker.HasPermissionAsync(user, resource, PermissionActions.View))
            return new(DocumentPrintStatus.Forbidden);

        PrintDocument? document;
        try { document = kind switch
        {
            "quotation" => await QuotationAsync(id, cancellationToken),
            "sales-order" => await SalesOrderAsync(id, cancellationToken),
            "delivery-order" => await DeliveryAsync(id, cancellationToken),
            "goods-issue" => await GoodsIssueAsync(id, cancellationToken),
            "sales-invoice" => await SalesInvoiceAsync(id, cancellationToken),
            "purchase-request" => await PurchaseRequestAsync(id, cancellationToken),
            "purchase-order" => await PurchaseOrderAsync(id, cancellationToken),
            "goods-receipt" => await GoodsReceiptAsync(id, cancellationToken),
            "supplier-invoice" => await SupplierInvoiceAsync(id, cancellationToken),
            "payment" => await PaymentAsync(user, id, cancellationToken),
            "payment-withholding" => await WithholdingAsync(user, id, cancellationToken),
            "general-journal" => await JournalWithFxAccessAsync(user, id, cancellationToken),
            "transfer" => await TransferAsync(id, cancellationToken),
            "adjustment" => await AdjustmentAsync(id, cancellationToken),
            "stock-count" => await StockCountAsync(id, cancellationToken),
            "work-order" => await WorkOrderAsync(user, id, cancellationToken),
            _ => null
        }; }
        catch (UnauthorizedAccessException) { return new(DocumentPrintStatus.Forbidden); }
        if (document is null) return new(DocumentPrintStatus.NotFound);
        if (document.Company is null)
        {
            document.Company = await db.Companies.AsNoTracking()
                .Where(x => !x.IsDeleted && x.IsActive)
                .OrderBy(x => x.Code)
                .Select(x => new PrintParty(x.LegalName != "" ? x.LegalName : x.DisplayName,
                    x.Address, x.Phone, x.Email, x.TaxId))
                .FirstOrDefaultAsync(cancellationToken);
        }
        // The dedicated withholding read model already requires every displayed
        // source/rate/taxpayer field to be visible and unmasked.
        if (fieldAccess is not null && kind != "payment-withholding")
            await ApplyFieldPrivacyAsync(user, resource, document, cancellationToken);
        return new(DocumentPrintStatus.Found, document);
    }

    public static string? ResourceFor(string kind) => kind switch
    {
        "quotation" => PermissionResources.Quotation,
        "sales-order" or "delivery-order" or "goods-issue" => PermissionResources.SalesOrder,
        "sales-invoice" => PermissionResources.SalesInvoice,
        "purchase-request" or "purchase-order" or "goods-receipt" or "supplier-invoice" => PermissionResources.Purchasing,
        "payment" or "payment-withholding" => PermissionResources.Payment,
        "general-journal" => PermissionResources.GeneralJournal,
        "transfer" or "adjustment" or "stock-count" => PermissionResources.Inventory,
        "work-order" => PermissionResources.WorkOrder,
        _ => null
    };

    private async Task<PrintDocument?> JournalWithFxAccessAsync(ClaimsPrincipal user,Guid id,CancellationToken token)
    {
        var journal=await db.JournalEntries.AsNoTracking().SingleOrDefaultAsync(x=>x.Id==id,token);
        if(journal is null)return null;
        await new SOPDB.Finance.FxValuationService(db,permissionChecker,new SOPDB.Services.TransactionNumberService(db),new SOPDB.Services.AuditService(db))
            .ValidateSourceAccessAsync(journal,user,PermissionActions.View,token);
        return await JournalAsync(id,token);
    }

    private static PrintDocument Doc(string kind, Guid id, string title, string number,
        string status, DateOnly date, string? notes = null) => new()
    {
        Kind = kind, Id = id, Title = title, Number = number,
        Status = status, Date = date.ToString("dd/MM/yyyy"), Notes = notes
    };

    private static string Money(decimal value) => value.ToString("N2", PrintCulture);
    private static string Qty(decimal value) => value.ToString("#,##0.####", PrintCulture);
    private static string Date(DateOnly value) => value.ToString("dd/MM/yyyy");
    private static string Join(params string?[] values) => string.Join(" - ", values.Where(x => !string.IsNullOrWhiteSpace(x)));
    private static void Field(PrintDocument doc, string label, string? value)
    {
        if (!string.IsNullOrWhiteSpace(value)) doc.Fields.Add(new(label, value));
    }

    private async Task PartnerAsync(PrintDocument doc, Guid? id, string label, CancellationToken ct)
    {
        doc.PartnerLabel = label;
        doc.Partner = await db.BusinessPartners.AsNoTracking().Where(x => x.Id == id)
            .Select(x => new PrintParty(x.Code + " - " + x.Name, x.Address, x.Phone, x.Email, x.TaxId))
            .SingleOrDefaultAsync(ct);
    }

    private async Task BranchAsync(PrintDocument doc, Guid id, CancellationToken ct)
    {
        var branch = await db.Branches.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id, ct);
        if (branch is null) return;
        Field(doc, "Cabang", Join(branch.Code, branch.Name));
        Field(doc, "Alamat cabang", branch.Address);
        doc.Company = await db.Companies.AsNoTracking()
            .Where(x => x.Id == branch.CompanyId && !x.IsDeleted)
            .Select(x => new PrintParty(x.LegalName != "" ? x.LegalName : x.DisplayName,
                x.Address, x.Phone, x.Email, x.TaxId)).SingleOrDefaultAsync(ct);
    }

    private async Task CurrencyAsync(PrintDocument doc, Guid? id, CancellationToken ct) =>
        doc.Currency = await db.Currencies.AsNoTracking().Where(x => x.Id == id)
            .Select(x => x.CurrencyCode).SingleOrDefaultAsync(ct);

    private async Task TermAsync(PrintDocument doc, Guid? id, CancellationToken ct) =>
        Field(doc, "Pembayaran", await db.PaymentTerms.AsNoTracking().Where(x => x.Id == id)
            .Select(x => x.Name).SingleOrDefaultAsync(ct));

    private async Task<string?> WarehouseAsync(Guid? id, CancellationToken ct) =>
        await db.Warehouses.AsNoTracking().Where(x => x.Id == id)
            .Select(x => x.Code + " - " + x.Name).SingleOrDefaultAsync(ct);

    private static void Totals(PrintDocument doc, decimal subtotal, decimal discount,
        decimal tax, decimal freight, decimal total, bool headerDiscount = false)
    {
        doc.Totals.Add(new(headerDiscount ? "Subtotal setelah diskon line" : "Subtotal", Money(subtotal)));
        if (discount != 0) doc.Totals.Add(new(headerDiscount ? "Diskon header" : "Diskon", Money(discount)));
        doc.Totals.Add(new("Pajak", Money(tax)));
        if (freight != 0) doc.Totals.Add(new("Biaya kirim", Money(freight)));
        doc.Totals.Add(new("Total " + doc.Currency, Money(total)));
    }

    private sealed record ItemRow(int No, Guid? ProductId, string? Description, params string[] Cells);

    private async Task ItemsAsync(PrintDocument doc, IEnumerable<ItemRow> items,
        PrintColumn[] columns, CancellationToken ct)
    {
        var rows = items.ToList();
        var ids = rows.Where(x => x.ProductId.HasValue).Select(x => x.ProductId!.Value).Distinct().ToList();
        var products = await db.Products.AsNoTracking().Where(x => ids.Contains(x.Id))
            .Select(x => new { x.Id, x.Code, x.Name, x.DefaultUom }).ToDictionaryAsync(x => x.Id, ct);
        doc.Columns.AddRange([new("No", true), new("Produk / Deskripsi")]);
        doc.Columns.AddRange(columns);
        foreach (var row in rows)
        {
            var product = row.ProductId.HasValue ? products.GetValueOrDefault(row.ProductId.Value) : null;
            var name = product is null ? "" : Join(product.Code, product.Name);
            if (!string.IsNullOrWhiteSpace(row.Description) && row.Description != name)
                name = Join(name, row.Description);
            var cells = row.Cells.ToArray();
            var uomColumn = Array.FindIndex(columns, x => x.Label == "UOM");
            if (uomColumn >= 0 && cells[uomColumn] == "-" && product is not null)
                cells[uomColumn] = product.DefaultUom;
            doc.Rows.Add(new[] { row.No.ToString(), name }.Concat(cells).ToArray());
        }
    }

    private static readonly PrintColumn[] CommercialColumns =
        [new("Qty", true), new("UOM"), new("Harga", true), new("Diskon", true), new("Pajak", true), new("Jumlah", true)];
}
