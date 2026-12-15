using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using SOPDB.Persistence;
using SOPDB.Security;

namespace SOP.Pages.SalesLogistics;

public sealed class IndexModel(ApplicationDbContext db, IPermissionChecker permissions) : PageModel
{
    [BindProperty(SupportsGet = true)] public string Kind { get; set; } = "delivery";
    public string Title => Kind == "delivery" ? "Delivery Order" : "Goods Issue";
    public IReadOnlyList<Row> Rows { get; private set; } = [];
    public bool CanCreate { get; private set; }
    public async Task<IActionResult> OnGetAsync()
    {
        if (Kind is not ("delivery" or "issue")) return NotFound();
        if (!await permissions.HasPermissionAsync(User, PermissionResources.SalesOrder, PermissionActions.View))
            return Forbid();
        CanCreate = await permissions.HasPermissionAsync(User, PermissionResources.SalesOrder, PermissionActions.Create);
        Rows = Kind == "delivery"
            ? await (from delivery in db.OrderDeliveries.AsNoTracking()
                     join link in db.SalesOrderDeliveries on delivery.Id equals link.OrderDeliveryId into links
                     from link in links.DefaultIfEmpty()
                     join order in db.SalesOrders on link.SalesOrderId equals order.Id into orders
                     from order in orders.DefaultIfEmpty()
                     join customer in db.BusinessPartners on delivery.CustomerId equals customer.Id
                     orderby delivery.DeliveryDate descending, delivery.Number
                     select new Row(delivery.Id, delivery.Number, delivery.Status, customer.Name,
                         order == null ? null : (Guid?)order.Id, order == null ? "" : order.Number)).ToListAsync()
            : await (from issue in db.SalesGoodsIssues.AsNoTracking()
                     join order0 in db.SalesOrders on issue.SalesOrderId equals order0.Id into sourceOrders
                     from order in sourceOrders.DefaultIfEmpty()
                     join customer in db.BusinessPartners on issue.CustomerId equals customer.Id
                     orderby issue.IssueDate descending, issue.Number
                     select new Row(issue.Id, issue.Number, issue.Status, customer.Name,
                         order == null ? null : (Guid?)order.Id, order == null ? "" : order.Number)).ToListAsync();
        return Page();
    }
    public sealed record Row(Guid Id, string Number, string Status, string Customer, Guid? SalesOrderId, string SalesOrder);
}
