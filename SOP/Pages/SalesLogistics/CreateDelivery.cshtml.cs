using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Core;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPMODEL.Entities.Sales;

namespace SOP.Pages.SalesLogistics;

public sealed class CreateDeliveryModel(ApplicationDbContext db, IPermissionChecker permissions,
    IDocumentFlowService flow) : PageModel
{
    [BindProperty(SupportsGet = true)] public Guid? SalesOrderId { get; set; }
    [BindProperty] public InputModel Input { get; set; } = new();
    public IReadOnlyList<SelectListItem> Customers { get; private set; } = [];
    public IReadOnlyList<SelectListItem> Branches { get; private set; } = [];
    public IReadOnlyList<SelectListItem> Products { get; private set; } = [];
    public async Task<IActionResult> OnGetAsync()
    {
        if (!await CanCreateAsync()) return Forbid();
        Input.Date = await SOPDB.Services.BusinessDateClock.CompanyTodayAsync(db);
        await LoadAsync();
        return Page();
    }
    public async Task<IActionResult> OnPostAddLineAsync()
    {
        if (!await CanCreateAsync()) return Forbid();
        if (Input.Lines.Count < 100) Input.Lines.Add(new());
        ModelState.Clear();
        await LoadAsync();
        return Page();
    }
    public async Task<IActionResult> OnPostRemoveLineAsync(int index)
    {
        if (!await CanCreateAsync()) return Forbid();
        if (index >= 0 && index < Input.Lines.Count) Input.Lines.RemoveAt(index);
        ModelState.Clear();
        await LoadAsync();
        return Page();
    }
    public Task<IActionResult> OnPostAsync() => OnPostSaveAsync();

    public async Task<IActionResult> OnPostSaveAsync()
    {
        if (!await CanCreateAsync()) return Forbid();
        if (ModelState.IsValid)
        {
            var result = await flow.CreateOrderDeliveryAsync(new(SalesOrderId is { } source ? [source] : [], Input.Date, Input.Note,
                Input.RequestId, Input.Lines.Select(x => new CreateOrderDeliveryLineCommand(
                    SalesOrderId.HasValue ? x.ProductId!.Value : Guid.Empty, x.Quantity,
                    SalesOrderId.HasValue ? null : x.ProductId)).ToArray(), Input.CustomerId, Input.BranchId), User);
            if (result.Succeeded) return RedirectToPage("Delivery", new { id = result.Id });
            foreach (var error in result.Errors ?? []) ModelState.AddModelError("", error);
        }
        await LoadAsync();
        return Page();
    }
    private async Task<bool> CanCreateAsync()
    {
        if (SalesOrderId is not { } source)
            return await permissions.HasPermissionAsync(User, PermissionResources.SalesOrder, PermissionActions.Create);
        if (!await permissions.HasPermissionAsync(User, PermissionResources.SalesOrder, PermissionActions.Edit))
            return false;
        var order = await db.SalesOrders.AsNoTracking().SingleOrDefaultAsync(item => item.Id == source && !item.IsDeleted);
        if (order is null || order.Status is not (SalesOrderStatuses.Confirmed or SalesOrderStatuses.Processing or SalesOrderStatuses.PartiallyFulfilled))
            return false;
        if (!await RecordScopeGuard.AllowsAsync(db, User, PermissionResources.SalesOrder,
                PermissionActions.Edit, order.BranchId, null, order.CreatedBy, HttpContext.RequestAborted))
            return false;
        Input.CustomerId = order.CustomerId;
        Input.BranchId = order.BranchId;
        ModelState.Remove("Input.CustomerId");
        ModelState.Remove("Input.BranchId");
        return true;
    }
    private async Task LoadAsync()
    {
        if (SalesOrderId is { } source)
        {
            Products = await db.SalesOrderLines.AsNoTracking()
                .Where(line => line.SalesOrderId == source && line.Quantity > line.CancelledQuantity)
                .OrderBy(line => line.LineNumber)
                .Select(line => new SelectListItem(line.LineNumber + " · " + line.Description, line.Id.ToString())).ToListAsync();
            return;
        }
        Customers = await db.BusinessPartners.AsNoTracking()
            .Where(x => x.IsActive && (x.PartnerType == "Customer" || x.PartnerType == "Both"))
            .OrderBy(x => x.Name).Select(x => new SelectListItem(x.Code + " · " + x.Name, x.Id.ToString())).ToListAsync();
        Branches = await db.Branches.AsNoTracking().Where(x => x.IsActive)
            .OrderBy(x => x.Name).Select(x => new SelectListItem(x.Code + " · " + x.Name, x.Id.ToString())).ToListAsync();
        Products = await db.Products.AsNoTracking().Where(x => x.IsActive && x.IsSellable)
            .OrderBy(x => x.Name).Select(x => new SelectListItem(x.Code + " · " + x.Name + " · " + x.DefaultUom, x.Id.ToString())).ToListAsync();
    }
    public sealed class InputModel
    {
        [Required(ErrorMessage = "Pilih customer.")]
        public Guid? CustomerId { get; set; }
        [Required(ErrorMessage = "Pilih cabang.")]
        public Guid? BranchId { get; set; }
        public DateOnly Date { get; set; } = DateOnly.FromDateTime(DateTime.Today);
        [MaxLength(1000)] public string? Note { get; set; }
        [Required, MaxLength(100)] public string RequestId { get; set; } = Guid.NewGuid().ToString("N");
        public List<LineInput> Lines { get; set; } = [new()];
    }
    public sealed class LineInput
    {
        [Required(ErrorMessage = "Pilih produk pada baris item.")]
        public Guid? ProductId { get; set; }
        public decimal Quantity { get; set; } = 1;
    }
}
