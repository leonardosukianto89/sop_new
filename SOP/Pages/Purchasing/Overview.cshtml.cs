using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Integration;
using SOPAPPLICATION.Purchasing;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Core;
using SOPMODEL.Entities.MasterData;
using SOPMODEL.Entities.Purchasing;

namespace SOP.Pages.Purchasing;

public sealed class OverviewModel(
    ApplicationDbContext db,
    IPermissionChecker permissionChecker,
    IPurchasingService service,
    IIntegrationTransactionUpdateService transactionUpdateService,
    UiPreferenceService preferences) : PageModel
{
    [BindProperty(SupportsGet = true)] public string Type { get; set; } = "request";
    [BindProperty] public long BaseVersion { get; set; }
    [BindProperty] public string EditSupplierInvoiceNumber { get; set; } = string.Empty;
    [BindProperty] public DateOnly EditInvoiceDate { get; set; }
    [BindProperty] public DateOnly EditDueDate { get; set; }
    [BindProperty] public decimal EditInvoiceFreightAmount { get; set; }
    [BindProperty] public string? EditInvoiceNote { get; set; }
    public Guid Id { get; private set; }
    public string Code { get; private set; } = string.Empty;
    public string Status { get; private set; } = string.Empty;
    public string Title { get; private set; } = "Purchasing";
    public string TypeLabel { get; private set; } = "Purchase Request";
    public int PageSize { get; private set; }
    public bool CanSubmitRequest { get; private set; }
    public bool CanApproveRequest { get; private set; }
    public bool CanAddOrderLine { get; private set; }
    public bool CanAddRequestLine { get; private set; }
    public bool CanCreateOrder { get; private set; }
    public bool CanCreateRfq { get; private set; }
    public bool CanApproveOrder { get; private set; }
    public bool CanCreateReceipt { get; private set; }
    public bool CanCreateInvoice { get; private set; }
    public bool CanApproveInvoice { get; private set; }
    public bool CanEdit { get; private set; }
    public bool CanEditDraft { get; private set; }
    public bool CanEditSupplierInvoice { get; private set; }
    public PurchaseRequestDraft? RequestDraft { get; private set; }
    public PurchaseOrderDraft? OrderDraft { get; private set; }
    public IReadOnlyList<Option> Branches { get; private set; } = [];
    public IReadOnlyList<Option> Departments { get; private set; } = [];
    public IReadOnlyList<Option> Warehouses { get; private set; } = [];
    public IReadOnlyList<Option> Currencies { get; private set; } = [];
    public IReadOnlyList<Option> Requesters { get; private set; } = [];
    public IReadOnlyList<Option> Products { get; private set; } = [];
    public IReadOnlyList<Option> Suppliers { get; private set; } = [];
    public IReadOnlyList<Option> PaymentTerms { get; private set; } = [];
    public IReadOnlyList<FieldRow> Fields { get; private set; } = [];
    public IReadOnlyList<RelationGroup> Relations { get; private set; } = [];
    public ILookup<Guid, ReceivedSerialRow> ReceivedSerials { get; private set; } =
        Array.Empty<ReceivedSerialRow>().ToLookup(x => x.LineId);
    public bool ShowReceivedSerials { get; private set; }

    public async Task<IActionResult> OnGetAsync(Guid id)
    {
        if (!await CanViewAsync())
        {
            return Forbid();
        }
        Type = Normalize(Type);
        PageSize = await preferences.GetListPageSizeAsync();
        CanEdit = await CanAsync(PermissionActions.Edit);
        return Type switch
        {
            "order" => await LoadOrderAsync(id),
            "receipt" => await LoadReceiptAsync(id),
            "invoice" => await LoadInvoiceAsync(id),
            _ => await LoadRequestAsync(id)
        };
    }

    public async Task<IActionResult> OnPostSubmitRequestAsync(Guid id)
    {
        var result = await service.SubmitPurchaseRequestAsync(
            id,
            BaseVersion,
            User);
        TempData[result.Succeeded ? "StatusMessage" : "ErrorMessage"] =
            Message(result, "Purchase Request disubmit.");
        return RedirectToPage(new { id, type = "request" });
    }

    public async Task<IActionResult> OnPostApproveRequestAsync(Guid id)
    {
        var result = await service.ApprovePurchaseRequestAsync(
            id,
            BaseVersion,
            User);
        TempData[result.Succeeded ? "StatusMessage" : "ErrorMessage"] =
            Message(result, "Purchase Request diapprove.");
        return RedirectToPage(new { id, type = "request" });
    }

    public async Task<IActionResult> OnPostApproveOrderAsync(Guid id)
    {
        var result = await service.ApprovePurchaseOrderAsync(
            id,
            BaseVersion,
            User);
        TempData[result.Succeeded ? "StatusMessage" : "ErrorMessage"] =
            Message(result, "Purchase Order diapprove.");
        return RedirectToPage(new { id, type = "order" });
    }

    public async Task<IActionResult> OnPostApproveInvoiceAsync(Guid id)
    {
        var result = await service.ApproveSupplierInvoiceAsync(
            id,
            BaseVersion,
            User);
        TempData[result.Succeeded ? "StatusMessage" : "ErrorMessage"] =
            Message(result, "Supplier Invoice diapprove.");
        return RedirectToPage(new { id, type = "invoice" });
    }

    public async Task<IActionResult> OnPostEditInvoiceAsync(Guid id)
    {
        var result = await transactionUpdateService.UpdateAsync(
            BaseTransactionUpdate("supplier-invoices", id, BaseVersion) with
            {
                SupplierInvoiceNumber = EditSupplierInvoiceNumber,
                InvoiceDate = EditInvoiceDate,
                DueDate = EditDueDate,
                FreightAmount = EditInvoiceFreightAmount,
                Note = EditInvoiceNote
            },
            User);
        TempData[result.Succeeded ? "StatusMessage" : "ErrorMessage"] =
            result.Succeeded
                ? "Supplier Invoice berhasil diperbarui."
                : result.ErrorMessage ?? "Supplier Invoice gagal diperbarui.";
        return RedirectToPage(new { id, type = "invoice" });
    }

    private async Task<IActionResult> LoadRequestAsync(Guid id)
    {
        var request = await (from pr in db.PurchaseRequests.AsNoTracking()
                             join branch in db.Branches.AsNoTracking()
                                 on pr.BranchId equals branch.Id
                             join department in db.Departments.AsNoTracking()
                                 on pr.DepartmentId equals department.Id
                             join currency in db.Currencies.AsNoTracking()
                                 on pr.CurrencyId equals currency.Id
                             join requester in db.Users.AsNoTracking()
                                 on pr.RequesterUserId equals requester.Id
                             where pr.Id == id
                             select new
                             {
                                 Header = pr,
                                 BranchName = branch.Name,
                                 DepartmentName = department.Name,
                                 CurrencyName = currency.CurrencyCode,
                                 RequesterName = requester.FullName
                             })
            .SingleOrDefaultAsync();
        if (request is null)
        {
            return NotFound();
        }

        Id = id;
        Code = request.Header.Number;
        Status = request.Header.Status;
        BaseVersion = request.Header.Version;
        TypeLabel = "Purchase Request";
        Title = $"{TypeLabel} {Code}";
        var canEdit = await CanAsync(PermissionActions.Edit);
        var canCreate = await CanAsync(PermissionActions.Create);
        CanSubmitRequest = Status == PurchaseRequestStatuses.Draft &&
            await CanAsync(PermissionActions.Submit);
        CanApproveRequest = Status == PurchaseRequestStatuses.PendingApproval &&
            await CanAsync(PermissionActions.Approve);
        CanAddRequestLine = Status == PurchaseRequestStatuses.Draft && canEdit;
        CanCreateOrder = Status is PurchaseRequestStatuses.Approved or
            PurchaseRequestStatuses.PartiallySourced && canCreate;
        CanCreateRfq = CanCreateOrder && await SOPDB.Purchasing.PurchaseRfqAccess.CanAsync(db, permissionChecker, User, "CREATE", editing: true);
        CanEditDraft = Status == PurchaseRequestStatuses.Draft && canEdit;
        if (CanEditDraft)
        {
            RequestDraft = new PurchaseRequestDraft(
                request.Header.BranchId,
                request.Header.DepartmentId,
                request.Header.WarehouseId,
                request.Header.CurrencyId,
                request.Header.RequesterUserId,
                request.Header.RequestDate,
                request.Header.RequiredDate,
                request.Header.SourceType,
                request.Header.SourceReference,
                request.Header.Note);
            await LoadRequestDraftOptionsAsync();
        }
        Fields =
        [
            Field("Requester", request.RequesterName, "/Users/Edit", null, request.Header.RequesterUserId),
            Field("Branch", request.BranchName, "/MasterData/Overview", "branch", request.Header.BranchId),
            Field("Department", request.DepartmentName, "/MasterData/Overview", "department", request.Header.DepartmentId),
            Field("Currency", request.CurrencyName, "/MasterData/Overview", "currency", request.Header.CurrencyId),
            Field("Request Date", request.Header.RequestDate.ToString("yyyy-MM-dd")),
            Field("Required Date", request.Header.RequiredDate.ToString("yyyy-MM-dd")),
            Field("Estimated Total", request.Header.EstimatedTotal.ToString("N2")),
            Field("Source", $"{request.Header.SourceType} {request.Header.SourceReference}".Trim()),
            Field("Version", request.Header.Version.ToString())
        ];

        var lines = await (from line in db.PurchaseRequestLines.AsNoTracking()
                           join product in db.Products.AsNoTracking()
                               on line.ProductId equals product.Id
                           join supplier in db.BusinessPartners.AsNoTracking()
                               on line.SuggestedSupplierId equals supplier.Id into supplierJoin
                           from supplier in supplierJoin.DefaultIfEmpty()
                           where line.PurchaseRequestId == id
                           orderby line.LineNumber
                           select new RelationRow(
                               line.Id,
                               product.Code,
                               product.Name,
                               line.NeedType,
                               $"{line.RequestedQuantity:N2} {line.Uom} - sourced {line.SourcedQuantity:N2} - est {line.EstimatedLineTotal:N2}" +
                               (supplier == null ? "" : $" - supplier {supplier.Name}"),
                               "/MasterData/Overview",
                               "product")
                           {
                               TargetId = line.ProductId,
                               Version = line.Version,
                               ProductId = line.ProductId,
                               SuggestedSupplierId = line.SuggestedSupplierId,
                               NeedTypeValue = line.NeedType,
                               Uom = line.Uom,
                               RequestedQuantity = line.RequestedQuantity,
                               RequiredDate = line.RequiredDate,
                               EstimatedUnitPrice = line.EstimatedUnitPrice,
                               Note = line.Note,
                               SourcedQuantity = line.SourcedQuantity
                           })
            .ToListAsync();
        var orders = (await (from prLine in db.PurchaseRequestLines.AsNoTracking()
                             join poLine in db.PurchaseOrderLines.AsNoTracking()
                                 on prLine.Id equals poLine.PurchaseRequestLineId
                             join po in db.PurchaseOrders.AsNoTracking()
                                 on poLine.PurchaseOrderId equals po.Id
                             where prLine.PurchaseRequestId == id
                             orderby po.Number
                             select new RelationRow(
                                 po.Id,
                                 po.Number,
                                 po.Status,
                                 "Purchase Order",
                                 $"{po.TotalAmount:N2} - received {po.ReceivedAmount:N2} - invoiced {po.InvoicedAmount:N2}",
                                 "/Purchasing/Overview",
                                 "order"))
            .ToListAsync())
            .Distinct()
            .ToList();
        Relations =
        [
            new("line", "Line", lines),
            new("order", "Purchase Order", orders)
        ];
        return Page();
    }

    private async Task<IActionResult> LoadOrderAsync(Guid id)
    {
        var order = await (from po in db.PurchaseOrders.AsNoTracking()
                           join supplier in db.BusinessPartners.AsNoTracking()
                               on po.SupplierId equals supplier.Id
                           join branch in db.Branches.AsNoTracking()
                               on po.BranchId equals branch.Id
                           join department in db.Departments.AsNoTracking()
                               on po.DepartmentId equals department.Id
                           join currency in db.Currencies.AsNoTracking()
                               on po.CurrencyId equals currency.Id
                           join warehouse in db.Warehouses.AsNoTracking()
                               on po.WarehouseId equals warehouse.Id into warehouseJoin
                           from warehouse in warehouseJoin.DefaultIfEmpty()
                           where po.Id == id
                           select new
                           {
                               Header = po,
                               SupplierName = supplier.Name,
                               BranchName = branch.Name,
                               DepartmentName = department.Name,
                               CurrencyName = currency.CurrencyCode,
                               WarehouseName = warehouse == null ? "" : warehouse.Name
                           })
            .SingleOrDefaultAsync();
        if (order is null)
        {
            return NotFound();
        }

        Id = id;
        Code = order.Header.Number;
        Status = order.Header.Status;
        BaseVersion = order.Header.Version;
        TypeLabel = "Purchase Order";
        Title = $"{TypeLabel} {Code}";
        var canEdit = await CanAsync(PermissionActions.Edit);
        var canCreate = await CanAsync(PermissionActions.Create);
        CanApproveOrder = Status == PurchaseOrderStatuses.Draft &&
            await CanAsync(PermissionActions.Approve);
        CanCreateReceipt = Status is PurchaseOrderStatuses.Approved or
            PurchaseOrderStatuses.PartiallyReceived && canCreate;
        CanCreateInvoice = Status is PurchaseOrderStatuses.Received or
            PurchaseOrderStatuses.PartiallyReceived or
            PurchaseOrderStatuses.PartiallyInvoiced && canCreate;
        CanEditDraft = Status == PurchaseOrderStatuses.Draft && canEdit;
        CanAddOrderLine = CanEditDraft && order.Header.CustomData.Contains("\"directCreateHash\"") &&
            !await db.PurchaseRequestPurchaseOrders.AnyAsync(x => x.PurchaseOrderId == id) &&
            !await db.RfqPurchaseOrderLinks.AnyAsync(x => x.PurchaseOrderId == id);
        if (CanEditDraft)
        {
            OrderDraft = new PurchaseOrderDraft(
                order.Header.SupplierId,
                order.Header.BranchId,
                order.Header.DepartmentId,
                order.Header.WarehouseId,
                order.Header.CurrencyId,
                order.Header.PaymentTermId,
                order.Header.OrderDate,
                order.Header.RequiredDate,
                order.Header.ExchangeRateSnapshot,
                order.Header.FreightAmount,
                order.Header.Note);
            await LoadOrderDraftOptionsAsync();
        }
        Fields =
        [
            Field("Supplier", order.SupplierName, "/MasterData/Overview", "business-partner", order.Header.SupplierId),
            Field("Branch", order.BranchName, "/MasterData/Overview", "branch", order.Header.BranchId),
            Field("Department", order.DepartmentName, "/MasterData/Overview", "department", order.Header.DepartmentId),
            Field("Warehouse", order.WarehouseName, "/MasterData/Overview", "warehouse", order.Header.WarehouseId),
            Field("Currency", order.CurrencyName, "/MasterData/Overview", "currency", order.Header.CurrencyId),
            Field("Order Date", order.Header.OrderDate.ToString("yyyy-MM-dd")),
            Field("Required Date", order.Header.RequiredDate.ToString("yyyy-MM-dd")),
            Field("Total", order.Header.TotalAmount.ToString("N2")),
            Field("Received", order.Header.ReceivedAmount.ToString("N2")),
            Field("Invoiced", order.Header.InvoicedAmount.ToString("N2")),
            Field("Version", order.Header.Version.ToString())
        ];
        var lines = await (from line in db.PurchaseOrderLines.AsNoTracking()
                           join product in db.Products.AsNoTracking()
                               on line.ProductId equals product.Id
                           where line.PurchaseOrderId == id
                           orderby line.LineNumber
                           select new RelationRow(
                               line.Id,
                               product.Code,
                               product.Name,
                               line.NeedType,
                               $"{line.OrderedQuantity:N2} {line.Uom} - received {line.ReceivedQuantity:N2} - invoiced {line.InvoicedQuantity:N2} - {line.LineTotal:N2}",
                               "/MasterData/Overview",
                               "product")
                           {
                               TargetId = line.ProductId,
                               Version = line.Version,
                               ProductId = line.ProductId,
                               IsSerialTracked = product.TrackingType == "Serial",
                               NeedTypeValue = line.NeedType,
                               Uom = line.Uom,
                               OrderedQuantity = line.OrderedQuantity,
                               ReceivedQuantity = line.ReceivedQuantity,
                               InvoicedQuantity = line.InvoicedQuantity,
                               CancelledQuantity = line.CancelledQuantity,
                               UnitPrice = line.UnitPrice,
                               DiscountAmount = line.DiscountAmount,
                               TaxAmount = line.TaxAmount,
                               LineTotal = line.LineTotal,
                               Note = line.Note
                           })
            .ToListAsync();
        var requests = (await (from poLine in db.PurchaseOrderLines.AsNoTracking()
                               join prLine in db.PurchaseRequestLines.AsNoTracking()
                                   on poLine.PurchaseRequestLineId equals prLine.Id
                               join pr in db.PurchaseRequests.AsNoTracking()
                                   on prLine.PurchaseRequestId equals pr.Id
                               where poLine.PurchaseOrderId == id
                               select new RelationRow(
                                   pr.Id,
                                   pr.Number,
                                   pr.Status,
                                   "Purchase Request",
                                   $"{pr.EstimatedTotal:N2}",
                                   "/Purchasing/Overview",
                                   "request"))
            .ToListAsync())
            .Distinct()
            .ToList();
        var receipts = await db.PurchaseReceipts.AsNoTracking()
            .Where(x => x.PurchaseOrderId == id)
            .OrderBy(x => x.Number)
            .Select(x => new RelationRow(
                x.Id,
                x.Number,
                x.Status,
                x.ReceiptType,
                $"{x.ReceiptDate:yyyy-MM-dd} - {x.AcceptedAmount:N2}",
                "/Purchasing/Overview",
                "receipt"))
            .ToListAsync();
        var invoices = await db.SupplierInvoices.AsNoTracking()
            .Where(x => x.PurchaseOrderId == id)
            .OrderBy(x => x.Number)
            .Select(x => new RelationRow(
                x.Id,
                x.Number,
                x.SupplierInvoiceNumber,
                x.Status,
                $"{x.InvoiceDate:yyyy-MM-dd} - {x.TotalAmount:N2}",
                "/Purchasing/Overview",
                "invoice"))
            .ToListAsync();
        var returns = await (from document in db.TradeReturns.AsNoTracking()
                             join invoice in db.SupplierInvoices.AsNoTracking() on document.SourceInvoiceId equals invoice.Id
                             join currency in db.Currencies.AsNoTracking() on document.CurrencyId equals currency.Id
                             where document.Direction == "Purchase" && invoice.PurchaseOrderId == id
                             orderby document.ReturnDate descending, document.Number
                             select new RelationRow(document.Id, document.Number, invoice.Number, document.Status,
                                 $"{document.ReturnDate:yyyy-MM-dd} · {currency.CurrencyCode} {document.TotalAmount:N2}",
                                 "/Returns/Overview", null))
            .ToListAsync(HttpContext.RequestAborted);
        var refunds = await LoadSupplierRefundsAsync(orderId: id);
        await LoadReceivedSerialsAsync(lines, orderId: id);

        Relations =
        [
            new("line", "Line Item", lines),
            new("receipt", "GR", receipts),
            new("supplier-return", "Supplier Return", returns),
            new("supplier-refund", "Supplier Refund", refunds),
            new("request", "Purchase Request", requests),
            new("invoice", "Supplier Invoice", invoices)
        ];
        return Page();
    }

    private Task<List<RelationRow>> LoadSupplierRefundsAsync(Guid? orderId = null, Guid? receiptId = null) =>
        (from refund in db.SupplierRefunds.AsNoTracking()
                             join line in db.PurchaseReceiptLines.AsNoTracking() on refund.PurchaseReceiptLineId equals line.Id
                             join receipt in db.PurchaseReceipts.AsNoTracking() on line.PurchaseReceiptId equals receipt.Id
                             join product in db.Products.AsNoTracking() on line.ProductId equals product.Id
                             join currency in db.Currencies.AsNoTracking() on receipt.CurrencyId equals currency.Id
                             where receiptId.HasValue ? receipt.Id == receiptId : receipt.PurchaseOrderId == orderId
                             orderby refund.RefundDate descending, refund.Number
                             select new RelationRow(refund.Id, refund.Number, product.Code + " · " + product.Name, receipt.Number,
                                 $"{refund.RefundDate:yyyy-MM-dd} · {currency.CurrencyCode} {refund.TotalAmount:N2}",
                                 "/SupplierRefunds/Overview", null))
            .ToListAsync(HttpContext.RequestAborted);

    private async Task LoadReceivedSerialsAsync(IReadOnlyList<RelationRow> lines, Guid? orderId = null, Guid? receiptId = null)
    {
        ShowReceivedSerials = lines.Any(line => line.IsSerialTracked) &&
            await permissionChecker.HasPermissionAsync(User, PermissionResources.Inventory, PermissionActions.View);
        if (!ShowReceivedSerials) return;

        var lineIds = lines.Where(line => line.IsSerialTracked).Select(line => line.Id).ToArray();
        var serials = await (from unit in db.StockLotSerials.AsNoTracking()
                             join received in db.PurchaseReceiptLines.AsNoTracking() on unit.PurchaseReceiptLineId equals received.Id
                             join receipt in db.PurchaseReceipts.AsNoTracking() on received.PurchaseReceiptId equals receipt.Id
                             where unit.TrackingType == "Serial" && (receiptId.HasValue
                                 ? receipt.Id == receiptId && lineIds.Contains(received.Id)
                                 : receipt.PurchaseOrderId == orderId && received.PurchaseOrderLineId.HasValue && lineIds.Contains(received.PurchaseOrderLineId.Value))
                             orderby receipt.Number, unit.Number
                             select new ReceivedSerialRow(receiptId.HasValue ? received.Id : received.PurchaseOrderLineId!.Value,
                                 unit.Id, unit.Number, receipt.Id, receipt.Number))
            .ToListAsync(HttpContext.RequestAborted);
        ReceivedSerials = serials.ToLookup(x => x.LineId);
    }

    public bool IsStandaloneReceipt { get; private set; }

    private async Task<IActionResult> LoadReceiptAsync(Guid id)
    {
        var receipt = await (from gr in db.PurchaseReceipts.AsNoTracking()
                             join po0 in db.PurchaseOrders.AsNoTracking()
                                 on gr.PurchaseOrderId equals po0.Id into sourceOrders
                             from po in sourceOrders.DefaultIfEmpty()
                             join supplier in db.BusinessPartners.AsNoTracking()
                                 on gr.SupplierId equals supplier.Id
                             join branch in db.Branches.AsNoTracking()
                                 on gr.BranchId equals branch.Id
                             join warehouse in db.Warehouses.AsNoTracking()
                                 on gr.WarehouseId equals warehouse.Id into warehouseJoin
                             from warehouse in warehouseJoin.DefaultIfEmpty()
                             where gr.Id == id
                             select new
                             {
                                 Header = gr,
                                 PurchaseOrderNumber = po == null ? "Langsung" : po.Number,
                                 SupplierName = supplier.Name,
                                 BranchName = branch.Name,
                                 WarehouseName = warehouse == null
                                     ? null
                                     : warehouse.Code + " · " + warehouse.Name
                             })
            .SingleOrDefaultAsync();
        if (receipt is null)
        {
            return NotFound();
        }

        Id = id;
        Code = receipt.Header.Number;
        IsStandaloneReceipt = receipt.Header.PurchaseOrderId is null;
        Status = receipt.Header.Status;
        BaseVersion = receipt.Header.Version;
        TypeLabel = "Purchase Receipt";
        Title = $"{TypeLabel} {Code}";
        Fields =
        [
            Field("Purchase Order", receipt.PurchaseOrderNumber, "/Purchasing/Overview", "order", receipt.Header.PurchaseOrderId),
            Field("Supplier", receipt.SupplierName, "/MasterData/Overview", "business-partner", receipt.Header.SupplierId),
            Field("Branch", receipt.BranchName, "/MasterData/Overview", "branch", receipt.Header.BranchId),
            receipt.Header.WarehouseId.HasValue
                ? Field("Warehouse", receipt.WarehouseName, "/MasterData/Overview", "warehouse", receipt.Header.WarehouseId)
                : Field("Warehouse", "-"),
            Field("Receipt Type", receipt.Header.ReceiptType),
            Field("Receipt Date", receipt.Header.ReceiptDate.ToString("yyyy-MM-dd")),
            Field("Accepted Amount", receipt.Header.AcceptedAmount.ToString("N2")),
            Field("Version", receipt.Header.Version.ToString())
        ];
        var lines = await (from line in db.PurchaseReceiptLines.AsNoTracking()
                           join product in db.Products.AsNoTracking()
                               on line.ProductId equals product.Id
                           where line.PurchaseReceiptId == id
                           orderby line.LineNumber
                           select new RelationRow(
                               line.Id,
                               product.Code,
                               product.Name,
                               "Receipt Line",
                               $"Shelf {line.Shelf ?? "-"} · {line.AcceptedQuantity:N2} {line.Uom} - rejected {line.RejectedQuantity:N2} - {line.LineAmount:N2}",
                               "/MasterData/Overview",
                               "product")
                           {
                               TargetId = line.ProductId,
                               IsSerialTracked = product.TrackingType == "Serial",
                               Uom = line.Uom,
                               Shelf = line.Shelf,
                               ReceivedQuantity = line.ReceivedQuantity,
                               AcceptedQuantity = line.AcceptedQuantity,
                               RejectedQuantity = line.RejectedQuantity,
                               LineTotal = line.LineAmount
                           })
            .ToListAsync();

        await LoadReceivedSerialsAsync(lines, receiptId: id);
        var receiptLineIds = db.PurchaseReceiptLines.Where(line => line.PurchaseReceiptId == id).Select(line => line.Id);
        var receiptUnitIds = db.StockLotSerials.Where(unit => unit.PurchaseReceiptLineId.HasValue &&
            receiptLineIds.Contains(unit.PurchaseReceiptLineId.Value)).Select(unit => unit.Id);
        var invoicedSerialLines = db.StockUnitEvents.Where(e => e.SourceType == "SupplierInvoice" && e.EventType == "Invoice" &&
            e.SourceLineId.HasValue && receiptUnitIds.Contains(e.StockLotSerialId)).Select(e => e.SourceLineId!.Value);

        // Match the receipt line or an invoiced unit. Sharing a PO alone does not identify a receipt.
        var invoiceLines = db.SupplierInvoiceLines.AsNoTracking().Where(line =>
            line.PurchaseReceiptLineId.HasValue && receiptLineIds.Contains(line.PurchaseReceiptLineId.Value) ||
            invoicedSerialLines.Contains(line.Id));
        var invoices = await (from invoice in db.SupplierInvoices.AsNoTracking()
                              join currency in db.Currencies.AsNoTracking() on invoice.CurrencyId equals currency.Id
                              where receipt.Header.PurchaseOrderId.HasValue && invoice.PurchaseOrderId == receipt.Header.PurchaseOrderId &&
                                  invoiceLines.Any(line => line.SupplierInvoiceId == invoice.Id)
                              orderby invoice.InvoiceDate descending, invoice.Number
                              select new RelationRow(invoice.Id, invoice.Number, invoice.SupplierInvoiceNumber, invoice.Status,
                                  $"{invoice.InvoiceDate:yyyy-MM-dd} · {currency.CurrencyCode} {invoice.TotalAmount:N2}",
                                  "/Purchasing/Overview", "invoice"))
            .ToListAsync(HttpContext.RequestAborted);

        var returnLines = db.TradeReturnLines.AsNoTracking().Where(line =>
            db.TradeReturnUnits.Any(unit => unit.TradeReturnLineId == line.Id && receiptUnitIds.Contains(unit.StockLotSerialId)) ||
            !db.TradeReturnUnits.Any(unit => unit.TradeReturnLineId == line.Id) &&
            invoiceLines.Any(source => source.Id == line.SourceInvoiceLineId));
        var returns = await (from document in db.TradeReturns.AsNoTracking()
                             join invoice in db.SupplierInvoices.AsNoTracking() on document.SourceInvoiceId equals invoice.Id
                             join currency in db.Currencies.AsNoTracking() on document.CurrencyId equals currency.Id
                             where document.Direction == "Purchase" && receipt.Header.PurchaseOrderId.HasValue && invoice.PurchaseOrderId == receipt.Header.PurchaseOrderId &&
                                 returnLines.Any(line => line.TradeReturnId == document.Id)
                             orderby document.ReturnDate descending, document.Number
                             select new RelationRow(document.Id, document.Number, invoice.Number, document.Status,
                                 $"{document.ReturnDate:yyyy-MM-dd} · {currency.CurrencyCode} {document.TotalAmount:N2}",
                                 "/Returns/Overview", null))
            .ToListAsync(HttpContext.RequestAborted);
        var refunds = await LoadSupplierRefundsAsync(receiptId: id);
        Relations =
        [
            new("line", "Line Item", lines),
            new("invoice", "Supplier Invoice", invoices),
            new("supplier-return", "Supplier Return", returns),
            new("supplier-refund", "Supplier Refund", refunds)
        ];
        return Page();
    }

    private async Task<IActionResult> LoadInvoiceAsync(Guid id)
    {
        var invoice = await (from api in db.SupplierInvoices.AsNoTracking()
                             join po0 in db.PurchaseOrders.AsNoTracking()
                                 on api.PurchaseOrderId equals po0.Id into sourceOrders
                             from po in sourceOrders.DefaultIfEmpty()
                             join supplier in db.BusinessPartners.AsNoTracking()
                                 on api.SupplierId equals supplier.Id
                             join branch in db.Branches.AsNoTracking()
                                 on api.BranchId equals branch.Id
                             join currency in db.Currencies.AsNoTracking()
                                 on api.CurrencyId equals currency.Id
                             where api.Id == id
                             select new
                             {
                                 Header = api,
                                 PurchaseOrderNumber = po == null ? "Langsung" : po.Number,
                                 SupplierName = supplier.Name,
                                 BranchName = branch.Name,
                                 CurrencyName = currency.CurrencyCode
                             })
            .SingleOrDefaultAsync();
        if (invoice is null)
        {
            return NotFound();
        }

        Id = id;
        Code = invoice.Header.Number;
        Status = invoice.Header.Status;
        BaseVersion = invoice.Header.Version;
        TypeLabel = "Supplier Invoice";
        Title = $"{TypeLabel} {Code}";
        CanApproveInvoice =
            (Status is SupplierInvoiceStatuses.Matched or
                SupplierInvoiceStatuses.PendingApproval) &&
            await CanAsync(PermissionActions.Approve);
        CanEditSupplierInvoice = Status == SupplierInvoiceStatuses.Draft &&
            await CanAsync(PermissionActions.Edit);
        EditSupplierInvoiceNumber = invoice.Header.SupplierInvoiceNumber;
        EditInvoiceDate = invoice.Header.InvoiceDate;
        EditDueDate = invoice.Header.DueDate;
        EditInvoiceFreightAmount = invoice.Header.FreightAmount;
        EditInvoiceNote = invoice.Header.Note;
        Fields =
        [
            Field("Supplier Invoice No", invoice.Header.SupplierInvoiceNumber),
            Field("Purchase Order", invoice.PurchaseOrderNumber, "/Purchasing/Overview", "order", invoice.Header.PurchaseOrderId),
            Field("Supplier", invoice.SupplierName, "/MasterData/Overview", "business-partner", invoice.Header.SupplierId),
            Field("Branch", invoice.BranchName, "/MasterData/Overview", "branch", invoice.Header.BranchId),
            Field("Currency", invoice.CurrencyName, "/MasterData/Overview", "currency", invoice.Header.CurrencyId),
            Field("Invoice Date", invoice.Header.InvoiceDate.ToString("yyyy-MM-dd")),
            Field("Due Date", invoice.Header.DueDate.ToString("yyyy-MM-dd")),
            Field("Total", invoice.Header.TotalAmount.ToString("N2")),
            Field("Open Item AP", invoice.Header.OpenItemId.HasValue ? "Lihat Open Item" : "-", "/Payments/Overview", "open-item", invoice.Header.OpenItemId),
            Field("Note", invoice.Header.Note ?? "-"),
            Field("Version", invoice.Header.Version.ToString())
        ];
        var lines = await (from line in db.SupplierInvoiceLines.AsNoTracking()
                           join product in db.Products.AsNoTracking()
                               on line.ProductId equals product.Id
                           where line.SupplierInvoiceId == id
                           orderby line.LineNumber
                           select new RelationRow(
                               line.ProductId,
                               product.Code,
                               product.Name,
                               "Invoice Line",
                               $"{line.Quantity:N2} {line.Uom} - {line.UnitPrice:N2} - {line.LineTotal:N2}",
                               "/MasterData/Overview",
                               "product"))
            .ToListAsync();
        var matches = await db.ThreeWayMatches.AsNoTracking()
            .Where(x => x.SupplierInvoiceId == id)
            .OrderBy(x => x.CreatedAt)
            .Select(x => new RelationRow(
                x.Id,
                x.Status,
                "Three-way Match",
                x.QuantityVariance == 0m && x.AmountVariance == 0m ? "No Variance" : "Variance",
                $"qty var {x.QuantityVariance:N2} - price var {x.UnitPriceVariance:N2} - amount var {x.AmountVariance:N2}",
                null,
                null))
            .ToListAsync();
        Relations =
        [
            new("line", "Line", lines),
            new("match", "Three-way Match", matches)
        ];
        return Page();
    }

    private async Task LoadRequestDraftOptionsAsync()
    {
        await LoadCoreDraftOptionsAsync();
        Products = await db.Products.AsNoTracking()
            .Where(x => x.IsActive && x.IsPurchasable)
            .OrderBy(x => x.Code)
            .Select(x => new Option(x.Id, x.Code, x.Name))
            .ToListAsync();
        Suppliers = await db.BusinessPartners.AsNoTracking()
            .Where(x =>
                x.IsActive &&
                (x.PartnerType == "Supplier" ||
                 x.PartnerType == "Both"))
            .OrderBy(x => x.Code)
            .Select(x => new Option(x.Id, x.Code, x.Name))
            .ToListAsync();
        var users = await db.Users.AsNoTracking()
            .Where(x =>
                x.Status == UserStatuses.Active &&
                !x.IsDeleted)
            .OrderBy(x => x.UserName)
            .Select(x => new
            {
                x.Id,
                x.UserName,
                x.Email,
                x.FullName
            })
            .ToListAsync();
        Requesters = users
            .Select(x =>
            {
                var code = x.UserName ?? x.Email ?? x.Id.ToString();
                var name = string.IsNullOrWhiteSpace(x.FullName)
                    ? code
                    : x.FullName;
                return new Option(x.Id, code, name);
            })
            .ToList();
    }

    private async Task LoadOrderDraftOptionsAsync()
    {
        await LoadCoreDraftOptionsAsync();
        Suppliers = await db.BusinessPartners.AsNoTracking()
            .Where(x =>
                x.IsActive &&
                (x.PartnerType == "Supplier" ||
                 x.PartnerType == "Both"))
            .OrderBy(x => x.Code)
            .Select(x => new Option(x.Id, x.Code, x.Name))
            .ToListAsync();
        PaymentTerms = await db.PaymentTerms.AsNoTracking()
            .Where(x =>
                x.IsActive &&
                !x.IsDeleted &&
                (x.AppliesTo == PaymentTermAppliesTo.Purchase ||
                 x.AppliesTo == PaymentTermAppliesTo.Both))
            .OrderBy(x => x.Code)
            .Select(x => new Option(x.Id, x.Code, x.Name))
            .ToListAsync();
    }

    private async Task LoadCoreDraftOptionsAsync()
    {
        Branches = await db.Branches.AsNoTracking()
            .Where(x => x.IsActive)
            .OrderBy(x => x.Code)
            .Select(x => new Option(x.Id, x.Code, x.Name))
            .ToListAsync();
        Departments = await db.Departments.AsNoTracking()
            .Where(x => x.IsActive)
            .OrderBy(x => x.Code)
            .Select(x => new Option(x.Id, x.Code, x.Name))
            .ToListAsync();
        Warehouses = await db.Warehouses.AsNoTracking()
            .Where(x => x.IsActive)
            .OrderBy(x => x.Code)
            .Select(x => new Option(x.Id, x.Code, x.Name))
            .ToListAsync();
        Currencies = await db.Currencies.AsNoTracking()
            .Where(x =>
                x.IsActive &&
                x.IsPurchaseEnabled &&
                !x.IsDeleted)
            .OrderBy(x => x.CurrencyCode)
            .Select(x => new Option(x.Id, x.CurrencyCode, x.Name))
            .ToListAsync();
    }

    private async Task<bool> CanViewAsync() =>
        await CanAsync(PermissionActions.View);

    private async Task<bool> CanAsync(string action) =>
        await permissionChecker.HasPermissionAsync(
            User,
            PermissionResources.Purchasing,
            action);

    private static IntegrationTransactionUpdateCommand BaseTransactionUpdate(
        string documentType,
        Guid id,
        long baseVersion) =>
        new(
            documentType,
            id,
            baseVersion,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            null);

    private static string Normalize(string? type) =>
        type?.Trim().ToLowerInvariant() switch
        {
            "order" => "order",
            "receipt" => "receipt",
            "invoice" => "invoice",
            _ => "request"
        };

    private static string Message(PurchasingResult result, string success) =>
        result.Succeeded ? success : SOP.Localization.UiText.Messages(result.Errors ?? []);

    private static FieldRow Field(
        string label,
        string? value,
        string? targetPage = null,
        string? targetType = null,
        Guid? targetId = null) =>
        new(label, string.IsNullOrWhiteSpace(value) ? "-" : value, targetPage, targetType, targetId);

    public sealed record FieldRow(
        string Label,
        string Value,
        string? TargetPage,
        string? TargetType,
        Guid? TargetId);

    public sealed record PurchaseRequestDraft(
        Guid BranchId,
        Guid DepartmentId,
        Guid? WarehouseId,
        Guid CurrencyId,
        Guid RequesterUserId,
        DateOnly RequestDate,
        DateOnly RequiredDate,
        string SourceType,
        string? SourceReference,
        string? Note);

    public sealed record PurchaseOrderDraft(
        Guid SupplierId,
        Guid BranchId,
        Guid DepartmentId,
        Guid? WarehouseId,
        Guid CurrencyId,
        Guid? PaymentTermId,
        DateOnly OrderDate,
        DateOnly RequiredDate,
        decimal ExchangeRateSnapshot,
        decimal FreightAmount,
        string? Note);

    public sealed record RelationGroup(
        string Key,
        string Label,
        IReadOnlyList<RelationRow> Items);

    public sealed record ReceivedSerialRow(Guid LineId, Guid UnitId, string Number, Guid ReceiptId, string ReceiptNumber);

    public sealed record RelationRow(
        Guid Id,
        string Code,
        string Name,
        string Type,
        string Summary,
        string? TargetPage,
        string? TargetType)
    {
        public Guid? TargetId { get; init; }
        public long Version { get; init; }
        public Guid? ProductId { get; init; }
        public bool IsSerialTracked { get; init; }
        public Guid? SuggestedSupplierId { get; init; }
        public string? NeedTypeValue { get; init; }
        public string? Uom { get; init; }
        public decimal? RequestedQuantity { get; init; }
        public DateOnly? RequiredDate { get; init; }
        public decimal? EstimatedUnitPrice { get; init; }
        public string? Note { get; init; }
        public decimal? SourcedQuantity { get; init; }
        public decimal? OrderedQuantity { get; init; }
        public decimal? ReceivedQuantity { get; init; }
        public decimal? AcceptedQuantity { get; init; }
        public decimal? RejectedQuantity { get; init; }
        public string? Shelf { get; init; }
        public decimal? InvoicedQuantity { get; init; }
        public decimal? CancelledQuantity { get; init; }
        public decimal? UnitPrice { get; init; }
        public decimal? DiscountAmount { get; init; }
        public decimal? TaxAmount { get; init; }
        public decimal? LineTotal { get; init; }
    }

    public sealed record Option(Guid Id, string Code, string Name);
}
