using SOP.Services;
using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Purchasing;
using SOPDB.Persistence;
using SOPDB.Security;

namespace SOP.Pages.Purchasing;

[Authorize]
public sealed class DirectOrderModel(ApplicationDbContext db, IPermissionChecker permissions, IPurchasingService service) : PageModel
{
    [BindProperty] public InputModel Input { get; set; } = new();
    public SelectList Branches { get; private set; } = default!;
    public SelectList Departments { get; private set; } = default!;
    public SelectList Warehouses { get; private set; } = default!;
    public SelectList Currencies { get; private set; } = default!;
    public SelectList Suppliers { get; private set; } = default!;
    public SelectList PaymentTerms { get; private set; } = default!;

    public async Task<IActionResult> OnGetAsync()
    {
        if (!await CanCreateAsync()) return Forbid();
        var defaults = await db.ReadTransactionDefaultsAsync(User, HttpContext.RequestAborted);
        Input.OrderDate = DateOnly.FromDateTime(defaults is null ? DateTime.UtcNow :
            SOPDB.Services.BusinessDateClock.ToCompanyLocal(DateTime.UtcNow, defaults.Timezone));
        Input.RequiredDate = Input.OrderDate.AddDays(7);
        Input.BranchId = defaults?.BranchId ?? Guid.Empty;
        Input.CurrencyId = defaults?.CurrencyId ?? Guid.Empty;
        Input.WarehouseId = defaults?.WarehouseId;
        await LoadOptionsAsync();
        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        if (!await CanCreateAsync()) return Forbid();
        if (ModelState.IsValid)
        {
            var result = await service.CreateDirectPurchaseOrderAsync(new(
                Input.SupplierId, Input.BranchId, Input.DepartmentId, Input.WarehouseId,
                Input.CurrencyId, Input.PaymentTermId, Input.OrderDate, Input.RequiredDate,
                Input.ExchangeRate, Input.FreightAmount, Input.Note, Input.IdempotencyKey,
                Array.Empty<DirectPurchaseOrderLineCommand>()), User, HttpContext.RequestAborted);
            if (result.Succeeded) return await this.ToTransactionAsync<SOPMODEL.Entities.Purchasing.PurchaseOrder>(db, result.Id, "/Purchasing/Overview", "/Purchasing/Index", new { id = result.Id, type = "order" }, new { type = "order" });
            ModelState.AddModelError("", SOP.Localization.UiText.Messages(result.Errors ?? []));
        }
        await LoadOptionsAsync();
        return Page();
    }

    private Task<bool> CanCreateAsync() => permissions.HasPermissionAsync(User, PermissionResources.Purchasing, PermissionActions.Create);

    private async Task LoadOptionsAsync()
    {
        using var entry = db.BeginTransactionEntry();
        Branches = new(await db.Branches.AsNoTracking().Where(x => x.IsActive).OrderBy(x => x.Code)
            .Select(x => new { x.Id, Label = x.Code + " · " + x.Name }).Take(100).ToListAsync(), "Id", "Label");
        Departments = new(await db.Departments.AsNoTracking().Where(x => x.IsActive).OrderBy(x => x.Code)
            .Select(x => new { x.Id, Label = x.Code + " · " + x.Name }).Take(100).ToListAsync(), "Id", "Label");
        Warehouses = new(await db.Warehouses.AsNoTracking().Where(x => x.IsActive).OrderBy(x => x.Code)
            .Select(x => new { x.Id, x.BranchId, Label = x.Code + " · " + x.Name }).Take(100).ToListAsync(), "Id", "Label");
        Currencies = new(await db.Currencies.AsNoTracking().Where(x => x.IsActive && !x.IsDeleted && x.IsPurchaseEnabled)
            .OrderBy(x => x.CurrencyCode).Select(x => new { x.Id, Label = x.CurrencyCode + " · " + x.Name }).Take(100).ToListAsync(), "Id", "Label");
        Suppliers = new(await db.BusinessPartners.AsNoTracking().Where(x => x.Id == Input.SupplierId && x.IsActive &&
            (x.PartnerType == "Supplier" || x.PartnerType == "Both")).Select(x => new { x.Id, Label = x.Code + " · " + x.Name }).ToListAsync(), "Id", "Label");
        PaymentTerms = new(await db.PaymentTerms.AsNoTracking().Where(x => x.Id == Input.PaymentTermId && x.IsActive &&
            !x.IsDeleted && (x.AppliesTo == "Purchase" || x.AppliesTo == "Both"))
            .Select(x => new { x.Id, Label = x.Code + " · " + x.Name }).ToListAsync(), "Id", "Label");

    }

    public sealed class InputModel
    {
        public Guid SupplierId { get; set; }
        public Guid BranchId { get; set; }
        public Guid DepartmentId { get; set; }
        public Guid? WarehouseId { get; set; }
        public Guid CurrencyId { get; set; }
        public Guid? PaymentTermId { get; set; }
        public DateOnly OrderDate { get; set; } = DateOnly.FromDateTime(DateTime.Today);
        public DateOnly RequiredDate { get; set; } = DateOnly.FromDateTime(DateTime.Today.AddDays(7));
        public decimal ExchangeRate { get; set; } = 1;
        public decimal FreightAmount { get; set; }
        [MaxLength(1000)] public string? Note { get; set; }
        [Required, MaxLength(120)] public string IdempotencyKey { get; set; } = "direct-po:" + Guid.NewGuid().ToString("N");
    }
}
