using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using SOPAPPLICATION.Printing;
using SOPDB.Services;
using SOPDB.Security;

namespace SOP.Pages.Print;

[ResponseCache(Location = ResponseCacheLocation.None, NoStore = true)]
public sealed class DocumentModel(IDocumentPrintService service, AuditService audit) : PageModel
{
    public PrintDocument Document { get; private set; } = null!;

    public async Task<IActionResult> OnGetAsync(string kind, Guid id, CancellationToken cancellationToken)
    {
        var result = await service.GetAsync(User, kind, id, cancellationToken);
        if (result.Status == DocumentPrintStatus.Forbidden) return Forbid();
        if (result.Document is null) return NotFound();
        Document = result.Document;
        return Page();
    }

    public async Task<IActionResult> OnPostPrintAsync(string kind, Guid id, CancellationToken cancellationToken)
    {
        var result = await service.GetAsync(User, kind, id, cancellationToken);
        if (result.Status == DocumentPrintStatus.Forbidden) return Forbid();
        if (result.Document is null) return NotFound();
        var resource = kind switch
        {
            "sales-invoice" => PermissionResources.SalesInvoice, "sales-order" => PermissionResources.SalesOrder,
            "quotation" => PermissionResources.Quotation, "payment" or "payment-withholding" => PermissionResources.Payment,
            "general-journal" => PermissionResources.GeneralJournal,
            "purchase-order" or "goods-receipt" or "supplier-invoice" or "purchase-request" => PermissionResources.Purchasing,
            "work-order" => PermissionResources.WorkOrder, _ => PermissionResources.Inventory
        };
        await audit.WriteAsync(User, "PRINT_REQUEST", resource, id.ToString(), "meminta cetak " + result.Document.Title + " " + result.Document.Number,
            after: new { Kind = kind, result.Document.Number, result.Document.Status }, cancellationToken: cancellationToken);
        return new JsonResult(new { logged = true });
    }
}
