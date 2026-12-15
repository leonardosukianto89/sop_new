using System.Security.Claims;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Sales;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;
using SOPDB.Inventory;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Core;
using SOPMODEL.Entities.Inventory;
using SOPMODEL.Entities.MasterData;
using SOPMODEL.Entities.Sales;
using SOPMODEL.Entities.Workflow;

namespace SOPDB.Sales;

public sealed partial class SalesOrderService(
    ApplicationDbContext db,
    IPermissionChecker permissionChecker,
    TransactionNumberService numberService,
    AuditService audit,
    SOPDB.Workflow.DocumentWorkflowBridge? workflows = null) : ISalesOrderService
{
    public const string SalesOrderDocumentType = "SALES_ORDER";
    public const string SalesGoodsIssueDocumentType = "SALES_GOODS_ISSUE";

    public async Task<SalesOrderResult> CreateFromQuotationAsync(
        CreateSalesOrderFromQuotationCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default)
    {
        if (!await CanAsync(principal, PermissionActions.Create))
        {
            return SalesOrderResult.Failure(
                "Tidak memiliki akses membuat Sales Order.");
        }
        var actorId = ActorId(principal);
        if (!actorId.HasValue)
        {
            return SalesOrderResult.Failure("Identitas actor tidak valid.");
        }
        if (command.IdempotencyKey?.Trim().Length > 100)
            return SalesOrderResult.Failure("Idempotency key maksimum 100 karakter.");
        var idempotencyKey = Clean(command.IdempotencyKey, 100);
        if (command.Quantities.Any(x => x.Key == Guid.Empty || x.Value < 0 || decimal.Round(x.Value, 4) != x.Value))
            return SalesOrderResult.Failure("Quantity wajib tidak negatif dan maksimum empat desimal.");
        var requestHash = CreateHash(command);
        if (!string.IsNullOrWhiteSpace(idempotencyKey))
        {
            var existing = await db.SalesOrders.AsNoTracking()
                .SingleOrDefaultAsync(
                    x => x.CreatedBy == actorId.Value &&
                         x.IdempotencyKey == idempotencyKey,
                    cancellationToken);
            if (existing is not null)
            {
                if (existing.CreateRequestHash is not null ? existing.CreateRequestHash != requestHash : !await LegacyCreateMatchesAsync(existing, command, cancellationToken))
                    return SalesOrderResult.Failure("Idempotency key sudah dipakai untuk payload berbeda.");
                return SalesOrderResult.Success(
                    existing.Id,
                    existing.Number,
                    existing.Version);
            }
        }

        NormalizedCreate normalized;
        try
        {
            normalized = await NormalizeCreateAsync(
                command,
                cancellationToken);
        }
        catch (InvalidOperationException exception)
        {
            return SalesOrderResult.Failure(exception.Message);
        }

        var now = DateTime.UtcNow;
        var order = new SalesOrder
        {
            QuotationId = normalized.Quotation.Id,
            CustomerId = normalized.Quotation.CustomerId,
            CurrencyId = normalized.Quotation.CurrencyId,
            CreatedBy = actorId.Value,
            SalesPriceListId = normalized.Quotation.SalesPriceListId,
            PaymentTermId = normalized.Quotation.PaymentTermId,
            Number = await numberService.NextAsync(
                SalesOrderDocumentType,
                "SO",
                4),
            Status = SalesOrderStatuses.Draft,
            OrderDate = normalized.OrderDate,
            ExchangeRate = normalized.Quotation.ExchangeRate,
            HeaderDiscountAmount = 0m,
            Notes = normalized.Notes,
            IdempotencyKey = idempotencyKey,
            CreateRequestHash = idempotencyKey is null ? null : requestHash,
            CustomData = "{}",
            CreatedAt = now,
            UpdatedAt = now,
            UpdatedBy = actorId.Value
        };
        db.SalesOrders.Add(order);
        db.SalesOrderQuotations.Add(new SalesOrderQuotation
        {
            SalesOrderId = order.Id,
            QuotationId = normalized.Quotation.Id,
            IsPrimary = true,
            LinkedAt = now,
            LinkedBy = actorId.Value
        });

        var lineNumber = 0;
        foreach (var source in normalized.Lines)
        {
            lineNumber++;
            var gross = source.Quantity * source.QuotationLine.BaseUnitPrice;
            var discount = Math.Round(
                gross * source.QuotationLine.DiscountPercent / 100m,
                2);
            var net = gross - discount;
            var tax = Math.Round(
                net * source.QuotationLine.TaxPercent / 100m,
                2);
            db.SalesOrderLines.Add(new SalesOrderLine
            {
                SalesOrderId = order.Id,
                QuotationLineId = source.QuotationLine.Id,
                ProductId = source.QuotationLine.ProductId,
                UnitOfMeasureId = source.QuotationLine.UnitOfMeasureId,
                WarehouseId = normalized.WarehouseId,
                LineNumber = lineNumber,
                Description = source.QuotationLine.Description,
                FulfillmentStatus = "Open",
                Quantity = source.Quantity,
                BaseUnitPrice = source.QuotationLine.BaseUnitPrice,
                UnitPrice = source.QuotationLine.UnitPrice,
                DiscountPercent = source.QuotationLine.DiscountPercent,
                DiscountAmount = discount,
                TaxPercent = source.QuotationLine.TaxPercent,
                TaxAmount = tax,
                LineTotal = net + tax
            });
        }
        await RecalculateAsync(order, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);

        await audit.WriteAsync(
            principal,
            "CREATE_FROM_QUOTATION",
            PermissionResources.SalesOrder,
            order.Id.ToString(),
            $"membuat Sales Order {order.Number} dari Quotation {normalized.Quotation.Number}.",
            after: Snapshot(order),
            cancellationToken: cancellationToken);
        return SalesOrderResult.Success(order.Id, order.Number, order.Version);
    }

    public async Task<SalesOrderResult> UpdateDetailsAsync(
        UpdateSalesOrderDetailsCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default)
    {
        if (!await CanAsync(principal, PermissionActions.Edit))
        {
            return SalesOrderResult.Failure(
                "Tidak memiliki akses mengubah Sales Order.");
        }
        var actorId = ActorId(principal);
        if (!actorId.HasValue)
        {
            return SalesOrderResult.Failure("Identitas actor tidak valid.");
        }
        var order = await LoadAsync(command.SalesOrderId, cancellationToken);
        if (order is null)
        {
            return SalesOrderResult.Failure("Sales Order tidak ditemukan.");
        }
        if (order.Version != command.BaseVersion)
        {
            return VersionConflict(order);
        }
        if (order.Status != SalesOrderStatuses.Draft)
        {
            return SalesOrderResult.Failure(
                "Detail hanya dapat diedit saat Sales Order Draft.");
        }

        NormalizedUpdate normalized;
        try
        {
            normalized = await NormalizeUpdateAsync(
                order,
                command,
                cancellationToken);
        }
        catch (InvalidOperationException exception)
        {
            return SalesOrderResult.Failure(exception.Message);
        }

        var before = Snapshot(order);
        order.SalesPriceListId = normalized.SalesPriceListId;
        order.PaymentTermId = normalized.PaymentTermId;
        order.OrderDate = normalized.OrderDate;
        order.ExchangeRate = normalized.ExchangeRate;
        order.Notes = normalized.Notes;
        Touch(order, actorId.Value);
        await db.SaveChangesAsync(cancellationToken);

        await audit.WriteAsync(
            principal,
            "UPDATE",
            PermissionResources.SalesOrder,
            order.Id.ToString(),
            $"mengubah detail Sales Order {order.Number}.",
            before,
            Snapshot(order),
            cancellationToken: cancellationToken);
        return SalesOrderResult.Success(order.Id, order.Number, order.Version);
    }

    public async Task<SalesOrderResult> SubmitAsync(
        SubmitSalesOrderCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default)
    {
        if (!await CanAsync(principal, PermissionActions.Submit))
        {
            return SalesOrderResult.Failure(
                "Tidak memiliki akses submit Sales Order.");
        }
        var actorId = ActorId(principal);
        if (!actorId.HasValue)
        {
            return SalesOrderResult.Failure("Identitas actor tidak valid.");
        }
        var order = await LoadAsync(command.SalesOrderId, cancellationToken);
        if (order is null)
        {
            return SalesOrderResult.Failure("Sales Order tidak ditemukan.");
        }
        if (order.Version != command.BaseVersion)
        {
            return VersionConflict(order);
        }
        if (order.Status != SalesOrderStatuses.Draft)
        {
            return SalesOrderResult.Failure(
                "Hanya Sales Order Draft yang dapat disubmit.");
        }
        if (!await db.SalesOrderLines.AnyAsync(
                x => x.SalesOrderId == order.Id,
                cancellationToken))
        {
            return SalesOrderResult.Failure(
                "Sales Order wajib memiliki minimal satu line.");
        }

        var before = Snapshot(order);
        if (order.RequiresApproval || workflows is not null && await workflows.HasConfigurationAsync(PermissionResources.SalesOrder, cancellationToken))
        {
            await RecalculateAsync(order, cancellationToken);
            order.SubmittedAt = DateTime.UtcNow;
            order.SubmittedBy = actorId.Value;
            order.Status = SalesOrderStatuses.PendingApproval;
            order.RequiresApproval = true;
            order.ApprovalReason ??= "Configured approval workflow.";
        }
        else
        {
            var reservation = await ReserveInventoryAsync(
                order,
                actorId.Value,
                principal,
                PermissionActions.Submit,
                cancellationToken);
            if (reservation.Count > 0)
            {
                return SalesOrderResult.Failure(reservation.ToArray());
            }
            await RecalculateAsync(order, cancellationToken);
            order.SubmittedAt = DateTime.UtcNow;
            order.SubmittedBy = actorId.Value;
            Confirm(order, actorId.Value);
        }
        Touch(order, actorId.Value);
        if (order.Status == SalesOrderStatuses.PendingApproval && workflows is not null)
        {
            var workflowError = await workflows.StartAsync(PermissionResources.SalesOrder, order.Id, "sales-order", order.Version,
                order.Number, order.GrandTotal, order.CreatedBy, principal, cancellationToken);
            if (workflowError is not null) return SalesOrderResult.Failure(workflowError);
        }
        await db.SaveChangesAsync(cancellationToken);

        await audit.WriteAsync(
            principal,
            "SUBMIT",
            PermissionResources.SalesOrder,
            order.Id.ToString(),
            $"submit Sales Order {order.Number}.",
            before,
            Snapshot(order),
            cancellationToken: cancellationToken);
        return SalesOrderResult.Success(order.Id, order.Number, order.Version);
    }

    public async Task<SalesOrderResult> ApproveAsync(
        ApproveSalesOrderCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default)
    {
        if (!await CanAsync(principal, PermissionActions.Approve))
        {
            return SalesOrderResult.Failure(
                "Tidak memiliki akses approve Sales Order.");
        }
        var actorId = ActorId(principal);
        if (!actorId.HasValue)
        {
            return SalesOrderResult.Failure("Identitas actor tidak valid.");
        }
        var order = await LoadAsync(command.SalesOrderId, cancellationToken);
        if (order is null)
        {
            return SalesOrderResult.Failure("Sales Order tidak ditemukan.");
        }
        if (order.Version != command.BaseVersion)
        {
            return VersionConflict(order);
        }
        if (order.Status != SalesOrderStatuses.PendingApproval)
        {
            return SalesOrderResult.Failure(
                "Hanya Sales Order PendingApproval yang dapat diapprove.");
        }
        if (workflows is not null && await workflows.RequiresInboxAsync(PermissionResources.SalesOrder, order.Id, cancellationToken))
            return SalesOrderResult.Failure("Use the Approval Inbox for this document.");

        var before = Snapshot(order);
        var reservation = await ReserveInventoryAsync(
            order,
            actorId.Value,
            principal,
            PermissionActions.Approve,
            cancellationToken);
        if (reservation.Count > 0)
        {
            return SalesOrderResult.Failure(reservation.ToArray());
        }
        Confirm(order, actorId.Value);
        Touch(order, actorId.Value);
        await db.SaveChangesAsync(cancellationToken);

        await audit.WriteAsync(
            principal,
            "APPROVE",
            PermissionResources.SalesOrder,
            order.Id.ToString(),
            $"approve Sales Order {order.Number}.",
            before,
            Snapshot(order),
            cancellationToken: cancellationToken);
        return SalesOrderResult.Success(order.Id, order.Number, order.Version);
    }

    public async Task<SalesOrderResult> CancelAsync(
        CancelSalesOrderCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default)
    {
        if (!await CanAsync(principal, PermissionActions.Cancel))
        {
            return SalesOrderResult.Failure(
                "Tidak memiliki akses cancel Sales Order.");
        }
        var actorId = ActorId(principal);
        if (!actorId.HasValue)
        {
            return SalesOrderResult.Failure("Identitas actor tidak valid.");
        }
        var order = await LoadAsync(command.SalesOrderId, cancellationToken);
        if (order is null)
        {
            return SalesOrderResult.Failure("Sales Order tidak ditemukan.");
        }
        if (order.Version != command.BaseVersion)
        {
            return VersionConflict(order);
        }
        if (order.Status is SalesOrderStatuses.Completed or
            SalesOrderStatuses.Cancelled or
            SalesOrderStatuses.Closed)
        {
            return SalesOrderResult.Failure(
                "Sales Order status final tidak dapat dicancel.");
        }
        var reason = Clean(command.Reason, 500);
        if (string.IsNullOrWhiteSpace(reason))
        {
            return SalesOrderResult.Failure("Reason wajib diisi.");
        }
        var lines = await db.SalesOrderLines
            .Where(x => x.SalesOrderId == order.Id)
            .ToListAsync(cancellationToken);
        if (lines.Any(x => x.DeliveredQuantity > 0 || x.InvoicedQuantity > 0))
        {
            return SalesOrderResult.Failure(
                "Sales Order yang sudah delivery/invoice tidak dapat dicancel penuh.");
        }

        var before = Snapshot(order);
        var releaseErrors = await ReleaseReservationsAsync(
            order,
            lines,
            principal,
            cancellationToken);
        if (releaseErrors.Count > 0)
        {
            return SalesOrderResult.Failure(releaseErrors.ToArray());
        }
        foreach (var line in lines)
        {
            line.CancelledQuantity = line.Quantity;
            line.FulfillmentStatus = "Cancelled";
            line.Version++;
        }
        order.Status = SalesOrderStatuses.Cancelled;
        order.CancelledAt = DateTime.UtcNow;
        order.CancelledBy = actorId.Value;
        order.ApprovalReason = reason;
        Touch(order, actorId.Value);
        await db.SaveChangesAsync(cancellationToken);

        await audit.WriteAsync(
            principal,
            "CANCEL",
            PermissionResources.SalesOrder,
            order.Id.ToString(),
            $"cancel Sales Order {order.Number}.",
            before,
            new
            {
                Order = Snapshot(order),
                Lines = lines.Select(Snapshot).ToArray()
            },
            cancellationToken: cancellationToken);
        return SalesOrderResult.Success(order.Id, order.Number, order.Version);
    }

    public async Task<SalesOrderResult> CloseAsync(
        CloseSalesOrderCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default)
    {
        if (!await CanAsync(principal, PermissionActions.Edit))
        {
            return SalesOrderResult.Failure(
                "Tidak memiliki akses close Sales Order.");
        }
        var actorId = ActorId(principal);
        if (!actorId.HasValue)
        {
            return SalesOrderResult.Failure("Identitas actor tidak valid.");
        }
        var order = await LoadAsync(command.SalesOrderId, cancellationToken);
        if (order is null)
        {
            return SalesOrderResult.Failure("Sales Order tidak ditemukan.");
        }
        if (order.Version != command.BaseVersion)
        {
            return VersionConflict(order);
        }
        if (order.Status is SalesOrderStatuses.Draft or
            SalesOrderStatuses.PendingApproval or
            SalesOrderStatuses.Cancelled or
            SalesOrderStatuses.Closed)
        {
            return SalesOrderResult.Failure(
                "Sales Order belum dapat diclose pada status saat ini.");
        }
        var reason = Clean(command.Reason, 500);
        if (string.IsNullOrWhiteSpace(reason))
        {
            return SalesOrderResult.Failure("Reason wajib diisi.");
        }

        var before = Snapshot(order);
        order.Status = SalesOrderStatuses.Closed;
        order.ClosedAt = DateTime.UtcNow;
        order.ClosedBy = actorId.Value;
        order.ApprovalReason = reason;
        Touch(order, actorId.Value);
        await db.SaveChangesAsync(cancellationToken);

        await audit.WriteAsync(
            principal,
            "CLOSE",
            PermissionResources.SalesOrder,
            order.Id.ToString(),
            $"close Sales Order {order.Number}.",
            before,
            Snapshot(order),
            cancellationToken: cancellationToken);
        return SalesOrderResult.Success(order.Id, order.Number, order.Version);
    }

    public async Task<SalesOrderResult> CreateGoodsIssueAsync(
        CreateSalesGoodsIssueCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default)
    {
        if (!await CanAsync(principal, PermissionActions.Edit))
        {
            return SalesOrderResult.Failure(
                "Tidak memiliki akses membuat Sales Goods Issue.");
        }
        var actorId = ActorId(principal);
        if (!actorId.HasValue)
        {
            return SalesOrderResult.Failure("Identitas actor tidak valid.");
        }
        var idempotencyKey = Clean(command.IdempotencyKey, 100);
        if (!string.IsNullOrWhiteSpace(idempotencyKey))
        {
            var existing = await db.SalesGoodsIssues.AsNoTracking()
                .SingleOrDefaultAsync(
                    x => x.IdempotencyKey == idempotencyKey,
                    cancellationToken);
            if (existing is not null)
            {
                if (existing.SalesOrderId != command.SalesOrderId)
                    return SalesOrderResult.Failure("Permintaan Goods Issue sudah digunakan untuk Sales Order lain.");
                var linkedDeliveryIds = await db.OrderDeliveryGoodsIssues.AsNoTracking()
                    .Where(link => link.SalesGoodsIssueId == existing.Id)
                    .Select(link => link.OrderDeliveryId).ToListAsync(cancellationToken);
                if (command.DeliveryId is { } requestedDelivery
                    ? linkedDeliveryIds.Count != 1 || linkedDeliveryIds[0] != requestedDelivery
                    : linkedDeliveryIds.Count != 0)
                    return SalesOrderResult.Failure("Permintaan Goods Issue sudah digunakan untuk Delivery Order berbeda.");
                return SalesOrderResult.Success(
                    existing.Id, existing.Number, existing.Version);
            }
        }
        if (command.Lines.Count == 0)
        {
            return SalesOrderResult.Failure(
                "Sales Goods Issue wajib memiliki minimal satu line.");
        }
        if (command.Lines.Any(x => x.Quantity <= 0m))
        {
            return SalesOrderResult.Failure(
                "Quantity Goods Issue wajib lebih besar dari nol.");
        }
        var requestedLineIds = command.Lines
            .Select(x => x.SalesOrderLineId)
            .ToArray();
        if (requestedLineIds.Distinct().Count() != requestedLineIds.Length)
        {
            return SalesOrderResult.Failure(
                "Line Sales Order tidak boleh dipilih ganda.");
        }

        var order = await LoadAsync(command.SalesOrderId, cancellationToken);
        if (order is null)
        {
            return SalesOrderResult.Failure("Sales Order tidak ditemukan.");
        }
        if (order.Version != command.BaseVersion)
        {
            return VersionConflict(order);
        }
        if (order.Status is not SalesOrderStatuses.Confirmed and
            not SalesOrderStatuses.Processing and
            not SalesOrderStatuses.PartiallyFulfilled)
        {
            return SalesOrderResult.Failure(
                "Goods Issue hanya dapat dibuat untuk Sales Order yang sudah dikonfirmasi.");
        }
        if (command.IssueDate < DateOnly.FromDateTime(order.OrderDate))
        {
            return SalesOrderResult.Failure(
                "Issue Date tidak boleh lebih awal dari Order Date.");
        }
        if (command.DeliveryId is { } sourceDelivery)
        {
            var remaining = await (from delivery in db.OrderDeliveries.AsNoTracking()
                join line in db.OrderDeliveryLines.AsNoTracking() on delivery.Id equals line.OrderDeliveryId
                where delivery.Id == sourceDelivery && delivery.CustomerId == order.CustomerId
                    && (delivery.Status == OrderDeliveryStatuses.Ready || delivery.Status == OrderDeliveryStatuses.PartiallyIssued)
                    && db.SalesOrderDeliveries.Any(link => link.OrderDeliveryId == delivery.Id && link.SalesOrderId == order.Id)
                    && line.SalesOrderLineId.HasValue
                group line by line.SalesOrderLineId!.Value into lines
                select new { LineId = lines.Key, Quantity = lines.Sum(line => line.Quantity - line.IssuedQuantity) })
                .ToDictionaryAsync(line => line.LineId, line => line.Quantity, cancellationToken);
            if (command.Lines.Any(line => line.Quantity > remaining.GetValueOrDefault(line.SalesOrderLineId)))
                return SalesOrderResult.Failure("Baris Goods Issue harus sesuai dengan sisa Delivery Order yang aktif.");
        }

        var orderLines = await db.SalesOrderLines
            .Where(x => x.SalesOrderId == order.Id)
            .OrderBy(x => x.LineNumber)
            .ToListAsync(cancellationToken);
        var requestedLines = orderLines
            .Where(x => requestedLineIds.Contains(x.Id))
            .ToDictionary(x => x.Id);
        if (requestedLines.Count != command.Lines.Count)
        {
            return SalesOrderResult.Failure(
                "Line Goods Issue bukan milik Sales Order.");
        }

        var productIds = orderLines.Select(x => x.ProductId).Distinct().ToArray();
        var products = await db.Products.AsNoTracking()
            .Where(x => productIds.Contains(x.Id))
            .ToDictionaryAsync(x => x.Id, cancellationToken);
        var unitIds = orderLines
            .Select(x => x.UnitOfMeasureId)
            .OfType<Guid>()
            .Distinct()
            .ToArray();
        var units = await db.UnitsOfMeasure.AsNoTracking()
            .Where(x => unitIds.Contains(x.Id))
            .ToDictionaryAsync(x => x.Id, cancellationToken);
        var errors = new List<string>();
        foreach (var commandLine in command.Lines)
        {
            var line = requestedLines[commandLine.SalesOrderLineId];
            if (!products.TryGetValue(line.ProductId, out var product) ||
                !product.IsActive ||
                !product.IsInventoryItem)
            {
                errors.Add($"Line {line.LineNumber}: hanya product inventory aktif yang dapat dikeluarkan.");
                continue;
            }
            if (!line.WarehouseId.HasValue)
            {
                errors.Add($"Line {line.LineNumber}: warehouse wajib diisi.");
            }
            var remaining = line.Quantity - line.CancelledQuantity - line.DeliveredQuantity;
            if (commandLine.Quantity > remaining)
            {
                errors.Add($"Line {line.LineNumber}: quantity melebihi sisa delivery {remaining:N4}.");
            }
            if (commandLine.Quantity > line.ReservedQuantity)
            {
                errors.Add($"Line {line.LineNumber}: quantity melebihi reserved {line.ReservedQuantity:N4}.");
            }
        }
        if (errors.Count > 0)
        {
            return SalesOrderResult.Failure(errors.ToArray());
        }

        var warehouseIds = requestedLines.Values
            .Select(x => x.WarehouseId!.Value)
            .Distinct()
            .ToArray();
        var stockScopeError = await CheckStockScopeAsync(order, requestedLines.Values, principal, PermissionActions.Edit, cancellationToken);
        if (stockScopeError is not null) return SalesOrderResult.Failure(stockScopeError);
        var locations = await db.WarehouseProductLocations.AsNoTracking()
            .Where(x =>
                warehouseIds.Contains(x.WarehouseId) &&
                productIds.Contains(x.ProductId) &&
                x.IsActive &&
                x.IsDefaultIssue)
            .ToListAsync(cancellationToken);
        var balances = await db.StockBalances.IgnoreQueryFilters()
            .Where(x =>
                warehouseIds.Contains(x.WarehouseId) &&
                productIds.Contains(x.ProductId))
            .ToListAsync(cancellationToken);
        foreach (var commandLine in command.Lines)
        {
            var line = requestedLines[commandLine.SalesOrderLineId];
            var warehouseId = line.WarehouseId!.Value;
            var location = locations.SingleOrDefault(x =>
                x.WarehouseId == warehouseId && x.ProductId == line.ProductId);
            if (location is null)
            {
                errors.Add(
                    $"Line {line.LineNumber}: shelf default Goods Issue belum dikonfigurasi.");
                continue;
            }
            var balance = balances.SingleOrDefault(x =>
                x.WarehouseId == warehouseId && x.ProductId == line.ProductId);
            if (balance is null ||
                balance.OnHandQuantity < commandLine.Quantity ||
                balance.ReservedQuantity < commandLine.Quantity)
            {
                errors.Add(
                    $"Line {line.LineNumber}: saldo on-hand/reserved tidak cukup untuk Goods Issue.");
            }
        }
        if (errors.Count > 0)
        {
            return SalesOrderResult.Failure(errors.ToArray());
        }

        var unitPosting = new SOPDB.Inventory.SerialUnitPosting(db);
        var reservationErrors = await ValidateReservationLedgerAsync(order, requestedLines.Values, balances, cancellationToken);
        if (reservationErrors.Count > 0) return SalesOrderResult.Failure(reservationErrors.ToArray());
        Dictionary<Guid, List<StockLotSerial>> serialPlans;
        try { serialPlans = await unitPosting.PrepareIssueAsync(command, requestedLines, cancellationToken); }
        catch (InvalidOperationException ex) { return SalesOrderResult.Failure(ex.Message); }

        var issue = new SalesGoodsIssue
        {
            SalesOrderId = order.Id,
            CustomerId = order.CustomerId,
            Number = await numberService.NextAsync(
                SalesGoodsIssueDocumentType, "GI", 5),
            IssueDate = command.IssueDate,
            Status = SalesGoodsIssueStatuses.Posted,
            IdempotencyKey = idempotencyKey,
            Note = Clean(command.Note, 1000),
            CreatedBy = actorId.Value,
            PostedBy = actorId.Value
        };
        var now = DateTime.UtcNow;
        issue.CreatedAt = now;
        issue.PostedAt = now;
        db.SalesGoodsIssues.Add(issue);

        var sourceNumbers = requestedLines.Values
            .Select(x => ReservationSourceNumber(order, x))
            .ToArray();
        var reservations = await db.InventoryReservations.IgnoreQueryFilters()
            .Where(InventoryReservationRules.Open)
            .Where(x =>
                x.SourceType == "SalesOrder" &&
                sourceNumbers.Contains(x.SourceNumber))
            .OrderBy(x => x.Number)
            .ToListAsync(cancellationToken);
        var issueLines = new List<SalesGoodsIssueLine>();
        var lineNumber = 0;
        foreach (var commandLine in command.Lines)
        {
            var line = requestedLines[commandLine.SalesOrderLineId];
            var warehouseId = line.WarehouseId!.Value;
            var location = locations.Single(x =>
                x.WarehouseId == warehouseId && x.ProductId == line.ProductId);
            var balance = balances.Single(x =>
                x.WarehouseId == warehouseId && x.ProductId == line.ProductId);

            var remainingToConsume = commandLine.Quantity;
            foreach (var reservation in reservations.Where(x =>
                         x.SourceNumber == ReservationSourceNumber(order, line)))
            {
                if (remainingToConsume <= 0m) break;
                var open = reservation.ReservedQuantity -
                    reservation.ConsumedQuantity - reservation.ReleasedQuantity;
                if (open <= 0m) continue;
                var consumed = Math.Min(open, remainingToConsume);
                reservation.ConsumedQuantity += consumed;
                remainingToConsume -= consumed;
                reservation.Version++;
                InventoryReservationRules.RefreshStatus(reservation);
            }
            if (remainingToConsume > 0m)
            {
                return SalesOrderResult.Failure(
                    $"Line {line.LineNumber}: detail reservation tidak cukup untuk dikonsumsi.");
            }

            balance.OnHandQuantity -= commandLine.Quantity;
            balance.ReservedQuantity -= commandLine.Quantity;
            balance.Shelf = location.Shelf;
            balance.UpdatedAt = now;
            balance.Version++;
            line.ReservedQuantity -= commandLine.Quantity;
            line.DeliveredQuantity += commandLine.Quantity;
            line.FulfillmentStatus =
                line.DeliveredQuantity + line.CancelledQuantity >= line.Quantity
                    ? "Fulfilled"
                    : "PartiallyFulfilled";
            line.Version++;

            var issueLine = new SalesGoodsIssueLine
            {
                SalesGoodsIssueId = issue.Id,
                SalesOrderLineId = line.Id,
                ProductId = line.ProductId,
                WarehouseId = warehouseId,
                LineNumber = ++lineNumber,
                Uom = line.UnitOfMeasureId.HasValue &&
                      units.TryGetValue(line.UnitOfMeasureId.Value, out var unit)
                    ? unit.Code
                    : products[line.ProductId].DefaultUom,
                Shelf = location.Shelf,
                Quantity = commandLine.Quantity,
                CreatedAt = now
            };
            issueLines.Add(issueLine);
            db.SalesGoodsIssueLines.Add(issueLine);
            if (serialPlans.TryGetValue(line.Id, out var selectedSerials))
            {
                await unitPosting.IssueAsync(issue, issueLine, selectedSerials, actorId.Value, cancellationToken);
                continue;
            }
            db.StockLedgerEntries.Add(new StockLedgerEntry
            {
                ProductId = line.ProductId,
                WarehouseId = warehouseId,
                Shelf = location.Shelf,
                MovementType = "SalesGoodsIssue",
                SourceType = "SalesOrder",
                SourceNumber = issue.Number,
                Quantity = -commandLine.Quantity,
                UnitCost = 0m,
                PostedAt = issue.IssueDate.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc),
                IdempotencyKey = $"sales-goods-issue:{issue.Id:N}:{issueLine.Id:N}"
            });
        }

        var allInventoryFulfilled = orderLines
            .Where(x => products.GetValueOrDefault(x.ProductId)?.IsInventoryItem == true)
            .All(x => x.DeliveredQuantity + x.CancelledQuantity >= x.Quantity);
        order.Status = allInventoryFulfilled
            ? SalesOrderStatuses.Completed
            : SalesOrderStatuses.PartiallyFulfilled;
        Touch(order, actorId.Value);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (!DatabaseFailure.IsRetryable(exception))
        {
            return SalesOrderResult.Failure(
                "Nomor Goods Issue atau idempotency key sudah digunakan.");
        }

        await audit.WriteAsync(
            principal,
            "GOODS_ISSUE",
            PermissionResources.SalesOrder,
            order.Id.ToString(),
            $"posting Sales Goods Issue {issue.Number} untuk {order.Number}.",
            after: new
            {
                Issue = new
                {
                    issue.Id,
                    issue.Number,
                    issue.SalesOrderId,
                    issue.IssueDate,
                    issue.Status
                },
                Lines = issueLines.Select(x => new
                {
                    x.Id,
                    x.SalesOrderLineId,
                    x.ProductId,
                    x.WarehouseId,
                    x.Shelf,
                    x.Quantity
                }).ToArray(),
                Order = Snapshot(order)
            },
            cancellationToken: cancellationToken);
        if (command.DeliveryId is { } deliveryId)
        {
            var linked = await new DocumentFlowService(db, permissionChecker, numberService, audit)
                .LinkOrderDeliveriesToGoodsIssueAsync(new(issue.Id, [deliveryId]), principal, cancellationToken);
            if (!linked.Succeeded)
                return SalesOrderResult.Failure(linked.Errors?.ToArray() ?? []);
        }
        return SalesOrderResult.Success(issue.Id, issue.Number, issue.Version);
    }

    private async Task<IReadOnlyList<string>> ReserveInventoryAsync(
        SalesOrder order,
        Guid actorId,
        ClaimsPrincipal principal,
        string action,
        CancellationToken cancellationToken,
        bool refreshOnly = false)
    {
        var errors = new List<string>();
        var lines = await db.SalesOrderLines
            .Where(x => x.SalesOrderId == order.Id)
            .OrderBy(x => x.LineNumber)
            .ToListAsync(cancellationToken);
        var productIds = lines.Select(x => x.ProductId).Distinct().ToArray();
        var products = await db.Products.AsNoTracking()
            .Where(x => productIds.Contains(x.Id))
            .ToDictionaryAsync(x => x.Id, cancellationToken);

        var reservationPlans = new List<ReservationPlan>();
        foreach (var line in lines)
        {
            if (!products.TryGetValue(line.ProductId, out var product))
            {
                errors.Add($"Line {line.LineNumber}: product Sales Order tidak ditemukan.");
                continue;
            }
            if (!product.IsInventoryItem)
            {
                continue;
            }
            if (!line.WarehouseId.HasValue)
            {
                errors.Add(
                    $"Line {line.LineNumber}: warehouse wajib diisi untuk product inventory.");
                continue;
            }
            var required = line.Quantity -
                line.CancelledQuantity -
                line.DeliveredQuantity -
                line.ReservedQuantity;
            if (required <= 0m)
            {
                continue;
            }
            reservationPlans.Add(new ReservationPlan(
                line,
                line.WarehouseId.Value,
                required));
        }

        if (errors.Count > 0 || reservationPlans.Count == 0)
        {
            if (errors.Count == 0 && refreshOnly) errors.Add("No outstanding stock quantity needs reservation.");
            return errors;
        }

        var stockScopeError = await CheckStockScopeAsync(order, lines.Where(x => products.GetValueOrDefault(x.ProductId)?.IsInventoryItem == true), principal, action, cancellationToken);
        if (stockScopeError is not null) return [stockScopeError];

        var warehouseIds = reservationPlans
            .Select(x => x.WarehouseId)
            .Distinct()
            .ToArray();
        var warehouses = await db.Warehouses.IgnoreQueryFilters().AsNoTracking()
            .Where(x => warehouseIds.Contains(x.Id))
            .ToDictionaryAsync(x => x.Id, cancellationToken);
        foreach (var warehouseId in warehouseIds)
        {
            if (!warehouses.TryGetValue(warehouseId, out var warehouse) ||
                !warehouse.IsActive)
            {
                errors.Add("Warehouse reservation wajib aktif.");
            }
        }

        var balances = await db.StockBalances.IgnoreQueryFilters()
            .Where(x => productIds.Contains(x.ProductId) &&
                        warehouseIds.Contains(x.WarehouseId))
            .ToListAsync(cancellationToken);
        errors.AddRange(await ValidateReservationLedgerAsync(order, lines, balances, cancellationToken));
        foreach (var group in reservationPlans.GroupBy(
                     x => new { x.Line.ProductId, x.WarehouseId }))
        {
            var balance = balances.SingleOrDefault(
                x => x.ProductId == group.Key.ProductId &&
                     x.WarehouseId == group.Key.WarehouseId);
            var available = balance?.AvailableQuantity ?? 0m;
            foreach (var plan in group.OrderBy(x => x.Line.LineNumber))
            {
                var reserved = Math.Min(plan.Quantity, Math.Max(0m, available));
                plan.ReservedQuantity = reserved;
                plan.ShortageQuantity = plan.Quantity - reserved;
                available -= reserved;
            }
        }
        if (errors.Count > 0)
        {
            return errors;
        }

        if (refreshOnly && reservationPlans.All(x => x.ReservedQuantity == 0m))
            return ["No available stock yet. Receive or transfer stock to the order warehouse, then reserve again."];

        foreach (var plan in reservationPlans.Where(x => x.ReservedQuantity > 0m))
        {
            plan.Number = await numberService.NextAsync(
                "INVENTORY_RESERVATION",
                "RSV",
                5);
        }
        var shortagePlans = reservationPlans
            .Where(x => x.ShortageQuantity > 0m)
            .ToArray();
        var backorderTaskNumber = shortagePlans.Length > 0 && !refreshOnly
            ? await numberService.NextAsync("TASK", "TSK", 6)
            : null;
        var backorderAssignees = shortagePlans.Length > 0 && !refreshOnly
            ? await ResolvePurchasingTaskAssigneesAsync(
                actorId,
                cancellationToken)
            : Array.Empty<Guid>();

        var now = DateTime.UtcNow;
        foreach (var plan in reservationPlans)
        {
            if (plan.ReservedQuantity > 0m)
            {
                var balance = balances.Single(
                    x => x.ProductId == plan.Line.ProductId &&
                         x.WarehouseId == plan.WarehouseId);
                balance.ReservedQuantity += plan.ReservedQuantity;
                balance.UpdatedAt = now;
                balance.Version++;
                plan.Line.ReservedQuantity += plan.ReservedQuantity;
                db.InventoryReservations.Add(new InventoryReservation
                {
                    Number = plan.Number!,
                    ProductId = plan.Line.ProductId,
                    WarehouseId = plan.WarehouseId,
                    SourceType = "SalesOrder",
                    SourceNumber = ReservationSourceNumber(order, plan.Line),
                    RequestedQuantity = plan.Quantity,
                    ReservedQuantity = plan.ReservedQuantity,
                    Status = "Active",
                    CreatedAt = now
                });
            }

            plan.Line.FulfillmentStatus = plan.ShortageQuantity > 0m
                ? plan.Line.ReservedQuantity > 0m
                    ? "PartiallyReserved"
                    : "Backordered"
                : "Reserved";
            plan.Line.Version++;
        }
        if (shortagePlans.Length > 0 && !refreshOnly)
        {
            AddBackorderTask(
                order,
                products,
                shortagePlans,
                backorderTaskNumber!,
                backorderAssignees,
                actorId,
                now);
        }

        return errors;
    }

    private async Task<IReadOnlyList<Guid>> ResolvePurchasingTaskAssigneesAsync(
        Guid fallbackUserId,
        CancellationToken cancellationToken)
    {
        var users = await (
            from user in db.Users.AsNoTracking()
            join userRole in db.UserRoles.AsNoTracking()
                on user.Id equals userRole.UserId
            join permission in db.RolePermissions.AsNoTracking()
                on userRole.RoleId equals permission.RoleId
            where !user.IsDeleted &&
                  user.Status == UserStatuses.Active &&
                  permission.Resource == PermissionResources.Purchasing &&
                  permission.Action == PermissionActions.Create &&
                  permission.IsAllowed
            orderby user.UserName
            select user.Id)
            .Distinct()
            .Take(5)
            .ToListAsync(cancellationToken);
        if (users.Count > 0)
        {
            return users;
        }

        users = await db.Users.AsNoTracking()
            .Where(x =>
                x.IsBuiltinAdmin &&
                !x.IsDeleted &&
                x.Status == UserStatuses.Active)
            .OrderBy(x => x.UserName)
            .Select(x => x.Id)
            .Take(1)
            .ToListAsync(cancellationToken);
        return users.Count > 0
            ? users
            : [fallbackUserId];
    }

    private void AddBackorderTask(
        SalesOrder order,
        IReadOnlyDictionary<Guid, Product> products,
        IReadOnlyList<ReservationPlan> shortagePlans,
        string taskNumber,
        IReadOnlyList<Guid> assigneeUserIds,
        Guid actorId,
        DateTime now)
    {
        var detailLines = shortagePlans
            .Select(x =>
            {
                var productName = products.TryGetValue(x.Line.ProductId, out var product)
                    ? $"{product.Code} - {product.Name}"
                    : x.Line.ProductId.ToString();
                return $"Line {x.Line.LineNumber}: {productName}, shortage {x.ShortageQuantity:0.####} dari kebutuhan {x.Quantity:0.####}.";
            })
            .ToArray();
        var task = new WorkTask
        {
            Number = taskNumber,
            Title = $"Backorder Sales Order {order.Number}",
            Description =
                "Kekurangan stok saat konfirmasi Sales Order. Buat Purchase Request atau replenishment untuk item berikut:\n" +
                string.Join("\n", detailLines),
            SourceType = TaskSourceTypes.Exception,
            Resource = PermissionResources.SalesOrder,
            EntityId = order.Id,
            Priority = TaskPriorities.High,
            Status = TaskStatuses.ToDo,
            StartAt = now,
            DueAt = now.AddDays(1),
            CreatedAt = now,
            CreatedBy = actorId
        };
        db.WorkTasks.Add(task);
        foreach (var userId in assigneeUserIds.Distinct())
        {
            db.TaskAssignees.Add(new TaskAssignee
            {
                TaskId = task.Id,
                UserId = userId,
                AssignedAt = now,
                AssignedBy = actorId
            });
            db.Notifications.Add(new Notification
            {
                RecipientUserId = userId,
                EventCode = "SALES_ORDER_BACKORDER",
                Title = "Backorder Sales Order",
                Message = $"{order.Number} membutuhkan replenishment.",
                Severity = NotificationSeverities.Warning,
                Resource = PermissionResources.SalesOrder,
                EntityId = order.Id,
                TaskId = task.Id,
                DeepLink = $"/Tasks/Overview?id={task.Id}",
                DeduplicationKey =
                    $"sales-order-backorder:{order.Id:N}:{userId:N}"
            });
        }
    }

    private async Task<IReadOnlyList<string>> ReleaseReservationsAsync(
        SalesOrder order,
        IReadOnlyList<SalesOrderLine> lines,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken)
    {
        var errors = new List<string>();
        var reservationLines = lines
            .Where(x => x.ReservedQuantity > 0m)
            .ToArray();
        if (reservationLines.Length == 0)
        {
            return errors;
        }

        var stockScopeError = await CheckStockScopeAsync(order, reservationLines, principal, PermissionActions.Cancel, cancellationToken);
        if (stockScopeError is not null) return [stockScopeError];

        var productIds = reservationLines.Select(x => x.ProductId).Distinct().ToArray();
        var warehouseIds = reservationLines
            .Select(x => x.WarehouseId)
            .OfType<Guid>()
            .Distinct()
            .ToArray();
        var balances = await db.StockBalances.IgnoreQueryFilters()
            .Where(x => productIds.Contains(x.ProductId) &&
                        warehouseIds.Contains(x.WarehouseId))
            .ToListAsync(cancellationToken);
        foreach (var line in reservationLines)
        {
            if (!line.WarehouseId.HasValue)
            {
                errors.Add(
                    $"Line {line.LineNumber}: warehouse reservation tidak ditemukan.");
                continue;
            }
            var balance = balances.SingleOrDefault(
                x => x.ProductId == line.ProductId &&
                     x.WarehouseId == line.WarehouseId.Value);
            if (balance is null ||
                balance.ReservedQuantity < line.ReservedQuantity)
            {
                errors.Add(
                    $"Line {line.LineNumber}: stock reserved tidak cukup untuk release.");
            }
        }
        if (errors.Count > 0)
        {
            return errors;
        }

        var sourceNumbers = reservationLines
            .Select(x => ReservationSourceNumber(order, x))
            .ToArray();
        var reservations = await db.InventoryReservations.IgnoreQueryFilters()
            .Where(InventoryReservationRules.Open)
            .Where(x => x.SourceType == "SalesOrder" &&
                        sourceNumbers.Contains(x.SourceNumber))
            .ToListAsync(cancellationToken);
        errors.AddRange(await ValidateReservationLedgerAsync(order, reservationLines, balances, cancellationToken));
        if (errors.Count > 0) return errors;
        var now = DateTime.UtcNow;
        foreach (var line in reservationLines)
        {
            var balance = balances.Single(
                x => x.ProductId == line.ProductId &&
                     x.WarehouseId == line.WarehouseId!.Value);
            var releaseQuantity = line.ReservedQuantity;
            balance.ReservedQuantity -= releaseQuantity;
            balance.UpdatedAt = now;
            balance.Version++;

            var lineReservations = reservations
                .Where(x => x.SourceNumber == ReservationSourceNumber(order, line))
                .OrderBy(x => x.Number)
                .ToArray();
            var remainingRelease = releaseQuantity;
            foreach (var reservation in lineReservations)
            {
                if (remainingRelease <= 0m)
                {
                    break;
                }
                var openQuantity = reservation.ReservedQuantity -
                    reservation.ConsumedQuantity -
                    reservation.ReleasedQuantity;
                if (openQuantity <= 0m)
                {
                    continue;
                }
                var released = Math.Min(openQuantity, remainingRelease);
                reservation.ReleasedQuantity += released;
                remainingRelease -= released;
                reservation.Version++;
                InventoryReservationRules.RefreshStatus(reservation);
            }
            line.ReservedQuantity = 0m;
        }

        return errors;
    }

    private async Task<List<string>> ValidateReservationLedgerAsync(SalesOrder order, IEnumerable<SalesOrderLine> lines,
        IReadOnlyCollection<StockBalance> balances, CancellationToken token)
    {
        var errors = new List<string>();
        foreach (var line in lines.Where(x => x.WarehouseId.HasValue))
        {
            var open = await db.InventoryReservations.IgnoreQueryFilters().Where(InventoryReservationRules.Open)
                .Where(x => x.ProductId == line.ProductId && x.WarehouseId == line.WarehouseId).ToListAsync(token);
            var balance = balances.SingleOrDefault(x => x.ProductId == line.ProductId && x.WarehouseId == line.WarehouseId);
            if ((balance?.ReservedQuantity ?? 0) != open.Sum(InventoryReservationRules.Remaining) ||
                line.ReservedQuantity != open.Where(x => x.SourceType == "SalesOrder" && x.SourceNumber == ReservationSourceNumber(order, line)).Sum(InventoryReservationRules.Remaining))
                errors.Add($"Line {line.LineNumber}: saldo reserved berbeda dari dokumen. Minta administrator menjalankan rekonsiliasi reservasi.");
        }
        return errors;
    }

    private async Task<NormalizedCreate> NormalizeCreateAsync(
        CreateSalesOrderFromQuotationCommand command,
        CancellationToken cancellationToken)
    {
        var quotation = await db.Quotations.AsNoTracking()
            .SingleOrDefaultAsync(
                x => x.Id == command.QuotationId &&
                     !x.IsDeleted,
                cancellationToken);
        if (quotation is null)
        {
            throw new InvalidOperationException("Quotation tidak ditemukan.");
        }
        if (quotation.Status != QuotationStatuses.Accepted)
        {
            throw new InvalidOperationException(
                "Sales Order hanya dapat dibuat dari Quotation Accepted.");
        }
        if (quotation.ValidUntil.Date < DateTime.UtcNow.Date)
        {
            throw new InvalidOperationException(
                "Quotation sudah expired.");
        }
        if (command.OrderDate.Date < quotation.QuotationDate.Date)
        {
            throw new InvalidOperationException(
                "Order Date tidak boleh sebelum Quotation Date.");
        }
        var customerActive = await db.BusinessPartners.AsNoTracking()
            .AnyAsync(
                x => x.Id == quotation.CustomerId &&
                     x.IsActive &&
                     (x.PartnerType == "Customer" ||
                      x.PartnerType == "Both"),
                cancellationToken);
        if (!customerActive)
        {
            throw new InvalidOperationException(
                "Customer Quotation wajib aktif.");
        }

        Guid? warehouseId = null;
        if (command.WarehouseId.HasValue)
        {
            var warehouse = await db.Warehouses.AsNoTracking()
                .SingleOrDefaultAsync(
                    x => x.Id == command.WarehouseId.Value &&
                         x.IsActive,
                    cancellationToken);
            if (warehouse is null)
            {
                throw new InvalidOperationException(
                    "Warehouse wajib aktif.");
            }
            warehouseId = warehouse.Id;
        }

        var quotationLines = await db.QuotationLines.AsNoTracking()
            .Where(x => x.QuotationId == quotation.Id &&
                        x.AcceptedQuantity > 0)
            .OrderBy(x => x.LineNumber)
            .ToListAsync(cancellationToken);
        if (quotationLines.Count == 0)
        {
            throw new InvalidOperationException(
                "Quotation Accepted wajib memiliki accepted quantity.");
        }
        var quotationLineIds = quotationLines.Select(x => x.Id).ToArray();
        var orderedByLine = await (
            from salesLine in db.SalesOrderLines.IgnoreQueryFilters().AsNoTracking()
            join salesOrder in db.SalesOrders.IgnoreQueryFilters().AsNoTracking()
                on salesLine.SalesOrderId equals salesOrder.Id
            where salesLine.QuotationLineId.HasValue &&
                  quotationLineIds.Contains(salesLine.QuotationLineId.Value) &&
                  !salesOrder.IsDeleted &&
                  salesOrder.Status != SalesOrderStatuses.Cancelled
            group salesLine by salesLine.QuotationLineId!.Value
            into grouped
            select new
            {
                QuotationLineId = grouped.Key,
                Quantity = grouped.Sum(x => x.Quantity - x.CancelledQuantity)
            }).ToDictionaryAsync(
                x => x.QuotationLineId,
                x => x.Quantity,
                cancellationToken);

        var unknownLines = command.Quantities.Keys
            .Except(quotationLineIds)
            .ToArray();
        if (unknownLines.Length > 0)
        {
            throw new InvalidOperationException(
                "Quantity mengandung line yang bukan milik Quotation.");
        }

        var requestedLines = new List<NormalizedLine>();
        foreach (var quotationLine in quotationLines)
        {
            var ordered = orderedByLine.GetValueOrDefault(quotationLine.Id);
            var remaining = quotationLine.AcceptedQuantity - ordered;
            if (remaining <= 0)
            {
                if (command.Quantities.GetValueOrDefault(quotationLine.Id) > 0)
                    throw new InvalidOperationException($"Quantity line {quotationLine.LineNumber} melebihi sisa accepted quantity 0.");
                continue;
            }
            var requested = command.Quantities.Count == 0
                ? remaining
                : command.Quantities.GetValueOrDefault(quotationLine.Id);
            if (requested < 0)
            {
                throw new InvalidOperationException(
                    $"Quantity line {quotationLine.LineNumber} tidak boleh negatif.");
            }
            if (requested == 0)
            {
                continue;
            }
            if (requested > remaining)
            {
                throw new InvalidOperationException(
                    $"Quantity line {quotationLine.LineNumber} melebihi sisa accepted quantity {remaining:N4}.");
            }
            requestedLines.Add(new NormalizedLine(quotationLine, requested));
        }
        if (requestedLines.Count == 0)
        {
            throw new InvalidOperationException(
                "Minimal satu line harus dipilih untuk Sales Order.");
        }

        return new NormalizedCreate(
            quotation,
            warehouseId,
            BusinessDateClock.CalendarDateUtc(command.OrderDate),
            Clean(command.Notes, 2000),
            requestedLines);
    }

    private static string CreateHash(CreateSalesOrderFromQuotationCommand command)
    {
        var payload = JsonSerializer.Serialize(new { command.QuotationId,
            OrderDate = BusinessDateClock.CalendarDateUtc(command.OrderDate).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            command.WarehouseId, Notes = Clean(command.Notes, 2000),
            UseAllRemaining = command.Quantities.Count == 0,
            Quantities = command.Quantities.Where(x => x.Value != 0).OrderBy(x => x.Key)
                .Select(x => new { Id = x.Key, Quantity = x.Value.ToString("G29", CultureInfo.InvariantCulture) }) });
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(payload)));
    }

    private async Task<bool> LegacyCreateMatchesAsync(SalesOrder existing, CreateSalesOrderFromQuotationCommand command, CancellationToken token)
    {
        if (existing.QuotationId != command.QuotationId || existing.OrderDate.Date != command.OrderDate.Date || existing.Notes != Clean(command.Notes, 2000)) return false;
        var lines = await db.SalesOrderLines.AsNoTracking().Where(x => x.SalesOrderId == existing.Id).ToListAsync(token);
        if (lines.Any(x => x.WarehouseId != command.WarehouseId || !x.QuotationLineId.HasValue)) return false;
        if (command.Quantities.Count == 0) return false;
        var requested = command.Quantities.Where(x => x.Value > 0).ToDictionary(x => x.Key, x => x.Value);
        return lines.Count == requested.Count && lines.All(x => requested.TryGetValue(x.QuotationLineId!.Value, out var quantity) && quantity == x.Quantity);
    }

    private async Task<NormalizedUpdate> NormalizeUpdateAsync(
        SalesOrder order,
        UpdateSalesOrderDetailsCommand command,
        CancellationToken cancellationToken)
    {
        if (command.ExchangeRate <= 0)
        {
            throw new InvalidOperationException(
                "Exchange Rate wajib lebih besar dari nol.");
        }

        var quotation = order.QuotationId.HasValue ? await db.Quotations.AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == order.QuotationId && !x.IsDeleted, cancellationToken) : null;
        if (order.QuotationId.HasValue && quotation is null)
            throw new InvalidOperationException("Quotation sumber Sales Order tidak ditemukan.");
        if (quotation is not null && command.OrderDate.Date < quotation.QuotationDate.Date)
        {
            throw new InvalidOperationException(
                "Order Date tidak boleh sebelum Quotation Date.");
        }

        Guid? salesPriceListId = null;
        if (command.SalesPriceListId.HasValue)
        {
            var priceList = await db.SalesPriceLists.AsNoTracking()
                .SingleOrDefaultAsync(
                    x => x.Id == command.SalesPriceListId.Value &&
                         x.CurrencyId == order.CurrencyId &&
                         x.IsActive &&
                         !x.IsDeleted,
                    cancellationToken);
            if (priceList is null)
            {
                throw new InvalidOperationException(
                    "Sales Price List wajib aktif dan memakai currency Sales Order.");
            }
            salesPriceListId = priceList.Id;
        }

        Guid? paymentTermId = null;
        if (command.PaymentTermId.HasValue)
        {
            var term = await db.PaymentTerms.AsNoTracking()
                .SingleOrDefaultAsync(
                    x => x.Id == command.PaymentTermId.Value &&
                         x.IsActive &&
                         !x.IsDeleted &&
                         (x.AppliesTo == PaymentTermAppliesTo.Sales ||
                          x.AppliesTo == PaymentTermAppliesTo.Both),
                    cancellationToken);
            if (term is null)
            {
                throw new InvalidOperationException(
                    "Payment Term wajib aktif dan berlaku untuk Sales.");
            }
            paymentTermId = term.Id;
        }

        return new NormalizedUpdate(
            salesPriceListId,
            paymentTermId,
            BusinessDateClock.CalendarDateUtc(command.OrderDate),
            command.ExchangeRate,
            Clean(command.Notes, 2000));
    }

    private async Task RecalculateAsync(
        SalesOrder order,
        CancellationToken cancellationToken)
    {
        var lines = await db.SalesOrderLines.AsNoTracking()
            .Where(x => x.SalesOrderId == order.Id)
            .ToListAsync(cancellationToken);
        foreach (var entry in db.ChangeTracker.Entries<SalesOrderLine>()
                     .Where(x => x.Entity.SalesOrderId == order.Id))
        {
            if (entry.State == EntityState.Deleted)
            {
                lines.RemoveAll(x => x.Id == entry.Entity.Id);
                continue;
            }
            lines.RemoveAll(x => x.Id == entry.Entity.Id);
            lines.Add(entry.Entity);
        }
        order.Subtotal = lines.Sum(x =>
            x.Quantity * x.UnitPrice - x.DiscountAmount);
        order.TaxAmount = lines.Sum(x => x.TaxAmount);
        order.GrandTotal =
            order.Subtotal - order.HeaderDiscountAmount + order.TaxAmount;
    }

    private async Task<SalesOrder?> LoadAsync(
        Guid id,
        CancellationToken cancellationToken) =>
        await db.SalesOrders.SingleOrDefaultAsync(
            x => x.Id == id && !x.IsDeleted,
            cancellationToken);

    private async Task<bool> CanAsync(
        ClaimsPrincipal principal,
        string action) =>
        await permissionChecker.HasPermissionAsync(
            principal,
            PermissionResources.SalesOrder,
            action);

    private static Guid? ActorId(ClaimsPrincipal principal)
    {
        var value = principal.FindFirstValue(ClaimTypes.NameIdentifier);
        return Guid.TryParse(value, out var id) ? id : null;
    }

    private static SalesOrderResult VersionConflict(SalesOrder order) =>
        SalesOrderResult.Failure(
            $"VERSION_CONFLICT: Sales Order sudah berubah. Version saat ini {order.Version}.");

    private static void Confirm(SalesOrder order, Guid actorId)
    {
        order.Status = SalesOrderStatuses.Confirmed;
        order.ConfirmedAt = DateTime.UtcNow;
        order.ConfirmedBy = actorId;
    }

    private static void Touch(SalesOrder order, Guid actorId)
    {
        order.UpdatedAt = DateTime.UtcNow;
        order.UpdatedBy = actorId;
        order.Version++;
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

    private static string ReservationSourceNumber(
        SalesOrder order,
        SalesOrderLine line) =>
        $"{order.Number}/{line.LineNumber:000}";

    private static object Snapshot(SalesOrder order) => new
    {
        order.Id,
        order.Number,
        order.QuotationId,
        order.CustomerId,
        order.CurrencyId,
        order.SalesPriceListId,
        order.PaymentTermId,
        order.Status,
        order.OrderDate,
        order.ExchangeRate,
        order.Subtotal,
        order.HeaderDiscountAmount,
        order.TaxAmount,
        order.GrandTotal,
        order.RequiresApproval,
        order.ApprovalReason,
        order.Version
    };

    private static object Snapshot(SalesOrderLine line) => new
    {
        line.Id,
        line.SalesOrderId,
        line.QuotationLineId,
        line.ProductId,
        line.UnitOfMeasureId,
        line.WarehouseId,
        line.LineNumber,
        line.FulfillmentStatus,
        line.Quantity,
        line.BaseUnitPrice,
        line.UnitPrice,
        line.DiscountPercent,
        line.DiscountAmount,
        line.TaxPercent,
        line.TaxAmount,
        line.LineTotal,
        line.ReservedQuantity,
        line.DeliveredQuantity,
        line.InvoicedQuantity,
        line.CancelledQuantity
    };

    private sealed record NormalizedCreate(
        Quotation Quotation,
        Guid? WarehouseId,
        DateTime OrderDate,
        string? Notes,
        IReadOnlyList<NormalizedLine> Lines);

    private sealed record NormalizedUpdate(
        Guid? SalesPriceListId,
        Guid? PaymentTermId,
        DateTime OrderDate,
        decimal ExchangeRate,
        string? Notes);

    private sealed record NormalizedLine(
        QuotationLine QuotationLine,
        decimal Quantity);

    private sealed class ReservationPlan(
        SalesOrderLine line,
        Guid warehouseId,
        decimal quantity)
    {
        public SalesOrderLine Line { get; } = line;
        public Guid WarehouseId { get; } = warehouseId;
        public decimal Quantity { get; } = quantity;
        public decimal ReservedQuantity { get; set; }
        public decimal ShortageQuantity { get; set; }
        public string? Number { get; set; }
    }
}
