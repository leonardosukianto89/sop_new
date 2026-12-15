using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Inventory;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;
using SOPMODEL.Entities.Inventory;

namespace SOPDB.Inventory;

public sealed partial class InventoryPostingService(
    ApplicationDbContext db,
    IPermissionChecker permissionChecker,
    AuditService audit) : IInventoryPostingService
{
    public async Task<InventoryPostingResult> UpdateRecordAsync(
        UpdateInventoryRecordCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default)
    {
        if (!await CanAsync(principal, PermissionActions.Edit))
            return InventoryPostingResult.Failure("Tidak memiliki akses edit Inventory.");

        var type = command.Type.Trim().ToLowerInvariant();
        if (type == "transfer")
        {
            var item = await db.InventoryTransfers.SingleOrDefaultAsync(
                x => x.Id == command.Id, cancellationToken);
            if (item is null) return InventoryPostingResult.Failure("Inventory Transfer tidak ditemukan.");
            if (item.Version != command.BaseVersion) return VersionConflict(item);
            if (item.Status != InventoryTransferStatuses.Draft)
                return InventoryPostingResult.Failure("Hanya Inventory Transfer Draft yang dapat diedit.");
            if (!command.DestinationWarehouseId.HasValue ||
                command.WarehouseId == command.DestinationWarehouseId ||
                await db.Warehouses.CountAsync(
                    x => x.IsActive && (x.Id == command.WarehouseId ||
                                        x.Id == command.DestinationWarehouseId), cancellationToken) != 2)
                return InventoryPostingResult.Failure("Source dan destination warehouse aktif wajib berbeda.");
            var before = Snapshot(item);
            item.SourceWarehouseId = command.WarehouseId;
            item.DestinationWarehouseId = command.DestinationWarehouseId.Value;
            item.TransferDate = command.DocumentDate;
            item.Note = Clean(command.Note);
            item.Version++;
            await db.SaveChangesAsync(cancellationToken);
            await audit.WriteAsync(principal, "UPDATE", PermissionResources.Inventory,
                item.Id.ToString(), $"mengubah Inventory Transfer {item.Number}.",
                before, Snapshot(item), cancellationToken: cancellationToken);
            return InventoryPostingResult.Success(item.Id, item.Number, item.Version);
        }

        if (type == "adjustment")
        {
            var item = await db.InventoryAdjustments.SingleOrDefaultAsync(
                x => x.Id == command.Id, cancellationToken);
            if (item is null) return InventoryPostingResult.Failure("Inventory Adjustment tidak ditemukan.");
            if (item.Version != command.BaseVersion) return VersionConflict(item);
            if (item.Status != InventoryAdjustmentStatuses.Draft)
                return InventoryPostingResult.Failure("Hanya Inventory Adjustment Draft yang dapat diedit.");
            var reason = command.ReasonId.HasValue
                ? await db.InventoryAdjustmentReasons.AsNoTracking().SingleOrDefaultAsync(
                    x => x.Id == command.ReasonId && x.IsActive, cancellationToken)
                : null;
            if (reason is null || !await db.Warehouses.AnyAsync(
                    x => x.Id == command.WarehouseId && x.IsActive, cancellationToken))
                return InventoryPostingResult.Failure("Warehouse atau Adjustment Reason tidak valid.");
            var before = Snapshot(item);
            item.WarehouseId = command.WarehouseId;
            item.ReasonId = reason.Id;
            item.AdjustmentType = reason.AllowedType;
            item.AdjustmentDate = command.DocumentDate;
            item.Note = Clean(command.Note);
            item.Version++;
            await db.SaveChangesAsync(cancellationToken);
            await audit.WriteAsync(principal, "UPDATE", PermissionResources.Inventory,
                item.Id.ToString(), $"mengubah Inventory Adjustment {item.Number}.",
                before, Snapshot(item), cancellationToken: cancellationToken);
            return InventoryPostingResult.Success(item.Id, item.Number, item.Version);
        }

        if (type == "stock-count")
        {
            var item = await db.InventoryStockCounts.SingleOrDefaultAsync(
                x => x.Id == command.Id, cancellationToken);
            if (item is null) return InventoryPostingResult.Failure("Stock Count tidak ditemukan.");
            if (item.Version != command.BaseVersion) return VersionConflict(item);
            if (item.Status != InventoryStockCountStatuses.Draft)
                return InventoryPostingResult.Failure("Hanya Stock Count Draft yang dapat diedit.");
            if (!await db.Warehouses.AnyAsync(
                    x => x.Id == command.WarehouseId && x.IsActive, cancellationToken))
                return InventoryPostingResult.Failure("Warehouse tidak valid.");
            if (!new[] { "Cycle", "Full", "Spot" }.Contains(
                    command.Method, StringComparer.Ordinal) ||
                !new[] { "Snapshot", "Freeze", "None" }.Contains(
                    command.SourceType, StringComparer.Ordinal))
                return InventoryPostingResult.Failure("Count Type atau Freeze Policy tidak valid.");
            var before = Snapshot(item);
            item.WarehouseId = command.WarehouseId;
            item.CountDate = command.DocumentDate;
            item.CountType = command.Method!;
            item.FreezePolicy = command.SourceType!;
            item.IsBlindCount = command.FlagA;
            item.Version++;
            await db.SaveChangesAsync(cancellationToken);
            await audit.WriteAsync(principal, "UPDATE", PermissionResources.Inventory,
                item.Id.ToString(), $"mengubah Stock Count {item.Number}.",
                before, Snapshot(item), cancellationToken: cancellationToken);
            return InventoryPostingResult.Success(item.Id, item.Number, item.Version);
        }

        if (type == "adjustment-reason")
        {
            var item = await db.InventoryAdjustmentReasons.SingleOrDefaultAsync(
                x => x.Id == command.Id && x.IsActive, cancellationToken);
            if (item is null) return InventoryPostingResult.Failure("Adjustment Reason tidak ditemukan.");
            if (command.BaseVersion > 0 && item.Version != command.BaseVersion)
                return InventoryPostingResult.Failure("Data sudah berubah. Muat ulang lalu coba kembali.");
            if (string.IsNullOrWhiteSpace(command.Name) || command.Name.Trim().Length > 200 ||
                !InventoryAdjustmentTypes.All.Contains(command.Method ?? string.Empty, StringComparer.Ordinal))
                return InventoryPostingResult.Failure("Nama atau Allowed Type tidak valid.");
            item.Name = command.Name.Trim();
            item.AllowedType = command.Method!;
            item.RequiresAttachment = command.FlagA;
            item.RequiresApproval = command.FlagB;
            item.Version++;
            await db.SaveChangesAsync(cancellationToken);
            await audit.WriteAsync(principal, "UPDATE", PermissionResources.Inventory,
                item.Id.ToString(), $"mengubah Adjustment Reason {item.Code}.",
                cancellationToken: cancellationToken);
            return InventoryPostingResult.Success(item.Id, item.Code, item.Version);
        }

        if (type == "reorder")
        {
            var item = await db.ReorderPolicies.SingleOrDefaultAsync(
                x => x.Id == command.Id && x.IsActive, cancellationToken);
            if (item is null) return InventoryPostingResult.Failure("Reorder Policy tidak ditemukan.");
            if (command.BaseVersion > 0 && item.Version != command.BaseVersion)
                return InventoryPostingResult.Failure("Data sudah berubah. Muat ulang lalu coba kembali.");
            if (!command.ProductId.HasValue || !await db.Products.AnyAsync(
                    x => x.Id == command.ProductId && x.IsActive && x.IsInventoryItem,
                    cancellationToken) || !await db.Warehouses.AnyAsync(
                    x => x.Id == command.WarehouseId && x.IsActive, cancellationToken))
                return InventoryPostingResult.Failure("Product atau Warehouse tidak valid.");
            if (!new[] { "MinMax", "ReorderPoint", "DaysOfSupply", "Manual" }.Contains(
                    command.Method, StringComparer.Ordinal) ||
                !new[] { "Purchase", "TransferFromWarehouse", "Manufacture" }.Contains(
                    command.SourceType, StringComparer.Ordinal) ||
                command.MinimumQuantity < 0 || command.MaximumQuantity < 0 ||
                command.ReorderPoint < 0 || command.SafetyStock < 0 ||
                command.MaximumQuantity < command.MinimumQuantity || command.OrderMultiple <= 0 ||
                command.LeadTimeDays < 0)
                return InventoryPostingResult.Failure("Aturan quantity Reorder Policy tidak valid.");
            if (await db.ReorderPolicies.AnyAsync(
                    x => x.Id != item.Id && x.IsActive &&
                         x.ProductId == command.ProductId &&
                         x.WarehouseId == command.WarehouseId,
                    cancellationToken))
                return InventoryPostingResult.Failure(
                    "Reorder Policy Product-Warehouse sudah tersedia.");
            if (command.SourceType == "TransferFromWarehouse" &&
                (!command.DestinationWarehouseId.HasValue ||
                 command.DestinationWarehouseId == command.WarehouseId ||
                 !await db.Warehouses.AnyAsync(
                     x => x.Id == command.DestinationWarehouseId && x.IsActive,
                     cancellationToken)))
                return InventoryPostingResult.Failure("Source warehouse transfer harus berbeda.");
            item.ProductId = command.ProductId.Value;
            item.WarehouseId = command.WarehouseId;
            item.Method = command.Method?.Trim() ?? "MinMax";
            item.MinimumQuantity = command.MinimumQuantity;
            item.MaximumQuantity = command.MaximumQuantity;
            item.ReorderPoint = command.ReorderPoint;
            item.SafetyStock = command.SafetyStock;
            item.OrderMultiple = command.OrderMultiple;
            item.LeadTimeDays = command.LeadTimeDays;
            item.SourceType = command.SourceType?.Trim() ?? "Purchase";
            item.SourceWarehouseId = item.SourceType == "TransferFromWarehouse"
                ? command.DestinationWarehouseId : null;
            item.UpdatedAt = DateTime.UtcNow;
            item.Version++;
            await db.SaveChangesAsync(cancellationToken);
            await audit.WriteAsync(principal, "UPDATE", PermissionResources.Inventory,
                item.Id.ToString(), "mengubah Reorder Policy.",
                cancellationToken: cancellationToken);
            return InventoryPostingResult.Success(item.Id, "Reorder Policy", item.Version);
        }

        return InventoryPostingResult.Failure("Record Inventory ini tidak mendukung edit langsung.");
    }

    public async Task<InventoryPostingResult> SubmitAdjustmentAsync(
        Guid adjustmentId,
        long baseVersion,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default)
    {
        if (!await CanAsync(principal, PermissionActions.Submit))
        {
            return InventoryPostingResult.Failure(
                "Tidak memiliki akses submit Inventory Adjustment.");
        }

        var adjustment = await db.InventoryAdjustments.SingleOrDefaultAsync(
            x => x.Id == adjustmentId,
            cancellationToken);
        if (adjustment is null)
        {
            return InventoryPostingResult.Failure("Inventory Adjustment tidak ditemukan.");
        }
        if (adjustment.Version != baseVersion)
        {
            return VersionConflict(adjustment);
        }
        if (adjustment.Status != InventoryAdjustmentStatuses.Draft)
        {
            return InventoryPostingResult.Failure(
                "Hanya Inventory Adjustment Draft yang dapat disubmit.");
        }

        var reason = await db.InventoryAdjustmentReasons.AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == adjustment.ReasonId, cancellationToken);
        if (reason is null || !reason.IsActive)
        {
            return InventoryPostingResult.Failure(
                "Adjustment Reason wajib aktif sebelum submit.");
        }
        if (!await db.InventoryAdjustmentLines.AsNoTracking().AnyAsync(
                x => x.InventoryAdjustmentId == adjustment.Id,
                cancellationToken))
        {
            return InventoryPostingResult.Failure(
                "Inventory Adjustment wajib memiliki line sebelum submit.");
        }
        if (adjustment.AdjustmentType != reason.AllowedType)
        {
            return InventoryPostingResult.Failure(
                "Adjustment Type harus sama dengan Allowed Type reason.");
        }

        var before = Snapshot(adjustment);
        adjustment.Status = reason.RequiresApproval
            ? InventoryAdjustmentStatuses.PendingApproval
            : InventoryAdjustmentStatuses.Approved;
        adjustment.Version++;
        await db.SaveChangesAsync(cancellationToken);

        await audit.WriteAsync(
            principal,
            "SUBMIT",
            PermissionResources.Inventory,
            adjustment.Id.ToString(),
            $"submit Inventory Adjustment {adjustment.Number}.",
            before,
            Snapshot(adjustment),
            cancellationToken: cancellationToken);
        return InventoryPostingResult.Success(
            adjustment.Id,
            adjustment.Number,
            adjustment.Version);
    }

    public async Task<InventoryPostingResult> ApproveAdjustmentAsync(
        Guid adjustmentId,
        long baseVersion,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default)
    {
        if (!await CanAsync(principal, PermissionActions.Approve))
        {
            return InventoryPostingResult.Failure(
                "Tidak memiliki akses approve Inventory Adjustment.");
        }

        var adjustment = await db.InventoryAdjustments.SingleOrDefaultAsync(
            x => x.Id == adjustmentId,
            cancellationToken);
        if (adjustment is null)
        {
            return InventoryPostingResult.Failure("Inventory Adjustment tidak ditemukan.");
        }
        if (adjustment.Version != baseVersion)
        {
            return VersionConflict(adjustment);
        }
        if (adjustment.Status != InventoryAdjustmentStatuses.PendingApproval)
        {
            return InventoryPostingResult.Failure(
                "Hanya Inventory Adjustment PendingApproval yang dapat diapprove.");
        }

        var before = Snapshot(adjustment);
        adjustment.Status = InventoryAdjustmentStatuses.Approved;
        adjustment.Version++;
        await db.SaveChangesAsync(cancellationToken);

        await audit.WriteAsync(
            principal,
            "APPROVE",
            PermissionResources.Inventory,
            adjustment.Id.ToString(),
            $"approve Inventory Adjustment {adjustment.Number}.",
            before,
            Snapshot(adjustment),
            cancellationToken: cancellationToken);
        return InventoryPostingResult.Success(
            adjustment.Id,
            adjustment.Number,
            adjustment.Version);
    }

    public async Task<InventoryPostingResult> PostAdjustmentAsync(
        Guid adjustmentId,
        long baseVersion,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default)
    {
        if (!await CanAsync(principal, PermissionActions.Post))
        {
            return InventoryPostingResult.Failure(
                "Tidak memiliki akses post Inventory Adjustment.");
        }

        var adjustment = await db.InventoryAdjustments.SingleOrDefaultAsync(
            x => x.Id == adjustmentId,
            cancellationToken);
        if (adjustment is null)
        {
            return InventoryPostingResult.Failure("Inventory Adjustment tidak ditemukan.");
        }
        if (adjustment.Version != baseVersion)
        {
            return VersionConflict(adjustment);
        }
        if (adjustment.Status != InventoryAdjustmentStatuses.Approved)
        {
            return InventoryPostingResult.Failure(
                "Hanya Inventory Adjustment Approved yang dapat diposting.");
        }

        var reason = await db.InventoryAdjustmentReasons.AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == adjustment.ReasonId, cancellationToken);
        if (reason is null || !reason.IsActive)
        {
            return InventoryPostingResult.Failure(
                "Adjustment Reason wajib aktif sebelum posting.");
        }
        if (adjustment.AdjustmentType != reason.AllowedType)
        {
            return InventoryPostingResult.Failure(
                "Adjustment Type harus sama dengan Allowed Type reason.");
        }
        if (!InventoryAdjustmentTypes.IsQuantityPostingSupported(
                adjustment.AdjustmentType))
        {
            return InventoryPostingResult.Failure(
                "Posting quantity baru mendukung adjustment Increase, InitialBalance, Decrease, dan Disposal.");
        }

        var lines = await db.InventoryAdjustmentLines
            .Where(x => x.InventoryAdjustmentId == adjustment.Id)
            .OrderBy(x => x.LineNumber)
            .ToListAsync(cancellationToken);
        if (lines.Count == 0)
        {
            return InventoryPostingResult.Failure(
                "Inventory Adjustment wajib memiliki line sebelum posting.");
        }

        var warehouse = await db.Warehouses.AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == adjustment.WarehouseId, cancellationToken);
        if (warehouse is null || !warehouse.IsActive)
        {
            return InventoryPostingResult.Failure(
                "Warehouse Adjustment wajib aktif sebelum posting.");
        }

        var validation = await BuildPostingPlanAsync(
            adjustment,
            warehouse.AllowNegativeStock,
            lines,
            cancellationToken);
        if (validation.Errors.Count > 0)
        {
            return InventoryPostingResult.Failure(validation.Errors);
        }
        if (validation.Plans.All(x => x.QuantityDelta == 0m))
        {
            return InventoryPostingResult.Failure(
                "Inventory Adjustment tidak memiliki variance quantity untuk diposting.");
        }

        var before = new
        {
            Adjustment = Snapshot(adjustment),
            Lines = lines.Select(Snapshot).ToArray(),
            Balances = validation.Plans.Select(x => Snapshot(x.Balance)).ToArray()
        };
        var now = DateTime.UtcNow;
        foreach (var plan in validation.Plans)
        {
            if (plan.Balance is null)
            {
                plan.Balance = new StockBalance
                {
                    ProductId = plan.Line.ProductId,
                    WarehouseId = adjustment.WarehouseId
                };
                db.StockBalances.Add(plan.Balance);
            }

            plan.Balance.OnHandQuantity += plan.QuantityDelta;
            plan.Balance.UpdatedAt = now;
            plan.Balance.Version++;
            if (plan.Lot is not null)
            {
                ApplyCountedUnit(plan.Lot, plan.QuantityDelta, plan.Balance, adjustment.AdjustmentDate, "InventoryAdjustment", adjustment.Id, plan.Line.Id, adjustment.Number, warehouse.BranchId, principal);
            }
            if (plan.QuantityDelta != 0m)
            {
                db.StockLedgerEntries.Add(new StockLedgerEntry
                {
                    ProductId = plan.Line.ProductId,
                    WarehouseId = adjustment.WarehouseId,
                    StockLotSerialId = plan.Line.StockLotSerialId,
                    MovementType = plan.QuantityDelta > 0m
                        ? "AdjustmentIncrease"
                        : "AdjustmentDecrease",
                    SourceType = "InventoryAdjustment",
                    SourceNumber = adjustment.Number,
                    Quantity = plan.QuantityDelta,
                    UnitCost = plan.Lot?.TrackingType == "Serial" ? plan.Lot.UnitCost : plan.Line.UnitCost,
                    PostedAt = adjustment.AdjustmentDate.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc),
                    IdempotencyKey =
                        $"inventory-adjustment:{adjustment.Id:N}:{plan.Line.Id:N}"
                });
            }
        }

        adjustment.Status = InventoryAdjustmentStatuses.Posted;
        adjustment.Version++;
        await db.SaveChangesAsync(cancellationToken);

        await audit.WriteAsync(
            principal,
            "POST",
            PermissionResources.Inventory,
            adjustment.Id.ToString(),
            $"post Inventory Adjustment {adjustment.Number}.",
            before,
            new
            {
                Adjustment = Snapshot(adjustment),
                Lines = lines.Select(Snapshot).ToArray(),
                Balances = validation.Plans.Select(x => Snapshot(x.Balance)).ToArray()
            },
            cancellationToken: cancellationToken);
        return InventoryPostingResult.Success(
            adjustment.Id,
            adjustment.Number,
            adjustment.Version);
    }

    public async Task<InventoryPostingResult> ShipTransferAsync(
        Guid transferId,
        long baseVersion,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default)
    {
        if (!await CanAsync(principal, PermissionActions.Post) ||
            !await TransferFieldsAllowedAsync(principal, false, cancellationToken))
        {
            return InventoryPostingResult.Failure(
                "Tidak memiliki akses ship Inventory Transfer.");
        }
        using var scope = new RecordCommandScope(db, PermissionResources.Inventory, PermissionActions.Post);

        var transfer = await db.InventoryTransfers.SingleOrDefaultAsync(
            x => x.Id == transferId,
            cancellationToken);
        if (transfer is null)
        {
            return InventoryPostingResult.Failure("Inventory Transfer tidak ditemukan.");
        }
        if (transfer.Version != baseVersion)
        {
            return VersionConflict(transfer);
        }
        if (transfer.Status != InventoryTransferStatuses.Draft)
        {
            return InventoryPostingResult.Failure(
                "Hanya Inventory Transfer Draft yang dapat diship.");
        }
        if (transfer.TransferDate > await BusinessDateClock.CompanyTodayAsync(db, cancellationToken))
            return InventoryPostingResult.Failure("Transfer date cannot be after the company business date.");
        if (transfer.SourceWarehouseId == transfer.DestinationWarehouseId)
        {
            return InventoryPostingResult.Failure(
                "Source dan destination warehouse harus berbeda.");
        }

        var warehouses = await db.Warehouses.AsNoTracking()
            .Where(x => x.Id == transfer.SourceWarehouseId ||
                        x.Id == transfer.DestinationWarehouseId)
            .ToListAsync(cancellationToken);
        var sourceWarehouse = warehouses.SingleOrDefault(
            x => x.Id == transfer.SourceWarehouseId);
        var destinationWarehouse = warehouses.SingleOrDefault(
            x => x.Id == transfer.DestinationWarehouseId);
        if (sourceWarehouse is null || !sourceWarehouse.IsActive)
        {
            return InventoryPostingResult.Failure(
                "Source Warehouse Transfer wajib aktif sebelum ship.");
        }
        if (destinationWarehouse is null || !destinationWarehouse.IsActive)
        {
            return InventoryPostingResult.Failure(
                "Destination Warehouse Transfer wajib aktif sebelum ship.");
        }
        foreach (var warehouse in warehouses)
            if (!await TransferWarehouseAllowedAsync(principal, warehouse.BranchId, warehouse.Id, cancellationToken))
                return InventoryPostingResult.Failure("Warehouse transfer berada di luar scope Post Anda.");

        var lines = await db.InventoryTransferLines
            .Where(x => x.InventoryTransferId == transfer.Id)
            .OrderBy(x => x.LineNumber)
            .ToListAsync(cancellationToken);
        if (lines.Count == 0)
        {
            return InventoryPostingResult.Failure(
                "Inventory Transfer wajib memiliki line sebelum ship.");
        }

        var validation = await BuildTransferShipPlanAsync(
            transfer,
            sourceWarehouse.AllowNegativeStock,
            lines,
            cancellationToken);
        if (validation.Errors.Count > 0)
        {
            return InventoryPostingResult.Failure(validation.Errors);
        }

        var before = new
        {
            Transfer = Snapshot(transfer),
            Lines = lines.Select(Snapshot).ToArray(),
            Balances = validation.Plans
                .SelectMany(x => new[]
                {
                    Snapshot(x.SourceBalance),
                    Snapshot(x.DestinationBalance)
                })
                .ToArray()
        };
        var now = DateTime.UtcNow;
        foreach (var plan in validation.Plans)
        {
            if (plan.SourceBalance is null)
            {
                plan.SourceBalance = new StockBalance
                {
                    ProductId = plan.Line.ProductId,
                    WarehouseId = transfer.SourceWarehouseId
                };
                db.StockBalances.Add(plan.SourceBalance);
            }
            if (plan.DestinationBalance is null)
            {
                plan.DestinationBalance = new StockBalance
                {
                    ProductId = plan.Line.ProductId,
                    WarehouseId = transfer.DestinationWarehouseId
                };
                db.StockBalances.Add(plan.DestinationBalance);
            }

            plan.SourceBalance.OnHandQuantity -= plan.Line.RequestedQuantity;
            plan.SourceBalance.UpdatedAt = now;
            plan.SourceBalance.Version++;
            plan.DestinationBalance.InTransitQuantity += plan.Line.RequestedQuantity;
            plan.DestinationBalance.UpdatedAt = now;
            plan.DestinationBalance.Version++;
            plan.Line.ShippedQuantity = plan.Line.RequestedQuantity;
            plan.Line.ReceivedQuantity = 0m;
            db.StockLedgerEntries.Add(new StockLedgerEntry
            {
                ProductId = plan.Line.ProductId,
                WarehouseId = transfer.SourceWarehouseId,
                MovementType = "TransferShip",
                SourceType = "InventoryTransfer",
                SourceNumber = transfer.Number,
                Quantity = -plan.Line.RequestedQuantity,
                UnitCost = 0m,
                PostedAt = transfer.TransferDate.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc),
                IdempotencyKey =
                    $"inventory-transfer:ship:{transfer.Id:N}:{plan.Line.Id:N}"
            });
        }

        transfer.Status = InventoryTransferStatuses.InTransit;
        transfer.Version++;
        await db.SaveChangesAsync(cancellationToken);

        await audit.WriteAsync(
            principal,
            "SHIP",
            PermissionResources.Inventory,
            transfer.Id.ToString(),
            $"ship Inventory Transfer {transfer.Number}.",
            before,
            new
            {
                Transfer = Snapshot(transfer),
                Lines = lines.Select(Snapshot).ToArray(),
                Balances = validation.Plans
                    .SelectMany(x => new[]
                    {
                        Snapshot(x.SourceBalance),
                        Snapshot(x.DestinationBalance)
                    })
                    .ToArray()
            },
            cancellationToken: cancellationToken);
        return InventoryPostingResult.Success(
            transfer.Id,
            transfer.Number,
            transfer.Version);
    }

    public async Task<InventoryPostingResult> PostStockCountAsync(
        Guid stockCountId,
        long baseVersion,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default)
    {
        if (!await CanAsync(principal, PermissionActions.Post))
        {
            return InventoryPostingResult.Failure(
                "Tidak memiliki akses post Inventory Stock Count.");
        }

        var stockCount = await db.InventoryStockCounts.SingleOrDefaultAsync(
            x => x.Id == stockCountId,
            cancellationToken);
        if (stockCount is null)
        {
            return InventoryPostingResult.Failure("Inventory Stock Count tidak ditemukan.");
        }
        if (stockCount.Version != baseVersion)
        {
            return VersionConflict(stockCount);
        }
        if (stockCount.Status != InventoryStockCountStatuses.Draft)
        {
            return InventoryPostingResult.Failure(
                "Hanya Inventory Stock Count Draft yang dapat diposting.");
        }

        var warehouse = await db.Warehouses.AsNoTracking()
            .SingleOrDefaultAsync(
                x => x.Id == stockCount.WarehouseId,
                cancellationToken);
        if (warehouse is null || !warehouse.IsActive)
        {
            return InventoryPostingResult.Failure(
                "Warehouse Stock Count wajib aktif sebelum posting.");
        }

        var lines = await db.InventoryStockCountLines
            .Where(x => x.InventoryStockCountId == stockCount.Id)
            .OrderBy(x => x.LineNumber)
            .ToListAsync(cancellationToken);
        if (lines.Count == 0)
        {
            return InventoryPostingResult.Failure(
                "Inventory Stock Count wajib memiliki line sebelum posting.");
        }

        var validation = await BuildStockCountPostingPlanAsync(
            stockCount,
            warehouse.AllowNegativeStock,
            lines,
            cancellationToken);
        if (validation.Errors.Count > 0)
        {
            return InventoryPostingResult.Failure(validation.Errors);
        }

        var before = new
        {
            StockCount = Snapshot(stockCount),
            Lines = lines.Select(Snapshot).ToArray(),
            Balances = validation.Plans.Select(x => Snapshot(x.Balance)).ToArray()
        };
        var now = DateTime.UtcNow;
        foreach (var plan in validation.Plans)
        {
            if (plan.QuantityDelta != 0m && plan.Balance is null)
            {
                plan.Balance = new StockBalance
                {
                    ProductId = plan.Line.ProductId,
                    WarehouseId = stockCount.WarehouseId
                };
                db.StockBalances.Add(plan.Balance);
            }

            if (plan.Balance is not null)
            {
                plan.Balance.OnHandQuantity += plan.QuantityDelta;
                plan.Balance.UpdatedAt = now;
                plan.Balance.Version++;
            }
            if (plan.Lot is not null)
            {
                var branchId = await db.Warehouses.Where(x => x.Id == stockCount.WarehouseId).Select(x => x.BranchId).SingleAsync(cancellationToken);
                ApplyCountedUnit(plan.Lot, plan.QuantityDelta, plan.Balance!, stockCount.CountDate, "InventoryStockCount", stockCount.Id, plan.Line.Id, stockCount.Number, branchId, principal);
            }
            if (plan.QuantityDelta != 0m)
            {
                db.StockLedgerEntries.Add(new StockLedgerEntry
                {
                    ProductId = plan.Line.ProductId,
                    WarehouseId = stockCount.WarehouseId,
                    StockLotSerialId = plan.Line.StockLotSerialId,
                    MovementType = plan.QuantityDelta > 0m
                        ? "StockCountIncrease"
                        : "StockCountDecrease",
                    SourceType = "InventoryStockCount",
                    SourceNumber = stockCount.Number,
                    Quantity = plan.QuantityDelta,
                    UnitCost = plan.Lot?.UnitCost ?? 0m,
                    PostedAt = stockCount.CountDate.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc),
                    IdempotencyKey =
                        $"inventory-stock-count:{stockCount.Id:N}:{plan.Line.Id:N}"
                });
            }
        }

        stockCount.Status = InventoryStockCountStatuses.Posted;
        stockCount.Version++;
        await db.SaveChangesAsync(cancellationToken);

        await audit.WriteAsync(
            principal,
            "POST",
            PermissionResources.Inventory,
            stockCount.Id.ToString(),
            $"post Inventory Stock Count {stockCount.Number}.",
            before,
            new
            {
                StockCount = Snapshot(stockCount),
                Lines = lines.Select(Snapshot).ToArray(),
                Balances = validation.Plans.Select(x => Snapshot(x.Balance)).ToArray()
            },
            cancellationToken: cancellationToken);
        return InventoryPostingResult.Success(
            stockCount.Id,
            stockCount.Number,
            stockCount.Version);
    }

    public async Task<InventoryPostingResult> RecountStockCountAsync(
        Guid stockCountId,
        long baseVersion,
        IReadOnlyList<RecountStockCountLineCommand> lines,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default)
    {
        if (!await CanAsync(principal, PermissionActions.Edit))
        {
            return InventoryPostingResult.Failure(
                "Tidak memiliki akses recount Inventory Stock Count.");
        }
        if (lines.Count == 0)
        {
            return InventoryPostingResult.Failure(
                "Recount wajib memiliki minimal satu line.");
        }

        var stockCount = await db.InventoryStockCounts.SingleOrDefaultAsync(
            x => x.Id == stockCountId,
            cancellationToken);
        if (stockCount is null)
        {
            return InventoryPostingResult.Failure("Inventory Stock Count tidak ditemukan.");
        }
        if (stockCount.Version != baseVersion)
        {
            return VersionConflict(stockCount);
        }
        if (stockCount.Status != InventoryStockCountStatuses.Draft)
        {
            return InventoryPostingResult.Failure(
                "Hanya Inventory Stock Count Draft yang dapat direcount.");
        }

        var duplicateLineIds = lines
            .GroupBy(x => x.StockCountLineId)
            .Where(x => x.Count() > 1)
            .Select(x => x.Key)
            .ToArray();
        if (duplicateLineIds.Length > 0)
        {
            return InventoryPostingResult.Failure(
                "Line Stock Count tidak boleh direcount ganda pada command yang sama.");
        }
        if (lines.Any(x => x.CountedQuantity < 0m))
        {
            return InventoryPostingResult.Failure(
                "Counted quantity recount tidak boleh negatif.");
        }

        var lineIds = lines.Select(x => x.StockCountLineId).ToArray();
        var existingLines = await db.InventoryStockCountLines
            .Where(x =>
                x.InventoryStockCountId == stockCount.Id &&
                lineIds.Contains(x.Id))
            .OrderBy(x => x.LineNumber)
            .ToListAsync(cancellationToken);
        if (existingLines.Count != lines.Count)
        {
            return InventoryPostingResult.Failure(
                "Line Stock Count tidak lengkap atau tidak valid.");
        }

        var before = new
        {
            StockCount = Snapshot(stockCount),
            Lines = existingLines.Select(Snapshot).ToArray()
        };
        var recountByLineId = lines.ToDictionary(
            x => x.StockCountLineId,
            x => x.CountedQuantity);
        foreach (var line in existingLines)
        {
            line.CountedQuantity = recountByLineId[line.Id];
            line.RecountNo++;
        }
        stockCount.Version++;
        await db.SaveChangesAsync(cancellationToken);

        await audit.WriteAsync(
            principal,
            "RECOUNT",
            PermissionResources.Inventory,
            stockCount.Id.ToString(),
            $"recount Inventory Stock Count {stockCount.Number}.",
            before,
            new
            {
                StockCount = Snapshot(stockCount),
                Lines = existingLines.Select(Snapshot).ToArray()
            },
            cancellationToken: cancellationToken);
        return InventoryPostingResult.Success(
            stockCount.Id,
            stockCount.Number,
            stockCount.Version);
    }

    private async Task<PostingValidation> BuildPostingPlanAsync(
        InventoryAdjustment adjustment,
        bool allowNegativeStock,
        IReadOnlyList<InventoryAdjustmentLine> lines,
        CancellationToken cancellationToken)
    {
        var errors = new List<string>();
        var plans = new List<PostingPlan>();
        var duplicateKeys = lines
            .GroupBy(x => new { x.ProductId, x.StockLotSerialId })
            .Where(x => x.Count() > 1)
            .Select(x => x.First().LineNumber)
            .ToArray();
        if (duplicateKeys.Length > 0)
        {
            errors.Add(
                "Inventory Adjustment tidak boleh memiliki duplicate product/lot line.");
        }

        foreach (var line in lines)
        {
            var productExists = await db.Products.AsNoTracking().AnyAsync(
                x => x.Id == line.ProductId &&
                     x.IsActive &&
                     x.IsInventoryItem,
                cancellationToken);
            if (!productExists)
            {
                errors.Add($"Line {line.LineNumber}: product inventory tidak valid.");
                continue;
            }

            var delta = line.VarianceQuantity;
            if (InventoryAdjustmentTypes.IsQuantityIncrease(
                    adjustment.AdjustmentType) &&
                delta < 0m)
            {
                errors.Add(
                    $"Line {line.LineNumber}: variance harus positif untuk adjustment {adjustment.AdjustmentType}.");
            }
            if (InventoryAdjustmentTypes.IsQuantityDecrease(
                    adjustment.AdjustmentType) &&
                delta > 0m)
            {
                errors.Add(
                    $"Line {line.LineNumber}: variance harus negatif untuk adjustment {adjustment.AdjustmentType}.");
            }

            var balance = await db.StockBalances.SingleOrDefaultAsync(
                x => x.ProductId == line.ProductId &&
                     x.WarehouseId == adjustment.WarehouseId,
                cancellationToken);
            StockLotSerial? lot = null;
            if (line.StockLotSerialId.HasValue)
            {
                lot = await db.StockLotSerials.SingleOrDefaultAsync(
                    x => x.Id == line.StockLotSerialId &&
                         x.ProductId == line.ProductId &&
                         x.WarehouseId == adjustment.WarehouseId,
                    cancellationToken);
                if (lot is null)
                {
                    errors.Add($"Line {line.LineNumber}: lot/serial tidak valid.");
                    continue;
                }
                if (lot.Quantity != line.SystemQuantity)
                {
                    errors.Add(
                        $"Line {line.LineNumber}: system quantity lot/serial sudah berubah.");
                }
                if (!allowNegativeStock &&
                    lot.Quantity + delta < 0m)
                {
                    errors.Add(
                        $"Line {line.LineNumber}: posting membuat lot/serial negatif.");
                }
            }
            else if ((balance?.OnHandQuantity ?? 0m) != line.SystemQuantity)
            {
                errors.Add(
                    $"Line {line.LineNumber}: system quantity stock balance sudah berubah.");
            }

            var unitError = await ValidateCountedUnitAsync(line.ProductId, lot, delta, adjustment.AdjustmentDate, cancellationToken);
            if (unitError is not null) errors.Add($"Line {line.LineNumber}: {unitError}");

            if (!allowNegativeStock &&
                (balance?.OnHandQuantity ?? 0m) + delta < 0m)
            {
                errors.Add(
                    $"Line {line.LineNumber}: posting membuat stock balance negatif.");
            }

            plans.Add(new PostingPlan(line, balance, lot, delta));
        }

        foreach (var group in plans.GroupBy(x => x.Line.ProductId))
        {
            var available = group.First().Balance?.AvailableQuantity ?? 0;
            var reduction = group.Where(x => x.QuantityDelta < 0).Sum(x => -x.QuantityDelta);
            var blocked = group.Count(x => x.QuantityDelta < 0 && x.Lot?.TrackingType == "Serial" && x.Lot.Status == "Blocked");
            if (reduction > available + blocked && (!allowNegativeStock || group.Any(x => x.Lot?.TrackingType == "Serial") || group.First().Balance is { ReservedQuantity: > 0 } or { QuarantineQuantity: > 0 } or { BlockedQuantity: > 0 })) errors.Add("Penyesuaian mengurangi stok yang direservasi atau dikarantina.");
        }
        return new PostingValidation(plans, errors);
    }

    private async Task<TransferShipValidation> BuildTransferShipPlanAsync(
        InventoryTransfer transfer,
        bool allowNegativeStock,
        IReadOnlyList<InventoryTransferLine> lines,
        CancellationToken cancellationToken)
    {
        var errors = new List<string>();
        var plans = new List<TransferShipPlan>();
        var duplicateProducts = lines
            .GroupBy(x => x.ProductId)
            .Where(x => x.Count() > 1)
            .Select(x => x.First().LineNumber)
            .ToArray();
        if (duplicateProducts.Length > 0)
        {
            errors.Add(
                "Inventory Transfer tidak boleh memiliki duplicate product line.");
        }

        var productIds = lines.Select(x => x.ProductId).Distinct().ToArray();
        var sourceBalances = await db.StockBalances
            .Where(x => productIds.Contains(x.ProductId) &&
                        x.WarehouseId == transfer.SourceWarehouseId)
            .ToDictionaryAsync(x => x.ProductId, cancellationToken);
        var destinationBalances = await db.StockBalances
            .Where(x => productIds.Contains(x.ProductId) &&
                        x.WarehouseId == transfer.DestinationWarehouseId)
            .ToDictionaryAsync(x => x.ProductId, cancellationToken);

        foreach (var line in lines)
        {
            var productExists = await db.Products.AsNoTracking().AnyAsync(
                x => x.Id == line.ProductId &&
                     x.IsActive &&
                     x.IsInventoryItem,
                cancellationToken);
            if (!productExists)
            {
                errors.Add($"Line {line.LineNumber}: product inventory tidak valid.");
                continue;
            }
            if (await db.Products.AnyAsync(x => x.Id == line.ProductId && (x.TrackingType == "Serial" || x.TrackingType == "Lot"), cancellationToken))
                errors.Add($"Line {line.LineNumber}: transfer lot/serial memerlukan rincian unit; gunakan operasi unit untuk serial.");
            if (line.RequestedQuantity <= 0m)
            {
                errors.Add($"Line {line.LineNumber}: requested quantity harus lebih dari 0.");
            }
            if (line.ShippedQuantity != 0m || line.ReceivedQuantity != 0m)
            {
                errors.Add(
                    $"Line {line.LineNumber}: transfer Draft belum boleh memiliki shipped/received quantity.");
            }

            sourceBalances.TryGetValue(line.ProductId, out var sourceBalance);
            destinationBalances.TryGetValue(line.ProductId, out var destinationBalance);
            if (!allowNegativeStock &&
                (sourceBalance?.OnHandQuantity ?? 0m) - line.RequestedQuantity < 0m)
            {
                errors.Add(
                    $"Line {line.LineNumber}: ship membuat source stock balance negatif.");
            }
            if ((sourceBalance?.AvailableQuantity ?? 0m) < line.RequestedQuantity &&
                (!allowNegativeStock || sourceBalance is { ReservedQuantity: > 0 } or { QuarantineQuantity: > 0 } or { BlockedQuantity: > 0 }))
                errors.Add($"Line {line.LineNumber}: quantity melebihi stok tersedia; stok reservasi, karantina atau blokir tidak dapat dikirim.");
            plans.Add(new TransferShipPlan(
                line,
                sourceBalance,
                destinationBalance));
        }

        return new TransferShipValidation(plans, errors);
    }

    private async Task<StockCountPostingValidation> BuildStockCountPostingPlanAsync(
        InventoryStockCount stockCount,
        bool allowNegativeStock,
        IReadOnlyList<InventoryStockCountLine> lines,
        CancellationToken cancellationToken)
    {
        var errors = new List<string>();
        var plans = new List<StockCountPostingPlan>();
        var duplicateKeys = lines
            .GroupBy(x => new { x.ProductId, x.StockLotSerialId })
            .Where(x => x.Count() > 1)
            .Select(x => x.First().LineNumber)
            .ToArray();
        if (duplicateKeys.Length > 0)
        {
            errors.Add(
                "Inventory Stock Count tidak boleh memiliki duplicate product/lot line.");
        }

        foreach (var line in lines)
        {
            var productExists = await db.Products.AsNoTracking().AnyAsync(
                x => x.Id == line.ProductId &&
                     x.IsActive &&
                     x.IsInventoryItem,
                cancellationToken);
            if (!productExists)
            {
                errors.Add($"Line {line.LineNumber}: product inventory tidak valid.");
                continue;
            }
            if (line.CountedQuantity < 0m)
            {
                errors.Add($"Line {line.LineNumber}: counted quantity tidak boleh negatif.");
            }

            var delta = line.VarianceQuantity;
            var balance = await db.StockBalances.SingleOrDefaultAsync(
                x => x.ProductId == line.ProductId &&
                     x.WarehouseId == stockCount.WarehouseId,
                cancellationToken);
            StockLotSerial? lot = null;
            if (line.StockLotSerialId.HasValue)
            {
                lot = await db.StockLotSerials.SingleOrDefaultAsync(
                    x => x.Id == line.StockLotSerialId &&
                         x.ProductId == line.ProductId &&
                         x.WarehouseId == stockCount.WarehouseId,
                    cancellationToken);
                if (lot is null)
                {
                    errors.Add($"Line {line.LineNumber}: lot/serial tidak valid.");
                    continue;
                }
                if (lot.Quantity != line.SystemQuantity)
                {
                    errors.Add(
                        $"Line {line.LineNumber}: system quantity lot/serial sudah berubah.");
                }
                if (!allowNegativeStock && lot.Quantity + delta < 0m)
                {
                    errors.Add(
                        $"Line {line.LineNumber}: posting membuat lot/serial negatif.");
                }
            }
            else if ((balance?.OnHandQuantity ?? 0m) != line.SystemQuantity)
            {
                errors.Add(
                    $"Line {line.LineNumber}: system quantity stock balance sudah berubah.");
            }

            var unitError = await ValidateCountedUnitAsync(line.ProductId, lot, delta, stockCount.CountDate, cancellationToken);
            if (unitError is not null) errors.Add($"Line {line.LineNumber}: {unitError}");

            if (!allowNegativeStock &&
                (balance?.OnHandQuantity ?? 0m) + delta < 0m)
            {
                errors.Add(
                    $"Line {line.LineNumber}: posting membuat stock balance negatif.");
            }

            plans.Add(new StockCountPostingPlan(line, balance, lot, delta));
        }

        foreach (var group in plans.GroupBy(x => x.Line.ProductId))
        {
            var available = group.First().Balance?.AvailableQuantity ?? 0;
            var reduction = group.Where(x => x.QuantityDelta < 0).Sum(x => -x.QuantityDelta);
            var blocked = group.Count(x => x.QuantityDelta < 0 && x.Lot?.TrackingType == "Serial" && x.Lot.Status == "Blocked");
            if (reduction > available + blocked && (!allowNegativeStock || group.Any(x => x.Lot?.TrackingType == "Serial") || group.First().Balance is { ReservedQuantity: > 0 } or { QuarantineQuantity: > 0 } or { BlockedQuantity: > 0 })) errors.Add("Selisih stok mengurangi stok yang direservasi atau dikarantina.");
        }
        return new StockCountPostingValidation(plans, errors);
    }

    private Task<bool> CanAsync(ClaimsPrincipal principal, string action) =>
        permissionChecker.HasPermissionAsync(
            principal,
            PermissionResources.Inventory,
            action);

    private static string? Clean(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static InventoryPostingResult VersionConflict(
        InventoryAdjustment adjustment) =>
        InventoryPostingResult.Failure(
            $"VERSION_CONFLICT: Inventory Adjustment sudah berubah. Version saat ini {adjustment.Version}.");

    private static InventoryPostingResult VersionConflict(
        InventoryTransfer transfer) =>
        InventoryPostingResult.Failure(
            $"VERSION_CONFLICT: Inventory Transfer sudah berubah. Version saat ini {transfer.Version}.");

    private static InventoryPostingResult VersionConflict(
        InventoryStockCount stockCount) =>
        InventoryPostingResult.Failure(
            $"VERSION_CONFLICT: Inventory Stock Count sudah berubah. Version saat ini {stockCount.Version}.");

    private static object? Snapshot(StockBalance? balance) =>
        balance is null
            ? null
            : new
            {
                balance.Id,
                balance.ProductId,
                balance.WarehouseId,
                balance.OnHandQuantity,
                balance.ReservedQuantity,
                balance.InTransitQuantity,
                balance.QuarantineQuantity,
                balance.BlockedQuantity,
                balance.Version
            };

    private static object Snapshot(InventoryAdjustment adjustment) => new
    {
        adjustment.Id,
        adjustment.Number,
        adjustment.WarehouseId,
        adjustment.ReasonId,
        adjustment.AdjustmentDate,
        adjustment.AdjustmentType,
        adjustment.Status,
        adjustment.Note,
        adjustment.Version
    };

    private static object Snapshot(InventoryAdjustmentLine line) => new
    {
        line.Id,
        line.InventoryAdjustmentId,
        line.LineNumber,
        line.ProductId,
        line.StockLotSerialId,
        line.SystemQuantity,
        line.AdjustedQuantity,
        line.VarianceQuantity,
        line.UnitCost
    };

    private static object Snapshot(InventoryTransfer transfer) => new
    {
        transfer.Id,
        transfer.Number,
        transfer.SourceWarehouseId,
        transfer.DestinationWarehouseId,
        transfer.TransferDate,
        transfer.Status,
        transfer.Note,
        transfer.Version
    };

    private static object Snapshot(InventoryTransferLine line) => new
    {
        line.Id,
        line.InventoryTransferId,
        line.LineNumber,
        line.ProductId,
        line.Uom,
        line.RequestedQuantity,
        line.ShippedQuantity,
        line.ReceivedQuantity
    };

    private static object Snapshot(InventoryStockCount stockCount) => new
    {
        stockCount.Id,
        stockCount.Number,
        stockCount.WarehouseId,
        stockCount.CountDate,
        stockCount.CountType,
        stockCount.FreezePolicy,
        stockCount.IsBlindCount,
        stockCount.Status,
        stockCount.Version
    };

    private static object Snapshot(InventoryStockCountLine line) => new
    {
        line.Id,
        line.InventoryStockCountId,
        line.LineNumber,
        line.ProductId,
        line.StockLotSerialId,
        line.SystemQuantity,
        line.CountedQuantity,
        line.VarianceQuantity,
        line.RecountNo
    };

    private sealed class PostingPlan(
        InventoryAdjustmentLine line,
        StockBalance? balance,
        StockLotSerial? lot,
        decimal quantityDelta)
    {
        public InventoryAdjustmentLine Line { get; } = line;
        public StockBalance? Balance { get; set; } = balance;
        public StockLotSerial? Lot { get; } = lot;
        public decimal QuantityDelta { get; } = quantityDelta;
    }

    private sealed record PostingValidation(
        IReadOnlyList<PostingPlan> Plans,
        IReadOnlyList<string> Errors);

    private sealed class TransferShipPlan(
        InventoryTransferLine line,
        StockBalance? sourceBalance,
        StockBalance? destinationBalance)
    {
        public InventoryTransferLine Line { get; } = line;
        public StockBalance? SourceBalance { get; set; } = sourceBalance;
        public StockBalance? DestinationBalance { get; set; } = destinationBalance;
    }

    private sealed record TransferShipValidation(
        IReadOnlyList<TransferShipPlan> Plans,
        IReadOnlyList<string> Errors);

    private sealed class StockCountPostingPlan(
        InventoryStockCountLine line,
        StockBalance? balance,
        StockLotSerial? lot,
        decimal quantityDelta)
    {
        public InventoryStockCountLine Line { get; } = line;
        public StockBalance? Balance { get; set; } = balance;
        public StockLotSerial? Lot { get; } = lot;
        public decimal QuantityDelta { get; } = quantityDelta;
    }

    private sealed record StockCountPostingValidation(
        IReadOnlyList<StockCountPostingPlan> Plans,
        IReadOnlyList<string> Errors);
}
