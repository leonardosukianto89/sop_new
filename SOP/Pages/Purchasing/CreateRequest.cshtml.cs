using SOP.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Purchasing;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;
using SOPMODEL.Entities.Sales;

namespace SOP.Pages.Purchasing;

public sealed class CreateRequestModel(
    ApplicationDbContext db,
    IPermissionChecker permissionChecker,
    IPurchasingService service) : PageModel
{
    [BindProperty] public InputModel Input { get; set; } = new();
    [BindProperty(SupportsGet = true)] public Guid? SalesOrderId { get; set; }
    public string? SourceSalesOrderNumber { get; private set; }
    public SelectList Branches { get; private set; } = default!;
    public SelectList Departments { get; private set; } = default!;
    public SelectList Warehouses { get; private set; } = default!;
    public SelectList Currencies { get; private set; } = default!;

    public async Task<IActionResult> OnGetAsync()
    {
        if (!await CanCreateAsync()) return Forbid();
        var defaults = await db.ReadTransactionDefaultsAsync(User, HttpContext.RequestAborted);
        Input.BranchId = defaults?.BranchId ?? Guid.Empty;
        Input.WarehouseId = defaults?.WarehouseId;
        Input.CurrencyId = defaults?.CurrencyId ?? Guid.Empty;
        Input.RequestDate = DateOnly.FromDateTime(defaults is null ? DateTime.UtcNow :
            SOPDB.Services.BusinessDateClock.ToCompanyLocal(DateTime.UtcNow, defaults.Timezone));
        Input.RequiredDate = Input.RequestDate.AddDays(7);
        if (SalesOrderId.HasValue)
        {
            var source = await LoadSalesOrderAsync();
            if (source?.BranchId is not { } branchId) return NotFound();
            if (Input.BranchId != branchId) Input.WarehouseId = null;
            Input.BranchId = branchId;
            Input.CurrencyId = source.CurrencyId;
            SourceSalesOrderNumber = source.Number;
        }
        await LoadOptionsAsync();
        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        if (!await CanCreateAsync()) return Forbid();
        if (SalesOrderId.HasValue)
        {
            var source = await LoadSalesOrderAsync();
            if (source?.BranchId is not { } branchId) return NotFound();
            SourceSalesOrderNumber = source.Number;
            if (Input.BranchId != branchId || Input.CurrencyId != source.CurrencyId)
                ModelState.AddModelError(string.Empty, "Cabang dan mata uang harus sesuai dengan Sales Order sumber.");
        }
        if (!ModelState.IsValid)
        {
            await LoadOptionsAsync();
            return Page();
        }

        var result = await service.CreatePurchaseRequestAsync(
            new CreatePurchaseRequestCommand(
                Input.BranchId,
                Input.DepartmentId,
                Input.WarehouseId,
                Input.CurrencyId,
                null,
                Input.RequestDate,
                Input.RequiredDate,
                "Manual",
                SourceSalesOrderNumber,
                Input.Note,
                Input.IdempotencyKey,
                SalesOrderIds: SalesOrderId is { } sourceId ? [sourceId] : null),
            User);
        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, SOP.Localization.UiText.Messages(result.Errors ?? []));
            await LoadOptionsAsync();
            return Page();
        }
        return await this.ToTransactionAsync<SOPMODEL.Entities.Purchasing.PurchaseRequest>(db, result.Id, "/Purchasing/Overview", "/Purchasing/Index", new { id = result.Id, type = "request" }, new { type = "request" });
    }

    private async Task<SalesOrder?> LoadSalesOrderAsync()
    {
        if (!await permissionChecker.HasPermissionAsync(User, PermissionResources.SalesOrder, PermissionActions.View))
            return null;
        using var scope = new RecordCommandScope(db, PermissionResources.SalesOrder, PermissionActions.View);
        return await db.SalesOrders.AsNoTracking().SingleOrDefaultAsync(order => order.Id == SalesOrderId &&
            !order.IsDeleted && (order.Status == SalesOrderStatuses.Confirmed ||
                order.Status == SalesOrderStatuses.Processing || order.Status == SalesOrderStatuses.PartiallyFulfilled),
            HttpContext.RequestAborted);
    }

    private async Task LoadOptionsAsync()
    {
        using var entry = db.BeginTransactionEntry();
        Branches = new SelectList(
            await db.Branches.AsNoTracking()
                .Where(x => x.IsActive)
                .OrderBy(x => x.Code)
                .Select(x => new { x.Id, Label = x.Code + " - " + x.Name })
                .ToListAsync(),
            "Id",
            "Label");
        Departments = new SelectList(
            await db.Departments.AsNoTracking()
                .Where(x => x.IsActive)
                .OrderBy(x => x.Code)
                .Select(x => new { x.Id, Label = x.Code + " - " + x.Name })
                .ToListAsync(),
            "Id",
            "Label");
        Warehouses = new SelectList(
            await db.Warehouses.AsNoTracking()
                .Where(x => x.IsActive)
                .OrderBy(x => x.Code)
                .Select(x => new { x.Id, Label = x.Code + " - " + x.Name })
                .ToListAsync(),
            "Id",
            "Label");
        Currencies = new SelectList(
            await db.Currencies.AsNoTracking()
                .Where(x => x.IsActive && x.IsPurchaseEnabled && !x.IsDeleted)
                .OrderBy(x => x.CurrencyCode)
                .Select(x => new { x.Id, Label = x.CurrencyCode + " - " + x.Name })
                .ToListAsync(),
            "Id",
            "Label");
    }

    private async Task<bool> CanCreateAsync() =>
        await permissionChecker.HasPermissionAsync(
            User,
            PermissionResources.Purchasing,
            PermissionActions.Create);

    public sealed class InputModel
    {
        public Guid BranchId { get; set; }
        public Guid DepartmentId { get; set; }
        public Guid? WarehouseId { get; set; }
        public Guid CurrencyId { get; set; }
        public DateOnly RequestDate { get; set; }
        public DateOnly RequiredDate { get; set; }
        public string? Note { get; set; }
        public string? IdempotencyKey { get; set; } = Guid.NewGuid().ToString("N");
    }
}
