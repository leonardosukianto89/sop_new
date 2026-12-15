using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Service;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;
using SOPMODEL.Entities.Service;

namespace SOPDB.Service;

public sealed partial class WorkOrderLineItemService(
    ApplicationDbContext db,
    IPermissionChecker permissionChecker,
    AuditService audit) : IWorkOrderLineItemService
{
    public async Task<WorkOrderLineItemResult> CreateAsync(
        CreateWorkOrderLineItemCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default)
    {
        if (!await CanAsync(principal, PermissionActions.Create))
        {
            return WorkOrderLineItemResult.Failure(
                "Tidak memiliki akses membuat Work Order Line Item.");
        }
        var actorId = ActorId(principal);
        if (!actorId.HasValue)
        {
            return WorkOrderLineItemResult.Failure("Identitas actor tidak valid.");
        }

        NormalizedLine normalized;
        try
        {
            normalized = await NormalizeAsync(
                command.WorkOrderId,
                command.ProductId,
                command.ItemType,
                command.Description,
                command.Uom,
                command.PlannedQuantity,
                command.UnitCost,
                null,
                cancellationToken);
        }
        catch (InvalidOperationException exception)
        {
            return WorkOrderLineItemResult.Failure(exception.Message);
        }

        if (!await CanSetPlannedCostAsync(principal, cancellationToken))
            return WorkOrderLineItemResult.Failure("Field Access does not allow setting the planned unit cost.");

        var lineNumber = await db.WorkOrderLineItems
            .Where(x => x.WorkOrderId == command.WorkOrderId)
            .Select(x => (int?)x.LineNumber)
            .MaxAsync(cancellationToken) ?? 0;
        var now = DateTime.UtcNow;
        var line = new WorkOrderLineItem
        {
            WorkOrderId = normalized.WorkOrderId,
            ProductId = normalized.ProductId,
            LineNumber = lineNumber + 1,
            ItemType = normalized.ItemType,
            Status = WorkOrderLineItemStatuses.Planned,
            Description = normalized.Description,
            Uom = normalized.Uom,
            PlannedQuantity = normalized.PlannedQuantity,
            UnitCost = normalized.UnitCost,
            PlannedCost = Money(normalized.PlannedQuantity * normalized.UnitCost),
            CreatedAt = now,
            CreatedBy = actorId.Value,
            UpdatedAt = now,
            UpdatedBy = actorId.Value
        };
        db.WorkOrderLineItems.Add(line);
        await db.SaveChangesAsync(cancellationToken);

        await audit.WriteAsync(
            principal,
            "CREATE",
            PermissionResources.WorkOrderLineItem,
            line.Id.ToString(),
            $"membuat line item #{line.LineNumber} untuk Work Order {normalized.WorkOrderNumber}.",
            after: Snapshot(line),
            cancellationToken: cancellationToken);
        return Success(line);
    }

    public async Task<WorkOrderLineItemResult> UpdateAsync(
        UpdateWorkOrderLineItemCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default)
    {
        if (!await CanAsync(principal, PermissionActions.Edit))
        {
            return WorkOrderLineItemResult.Failure(
                "Tidak memiliki akses mengubah Work Order Line Item.");
        }
        var actorId = ActorId(principal);
        if (!actorId.HasValue)
        {
            return WorkOrderLineItemResult.Failure("Identitas actor tidak valid.");
        }
        var line = await LoadAsync(command.LineItemId, cancellationToken);
        if (line is null)
        {
            return WorkOrderLineItemResult.Failure(
                "Work Order Line Item tidak ditemukan.");
        }
        if (line.Version != command.BaseVersion)
        {
            return VersionConflict(line);
        }
        if (line.Status != WorkOrderLineItemStatuses.Planned)
        {
            return WorkOrderLineItemResult.Failure(
                "Line Item hanya dapat diedit saat status Planned.");
        }
        if (command.UnitCost != line.UnitCost && !await CanSetPlannedCostAsync(principal, cancellationToken))
            return WorkOrderLineItemResult.Failure("Field Access does not allow changing the planned unit cost.");

        NormalizedLine normalized;
        try
        {
            normalized = await NormalizeAsync(
                line.WorkOrderId,
                command.ProductId,
                command.ItemType,
                command.Description,
                command.Uom,
                command.PlannedQuantity,
                command.UnitCost,
                line.Id,
                cancellationToken);
        }
        catch (InvalidOperationException exception)
        {
            return WorkOrderLineItemResult.Failure(exception.Message);
        }

        var before = Snapshot(line);
        line.ProductId = normalized.ProductId;
        line.ItemType = normalized.ItemType;
        line.Description = normalized.Description;
        line.Uom = normalized.Uom;
        line.PlannedQuantity = normalized.PlannedQuantity;
        line.UnitCost = normalized.UnitCost;
        line.PlannedCost = Money(normalized.PlannedQuantity * normalized.UnitCost);
        Touch(line, actorId.Value);
        await db.SaveChangesAsync(cancellationToken);

        await audit.WriteAsync(
            principal,
            "UPDATE",
            PermissionResources.WorkOrderLineItem,
            line.Id.ToString(),
            $"mengubah line item #{line.LineNumber} pada Work Order {normalized.WorkOrderNumber}.",
            before,
            Snapshot(line),
            cancellationToken: cancellationToken);
        return Success(line);
    }

    public async Task<WorkOrderLineItemResult> ChangeStatusAsync(
        ChangeWorkOrderLineItemStatusCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default)
    {
        if (!await CanAsync(principal, PermissionActions.Edit))
        {
            return WorkOrderLineItemResult.Failure(
                "Tidak memiliki akses mengubah status Work Order Line Item.");
        }
        var actorId = ActorId(principal);
        if (!actorId.HasValue)
        {
            return WorkOrderLineItemResult.Failure("Identitas actor tidak valid.");
        }
        var line = await LoadAsync(command.LineItemId, cancellationToken);
        if (line is null)
        {
            return WorkOrderLineItemResult.Failure(
                "Work Order Line Item tidak ditemukan.");
        }
        if (line.Version != command.BaseVersion)
        {
            return VersionConflict(line);
        }
        var workOrder = await db.WorkOrders.AsNoTracking()
            .SingleOrDefaultAsync(
                x => x.Id == line.WorkOrderId && !x.IsDeleted,
                cancellationToken);
        if (workOrder is null || WorkOrderStatuses.IsTerminal(workOrder.Status))
        {
            return WorkOrderLineItemResult.Failure(
                "Work Order parent tidak aktif untuk perubahan Line Item.");
        }

        string targetStatus;
        try
        {
            targetStatus = RequiredAllowed(
                command.Status,
                WorkOrderLineItemStatuses.All,
                "Status");
        }
        catch (InvalidOperationException exception)
        {
            return WorkOrderLineItemResult.Failure(exception.Message);
        }
        if (!IsValidTransition(line.Status, targetStatus))
        {
            return WorkOrderLineItemResult.Failure(
                $"Perubahan status Line Item {line.Status} ke {targetStatus} tidak valid.");
        }
        if (targetStatus is WorkOrderLineItemStatuses.InProgress or
                WorkOrderLineItemStatuses.Completed &&
            workOrder.Status != WorkOrderStatuses.InProgress)
        {
            return WorkOrderLineItemResult.Failure(
                "Line Item hanya dapat dimulai/diselesaikan saat Work Order In Progress.");
        }

        var note = Clean(command.OutcomeNote, 2000);
        if (targetStatus == WorkOrderLineItemStatuses.Completed &&
            (!command.ActualQuantity.HasValue || command.ActualQuantity <= 0m))
        {
            return WorkOrderLineItemResult.Failure(
                "Actual Quantity wajib lebih besar dari 0 saat Line Item selesai.");
        }
        if (targetStatus is WorkOrderLineItemStatuses.Completed or
                WorkOrderLineItemStatuses.Cancelled &&
            string.IsNullOrWhiteSpace(note))
        {
            return WorkOrderLineItemResult.Failure(
                "Outcome note wajib diisi untuk Completed/Cancelled.");
        }

        var before = Snapshot(line);
        if (targetStatus == WorkOrderLineItemStatuses.Completed && line.ItemType == WorkOrderLineItemTypes.Material)
        {
            var error = await StageMaterialConsumptionAsync(line, workOrder, command, principal, cancellationToken);
            if (error is not null) return WorkOrderLineItemResult.Failure(error);
        }
        line.Status = targetStatus;
        if (targetStatus == WorkOrderLineItemStatuses.InProgress &&
            line.ActualStart is null)
        {
            line.ActualStart = DateTime.UtcNow;
        }
        if (targetStatus == WorkOrderLineItemStatuses.Completed)
        {
            line.ActualStart ??= DateTime.UtcNow;
            line.ActualQuantity = command.ActualQuantity!.Value;
            line.ActualCost = Money(line.ActualQuantity * line.UnitCost);
            line.OutcomeNote = note;
            line.ActualEnd = DateTime.UtcNow;
        }
        else if (targetStatus == WorkOrderLineItemStatuses.Cancelled)
        {
            line.ActualQuantity = 0m;
            line.ActualCost = 0m;
            line.OutcomeNote = note;
            line.ActualEnd = DateTime.UtcNow;
        }
        Touch(line, actorId.Value);
        await db.SaveChangesAsync(cancellationToken);

        await audit.WriteAsync(
            principal,
            "CHANGE_STATUS",
            PermissionResources.WorkOrderLineItem,
            line.Id.ToString(),
            $"mengubah status line item #{line.LineNumber} ke {targetStatus}.",
            before,
            Snapshot(line),
            cancellationToken: cancellationToken);
        return Success(line);
    }

    private async Task<NormalizedLine> NormalizeAsync(
        Guid workOrderId,
        Guid? productId,
        string? itemType,
        string? description,
        string? uom,
        decimal plannedQuantity,
        decimal unitCost,
        Guid? currentLineId,
        CancellationToken cancellationToken)
    {
        var workOrder = await db.WorkOrders.AsNoTracking()
            .SingleOrDefaultAsync(
                x => x.Id == workOrderId && !x.IsDeleted,
                cancellationToken);
        if (workOrder is null ||
            workOrder.Status is not WorkOrderStatuses.Draft and
                not WorkOrderStatuses.Scheduled)
        {
            throw new InvalidOperationException(
                "Line Item hanya dapat ditambah/diubah saat Work Order Draft/Scheduled.");
        }
        var normalizedType = RequiredAllowed(
            itemType,
            WorkOrderLineItemTypes.All,
            "Item Type");
        if (normalizedType is WorkOrderLineItemTypes.Material or
                WorkOrderLineItemTypes.Service &&
            !productId.HasValue)
        {
            throw new InvalidOperationException(
                "Product wajib dipilih untuk Material/Service.");
        }
        if (productId.HasValue &&
            !await db.Products.AsNoTracking().AnyAsync(
                x => x.Id == productId.Value && x.IsActive,
                cancellationToken))
        {
            throw new InvalidOperationException("Product Line Item wajib aktif.");
        }
        if (plannedQuantity <= 0m)
        {
            throw new InvalidOperationException(
                "Planned Quantity wajib lebih besar dari 0.");
        }
        if (unitCost < 0m)
        {
            throw new InvalidOperationException("Unit Cost tidak boleh negatif.");
        }

        var normalizedDescription = Required(description, "Description", 500);
        var duplicates = await db.WorkOrderLineItems.AsNoTracking()
            .Where(x => x.WorkOrderId == workOrderId &&
                        !x.IsDeleted &&
                        x.Status != WorkOrderLineItemStatuses.Completed &&
                        x.Status != WorkOrderLineItemStatuses.Cancelled &&
                        (!currentLineId.HasValue || x.Id != currentLineId.Value))
            .Select(x => x.Description)
            .ToListAsync(cancellationToken);
        if (duplicates.Any(x => x.Equals(
                normalizedDescription,
                StringComparison.OrdinalIgnoreCase)))
        {
            throw new InvalidOperationException(
                "Line Item aktif dengan description yang sama sudah ada.");
        }

        return new NormalizedLine(
            workOrderId,
            workOrder.Number,
            productId,
            normalizedType,
            normalizedDescription,
            Required(uom, "UOM", 30).ToUpperInvariant(),
            plannedQuantity,
            Money(unitCost));
    }

    private async Task<WorkOrderLineItem?> LoadAsync(
        Guid id,
        CancellationToken cancellationToken) =>
        await db.WorkOrderLineItems.SingleOrDefaultAsync(
            x => x.Id == id && !x.IsDeleted,
            cancellationToken);

    private async Task<bool> CanAsync(
        ClaimsPrincipal principal,
        string action) =>
        await permissionChecker.HasPermissionAsync(
            principal,
            PermissionResources.WorkOrderLineItem,
            action);

    private static bool IsValidTransition(string current, string target) =>
        current switch
        {
            WorkOrderLineItemStatuses.Planned => target is
                WorkOrderLineItemStatuses.InProgress or
                WorkOrderLineItemStatuses.Completed or
                WorkOrderLineItemStatuses.Cancelled,
            WorkOrderLineItemStatuses.InProgress => target is
                WorkOrderLineItemStatuses.Completed or
                WorkOrderLineItemStatuses.Cancelled,
            _ => false
        };

    private static Guid? ActorId(ClaimsPrincipal principal)
    {
        var value = principal.FindFirstValue(ClaimTypes.NameIdentifier);
        return Guid.TryParse(value, out var id) ? id : null;
    }

    private static WorkOrderLineItemResult VersionConflict(
        WorkOrderLineItem line) =>
        WorkOrderLineItemResult.Failure(
            $"VERSION_CONFLICT: Work Order Line Item sudah berubah. Version saat ini {line.Version}.");

    private static WorkOrderLineItemResult Success(WorkOrderLineItem line) =>
        WorkOrderLineItemResult.Success(line.Id, line.LineNumber, line.Version);

    private static void Touch(WorkOrderLineItem line, Guid actorId)
    {
        line.UpdatedAt = DateTime.UtcNow;
        line.UpdatedBy = actorId;
        line.Version++;
    }

    private static decimal Money(decimal value) =>
        decimal.Round(value, 2, MidpointRounding.AwayFromZero);

    private static string Required(string? value, string name, int maxLength)
    {
        var cleaned = Clean(value, maxLength);
        if (string.IsNullOrWhiteSpace(cleaned))
        {
            throw new InvalidOperationException($"{name} wajib diisi.");
        }
        return cleaned;
    }

    private static string RequiredAllowed(
        string? value,
        IReadOnlyCollection<string> allowed,
        string name)
    {
        var cleaned = Required(value, name, 50);
        if (!allowed.Contains(cleaned))
        {
            throw new InvalidOperationException($"{name} tidak valid.");
        }
        return cleaned;
    }

    private static string? Clean(string? value, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }
        var trimmed = value.Trim();
        return trimmed.Length <= maxLength ? trimmed : trimmed[..maxLength];
    }

    private static object Snapshot(WorkOrderLineItem line) => new
    {
        line.Id,
        line.WorkOrderId,
        line.ProductId,
        line.LineNumber,
        line.ItemType,
        line.Status,
        line.Description,
        line.Uom,
        line.PlannedQuantity,
        line.ActualQuantity,
        line.UnitCost,
        line.PlannedCost,
        line.ActualCost,
        line.MaterialWarehouseId,
        line.MaterialStockLotSerialId,
        line.MaterialShelf,
        line.MaterialLedgerId,
        line.MaterialPostingDate,
        line.MaterialActualUnitCost,
        line.ActualStart,
        line.ActualEnd,
        line.OutcomeNote,
        line.Version
    };

    private sealed record NormalizedLine(
        Guid WorkOrderId,
        string WorkOrderNumber,
        Guid? ProductId,
        string ItemType,
        string Description,
        string Uom,
        decimal PlannedQuantity,
        decimal UnitCost);
}
