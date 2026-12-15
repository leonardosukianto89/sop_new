using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Inventory;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;
using SOPDB.Inventory;
using SOPMODEL.Entities.Inventory;

namespace SOP.Pages.Inventory;

public sealed class OverviewModel(
    ApplicationDbContext db,
    IPermissionChecker permissionChecker,
    IInventoryPostingService inventoryPostingService,
    UiPreferenceService preferences,
    IInventoryReservationService reservationService,
    InventoryCountGuidanceService countGuidance) : PageModel
{
    [BindProperty] public Guid ReservationRequestId { get; set; } = Guid.NewGuid();
    [BindProperty] public decimal? ReleaseQuantity { get; set; }
    [BindProperty] public string ReleaseReason { get; set; } = "";
    [BindProperty] public DateTime? ReservationExpiresAt { get; set; }
    public bool CanReleaseReservation { get; private set; }
    [BindProperty] public long BaseVersion { get; set; }
    [BindProperty] public InventoryEditInput Edit { get; set; } = new();
    [BindProperty(SupportsGet = true)] public string Type { get; set; } = "stock";
    public Guid Id { get; private set; }
    public string TypeLabel { get; private set; } = string.Empty;
    public string Code { get; private set; } = string.Empty;
    public string Title { get; private set; } = string.Empty;
    public string Status { get; private set; } = "Aktif";
    public int PageSize { get; private set; }
    public bool CanAddLine { get; private set; }
    public bool CanSubmitAdjustment { get; private set; }
    public bool CanApproveAdjustment { get; private set; }
    public bool CanPostAdjustment { get; private set; }
    public bool CanShipTransfer { get; private set; }
    public bool CanReceiveTransfer { get; private set; }
    public bool TransferNeedsReconciliation { get; private set; }
    public bool TransferUsesTrackedItems { get; private set; }
    public Guid? TransferUnitId { get; private set; }
    public bool CanPostStockCount { get; private set; }
    public InventoryCountIssues? CountIssues { get; private set; }
    public bool CanRecountStockCount { get; private set; }
    public bool CanEditRecord { get; private set; }
    public bool CanEdit { get; private set; }
    public string RealtimeResource => Type switch
    {
        "transfer" => RealtimeExtendedMutationService.InventoryTransferResource,
        "adjustment" => RealtimeExtendedMutationService.InventoryAdjustmentResource,
        "stock-count" => RealtimeExtendedMutationService.InventoryStockCountResource,
        "adjustment-reason" => RealtimeExtendedMutationService.InventoryAdjustmentReasonResource,
        "reorder" => RealtimeExtendedMutationService.InventoryReorderResource,
        _ => string.Empty
    };
    public IReadOnlyList<EditOption> EditProducts { get; private set; } = [];
    public IReadOnlyList<EditOption> EditWarehouses { get; private set; } = [];
    public IReadOnlyList<EditOption> EditReasons { get; private set; } = [];
    public IReadOnlyList<Field> Fields { get; private set; } = [];
    public IReadOnlyList<Relation> Relations { get; private set; } = [];
    [BindProperty] public List<StockCountRecountLineInput> RecountLines { get; set; } = [];
    [BindProperty] public Guid TransferReceiptRequestId { get; set; } = Guid.NewGuid();
    [BindProperty] public List<TransferReceiptLineInput> TransferReceiptLines { get; set; } = [];
    private bool CanOpenProduct { get; set; }
    private bool CanOpenWarehouse { get; set; }

    public async Task<IActionResult> OnGetAsync(Guid id)
    {
        if (!await permissionChecker.HasPermissionAsync(
                User, PermissionResources.Inventory, PermissionActions.View))
        {
            return Forbid();
        }
        Id = id;
        Type = Normalize(Type);
        PageSize = await preferences.GetListPageSizeAsync();
        CanEdit = await permissionChecker.HasPermissionAsync(
            User, PermissionResources.Inventory, PermissionActions.Edit);
        CanOpenProduct = await permissionChecker.HasPermissionAsync(
            User, PermissionResources.Product, PermissionActions.View);
        CanOpenWarehouse = await permissionChecker.HasPermissionAsync(
            User, PermissionResources.Warehouse, PermissionActions.View);
        var found = Type switch
        {
            "lot-serial" => await LoadLotSerialAsync(id),
            "ledger" => await LoadLedgerAsync(id),
            "reservation" => await LoadReservationAsync(id),
            "transfer" => await LoadTransferAsync(id),
            "adjustment" => await LoadAdjustmentAsync(id),
            "adjustment-reason" => await LoadReasonAsync(id),
            "stock-count" => await LoadStockCountAsync(id),
            "reorder" => await LoadReorderAsync(id),
            _ => await LoadStockAsync(id)
        };
        if (!found) return NotFound();
        if (Type is "stock-count" or "adjustment")
        {
            CountIssues = await countGuidance.IssuesAsync(User, Type, id, HttpContext.RequestAborted);
            if (CountIssues?.BlocksPosting == true) { CanPostStockCount = false;CanPostAdjustment = false;CanSubmitAdjustment = false; }
        }
        if (CanEditRecord) await LoadEditOptionsAsync();
        return Page();
    }

    public async Task<IActionResult> OnPostEditAsync(Guid id)
    {
        var result = await inventoryPostingService.UpdateRecordAsync(
            new UpdateInventoryRecordCommand(
                Normalize(Type), id, BaseVersion, Edit.ProductId,
                Edit.WarehouseId, Edit.DestinationWarehouseId, Edit.ReasonId,
                Edit.DocumentDate, Edit.Name, Edit.Method, Edit.SourceType,
                Edit.Note, Edit.MinimumQuantity, Edit.MaximumQuantity,
                Edit.ReorderPoint, Edit.SafetyStock, Edit.OrderMultiple,
                Edit.LeadTimeDays, Edit.FlagA, Edit.FlagB),
            User);
        return HandleMutation(result, id);
    }

    public async Task<IActionResult> OnPostEditReservationAsync(Guid id)
    {
        Type = "reservation";
        if (ModelState.GetFieldValidationState(nameof(ReservationExpiresAt)) == Microsoft.AspNetCore.Mvc.ModelBinding.ModelValidationState.Invalid)
        {
            TempData["Error"] = "Masa berlaku reservasi tidak valid.";
            return RedirectToPage(new { id, type = Type });
        }
        var result = await reservationService.UpdateExpiryAsync(id, BaseVersion, ReservationExpiresAt, User);
        return HandleMutation(result, id);
    }

    public async Task<IActionResult> OnPostReleaseReservationAsync(Guid id)
    {
        Type = "reservation";
        var result = await reservationService.ReleaseAsync(new(id, BaseVersion, ReleaseQuantity, ReleaseReason, ReservationRequestId), User);
        return HandleMutation(result, id);
    }

    public async Task<IActionResult> OnPostSubmitAdjustmentAsync(Guid id)
    {
        var result = await inventoryPostingService.SubmitAdjustmentAsync(
            id,
            BaseVersion,
            User);
        return HandleMutation(result, id);
    }

    public async Task<IActionResult> OnPostApproveAdjustmentAsync(Guid id)
    {
        var result = await inventoryPostingService.ApproveAdjustmentAsync(
            id,
            BaseVersion,
            User);
        return HandleMutation(result, id);
    }

    public async Task<IActionResult> OnPostPostAdjustmentAsync(Guid id)
    {
        var result = await inventoryPostingService.PostAdjustmentAsync(
            id,
            BaseVersion,
            User);
        return HandleMutation(result, id);
    }

    public async Task<IActionResult> OnPostShipTransferAsync(Guid id)
    {
        var result = await inventoryPostingService.ShipTransferAsync(
            id,
            BaseVersion,
            User);
        return HandleMutation(result, id);
    }

    public async Task<IActionResult> OnPostReceiveTransferAsync(Guid id)
    {
        if (ModelState.Any(entry => (entry.Key == nameof(BaseVersion) || entry.Key == nameof(TransferReceiptRequestId) ||
            entry.Key.StartsWith(nameof(TransferReceiptLines) + "[", StringComparison.Ordinal)) && entry.Value?.Errors.Count > 0))
            return HandleMutation(InventoryPostingResult.Failure("Quantity penerimaan tidak valid."), id);
        var result = await inventoryPostingService.ReceiveTransferAsync(
            new ReceiveInventoryTransferCommand(id, BaseVersion,
                TransferReceiptLines.Select(x => new ReceiveTransferLineCommand(x.TransferLineId, x.Quantity)).ToArray(), TransferReceiptRequestId),
            User);
        return HandleMutation(result, id);
    }

    public async Task<IActionResult> OnPostPostStockCountAsync(Guid id)
    {
        var result = await inventoryPostingService.PostStockCountAsync(
            id,
            BaseVersion,
            User);
        return HandleMutation(result, id);
    }

    public async Task<IActionResult> OnPostRecountStockCountAsync(Guid id)
    {
        var result = await inventoryPostingService.RecountStockCountAsync(
            id,
            BaseVersion,
            RecountLines
                .Select(x => new RecountStockCountLineCommand(
                    x.StockCountLineId,
                    x.CountedQuantity))
                .ToArray(),
            User);
        return HandleMutation(result, id);
    }

    private IActionResult HandleMutation(InventoryPostingResult result, Guid id)
    {
        var normalizedType = Normalize(Type);
        if (!result.Succeeded)
        {
            TempData["Error"] = SOP.Localization.UiText.Messages(result.Errors ?? []);
            return RedirectToPage(
                "/Inventory/Overview",
                new { id, type = normalizedType });
        }

        TempData["Success"] =
            SOP.Localization.UiText.Get("{0} {1} processed.", SOP.Localization.UiText.Get(PostingLabel(normalizedType)), result.Number);
        return RedirectToPage(
            "/Inventory/Overview",
            new { id = result.Id ?? id, type = normalizedType });
    }

    private async Task<bool> LoadStockAsync(Guid id)
    {
        var item = await (
            from balance in db.StockBalances.AsNoTracking()
            join product in db.Products.AsNoTracking() on balance.ProductId equals product.Id
            join warehouse in db.Warehouses.AsNoTracking() on balance.WarehouseId equals warehouse.Id
            where balance.Id == id
            select new { Balance = balance, Product = product, Warehouse = warehouse })
            .SingleOrDefaultAsync();
        if (item is null) return false;
        TypeLabel = "Stock Balance"; Code = item.Product.Code + "/" + item.Warehouse.Code;
        Title = item.Product.Name + " · " + item.Warehouse.Name;
        var available = item.Balance.OnHandQuantity - item.Balance.ReservedQuantity -
            item.Balance.QuarantineQuantity - item.Balance.BlockedQuantity;
        Fields =
        [
            RF("Product", item.Product.Code + " · " + item.Product.Name,
                "/MasterData/Overview", "product", item.Product.Id),
            RF("Warehouse", item.Warehouse.Code + " · " + item.Warehouse.Name,
                "/MasterData/Overview", "warehouse", item.Warehouse.Id),
            F("Shelf", item.Balance.Shelf ?? "-"),
            F("On Hand", item.Balance.OnHandQuantity),
            F("Reserved", item.Balance.ReservedQuantity),
            F("Available", available), F("In Transit", item.Balance.InTransitQuantity),
            F("Quarantine", item.Balance.QuarantineQuantity),
            F("Blocked", item.Balance.BlockedQuantity),
            F("Diperbarui", item.Balance.UpdatedAt.ToLocalTime().ToString("dd/MM/yyyy HH:mm"))
        ];
        var lots = await db.StockLotSerials.AsNoTracking()
            .Where(x => x.ProductId == item.Product.Id &&
                        x.WarehouseId == item.Warehouse.Id)
            .OrderBy(x => x.Number)
            .Select(x => new Row(
                x.Id, x.Number, x.TrackingType, x.Status,
                x.Quantity.ToString("0.######"), "/Inventory/Overview", "lot-serial",
                null, null, null))
            .ToListAsync();
        var reservations = await db.InventoryReservations.AsNoTracking()
            .Where(x => x.ProductId == item.Product.Id &&
                        x.WarehouseId == item.Warehouse.Id)
            .OrderBy(x => x.Number)
            .Select(x => new Row(
                x.Id, x.Number, x.SourceNumber, x.Status,
                x.ReservedQuantity + "/" + x.RequestedQuantity,
                "/Inventory/Overview", "reservation", null, null, null))
            .ToListAsync();
        Relations =
        [
            new("lot-serial", "Lot/Serial", lots),
            new("reservation", "Reservation", reservations)
        ];
        return true;
    }

    private async Task<bool> LoadLotSerialAsync(Guid id)
    {
        var item = await (
            from lot in db.StockLotSerials.AsNoTracking()
            join product in db.Products.AsNoTracking() on lot.ProductId equals product.Id
            join warehouse in db.Warehouses.AsNoTracking() on lot.WarehouseId equals warehouse.Id
            where lot.Id == id
            select new { Lot = lot, Product = product, Warehouse = warehouse })
            .SingleOrDefaultAsync();
        if (item is null) return false;
        TypeLabel = "Lot & Serial"; Code = item.Lot.Number;
        Title = item.Product.Code + " · " + item.Product.Name; Status = item.Lot.Status;
        Fields =
        [
            RF("Product", item.Product.Code + " · " + item.Product.Name,
                "/MasterData/Overview", "product", item.Product.Id),
            RF("Warehouse", item.Warehouse.Code + " · " + item.Warehouse.Name,
                "/MasterData/Overview", "warehouse", item.Warehouse.Id),
            F("Tracking", item.Lot.TrackingType), F("Quantity", item.Lot.Quantity),
            F("Manufacture Date", item.Lot.ManufactureDate?.ToString("dd/MM/yyyy")),
            F("Expiry Date", item.Lot.ExpiryDate?.ToString("dd/MM/yyyy"))
        ];
        var identifiers = await db.StockSerialIdentifiers.AsNoTracking()
            .Where(x => x.StockLotSerialId == id)
            .OrderByDescending(x => x.IsPrimary).ThenBy(x => x.IdentifierType)
            .Select(x => new Row(
                x.Id, x.Value, x.IdentifierType,
                x.SlotNo.HasValue ? "Slot " + x.SlotNo : "-",
                x.IsPrimary ? "Primary" : "Alternatif", null, null,
                null, null, null))
            .ToListAsync();
        var movements = await db.StockLedgerEntries.AsNoTracking()
            .Where(x => x.StockLotSerialId == id)
            .OrderByDescending(x => x.PostedAt)
            .Select(x => new Row(
                x.Id, x.SourceNumber, x.MovementType, x.Status,
                x.Quantity + " · " + x.PostedAt, "/Inventory/Overview", "ledger",
                null, null, null))
            .ToListAsync();
        Relations =
        [
            new("identifier", "Serial/IMEI Identifier", identifiers),
            new("movement", "Movement History", movements)
        ];
        return true;
    }

    private async Task<bool> LoadLedgerAsync(Guid id)
    {
        var item = await (
            from entry in db.StockLedgerEntries.AsNoTracking()
            join product in db.Products.AsNoTracking() on entry.ProductId equals product.Id
            join warehouse in db.Warehouses.AsNoTracking() on entry.WarehouseId equals warehouse.Id
            where entry.Id == id
            select new { Entry = entry, Product = product, Warehouse = warehouse })
            .SingleOrDefaultAsync();
        if (item is null) return false;
        TypeLabel = "Stock Ledger"; Code = item.Entry.SourceNumber;
        Title = item.Entry.MovementType + " · " + item.Product.Name; Status = item.Entry.Status;
        var fields = new List<Field>
        {
            RF("Product", item.Product.Code + " · " + item.Product.Name,
                "/MasterData/Overview", "product", item.Product.Id),
            RF("Warehouse", item.Warehouse.Code + " · " + item.Warehouse.Name,
                "/MasterData/Overview", "warehouse", item.Warehouse.Id),
            F("Shelf", item.Entry.Shelf ?? "-"),
            F("Source Type", item.Entry.SourceType), F("Quantity", item.Entry.Quantity),
            F("Unit Cost", item.Entry.UnitCost.ToString("N2")),
            F("Posted At", item.Entry.PostedAt.ToLocalTime().ToString("dd/MM/yyyy HH:mm")),
            F("Idempotency Key", item.Entry.IdempotencyKey)
        };
        if (item.Entry.StockLotSerialId is Guid lotId)
        {
            var lotNumber = await db.StockLotSerials.AsNoTracking()
                .Where(x => x.Id == lotId)
                .Select(x => x.Number)
                .SingleOrDefaultAsync();
            if (lotNumber is not null)
            {
                fields.Insert(2, RF("Lot/Serial", lotNumber,
                    "/Inventory/Overview", "lot-serial", lotId));
            }
        }
        Fields = fields;
        return true;
    }

    private async Task<bool> LoadReservationAsync(Guid id)
    {
        var item = await (
            from reservation in db.InventoryReservations.AsNoTracking()
            join product in db.Products.AsNoTracking() on reservation.ProductId equals product.Id
            join warehouse in db.Warehouses.AsNoTracking() on reservation.WarehouseId equals warehouse.Id
            where reservation.Id == id
            select new { Reservation = reservation, Product = product, Warehouse = warehouse })
            .SingleOrDefaultAsync();
        if (item is null) return false;
        TypeLabel = "Reservation"; Code = item.Reservation.Number;
        BaseVersion = item.Reservation.Version;
        ReleaseQuantity = item.Reservation.ReservedQuantity - item.Reservation.ConsumedQuantity - item.Reservation.ReleasedQuantity;
        CanReleaseReservation = CanEdit && item.Reservation.SourceType == "Manual" &&
            InventoryReservationStatuses.Open.Contains(item.Reservation.Status) && ReleaseQuantity > 0 &&
            await RecordScopeGuard.AllowsAsync(db, User, PermissionResources.Inventory, PermissionActions.Edit, item.Warehouse.BranchId, item.Warehouse.Id);
        if (item.Reservation.ExpiresAt is { } expiry)
            ReservationExpiresAt = BusinessDateClock.ToCompanyLocal(expiry, await BusinessDateClock.CompanyTimezoneAsync(db));
        Title = item.Product.Code + " · " + item.Product.Name; Status = item.Reservation.Status;
        var fields = new List<Field>
        {
            RF("Product", item.Product.Code + " · " + item.Product.Name,
                "/MasterData/Overview", "product", item.Product.Id),
            RF("Warehouse", item.Warehouse.Code + " · " + item.Warehouse.Name,
                "/MasterData/Overview", "warehouse", item.Warehouse.Id),
            F("Source", item.Reservation.SourceType + " · " + item.Reservation.SourceNumber),
            F("Requested", item.Reservation.RequestedQuantity),
            F("Reserved", item.Reservation.ReservedQuantity),
            F("Consumed", item.Reservation.ConsumedQuantity),
            F("Released", item.Reservation.ReleasedQuantity),
            F("Remaining", ReleaseQuantity), F("Version", item.Reservation.Version),
            F("Expires At", SOP.Services.CompanyTimeDisplay.Format(item.Reservation.ExpiresAt,
                await BusinessDateClock.CompanyTimezoneAsync(db), "dd/MM/yyyy HH:mm"))
        };
        if (item.Reservation.StockLotSerialId is Guid lotId)
        {
            var lotNumber = await db.StockLotSerials.AsNoTracking()
                .Where(x => x.Id == lotId)
                .Select(x => x.Number)
                .SingleOrDefaultAsync();
            if (lotNumber is not null)
            {
                fields.Insert(2, RF("Lot/Serial", lotNumber,
                    "/Inventory/Overview", "lot-serial", lotId));
            }
        }
        Fields = fields;
        return true;
    }

    private async Task<bool> LoadTransferAsync(Guid id)
    {
        var item = await (
            from transfer in db.InventoryTransfers.AsNoTracking()
            join source in db.Warehouses.AsNoTracking() on transfer.SourceWarehouseId equals source.Id
            join destination in db.Warehouses.AsNoTracking() on transfer.DestinationWarehouseId equals destination.Id
            where transfer.Id == id
            select new { Transfer = transfer, Source = source, Destination = destination })
            .SingleOrDefaultAsync();
        if (item is null) return false;
        TypeLabel = "Inventory Transfer"; Code = item.Transfer.Number;
        BaseVersion = item.Transfer.Version;
        Title = item.Source.Code + " → " + item.Destination.Code; Status = item.Transfer.Status;
        Fields =
        [
            RF("Source Warehouse", item.Source.Code + " · " + item.Source.Name,
                "/MasterData/Overview", "warehouse", item.Source.Id),
            RF("Destination Warehouse", item.Destination.Code + " · " + item.Destination.Name,
                "/MasterData/Overview", "warehouse", item.Destination.Id),
            F("Transfer Date", item.Transfer.TransferDate.ToString("dd/MM/yyyy")),
            F("Catatan", item.Transfer.Note),
            F("Version", item.Transfer.Version)
        ];
        var lines = await (
            from line in db.InventoryTransferLines.AsNoTracking()
            join product in db.Products.AsNoTracking() on line.ProductId equals product.Id
            where line.InventoryTransferId == id
            orderby line.LineNumber
            select new Row(
                line.Id, line.LineNumber.ToString(), product.Code + " · " + product.Name,
                line.Uom, $"Req {line.RequestedQuantity} · Ship {line.ShippedQuantity} · Receive {line.ReceivedQuantity}",
                null, null, CanOpenProduct ? "/MasterData/Overview" : null,
                CanOpenProduct ? "product" : null,
                CanOpenProduct ? product.Id : null)).ToListAsync();
        Relations = [new("item", "Item Detail", lines)];
        CanAddLine = item.Transfer.Status == "Draft" &&
            await permissionChecker.HasPermissionAsync(
                User, PermissionResources.Inventory, PermissionActions.Edit);
        CanEditRecord = CanAddLine;
        Edit = new InventoryEditInput
        {
            WarehouseId = item.Transfer.SourceWarehouseId,
            DestinationWarehouseId = item.Transfer.DestinationWarehouseId,
            DocumentDate = item.Transfer.TransferDate,
            Note = item.Transfer.Note
        };
        CanShipTransfer = item.Transfer.Status == InventoryTransferStatuses.Draft &&
            await permissionChecker.HasPermissionAsync(
                User, PermissionResources.Inventory, PermissionActions.Post);
        CanReceiveTransfer = item.Transfer.Status is InventoryTransferStatuses.InTransit or InventoryTransferStatuses.PartiallyReceived &&
            await permissionChecker.HasPermissionAsync(
                User, PermissionResources.Inventory, PermissionActions.Post);
        using (var transferScope = new RecordCommandScope(db, PermissionResources.Inventory, PermissionActions.View))
        {
            var demand = await db.InventoryTransferLines.AsNoTracking().Where(x => x.InventoryTransferId == id)
                .Select(x => new { x.Id, x.ProductId, x.ShippedQuantity }).ToListAsync();
            var productIds = demand.Select(x => x.ProductId).ToArray();
            var tracked = await db.Products.IgnoreQueryFilters().AsNoTracking().Where(x => productIds.Contains(x.Id) && (x.TrackingType == "Serial" || x.TrackingType == "Lot"))
                .Select(x => x.Id).ToArrayAsync();
            TransferUsesTrackedItems = tracked.Length > 0;
            var posted = await db.StockLedgerEntries.AsNoTracking().Where(x => x.SourceType == "InventoryTransfer" && x.SourceNumber == item.Transfer.Number &&
                x.WarehouseId == item.Transfer.SourceWarehouseId && x.Status == "Posted" && x.MovementType == "TransferShip").ToListAsync();
            TransferNeedsReconciliation = item.Transfer.Status != "Draft" && item.Transfer.Status != "Cancelled" &&
                (demand.Count == 0 || demand.Any(line => !posted.Any(m => m.IdempotencyKey == $"inventory-transfer:ship:{id:N}:{line.Id:N}" &&
                    m.ProductId == line.ProductId && m.Quantity == -line.ShippedQuantity && m.Quantity < 0)));
            var inventoryPolicy = await new FieldAccessService(db).GetPolicyAsync(User, PermissionResources.Inventory);
            var fallback = !User.HasClaim(x => x.Type == SOPAPPLICATION.Integration.IntegrationClaimTypes.ApiClientId) && db.ScopeUserIsBuiltin &&
                !await db.FieldDefinitions.AnyAsync(x => x.Resource == PermissionResources.Inventory);
            if (TransferUsesTrackedItems && (fallback || inventoryPolicy.Rules.TryGetValue("lotSerial", out var rule) && rule.FormVisible && (!rule.IsSensitive || rule.CanViewUnmasked)))
                TransferUnitId = await db.StockLotSerials.AsNoTracking().Where(x => tracked.Contains(x.ProductId) && x.WarehouseId == item.Transfer.SourceWarehouseId &&
                    x.TrackingType == "Serial" && x.Quantity == 1 && x.Status == "Available" &&
                    db.InventoryCostLayers.Any(l => l.StockLotSerialId == x.Id && l.WarehouseId == x.WarehouseId && l.RemainingQuantity >= 1))
                    .OrderBy(x => x.Number).Select(x => (Guid?)x.Id).FirstOrDefaultAsync();
        }
        if (TransferUsesTrackedItems) CanShipTransfer = false;
        if (TransferNeedsReconciliation || TransferUsesTrackedItems) CanReceiveTransfer = false;
        if (CanReceiveTransfer)
        {
            var policy = await new FieldAccessService(db).GetPolicyAsync(User, PermissionResources.Inventory);
            var builtinFallback = !User.HasClaim(x => x.Type == SOPAPPLICATION.Integration.IntegrationClaimTypes.ApiClientId) &&
                db.ScopeUserIsBuiltin && !await db.FieldDefinitions.AnyAsync(x => x.Resource == PermissionResources.Inventory);
            CanReceiveTransfer = builtinFallback || new[] { "quantity", "productId", "warehouseId" }.All(key => policy.Rules.TryGetValue(key, out var rule) &&
                rule.FormVisible && (!rule.IsSensitive || rule.CanViewUnmasked) && (key != "quantity" || !rule.IsReadOnly));
            if (CanReceiveTransfer)
            {
                var productPolicy = await new FieldAccessService(db).GetPolicyAsync(User, PermissionResources.Product);
                using var receiptScope = new RecordCommandScope(db, PermissionResources.Inventory, PermissionActions.Post);
                TransferReceiptLines = await db.InventoryTransferLines.AsNoTracking().Where(x => x.InventoryTransferId == id && x.ShippedQuantity > x.ReceivedQuantity)
                    .OrderBy(x => x.LineNumber).Select(x => new TransferReceiptLineInput { TransferLineId = x.Id, ProductId = x.ProductId,
                        LineNumber = x.LineNumber, ShippedQuantity = x.ShippedQuantity, ReceivedQuantity = x.ReceivedQuantity,
                        Quantity = x.ShippedQuantity - x.ReceivedQuantity }).ToListAsync();
                var ids = TransferReceiptLines.Select(x => x.ProductId).ToArray();
                var codes = CanOpenProduct ? await db.Products.AsNoTracking().Where(x => ids.Contains(x.Id)).ToDictionaryAsync(x => x.Id, x => x.Code) : [];
                foreach (var line in TransferReceiptLines) line.ProductCode = codes.TryGetValue(line.ProductId, out var code)
                    ? productPolicy.ProtectTable("code", code) ?? "—" : "—";
            }
        }
        return true;
    }

    private async Task<bool> LoadAdjustmentAsync(Guid id)
    {
        var item = await (
            from adjustment in db.InventoryAdjustments.AsNoTracking()
            join warehouse in db.Warehouses.AsNoTracking() on adjustment.WarehouseId equals warehouse.Id
            join reason in db.InventoryAdjustmentReasons.AsNoTracking() on adjustment.ReasonId equals reason.Id
            where adjustment.Id == id
            select new { Adjustment = adjustment, Warehouse = warehouse, Reason = reason })
            .SingleOrDefaultAsync();
        if (item is null) return false;
        TypeLabel = "Inventory Adjustment"; Code = item.Adjustment.Number;
        BaseVersion = item.Adjustment.Version;
        Title = item.Warehouse.Code + " · " + item.Reason.Name; Status = item.Adjustment.Status;
        Fields =
        [
            RF("Warehouse", item.Warehouse.Code + " · " + item.Warehouse.Name,
                "/MasterData/Overview", "warehouse", item.Warehouse.Id),
            RF("Reason", item.Reason.Code + " · " + item.Reason.Name,
                "/Inventory/Overview", "adjustment-reason", item.Reason.Id),
            F("Type", item.Adjustment.AdjustmentType),
            F("Adjustment Date", item.Adjustment.AdjustmentDate.ToString("dd/MM/yyyy")),
            F("Catatan", item.Adjustment.Note),
            F("Version", item.Adjustment.Version)
        ];
        var lines = await (
            from line in db.InventoryAdjustmentLines.AsNoTracking()
            join product in db.Products.AsNoTracking() on line.ProductId equals product.Id
            where line.InventoryAdjustmentId == id
            orderby line.LineNumber
            select new Row(
                line.Id, line.LineNumber.ToString(), product.Code + " · " + product.Name,
                "Variance", $"System {line.SystemQuantity} · Adjusted {line.AdjustedQuantity}",
                null, null, CanOpenProduct ? "/MasterData/Overview" : null,
                CanOpenProduct ? "product" : null,
                CanOpenProduct ? product.Id : null)).ToListAsync();
        Relations = [new("item", "Item Detail", lines)];
        CanAddLine = item.Adjustment.Status == "Draft" &&
            await permissionChecker.HasPermissionAsync(
                User, PermissionResources.Inventory, PermissionActions.Edit);
        CanEditRecord = CanAddLine;
        Edit = new InventoryEditInput
        {
            WarehouseId = item.Adjustment.WarehouseId,
            ReasonId = item.Adjustment.ReasonId,
            DocumentDate = item.Adjustment.AdjustmentDate,
            Note = item.Adjustment.Note
        };
        CanSubmitAdjustment = item.Adjustment.Status == InventoryAdjustmentStatuses.Draft &&
            await permissionChecker.HasPermissionAsync(
                User, PermissionResources.Inventory, PermissionActions.Submit);
        CanApproveAdjustment = item.Adjustment.Status == InventoryAdjustmentStatuses.PendingApproval &&
            await permissionChecker.HasPermissionAsync(
                User, PermissionResources.Inventory, PermissionActions.Approve);
        CanPostAdjustment = item.Adjustment.Status == InventoryAdjustmentStatuses.Approved &&
            await permissionChecker.HasPermissionAsync(
                User, PermissionResources.Inventory, PermissionActions.Post);
        return true;
    }

    private async Task<bool> LoadReasonAsync(Guid id)
    {
        var item = await db.InventoryAdjustmentReasons.AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == id && x.IsActive);
        if (item is null) return false;
        BaseVersion = item.Version;
        TypeLabel = "Adjustment Reason"; Code = item.Code; Title = item.Name;
        Fields =
        [
            F("Allowed Type", item.AllowedType),
            F("Lampiran Wajib", item.RequiresAttachment ? "Ya" : "Tidak"),
            F("Approval Wajib", item.RequiresApproval ? "Ya" : "Tidak")
        ];
        var adjustments = await db.InventoryAdjustments.AsNoTracking()
            .Where(x => x.ReasonId == id).OrderBy(x => x.Number)
            .Select(x => new Row(
                x.Id, x.Number, x.AdjustmentType, x.Status,
                x.AdjustmentDate.ToString(), "/Inventory/Overview", "adjustment",
                null, null, null))
            .ToListAsync();
        Relations = [new("adjustment", "Adjustment", adjustments)];
        CanEditRecord = await permissionChecker.HasPermissionAsync(
            User, PermissionResources.Inventory, PermissionActions.Edit);
        Edit = new InventoryEditInput
        {
            Name = item.Name,
            Method = item.AllowedType,
            FlagA = item.RequiresAttachment,
            FlagB = item.RequiresApproval
        };
        return true;
    }

    private async Task<bool> LoadStockCountAsync(Guid id)
    {
        var item = await (
            from count in db.InventoryStockCounts.AsNoTracking()
            join warehouse in db.Warehouses.AsNoTracking() on count.WarehouseId equals warehouse.Id
            where count.Id == id
            select new { Count = count, Warehouse = warehouse })
            .SingleOrDefaultAsync();
        if (item is null) return false;
        TypeLabel = "Stock Count"; Code = item.Count.Number;
        BaseVersion = item.Count.Version;
        Title = item.Warehouse.Code + " · " + item.Count.CountType; Status = item.Count.Status;
        Fields =
        [
            RF("Warehouse", item.Warehouse.Code + " · " + item.Warehouse.Name,
                "/MasterData/Overview", "warehouse", item.Warehouse.Id),
            F("Count Date", item.Count.CountDate.ToString("dd/MM/yyyy")),
            F("Count Type", item.Count.CountType), F("Freeze Policy", item.Count.FreezePolicy),
            F("Blind Count", item.Count.IsBlindCount ? "Ya" : "Tidak"),
            F("Version", item.Count.Version)
        ];
        var lines = await (
            from line in db.InventoryStockCountLines.AsNoTracking()
            join product in db.Products.AsNoTracking() on line.ProductId equals product.Id
            where line.InventoryStockCountId == id
            orderby line.LineNumber
            select new Row(
                line.Id, line.LineNumber.ToString(), product.Code + " · " + product.Name,
                line.RecountNo > 0 ? "Recount " + line.RecountNo : "Initial",
                $"System {line.SystemQuantity} · Counted {line.CountedQuantity}",
                null, null, CanOpenProduct ? "/MasterData/Overview" : null,
                CanOpenProduct ? "product" : null,
                CanOpenProduct ? product.Id : null)).ToListAsync();
        Relations = [new("item", "Count Line", lines)];
        RecountLines = await (
            from line in db.InventoryStockCountLines.AsNoTracking()
            join product in db.Products.AsNoTracking() on line.ProductId equals product.Id
            where line.InventoryStockCountId == id
            orderby line.LineNumber
            select new StockCountRecountLineInput
            {
                StockCountLineId = line.Id,
                LineNumber = line.LineNumber,
                ProductCode = product.Code,
                ProductName = product.Name,
                SystemQuantity = line.SystemQuantity,
                CountedQuantity = line.CountedQuantity,
                RecountNo = line.RecountNo
            }).ToListAsync();
        CanAddLine = item.Count.Status == "Draft" &&
            await permissionChecker.HasPermissionAsync(
                User, PermissionResources.Inventory, PermissionActions.Edit);
        CanEditRecord = CanAddLine;
        Edit = new InventoryEditInput
        {
            WarehouseId = item.Count.WarehouseId,
            DocumentDate = item.Count.CountDate,
            Method = item.Count.CountType,
            SourceType = item.Count.FreezePolicy,
            FlagA = item.Count.IsBlindCount
        };
        CanRecountStockCount = item.Count.Status == InventoryStockCountStatuses.Draft &&
            RecountLines.Count > 0 &&
            await permissionChecker.HasPermissionAsync(
                User, PermissionResources.Inventory, PermissionActions.Edit);
        CanPostStockCount = item.Count.Status == InventoryStockCountStatuses.Draft &&
            await permissionChecker.HasPermissionAsync(
                User, PermissionResources.Inventory, PermissionActions.Post);
        return true;
    }

    private async Task<bool> LoadReorderAsync(Guid id)
    {
        var item = await (
            from policy in db.ReorderPolicies.AsNoTracking()
            join product in db.Products.AsNoTracking() on policy.ProductId equals product.Id
            join warehouse in db.Warehouses.AsNoTracking() on policy.WarehouseId equals warehouse.Id
            where policy.Id == id && policy.IsActive
            select new { Policy = policy, Product = product, Warehouse = warehouse })
            .SingleOrDefaultAsync();
        if (item is null) return false;
        BaseVersion = item.Policy.Version;
        TypeLabel = "Reorder Policy"; Code = item.Product.Code + "/" + item.Warehouse.Code;
        Title = item.Product.Name + " · " + item.Warehouse.Name;
        var fields = new List<Field>
        {
            RF("Product", item.Product.Code + " · " + item.Product.Name,
                "/MasterData/Overview", "product", item.Product.Id),
            RF("Warehouse", item.Warehouse.Code + " · " + item.Warehouse.Name,
                "/MasterData/Overview", "warehouse", item.Warehouse.Id),
            F("Metode", item.Policy.Method), F("Minimum", item.Policy.MinimumQuantity),
            F("Maximum", item.Policy.MaximumQuantity), F("Reorder Point", item.Policy.ReorderPoint),
            F("Safety Stock", item.Policy.SafetyStock), F("Order Multiple", item.Policy.OrderMultiple),
            F("Lead Time", item.Policy.LeadTimeDays + " hari"),
            F("Source", item.Policy.SourceType)
        };
        if (item.Policy.SourceWarehouseId is Guid sourceWarehouseId)
        {
            var sourceWarehouse = await db.Warehouses.AsNoTracking()
                .Where(x => x.Id == sourceWarehouseId && x.IsActive)
                .Select(x => new { x.Id, x.Code, x.Name })
                .SingleOrDefaultAsync();
            if (sourceWarehouse is not null)
            {
                fields.Add(RF("Source Warehouse",
                    sourceWarehouse.Code + " · " + sourceWarehouse.Name,
                    "/MasterData/Overview", "warehouse", sourceWarehouse.Id));
            }
        }
        Fields = fields;
        CanEditRecord = await permissionChecker.HasPermissionAsync(
            User, PermissionResources.Inventory, PermissionActions.Edit);
        Edit = new InventoryEditInput
        {
            ProductId = item.Policy.ProductId,
            WarehouseId = item.Policy.WarehouseId,
            DestinationWarehouseId = item.Policy.SourceWarehouseId,
            Method = item.Policy.Method,
            SourceType = item.Policy.SourceType,
            MinimumQuantity = item.Policy.MinimumQuantity,
            MaximumQuantity = item.Policy.MaximumQuantity,
            ReorderPoint = item.Policy.ReorderPoint,
            SafetyStock = item.Policy.SafetyStock,
            OrderMultiple = item.Policy.OrderMultiple,
            LeadTimeDays = item.Policy.LeadTimeDays
        };
        return true;
    }

    private async Task LoadEditOptionsAsync()
    {
        EditProducts = await db.Products.AsNoTracking()
            .Where(x => x.IsActive && x.IsInventoryItem).OrderBy(x => x.Code)
            .Select(x => new EditOption(x.Id, x.Code, x.Name)).ToListAsync();
        EditWarehouses = await db.Warehouses.AsNoTracking()
            .Where(x => x.IsActive).OrderBy(x => x.Code)
            .Select(x => new EditOption(x.Id, x.Code, x.Name)).ToListAsync();
        EditReasons = await db.InventoryAdjustmentReasons.AsNoTracking()
            .Where(x => x.IsActive).OrderBy(x => x.Code)
            .Select(x => new EditOption(x.Id, x.Code, x.Name)).ToListAsync();
    }

    private static Field F(string label, object? value)
        => new(label, value?.ToString() ?? "-");

    private Field RF(
        string label,
        object? value,
        string targetPage,
        string targetType,
        Guid targetId)
    {
        var canOpen = targetPage != "/MasterData/Overview" ||
            targetType switch
            {
                "product" => CanOpenProduct,
                "warehouse" => CanOpenWarehouse,
                _ => true
            };
        return canOpen
            ? new(label, value?.ToString() ?? "-", targetPage, targetType, targetId)
            : F(label, value);
    }

    private static string Normalize(string? type) => type?.Trim().ToLowerInvariant() switch
    {
        "lot-serial" => "lot-serial", "ledger" => "ledger",
        "reservation" => "reservation", "transfer" => "transfer",
        "adjustment" => "adjustment", "adjustment-reason" => "adjustment-reason",
        "stock-count" => "stock-count", "reorder" => "reorder", _ => "stock"
    };

    private static string PostingLabel(string type) => type switch
    {
        "transfer" => "Inventory Transfer",
        "adjustment" => "Inventory Adjustment",
        "stock-count" => "Inventory Stock Count",
        _ => "Inventory"
    };

    public sealed record Field(
        string Label,
        string Value,
        string? TargetPage = null,
        string? TargetType = null,
        Guid? TargetId = null);
    public sealed record Relation(string Key, string Label, IReadOnlyList<Row> Items);
    public sealed record EditOption(Guid Id, string Code, string Name);
    public sealed record Row(
        Guid Id, string Code, string Name, string Category, string Summary,
        string? TargetPage, string? TargetType,
        string? NameTargetPage = null,
        string? NameTargetType = null,
        Guid? NameTargetId = null);

    public sealed class StockCountRecountLineInput
    {
        public Guid StockCountLineId { get; set; }
        public int LineNumber { get; set; }
        public string ProductCode { get; set; } = string.Empty;
        public string ProductName { get; set; } = string.Empty;
        public decimal SystemQuantity { get; set; }
        public decimal CountedQuantity { get; set; }
        public int RecountNo { get; set; }
    }

    public sealed class TransferReceiptLineInput
    {
        public Guid TransferLineId { get; set; }
        public Guid ProductId { get; set; }
        public int LineNumber { get; set; }
        [Microsoft.AspNetCore.Mvc.ModelBinding.Validation.ValidateNever]
        public string ProductCode { get; set; } = "";
        public decimal ShippedQuantity { get; set; }
        public decimal ReceivedQuantity { get; set; }
        public decimal Quantity { get; set; }
    }

    public sealed class InventoryEditInput
    {
        public Guid? ProductId { get; set; }
        public Guid WarehouseId { get; set; }
        public Guid? DestinationWarehouseId { get; set; }
        public Guid? ReasonId { get; set; }
        public DateOnly DocumentDate { get; set; } = DateOnly.FromDateTime(DateTime.UtcNow);
        public string? Name { get; set; }
        public string? Method { get; set; }
        public string? SourceType { get; set; }
        public string? Note { get; set; }
        public decimal MinimumQuantity { get; set; }
        public decimal MaximumQuantity { get; set; }
        public decimal ReorderPoint { get; set; }
        public decimal SafetyStock { get; set; }
        public decimal OrderMultiple { get; set; } = 1;
        public int LeadTimeDays { get; set; }
        public bool FlagA { get; set; }
        public bool FlagB { get; set; }
    }
}
