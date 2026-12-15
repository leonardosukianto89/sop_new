using SOP.Services;
using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;
using SOPMODEL.Entities.Inventory;
using SOPAPPLICATION.Inventory;
using SOPDB.Inventory;

namespace SOP.Pages.Inventory;

public sealed class CreateModel(
    ApplicationDbContext db,
    IPermissionChecker permissionChecker,
    TransactionNumberService numberService,
    MasterCodeService codeService,
    AuditService audit,
    IInventoryReservationService reservationService,
    IInventoryPostingService postingService,
    InventoryCountGuidanceService countGuidance) : PageModel
{
    [BindProperty] public Guid RequestId { get; set; } = Guid.NewGuid();
    [BindProperty(SupportsGet = true)] public Guid? SourceBalanceId { get; set; }
    [BindProperty(SupportsGet = true)] public Guid? UnitId { get; set; }
    public bool HasFreshStockDefaults { get; private set; }
    [BindProperty(SupportsGet = true)] public string Type { get; set; } = "transfer";
    [BindProperty(SupportsGet = true)] public string? ParentType { get; set; }
    [BindProperty(SupportsGet = true)] public Guid? ParentId { get; set; }
    [BindProperty] public InventoryInput Input { get; set; } = new();
    public string Title { get; private set; } = string.Empty;
    public string InitialStatus => Type switch
    {
        "adjustment-reason" or "reorder" => "Aktif",
        "reservation" => "Active",
        _ => InventoryTransferStatuses.Draft
    };
    public string? PreviewNumber { get; private set; }
    public IReadOnlyList<Option> Products { get; private set; } = [];
    public IReadOnlyList<Option> Warehouses { get; private set; } = [];
    public IReadOnlyList<ReasonOption> Reasons { get; private set; } = [];
    public IReadOnlyList<Option> Lots { get; private set; } = [];
    public IReadOnlyList<StockLotSerial> CountUnits { get; private set; } = [];

    public async Task<IActionResult> OnGetAsync()
    {
        if (!await CanCreateAsync()) return Forbid();
        await LoadAsync();
        var defaults = await db.ReadTransactionDefaultsAsync(User, HttpContext.RequestAborted);
        if (defaults?.WarehouseId is { } warehouseId && Warehouses.Any(x => x.Id == warehouseId))
            Input.WarehouseId = warehouseId;
        if (ParentType == "reorder" && ParentId.HasValue)
            Input.ProductId = ParentId.Value;
        if (SourceBalanceId.HasValue && Type is "stock-count" or "adjustment")
        {
            var source = (await countGuidance.SourcesAsync(User, SourceBalanceId, "CREATE", HttpContext.RequestAborted)).SingleOrDefault();
            if (source is null) return Forbid();
            Input.WarehouseId = source.WarehouseId;
            Input.Lines[0] = new() { ProductId = source.ProductId, Quantity = source.OnHand };
            Input.Method = "Cycle";Input.SourceType = "Snapshot";Input.FlagA = false;HasFreshStockDefaults = true;
        }
        if (UnitId.HasValue && Type is "stock-count" or "adjustment")
        {
            var unit = await countGuidance.UnitSourceAsync(User, UnitId.Value, HttpContext.RequestAborted);
            if (unit is null) return Forbid();
            Input.WarehouseId = unit.WarehouseId;
            Input.Lines[0] = new() { ProductId = unit.ProductId, StockLotSerialId = unit.Id, Quantity = unit.Quantity };
            Input.Method = "Cycle";Input.SourceType = "Snapshot";Input.FlagA = false;HasFreshStockDefaults = true;
        }
        await LoadCountUnitsAsync();
        Input.DocumentDate = DateOnly.FromDateTime(defaults is null ? DateTime.UtcNow :
            BusinessDateClock.ToCompanyLocal(DateTime.UtcNow, defaults.Timezone));
        PreviewNumber = await PeekNumberAsync();
        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        if (!await CanCreateAsync()) return Forbid();
        await LoadAsync();
        PreviewNumber = await PeekNumberAsync();
        await ValidateInputAsync();
        if (!ModelState.IsValid) return Page();

        if (Type == "reservation")
        {
            var result = await reservationService.CreateManualAsync(new(Input.ProductId, Input.WarehouseId,
                Input.StockLotSerialId, Input.SourceNumber, Input.RequestedQuantity, Input.ReservedQuantity, Input.ExpiresAt, RequestId), User);
            if (!result.Succeeded) { ModelState.AddModelError(string.Empty, SOP.Localization.UiText.Messages(result.Errors ?? [])); return Page(); }
            TempData["Success"] = $"Reservation {result.Number} berhasil ditambahkan.";
            return await this.ToTransactionAsync<InventoryReservation>(db, result.Id, "/Inventory/Overview", "/Inventory/Index",
                new { type = "reservation", id = result.Id }, new { type = "reservation" });
        }
        if (Type is "transfer" or "adjustment" or "stock-count")
        {
            var result = await postingService.CreateDraftAsync(new(Type, Input.WarehouseId, Input.DestinationWarehouseId,
                Input.ReasonId, Input.DocumentDate, Input.Note, Input.Method, Input.SourceType, Input.FlagA,
                ActiveLines().Select(x => new InventoryDraftLine(x.Line.ProductId, x.Line.Quantity, x.Line.UnitCost, x.Line.StockLotSerialId)).ToArray(), RequestId), User);
            if (!result.Succeeded) { ModelState.AddModelError(string.Empty, SOP.Localization.UiText.Messages(result.Errors ?? [])); return Page(); }
            TempData["Success"] = SOP.Localization.UiText.Get("{0} {1} added.", SOP.Localization.UiText.Get(Title), result.Number);
            var route = new { type = Type, id = result.Id };
            return Type switch
            {
                "transfer" => await this.ToTransactionAsync<InventoryTransfer>(db, result.Id, "/Inventory/Overview", "/Inventory/Index", route, new { type = Type }),
                "adjustment" => await this.ToTransactionAsync<InventoryAdjustment>(db, result.Id, "/Inventory/Overview", "/Inventory/Index", route, new { type = Type }),
                _ => await this.ToTransactionAsync<InventoryStockCount>(db, result.Id, "/Inventory/Overview", "/Inventory/Index", route, new { type = Type })
            };
        }

        Guid entityId;
        string entityCode;
        if (Type == "adjustment-reason")
        {
            entityCode = await codeService.NextCodeAsync("ADJUSTMENT_REASON", "AR", 3);
            var reason = new InventoryAdjustmentReason
            {
                Code = entityCode,
                Name = Input.Name.Trim(),
                AllowedType = Input.AdjustmentType,
                RequiresAttachment = Input.FlagA,
                RequiresApproval = Input.FlagB
            };
            db.InventoryAdjustmentReasons.Add(reason);
            entityId = reason.Id;
        }
        else if (Type == "reorder")
        {
            var policy = new ReorderPolicy
            {
                ProductId = Input.ProductId,
                WarehouseId = Input.WarehouseId,
                Method = Input.Method,
                MinimumQuantity = Input.MinimumQuantity,
                MaximumQuantity = Input.MaximumQuantity,
                ReorderPoint = Input.ReorderPoint,
                SafetyStock = Input.SafetyStock,
                OrderMultiple = Input.OrderMultiple,
                LeadTimeDays = Input.LeadTimeDays,
                SourceType = Input.SourceType,
                SourceWarehouseId = Input.SourceType == "TransferFromWarehouse"
                    ? Input.DestinationWarehouseId
                    : null
            };
            db.ReorderPolicies.Add(policy);
            entityId = policy.Id;
            entityCode = Products.Single(x => x.Id == Input.ProductId).Code + "/" +
                Warehouses.Single(x => x.Id == Input.WarehouseId).Code;
        }
        else throw new InvalidOperationException("Unsupported inventory create type.");

        await db.SaveChangesAsync();
        await audit.WriteAsync(
            User, "CREATE", PermissionResources.Inventory, entityId.ToString(),
            $"membuat {Title} {entityCode}.");
        TempData["Success"] = SOP.Localization.UiText.Get("{0} {1} added.", SOP.Localization.UiText.Get(Title), entityCode);
        return RedirectToPage("/Inventory/Index", new { type = Type });
    }

    private async Task LoadAsync()
    {
        Type = Normalize(Type);
        Title = Type switch
        {
            "reservation" => "Reservation", "adjustment" => "Inventory Adjustment",
            "adjustment-reason" => "Adjustment Reason", "stock-count" => "Stock Count",
            "reorder" => "Reorder Policy", _ => "Inventory Transfer"
        };
        Products = await db.Products.AsNoTracking()
            .Where(x => x.IsActive && x.IsInventoryItem).OrderBy(x => x.Code)
            .Select(x => new Option(x.Id, x.Code, x.Name, x.DefaultUom))
            .ToListAsync();
        using var entry = db.BeginTransactionEntry();
        Warehouses = await db.Warehouses.AsNoTracking()
            .Where(x => x.IsActive).OrderBy(x => x.Code)
            .Select(x => new Option(x.Id, x.Code, x.Name, string.Empty))
            .ToListAsync();
        Reasons = await db.InventoryAdjustmentReasons.AsNoTracking()
            .Where(x => x.IsActive).OrderBy(x => x.Code)
            .Select(x => new ReasonOption(x.Id, x.Code, x.Name, x.AllowedType))
            .ToListAsync();
        if (Type == "reservation")
            Lots = await (from unit in db.StockLotSerials.AsNoTracking()
                join product in db.Products.AsNoTracking() on unit.ProductId equals product.Id
                join warehouse in db.Warehouses.AsNoTracking() on unit.WarehouseId equals warehouse.Id
                where unit.Status == "Available" && unit.Quantity > 0
                orderby product.Code, warehouse.Code, unit.Number
                select new Option(unit.Id, product.Code + "/" + warehouse.Code, unit.Number, unit.TrackingType)).ToListAsync();
        await LoadCountUnitsAsync();
    }

    private async Task LoadCountUnitsAsync()
    {
        using var entry = db.BeginTransactionEntry();
        if (Type is not "stock-count" and not "adjustment" || !await countGuidance.CanReadAsync(User, HttpContext.RequestAborted)) return;
        var policy = await new FieldAccessService(db).GetPolicyAsync(User, PermissionResources.Inventory);
        var builtin = !User.HasClaim(x => x.Type == SOPAPPLICATION.Integration.IntegrationClaimTypes.ApiClientId) && db.ScopeUserIsBuiltin &&
            !await db.FieldDefinitions.AnyAsync(x => x.Resource == PermissionResources.Inventory);
        if (!builtin && (!policy.Rules.TryGetValue("lotSerial", out var field) || !field.FormVisible || field.IsReadOnly || field.IsSensitive && !field.CanViewUnmasked)) return;
        CountUnits = await db.StockLotSerials.AsNoTracking().Where(x => (Input.WarehouseId == Guid.Empty || x.WarehouseId == Input.WarehouseId) &&
            (x.TrackingType == "Lot" || x.TrackingType == "Serial") && (x.Status == "Available" || x.Status == "Blocked" || x.Status == "Missing" || x.Status == "AdjustedOut"))
            .OrderBy(x => x.Number).Take(2000).ToListAsync();
    }

    private async Task ValidateInputAsync()
    {
        if (Type == "adjustment-reason")
        {
            if (string.IsNullOrWhiteSpace(Input.Name))
                ModelState.AddModelError("Input.Name", "Nama reason wajib diisi.");
            return;
        }
        if (Products.All(x => x.Id != Input.ProductId) &&
            Type is "reservation" or "reorder")
            ModelState.AddModelError("Input.ProductId", "Product tidak valid.");
        if (Warehouses.All(x => x.Id != Input.WarehouseId))
            ModelState.AddModelError("Input.WarehouseId", "Warehouse tidak valid.");

        if (Type == "reorder")
        {
            if (await db.ReorderPolicies.AnyAsync(x =>
                    x.ProductId == Input.ProductId &&
                    x.WarehouseId == Input.WarehouseId))
                ModelState.AddModelError(string.Empty, "Reorder Policy Product–Warehouse sudah tersedia.");
            if (Input.MaximumQuantity < Input.MinimumQuantity)
                ModelState.AddModelError("Input.MaximumQuantity", "Maximum tidak boleh lebih kecil dari minimum.");
            if (Input.SourceType == "TransferFromWarehouse" &&
                (!Input.DestinationWarehouseId.HasValue ||
                 Input.DestinationWarehouseId == Input.WarehouseId))
                ModelState.AddModelError("Input.DestinationWarehouseId", "Source warehouse transfer harus berbeda.");
            return;
        }
        if (Type == "reservation")
        {
            if (Input.SourceType != "Manual")
                ModelState.AddModelError(string.Empty, "Reservasi transaksi dibuat melalui dokumen sumber. Halaman ini hanya untuk reservasi Manual.");
            if (string.IsNullOrWhiteSpace(Input.SourceNumber))
                ModelState.AddModelError("Input.SourceNumber", "Source number wajib diisi.");
            if (Input.RequestedQuantity <= 0 ||
                Input.ReservedQuantity <= 0 ||
                Input.ReservedQuantity > Input.RequestedQuantity)
                ModelState.AddModelError("Input.ReservedQuantity", "Reserved harus lebih dari 0 dan tidak melebihi requested.");
            return;
        }
        if (Type == "transfer")
        {
            if (!Input.DestinationWarehouseId.HasValue ||
                Warehouses.All(x => x.Id != Input.DestinationWarehouseId))
                ModelState.AddModelError("Input.DestinationWarehouseId", "Destination warehouse tidak valid.");
            else if (Input.DestinationWarehouseId == Input.WarehouseId)
                ModelState.AddModelError("Input.DestinationWarehouseId", "Source dan destination harus berbeda.");
        }
        if (Type == "adjustment" && Reasons.All(x => x.Id != Input.ReasonId))
            ModelState.AddModelError("Input.ReasonId", "Adjustment reason tidak valid.");

        foreach (var (line, index) in Input.Lines.Select((line, index) => (line, index)))
            if (line.ProductId == Guid.Empty && (line.Quantity != 0 || line.UnitCost != 0 || line.StockLotSerialId.HasValue))
                ModelState.AddModelError($"Input.Lines[{index}].ProductId", "Pilih product untuk baris yang diisi.");
        var activeLines = ActiveLines().ToArray();
        if (activeLines.Length == 0)
            ModelState.AddModelError(string.Empty, "Minimal satu detail product wajib diisi.");
        foreach (var entry in activeLines)
        {
            if (Products.All(x => x.Id != entry.Line.ProductId))
                ModelState.AddModelError($"Input.Lines[{entry.LineNumber - 1}].ProductId", "Product tidak valid.");
            if (entry.Line.Quantity < 0 || (Type == "transfer" && entry.Line.Quantity <= 0))
                ModelState.AddModelError($"Input.Lines[{entry.LineNumber - 1}].Quantity", "Quantity tidak valid.");
        }
    }

    private IEnumerable<(int LineNumber, LineInput Line)> ActiveLines()
        => Input.Lines.Select((line, index) => (index + 1, line))
            .Where(x => x.line.ProductId != Guid.Empty)
            .Select(x => (x.Item1, x.line));

    private async Task<decimal> CurrentQuantityAsync(Guid productId, Guid warehouseId)
        => await db.StockBalances.AsNoTracking()
            .Where(x => x.ProductId == productId && x.WarehouseId == warehouseId)
            .Select(x => (decimal?)x.OnHandQuantity).FirstOrDefaultAsync() ?? 0;

    private async Task<decimal> CurrentAvailableAsync(Guid productId, Guid warehouseId)
        => await db.StockBalances.AsNoTracking()
            .Where(x => x.ProductId == productId && x.WarehouseId == warehouseId)
            .Select(x => (decimal?)(x.OnHandQuantity - x.ReservedQuantity -
                x.QuarantineQuantity - x.BlockedQuantity))
            .FirstOrDefaultAsync() ?? 0;

    private async Task<string?> PeekNumberAsync()
    {
        if (Type is "reorder") return null;
        if (Type == "adjustment-reason")
            return await codeService.PeekCodeAsync("ADJUSTMENT_REASON", "AR", 3);
        var definition = Type switch
        {
            "reservation" => ("INVENTORY_RESERVATION", "RSV"),
            "adjustment" => ("INVENTORY_ADJUSTMENT", "ADJ"),
            "stock-count" => ("STOCK_COUNT", "SC"),
            _ => ("INVENTORY_TRANSFER", "TR")
        };
        return await numberService.PeekAsync(definition.Item1, definition.Item2, 5);
    }

    private Task<bool> CanCreateAsync()
        => permissionChecker.HasPermissionAsync(
            User, PermissionResources.Inventory, PermissionActions.Create);

    private static string Normalize(string? type) => type?.Trim().ToLowerInvariant() switch
    {
        "reservation" => "reservation", "adjustment" => "adjustment",
        "adjustment-reason" => "adjustment-reason", "stock-count" => "stock-count",
        "reorder" => "reorder", _ => "transfer"
    };

    private static string? Clean(string? value)
        => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    public sealed class InventoryInput
    {
        public Guid ProductId { get; set; }
        public Guid? StockLotSerialId { get; set; }
        public Guid WarehouseId { get; set; }
        public Guid? DestinationWarehouseId { get; set; }
        public Guid ReasonId { get; set; }
        public DateOnly DocumentDate { get; set; } = DateOnly.FromDateTime(DateTime.UtcNow);
        [MaxLength(200)] public string Name { get; set; } = string.Empty;
        [MaxLength(30)] public string AdjustmentType { get; set; } = "Increase";
        [MaxLength(30)] public string Method { get; set; } = "MinMax";
        [MaxLength(30)] public string SourceType { get; set; } = "Manual";
        [MaxLength(50)] public string SourceNumber { get; set; } = string.Empty;
        [MaxLength(1000)] public string? Note { get; set; }
        public DateTime? ExpiresAt { get; set; }
        public decimal RequestedQuantity { get; set; }
        public decimal ReservedQuantity { get; set; }
        public decimal MinimumQuantity { get; set; }
        public decimal MaximumQuantity { get; set; }
        public decimal ReorderPoint { get; set; }
        public decimal SafetyStock { get; set; }
        public decimal OrderMultiple { get; set; } = 1;
        public int LeadTimeDays { get; set; }
        public bool FlagA { get; set; } = true;
        public bool FlagB { get; set; } = true;
        public List<LineInput> Lines { get; set; } = [new(), new(), new()];
    }

    public sealed class LineInput
    {
        public Guid ProductId { get; set; }
        public decimal Quantity { get; set; }
        public decimal UnitCost { get; set; }
        public Guid? StockLotSerialId { get; set; }
    }

    public sealed record Option(Guid Id, string Code, string Name, string Uom);
    public sealed record ReasonOption(Guid Id, string Code, string Name, string AllowedType);
}
