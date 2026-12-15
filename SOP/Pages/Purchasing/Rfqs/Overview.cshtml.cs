using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Purchasing;
using SOPDB.Persistence;
using SOPDB.Purchasing;
using SOPDB.Reporting;
using SOPDB.Security;
using SOPDB.Services;
using SOPMODEL.Entities.Purchasing;

namespace SOP.Pages.Purchasing.Rfqs;

public class OverviewModel(ApplicationDbContext db, IPermissionChecker permissions, IPurchaseRfqService service, AuditService audit) : PageModel
{
    [BindProperty(SupportsGet = true)] public Guid Id { get; set; }
    [BindProperty(SupportsGet = true)] public bool Print { get; set; }
    [BindProperty] public long ExpectedVersion { get; set; }
    [BindProperty] public long ExpectedWorkflowVersion { get; set; }
    [BindProperty] public string IdempotencyKey { get; set; } = Guid.NewGuid().ToString("N");
    [BindProperty(SupportsGet = true)] public Guid? OrderBidId { get; set; }
    [BindProperty] public List<AwardInput> ItemAwards { get; set; } = [];
    public IReadOnlyList<RfqItemAward> Awards { get; private set; } = [];
    public Guid? AwardBid(Guid lineId) => Awards.FirstOrDefault(x => x.RfqLineId == lineId)?.BidId ?? Document.SelectedBidId;
    [BindProperty] public Guid BidId { get; set; }
    [BindProperty] public string? Reason { get; set; }
    [BindProperty] public DateOnly OrderDate { get; set; }
    [BindProperty] public DateOnly RequiredDate { get; set; }
    [BindProperty] public List<OrderInput> OrderLines { get; set; } = [];
    [TempData] public string? Message { get; set; }
    public PurchaseRfq Document { get; private set; } = default!;
    public RfqComparisonSnapshot? Comparison { get; private set; }
    public bool Commercial { get; private set; }
    public bool CanIssue { get; private set; }
    public bool CanRecord { get; private set; }
    public bool CanSelect { get; private set; }
    public bool CanOrder { get; private set; }
    public bool CanExport { get; private set; }
    public bool CanApprove { get; private set; }
    public bool CanReject { get; private set; }
    public bool CanRevise { get; private set; }
    public Guid? WorkflowId { get; private set; }
    public IReadOnlyList<SourceRow> Sources { get; private set; } = [];
    public Dictionary<Guid, string> ProductCodes { get; private set; } = [];
    public IReadOnlyList<BidRow> Responses { get; private set; } = [];
    public IReadOnlyList<HistoryRow> History { get; private set; } = [];
    public IReadOnlyList<LinkRow> Orders { get; private set; } = [];
    public IReadOnlyList<Approver> Approvers { get; private set; } = [];
    public string NextStep => Document.Status switch
    {
        "Draft" => "Issue this RFQ to the invited qualified suppliers.",
        "Issued" or "Rejected" or "RevisionRequested" when Responses.Count == 0 => "Record a supplier response using the RFQ quantities and purchasing units.",
        "Issued" or "Rejected" or "RevisionRequested" => "Compare complete, valid responses and explain the supplier selection before approval.",
        "PendingApproval" => "Sign in with an assigned approver account to approve, reject or request revision.",
        "Awarded" or "PartiallyOrdered" => "Create a PO from the remaining awarded quantities. Supplier, prices, currency and terms are inherited.",
        "Completed" => "Continue approval, receipt and invoicing from the linked purchase orders.",
        _ => "Review the decision history and source documents."
    };
    public virtual async Task<IActionResult> OnGetAsync()
    {
        if (!await PurchaseRfqAccess.CanAsync(db, permissions, User, "VIEW", false)) return Forbid();
        var document = await db.PurchaseRfqs.AsNoTracking().SingleOrDefaultAsync(x => x.Id == Id);
        if (document is null) return NotFound();Document = document;
        CanSeeSelectionNotes = !db.HasBusinessPartnerAccessLimits;
        Commercial = await PurchaseRfqAccess.CanAsync(db, permissions, User, "VIEW");
        if (Print && !Commercial) return Forbid();
        if (!Commercial) return Page();
        Comparison = await service.CompareAsync(Id, User, HttpContext.RequestAborted);
        Sources = await (from line in db.PurchaseRfqLines.AsNoTracking() join source in db.PurchaseRequestLines.AsNoTracking() on line.PurchaseRequestLineId equals source.Id
            join request in db.PurchaseRequests.AsNoTracking() on source.PurchaseRequestId equals request.Id
            where line.PurchaseRfqId == Id orderby line.LineNumber
            select new SourceRow(line.Id, source.Id, request.Id, request.Number, line.LineNumber, line.Uom, line.RequestedQuantity,
                line.OrderedQuantity, source.RequestedQuantity - source.SourcedQuantity, source.Version, line.RequiredDate)).ToListAsync();
        var bids = await db.SupplierBids.AsNoTracking().Where(x => x.PurchaseRfqId == Id && !db.SupplierBids.Any(next => next.PreviousBidId == x.Id))
            .OrderBy(x => x.Number).ToListAsync();
        if (await permissions.HasPermissionAsync(User, PermissionResources.Product, "VIEW"))
            ProductCodes = await (from line in db.PurchaseRfqLines.AsNoTracking() join product in db.Products.AsNoTracking() on line.ProductId equals product.Id
                where line.PurchaseRfqId == Id select new { line.Id, product.Code }).ToDictionaryAsync(x => x.Id, x => x.Code);
        var supplierIds = bids.Select(x => x.SupplierId).ToArray();
        var suppliers = await permissions.HasPermissionAsync(User, PermissionResources.BusinessPartner, "VIEW")
            ? await db.BusinessPartners.AsNoTracking().Where(x => supplierIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, x => x.Code) : [];
        Responses = bids.Select(x => new BidRow(x.Id, x.SupplierId, x.Number, suppliers.GetValueOrDefault(x.SupplierId, "Restricted supplier"),
            x.SupplierReference, x.RevisionNumber, x.RateDate, x.QuotationDate, x.Note, Comparison.Bids.Single(b => b.BidId == x.Id))).ToArray();
        History = await db.PurchaseRfqDecisions.AsNoTracking().Where(x => x.PurchaseRfqId == Id).OrderByDescending(x => x.OccurredAt)
            .Select(x => new HistoryRow(x.Action, CanSeeSelectionNotes ? x.Reason : null, x.ActorId, x.OccurredAt, x.DocumentVersion)).Take(100).ToListAsync();
        Orders = await (from link in db.RfqPurchaseOrderLinks.AsNoTracking() join order in db.PurchaseOrders.AsNoTracking() on link.PurchaseOrderId equals order.Id
            where link.PurchaseRfqId == Id orderby link.LinkedAt select new LinkRow(order.Id, order.Number, order.Status)).ToListAsync();
        CanIssue = Document.Status == "Draft" && await PurchaseRfqAccess.CanAsync(db, permissions, User, "SUBMIT");
        CanRecord = Document.Status is "Issued" or "Rejected" or "RevisionRequested" &&
            await PurchaseRfqAccess.CanAsync(db, permissions, User, "EDIT", editing: true) && await permissions.HasPermissionAsync(User, PermissionResources.BusinessPartner, "VIEW");
        CanSelect = Document.Status is "Issued" or "Rejected" or "RevisionRequested" && Responses.Any(x => x.Comparison.Comparable) &&
            await PurchaseRfqAccess.CanAsync(db, permissions, User, "SUBMIT", editing: true);
        Awards = JsonSerializer.Deserialize<RfqComparisonSnapshot>(Document.ComparisonSnapshotJson)?.Awards ?? [];
        var awardBidIds = Awards.Count > 0 ? Awards.Select(x => x.BidId).Distinct().ToArray() : Document.SelectedBidId.HasValue ? new[] { Document.SelectedBidId.Value } : Array.Empty<Guid>();
        var canAccessAward = !db.HasBusinessPartnerAccessLimits || (awardBidIds.Length > 0 && awardBidIds.All(id => Responses.Any(x => x.Id == id)));
        ItemAwards = Sources.Select(x => new AwardInput { RfqLineId = x.Id, BidId = AwardBid(x.Id) ?? Guid.Empty,
            Reason = CanSeeSelectionNotes ? Awards.FirstOrDefault(a => a.RfqLineId == x.Id)?.Reason ?? "" : "" }).ToList();
        CanOrder = canAccessAward && Document.Status is "Awarded" or "PartiallyOrdered" && await PurchaseRfqAccess.CanAsync(db, permissions, User, "CREATE") &&
            await permissions.HasPermissionAsync(User, PermissionResources.Purchasing, "CREATE");
        CanExport = await PurchaseRfqAccess.CanAsync(db, permissions, User, "EXPORT");
        var workflow = await db.WorkflowInstances.AsNoTracking().Where(x => x.EntityId == Id && x.Resource == PermissionResources.PurchaseRfq)
            .OrderByDescending(x => x.DocumentRevisionNo).FirstOrDefaultAsync();
        WorkflowId = workflow?.Id;ExpectedWorkflowVersion = workflow?.Version ?? 0;
        if (canAccessAward && workflow?.Status == "Running")
        {
            Approvers = await (from assignment in db.ApprovalActions.AsNoTracking() join actor in db.Users.AsNoTracking() on assignment.AssignedUserId equals actor.Id
                where assignment.WorkflowInstanceId == workflow.Id && assignment.WorkflowStepId == workflow.CurrentStepId && assignment.CycleNumber == workflow.CycleNumber && assignment.Action == "Assigned"
                select new Approver(actor.Id, actor.UserName ?? "Approver")).Distinct().ToListAsync();
            var assigned = Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var actorId) && Approvers.Any(x => x.Id == actorId);
            CanApprove = assigned && await PurchaseRfqAccess.CanAsync(db, permissions, User, "APPROVE");
            CanReject = assigned && await PurchaseRfqAccess.CanAsync(db, permissions, User, "REJECT");
            CanRevise = assigned && await PurchaseRfqAccess.CanAsync(db, permissions, User, "REQUEST_REVISION");
        }
        ExpectedVersion = Document.Version;OrderDate = await BusinessDateClock.CompanyTodayAsync(db);RequiredDate = OrderDate.AddDays(7);
        OrderBidId ??= Sources.Where(x => x.Requested > x.Ordered).Select(x => AwardBid(x.Id)).FirstOrDefault();
        OrderLines = Sources.Where(x => x.Requested > x.Ordered && AwardBid(x.Id) == OrderBidId).Select(x => new OrderInput { SourceId = x.SourceId, Version = x.SourceVersion,
            Quantity = Math.Min(x.Requested - x.Ordered, x.SourceRemaining), Selected = true }).ToList();
        return Page();
    }
    public Task<IActionResult> OnPostIssueAsync() => ExecuteAsync(() => service.IssueAsync(new(Id, ExpectedVersion, IdempotencyKey), User, HttpContext.RequestAborted), [nameof(ExpectedVersion), nameof(IdempotencyKey)]);
    public Task<IActionResult> OnPostSelectAsync() => ExecuteAsync(() => service.SelectBidAsync(new(Id, BidId, ExpectedVersion, Reason ?? "", IdempotencyKey, ItemAwards.Select(x => new RfqItemAward(x.RfqLineId, x.BidId, x.Reason)).ToArray()), User, HttpContext.RequestAborted), [nameof(ItemAwards), nameof(BidId), nameof(Reason), nameof(ExpectedVersion), nameof(IdempotencyKey)]);
    public Task<IActionResult> OnPostDecisionAsync(string decision) => ExecuteAsync(() => service.DecideAsync(new(Id, ExpectedVersion, ExpectedWorkflowVersion, decision, Reason, IdempotencyKey), User, HttpContext.RequestAborted), [nameof(ExpectedVersion), nameof(ExpectedWorkflowVersion), nameof(Reason), nameof(IdempotencyKey)]);
    public Task<IActionResult> OnPostOrderAsync() => ExecuteAsync(() => service.CreateOrderAsync(new(Id, ExpectedVersion, OrderDate, RequiredDate,
        OrderLines.Where(x => x.Selected).Select(x => new RfqSourceQuantity(x.SourceId, x.Quantity, x.Version)).ToArray(), IdempotencyKey), User, HttpContext.RequestAborted),
        [nameof(ExpectedVersion), nameof(OrderDate), nameof(RequiredDate), nameof(OrderLines), nameof(IdempotencyKey)], true);
    private async Task<IActionResult> ExecuteAsync(Func<Task<PurchaseRfqResult>> action, string[] fields, bool order = false)
    {
        foreach (var key in ModelState.Keys.Where(x => !fields.Append(nameof(Id)).Any(field => x.Equals(field, StringComparison.OrdinalIgnoreCase) || x.StartsWith(field + "[", StringComparison.OrdinalIgnoreCase))).ToArray()) ModelState.Remove(key);
        if (!ModelState.IsValid) { Message = "Invalid RFQ date, quantity or version. Reload and try again.";return RedirectToPage(new { Id }); }
        var result = await action();
        if (result.Succeeded && order) return RedirectToPage("/Purchasing/Overview", new { id = result.Id, type = "order" });
        Message = result.Succeeded ? "RFQ updated." : SOP.Localization.UiText.Messages(result.Errors ?? []);return RedirectToPage(new { Id });
    }
    public async Task<IActionResult> OnGetExportAsync(string format = "CSV")
    {
        if (!await PurchaseRfqAccess.CanAsync(db, permissions, User, "EXPORT")) return Forbid();
        if (format is not ("CSV" or "XLSX")) return BadRequest();
        var loaded = await OnGetAsync();if (loaded is not PageResult) return loaded;
        var columns = new[] { "RFQ", "RFQ status", "Supplier response", "Supplier quotation reference", "Revision", "Supplier", "Currency", "FX to base", "Quotation date", "Rate date", "Valid until", "Payment terms", "Bid net", "Bid tax", "Bid freight", "Bid total quoted", "Bid total base", "Base currency", "Compared on", "Comparable", "On time", "Selected", "Issues", "Selection reason", "RFQ line", "Product", "Requested base qty", "Offered base qty", "Quoted UOM", "Quoted unit price", "Base unit price", "Line net", "Line tax", "Line total base", "Lead time days" };
        var rows = Responses.SelectMany(row => row.Comparison.Lines.Where(line => Sources.Any(source => source.Id == line.RfqLineId))
            .Select(line => { var c = row.Comparison;return new Dictionary<string, object?>
        {
            ["RFQ"] = Document.Number, ["RFQ status"] = Document.Status, ["Supplier response"] = row.Number,
            ["Supplier quotation reference"] = row.Reference, ["Revision"] = row.Revision, ["Compared on"] = Comparison!.ComparedOn.ToString("yyyy-MM-dd"),
            ["Supplier"] = row.SupplierCode, ["Currency"] = c.CurrencyCode,
            ["FX to base"] = c.ExchangeRateToBase, ["Quotation date"] = row.Date.ToString("yyyy-MM-dd"), ["Rate date"] = row.RateDate.ToString("yyyy-MM-dd"),
            ["Valid until"] = c.ValidUntil.ToString("yyyy-MM-dd"), ["Payment terms"] = c.PaymentTerms, ["Bid net"] = c.NetAmount, ["Bid tax"] = c.TaxAmount,
            ["Bid freight"] = c.FreightAmount, ["Bid total quoted"] = c.TotalAmount, ["Bid total base"] = c.TotalBaseAmount, ["Base currency"] = Comparison!.BaseCurrency,
            ["Comparable"] = c.Comparable, ["On time"] = c.MeetsRequiredDates, ["Selected"] = AwardBid(line.RfqLineId) == row.Id,
            ["Issues"] = string.Join("; ", c.Issues), ["Selection reason"] = CanSeeSelectionNotes ? Document.SelectionReason : null,
            ["RFQ line"] = Sources.First(x => x.Id == line.RfqLineId).Line, ["Product"] = ProductCodes.GetValueOrDefault(line.RfqLineId, "Restricted product"),
            ["Requested base qty"] = line.RequestedBaseQuantity, ["Offered base qty"] = line.OfferedBaseQuantity, ["Quoted UOM"] = line.QuotedUom,
            ["Quoted unit price"] = line.QuotedUnitPrice, ["Base unit price"] = line.BaseUnitPrice, ["Line net"] = line.NetAmount,
            ["Line tax"] = line.TaxAmount, ["Line total base"] = line.TotalBaseAmount, ["Lead time days"] = line.LeadTimeDays
        }; })).ToArray();
        var path = Path.Combine(Path.GetTempPath(), "rfq-export-" + Guid.NewGuid().ToString("N") + "." + format.ToLowerInvariant());
        try
        {
            await ReportFileWriter.WriteAsync(path, format, Document.Number, new ReportTable(columns, rows), HttpContext.RequestAborted);
            var content = await System.IO.File.ReadAllBytesAsync(path, HttpContext.RequestAborted);
            await audit.WriteAsync(User, "EXPORT_RFQ_COMPARISON", PermissionResources.PurchaseRfq, Id.ToString(), "Exported current authorized supplier comparison.",
                after: new { Format = format, Count = rows.Length, Document.Version }, isSensitive: true, cancellationToken: HttpContext.RequestAborted);
            return File(content, format == "CSV" ? "text/csv; charset=utf-8" : "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", Document.Number + "-comparison." + format.ToLowerInvariant());
        }
        finally { if (System.IO.File.Exists(path)) System.IO.File.Delete(path); }
    }
    public bool CanSeeSelectionNotes { get; private set; }
    public sealed class AwardInput { public Guid RfqLineId { get; set; } public Guid BidId { get; set; } public string Reason { get; set; } = ""; }
    public sealed class OrderInput { public Guid SourceId { get; set; } public long Version { get; set; } public decimal Quantity { get; set; } public bool Selected { get; set; } }
    public sealed record SourceRow(Guid Id, Guid SourceId, Guid RequestId, string RequestNumber, int Line, string Uom, decimal Requested, decimal Ordered, decimal SourceRemaining, long SourceVersion, DateOnly RequiredDate);
    public sealed record BidRow(Guid Id, Guid SupplierId, string Number, string SupplierCode, string Reference, int Revision, DateOnly RateDate, DateOnly Date, string? Note, ComparedSupplierBid Comparison);
    public sealed record LinkRow(Guid Id, string Number, string Status);
    public sealed record HistoryRow(string Action, string? Reason, Guid Actor, DateTime At, long Version);
    public sealed record Approver(Guid Id, string Login);
}
