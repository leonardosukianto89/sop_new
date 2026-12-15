using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Sales;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPMODEL.Entities.Sales;

namespace SOP.Pages.SalesOrders;

public sealed class CreateGoodsIssueModel(
    ApplicationDbContext db,
    ISalesOrderService salesOrderService,
    IPermissionChecker permissionChecker) : PageModel
{
    [BindProperty(SupportsGet = true)] public Guid SalesOrderId { get; set; }
    [BindProperty(SupportsGet = true)] public Guid? DeliveryId { get; set; }
    [BindProperty] public InputModel Input { get; set; } = new();
    public string SalesOrderNumber { get; private set; } = string.Empty;
    public string CustomerLabel { get; private set; } = string.Empty;
    public bool CanConfigureLocations { get; private set; }
    public IReadOnlyDictionary<Guid, LocationTarget> LocationTargets { get; private set; } = new Dictionary<Guid, LocationTarget>();

    public async Task<IActionResult> OnGetAsync()
    {
        if (!await CanCreateAsync()) return Forbid();
        if (!await LoadHeaderAsync()) return NotFound();
        Input.SalesOrderId = SalesOrderId;
        Input.IssueDate = DateOnly.FromDateTime(DateTime.UtcNow);
        Input.IdempotencyKey = Guid.NewGuid().ToString("N");
        Input.Lines = await LoadLinesAsync();
        await LoadLocationTargetsAsync();
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken cancellationToken)
    {
        if (!await CanCreateAsync()) return Forbid();
        SalesOrderId = Input.SalesOrderId;
        if (!ModelState.IsValid)
        {
            await LoadHeaderAsync();
            await RefreshLinesAsync();
            return Page();
        }
        var lines = Input.Lines
            .Where(x => x.IsSelected)
            .Select(x => new CreateSalesGoodsIssueLineCommand(
                x.SalesOrderLineId,
                x.Quantity, x.SerialUnitIds))
            .ToArray();
        var result = await salesOrderService.CreateGoodsIssueAsync(
            new CreateSalesGoodsIssueCommand(
                Input.SalesOrderId,
                Input.BaseVersion,
                Input.IssueDate,
                Input.Note,
                Input.IdempotencyKey,
                lines, DeliveryId),
            User,
            cancellationToken);
        if (!result.Succeeded)
        {
            ModelState.AddModelError(
                string.Empty,
                SOP.Localization.UiText.Messages(result.Errors ?? []));
            await LoadHeaderAsync();
            await RefreshLinesAsync();
            return Page();
        }

        TempData["Flash"] = $"Sales Goods Issue {result.Number} berhasil diposting.";
        return RedirectToPage(
            "/SalesOrders/Overview",
            null,
            new { id = Input.SalesOrderId },
            "sales-goods-issue");
    }

    public Task<SOP.Services.SerialChoiceSet> SerialChoicesAsync(Guid lineId) => SOP.Services.SerialUnitChoices.ForLineAsync(db, lineId, false, User);

    private async Task RefreshLinesAsync()
    {
        var submitted = Input.Lines.GroupBy(x => x.SalesOrderLineId).ToDictionary(x => x.Key, x => x.First());
        Input.Lines = await LoadLinesAsync();
        foreach (var line in Input.Lines)
            if (submitted.TryGetValue(line.SalesOrderLineId, out var input))
            {
                line.IsSelected = input.IsSelected;
                line.Quantity = input.Quantity;
                line.SerialUnitIds = input.SerialUnitIds;
            }
        await LoadLocationTargetsAsync();
    }

    private async Task LoadLocationTargetsAsync()
    {
        // Links use persisted source IDs, never hidden fields posted by a client.
        LocationTargets = await db.SalesOrderLines.AsNoTracking()
            .Where(x => x.SalesOrderId == SalesOrderId && x.WarehouseId != null)
            .ToDictionaryAsync(x => x.Id, x => new LocationTarget(x.WarehouseId!.Value, x.ProductId));
        CanConfigureLocations = await permissionChecker.HasPermissionAsync(User, PermissionResources.Warehouse, PermissionActions.Edit) &&
            await permissionChecker.HasPermissionAsync(User, PermissionResources.Product, PermissionActions.View);
    }

    private async Task<bool> LoadHeaderAsync()
    {
        if (DeliveryId.HasValue && !await db.SalesOrderDeliveries.AnyAsync(link =>
                link.OrderDeliveryId == DeliveryId && link.SalesOrderId == SalesOrderId))
            return false;
        var header = await (
            from order in db.SalesOrders.AsNoTracking()
            join customer in db.BusinessPartners.AsNoTracking()
                on order.CustomerId equals customer.Id
            where order.Id == SalesOrderId &&
                  !order.IsDeleted &&
                  (order.Status == SalesOrderStatuses.Confirmed ||
                   order.Status == SalesOrderStatuses.Processing ||
                   order.Status == SalesOrderStatuses.PartiallyFulfilled)
            select new
            {
                order.Number,
                order.Version,
                Customer = customer.Code + " · " + customer.Name
            }).SingleOrDefaultAsync();
        if (header is null) return false;
        SalesOrderNumber = header.Number;
        CustomerLabel = header.Customer;
        if (Input.BaseVersion == 0) Input.BaseVersion = header.Version;
        return true;
    }

    private async Task<IList<LineInput>> LoadLinesAsync()
    {
        var lines = await (
            from line in db.SalesOrderLines.AsNoTracking()
            join product in db.Products.AsNoTracking()
                on line.ProductId equals product.Id
            join warehouse in db.Warehouses.AsNoTracking()
                on line.WarehouseId equals warehouse.Id
            where line.SalesOrderId == SalesOrderId &&
                  product.IsActive &&
                  product.IsInventoryItem &&
                  line.ReservedQuantity > 0m
            orderby line.LineNumber
            select new LineInput
            {
                IsSelected = true,
                SalesOrderLineId = line.Id,
                LineNumber = line.LineNumber,
                ProductLabel = product.Code + " · " + product.Name,
                WarehouseLabel = warehouse.Code + " · " + warehouse.Name,
                Shelf = db.WarehouseProductLocations
                    .Where(x =>
                        x.WarehouseId == warehouse.Id &&
                        x.ProductId == product.Id &&
                        x.IsActive &&
                        x.IsDefaultIssue)
                    .Select(x => x.Shelf)
                    .FirstOrDefault(),
                ReservedQuantity = line.ReservedQuantity,
                RemainingQuantity = line.Quantity -
                    line.CancelledQuantity - line.DeliveredQuantity,
                Quantity = line.ReservedQuantity
            }).ToListAsync();
        if (!DeliveryId.HasValue) return lines;

        var remaining = await db.OrderDeliveryLines.AsNoTracking()
            .Where(line => line.OrderDeliveryId == DeliveryId && line.SalesOrderLineId.HasValue)
            .GroupBy(line => line.SalesOrderLineId!.Value)
            .Select(group => new { LineId = group.Key, Quantity = group.Sum(line => line.Quantity - line.IssuedQuantity) })
            .ToDictionaryAsync(line => line.LineId, line => line.Quantity);
        lines.RemoveAll(line => remaining.GetValueOrDefault(line.SalesOrderLineId) <= 0m);
        foreach (var line in lines)
        {
            line.RemainingQuantity = Math.Min(line.RemainingQuantity, remaining[line.SalesOrderLineId]);
            line.Quantity = Math.Min(line.Quantity, line.RemainingQuantity);
        }
        return lines;
    }

    private async Task<bool> CanCreateAsync() =>
        await permissionChecker.HasPermissionAsync(
            User, PermissionResources.SalesOrder, PermissionActions.Edit);

    public sealed class InputModel
    {
        [Required] public Guid SalesOrderId { get; set; }
        public long BaseVersion { get; set; }
        public DateOnly IssueDate { get; set; }

        [MaxLength(1000)] public string? Note { get; set; }
        [MaxLength(100)] public string? IdempotencyKey { get; set; }
        public IList<LineInput> Lines { get; set; } = [];
    }

    public sealed class LineInput
    {
        public List<Guid> SerialUnitIds { get; set; } = [];
        public bool IsSelected { get; set; }
        public Guid SalesOrderLineId { get; set; }
        public int LineNumber { get; set; }
        public string ProductLabel { get; set; } = string.Empty;
        public string WarehouseLabel { get; set; } = string.Empty;
        public string? Shelf { get; set; }
        public decimal ReservedQuantity { get; set; }
        public decimal RemainingQuantity { get; set; }
        public decimal Quantity { get; set; }
    }

    public sealed record LocationTarget(Guid WarehouseId, Guid ProductId);
}
