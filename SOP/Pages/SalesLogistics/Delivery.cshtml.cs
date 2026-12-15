using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPMODEL.Entities.Sales;

namespace SOP.Pages.SalesLogistics;

public sealed class DeliveryModel(ApplicationDbContext db, IPermissionChecker permissions) : PageModel
{
    [BindProperty(SupportsGet = true)] public Guid Id { get; set; }
    public OrderDelivery Document { get; private set; } = null!;
    public string Customer { get; private set; } = "";
    public IReadOnlyList<LineRow> Lines { get; private set; } = [];
    public IReadOnlyList<OrderRow> Orders { get; private set; } = [];
    public IReadOnlyList<GoodsIssueRow> GoodsIssues { get; private set; } = [];
    public bool CanCreateGoodsIssue { get; private set; }
    public async Task<IActionResult> OnGetAsync()
    {
        if (!await permissions.HasPermissionAsync(User, PermissionResources.SalesOrder, PermissionActions.View))
            return Forbid();
        var document = await db.OrderDeliveries.AsNoTracking().SingleOrDefaultAsync(x => x.Id == Id);
        if (document is null) return NotFound();
        Document = document;
        Customer = await db.BusinessPartners.Where(x => x.Id == document.CustomerId)
            .Select(x => x.Code + " · " + x.Name).SingleOrDefaultAsync() ?? "";
        Lines = await (from line in db.OrderDeliveryLines.AsNoTracking()
                       join product in db.Products on line.ProductId equals product.Id
                       join source in db.SalesOrderLines on line.SalesOrderLineId equals source.Id into sources
                       from source in sources.DefaultIfEmpty()
                       join unit in db.UnitsOfMeasure on source.UnitOfMeasureId equals unit.Id into units
                       from unit in units.DefaultIfEmpty()
                       where line.OrderDeliveryId == Id
                       orderby line.LineNumber
                       select new LineRow(line.LineNumber, product.Code + " · " + product.Name,
                           source == null ? line.StandaloneUom ?? product.DefaultUom : unit == null ? product.DefaultUom : unit.Code,
                           line.Quantity, line.IssuedQuantity)).ToListAsync();
        Orders = await (from link in db.SalesOrderDeliveries
                        join order in db.SalesOrders on link.SalesOrderId equals order.Id
                        where link.OrderDeliveryId == Id
                        select new OrderRow(order.Id, order.Number)).ToListAsync();
        GoodsIssues = await (from link in db.OrderDeliveryGoodsIssues.AsNoTracking()
                             join issue in db.SalesGoodsIssues.AsNoTracking() on link.SalesGoodsIssueId equals issue.Id
                             where link.OrderDeliveryId == Id
                             orderby issue.IssueDate descending, issue.Number
                             select new GoodsIssueRow(issue.Id, issue.SalesOrderId, issue.Number)).ToListAsync();
        CanCreateGoodsIssue = (document.Status is OrderDeliveryStatuses.Ready or OrderDeliveryStatuses.PartiallyIssued) &&
            await permissions.HasPermissionAsync(User, PermissionResources.SalesOrder, PermissionActions.Edit) &&
            (Orders.Count > 0 || await permissions.HasPermissionAsync(User, PermissionResources.SalesOrder, PermissionActions.Create));
        return Page();
    }
    public sealed record LineRow(int Number, string Product, string Uom, decimal Quantity, decimal Issued);
    public sealed record OrderRow(Guid Id, string Number);
    public sealed record GoodsIssueRow(Guid Id, Guid? SalesOrderId, string Number);
}
