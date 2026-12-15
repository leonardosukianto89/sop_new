using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Service;
using SOPDB.Inventory;
using SOPDB.Security;
using SOPDB.Services;
using SOPMODEL.Entities.Distribution;
using SOPMODEL.Entities.Inventory;
using SOPMODEL.Entities.Service;

namespace SOPDB.Service;

public sealed partial class WorkOrderLineItemService
{
    private async Task<bool> CanSetPlannedCostAsync(ClaimsPrincipal principal, CancellationToken token)
    {
        var actor = ActorId(principal);
        if (!principal.HasClaim(x => x.Type == SOPAPPLICATION.Integration.IntegrationClaimTypes.ApiClientId) &&
            actor.HasValue && await db.Users.AsNoTracking().AnyAsync(x => x.Id == actor && !x.IsDeleted && x.Status == "Active" && x.IsBuiltinAdmin, token)) return true;
        return await new FieldAccessService(db).CanEditAsync(principal, PermissionResources.WorkOrderLineItem, "unitCost", token);
    }

    private async Task<string?> StageMaterialConsumptionAsync(WorkOrderLineItem line, WorkOrder order,
        ChangeWorkOrderLineItemStatusCommand command, ClaimsPrincipal principal, CancellationToken token)
    {
        var product = await db.Products.AsNoTracking().SingleOrDefaultAsync(x => x.Id == line.ProductId && x.IsActive, token);
        if (product is null) return "The material product must be active before completion.";
        if (!product.IsInventoryItem) return null;
        if (line.MaterialLedgerId.HasValue) return "Material was already posted. Use a correction document.";
        if (!string.Equals(line.Uom.Trim(), product.DefaultUom.Trim(), StringComparison.OrdinalIgnoreCase))
            return "Material quantity must use the product's inventory UOM (" + product.DefaultUom + "). Correct the planned line before starting work.";
        var quantity = command.ActualQuantity!.Value;
        if (decimal.Round(quantity, 6) != quantity) return "Material quantity supports at most six decimal places.";
        if (!command.MaterialWarehouseId.HasValue) return "Choose the material issue warehouse before completing this stock material.";
        var warehouse = await db.Warehouses.IgnoreQueryFilters().AsNoTracking().SingleOrDefaultAsync(x => x.Id == command.MaterialWarehouseId && x.IsActive && x.BranchId == order.BranchId, token);
        if (warehouse is null || !await RecordScopeGuard.AllowsAsync(db, principal, PermissionResources.WorkOrderLineItem,
                PermissionActions.Edit, order.BranchId, warehouse.Id, order.OwnerUserId, token))
            return "The material warehouse must be active, in the Work Order branch and within your assigned scope.";
        var location = await db.WarehouseProductLocations.AsNoTracking().SingleOrDefaultAsync(x => x.WarehouseId == warehouse.Id && x.ProductId == product.Id && x.IsActive && x.IsDefaultIssue, token);
        if (location is null || string.IsNullOrWhiteSpace(location.Shelf))
            return "Configure an active default issue shelf for this product and warehouse in Master Data before completing the material.";
        // The Work Order permission and all three scope dimensions have been checked
        // explicitly. A technician need not gain global Inventory list permissions.
        var balance = await db.StockBalances.IgnoreQueryFilters().SingleOrDefaultAsync(x => x.WarehouseId == warehouse.Id && x.ProductId == product.Id, token);
        if (balance is null || balance.AvailableQuantity < quantity || balance.Shelf is not null && balance.Shelf != location.Shelf)
            return "Available material stock at the configured issue shelf is insufficient. Receive or release stock first.";
        var today = await BusinessDateClock.CompanyTodayAsync(db, token);
        var date = command.MaterialPostingDate ?? today;
        if (date > today) return "Material posting date cannot be in the future.";
        var endOfDay = date.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
        if (order.ActualStart.HasValue && DateOnly.FromDateTime(BusinessDateClock.ToCompanyLocal(order.ActualStart.Value,
                await BusinessDateClock.CompanyTimezoneAsync(db, token))) > date)
            return "Material posting date cannot precede the Work Order's actual start.";
        if (await db.StockLedgerEntries.IgnoreQueryFilters().AnyAsync(x => x.ProductId == product.Id && x.WarehouseId == warehouse.Id && x.PostedAt >= endOfDay, token))
            return "A later stock movement already exists. Choose a current posting date.";
        StockLotSerial? unit = null;
        if (product.TrackingType != "None")
        {
            unit = await db.StockLotSerials.IgnoreQueryFilters().SingleOrDefaultAsync(x => x.Id == command.MaterialStockLotSerialId && x.ProductId == product.Id && x.WarehouseId == warehouse.Id, token);
            if (unit is null || unit.TrackingType != product.TrackingType || unit.Status != "Available" || unit.Quantity < quantity ||
                unit.Shelf is not null && unit.Shelf != location.Shelf || unit.ExpiryDate < date || unit.ReceivedAt >= endOfDay ||
                product.TrackingType == "Serial" && (quantity != 1 || unit.Quantity != 1))
                return "Select an available, unexpired lot/serial at the issue shelf. A serial material consumes exactly one unit.";
            if (await db.InventoryReservations.IgnoreQueryFilters().Where(InventoryReservationRules.Open).AnyAsync(x => x.StockLotSerialId == unit.Id, token))
                return "This lot/serial is reserved for another transaction. Release its reservation or select another unit.";
        }
        else if (command.MaterialStockLotSerialId.HasValue) return "An untracked material cannot specify a lot/serial.";

        var movement = new StockLedgerEntry
        {
            ProductId = product.Id, WarehouseId = warehouse.Id, StockLotSerialId = unit?.Id, Shelf = location.Shelf,
            MovementType = "WorkOrderMaterialIssue", SourceType = "WorkOrderMaterial", SourceNumber = order.Number + ":L" + line.LineNumber,
            Quantity = -quantity, UnitCost = 0, PostedAt = date.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc),
            IdempotencyKey = "work-order-material:" + line.Id.ToString("N")
        };
        balance.OnHandQuantity -= quantity; balance.Version++; balance.UpdatedAt = DateTime.UtcNow;
        if (unit is not null)
        {
            unit.Quantity -= quantity; unit.Version++;
            if (unit.Quantity == 0) unit.Status = "Consumed";
            if (product.TrackingType == "Serial") db.StockUnitEvents.Add(new StockUnitEvent
            {
                StockLotSerialId = unit.Id, ProductId = product.Id, BranchId = order.BranchId, FromWarehouseId = warehouse.Id,
                EventType = "MaterialConsumption", SourceType = "WorkOrderMaterial", SourceId = line.Id, SourceNumber = movement.SourceNumber,
                PreviousCondition = unit.Condition, Condition = unit.Condition, EffectiveAt = movement.PostedAt,
                Note = Clean(command.OutcomeNote, 500), CreatedBy = ActorId(principal)!.Value
            });
        }
        db.StockLedgerEntries.Add(movement);
        line.MaterialWarehouseId = warehouse.Id; line.MaterialStockLotSerialId = unit?.Id; line.MaterialShelf = location.Shelf;
        line.MaterialLedgerId = movement.Id; line.MaterialPostingDate = date;
        // Actual carrying cost is filled by the shared valuation processor in SaveChanges,
        // before validation/audit. Planned unit cost and planned total remain unchanged.
        return null;
    }
}
