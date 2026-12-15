using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Core;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPMODEL.Entities.Core;
using SOPMODEL.Entities.Finance;
using SOPMODEL.Entities.Purchasing;
using SOPMODEL.Entities.Sales;

namespace SOPDB.Services;

public sealed partial class DocumentFlowService(
    ApplicationDbContext db,
    IPermissionChecker permissionChecker,
    TransactionNumberService numberService,
    AuditService audit) : IDocumentFlowService
{
    public const string OrderDeliveryDocumentType = "ORDER_DELIVERY";

    public async Task<DocumentFlowResult> AddQuotationToSalesOrderAsync(
        AddQuotationToSalesOrderCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default)
    {
        var actorId = ActorId(principal);
        if (!actorId.HasValue || !await CanAsync(
                principal, PermissionResources.SalesOrder,
                PermissionActions.Edit))
        {
            return DocumentFlowResult.Failure(
                "Tidak memiliki akses menambahkan Quotation ke Sales Order.");
        }
        var order = await db.SalesOrders.SingleOrDefaultAsync(
            x => x.Id == command.SalesOrderId && !x.IsDeleted,
            cancellationToken);
        if (order is null)
        {
            return DocumentFlowResult.Failure("Sales Order tidak ditemukan.");
        }
        if (order.Version != command.BaseVersion)
        {
            return DocumentFlowResult.Failure(
                $"VERSION_CONFLICT: Sales Order sudah berubah. Version saat ini {order.Version}.");
        }
        if (order.Status != SalesOrderStatuses.Draft)
        {
            return DocumentFlowResult.Failure(
                "Quotation hanya dapat ditambahkan saat Sales Order Draft.");
        }
        var quotation = await db.Quotations.AsNoTracking().SingleOrDefaultAsync(
            x => x.Id == command.QuotationId && !x.IsDeleted,
            cancellationToken);
        if (quotation is null || quotation.Status != QuotationStatuses.Accepted)
        {
            return DocumentFlowResult.Failure(
                "Quotation harus Accepted sebelum ditambahkan ke Sales Order.");
        }
        if (quotation.CustomerId != order.CustomerId ||
            quotation.CurrencyId != order.CurrencyId)
        {
            return DocumentFlowResult.Failure(
                "Customer dan currency Quotation harus sama dengan Sales Order.");
        }
        var existingLink = await db.SalesOrderQuotations.AsNoTracking()
            .SingleOrDefaultAsync(
                x => x.QuotationId == quotation.Id,
                cancellationToken);
        if (existingLink is not null)
        {
            return existingLink.SalesOrderId == order.Id
                ? DocumentFlowResult.Success(order.Id, order.Number)
                : DocumentFlowResult.Failure(
                    "Quotation sudah terhubung ke Sales Order lain.");
        }

        var quotationLines = await db.QuotationLines.AsNoTracking()
            .Where(x => x.QuotationId == quotation.Id && x.AcceptedQuantity > 0m)
            .OrderBy(x => x.LineNumber)
            .ToListAsync(cancellationToken);
        if (quotationLines.Count == 0)
        {
            return DocumentFlowResult.Failure(
                "Quotation tidak memiliki product line yang diterima.");
        }
        var nextLine = await db.SalesOrderLines
            .Where(x => x.SalesOrderId == order.Id)
            .Select(x => (int?)x.LineNumber)
            .MaxAsync(cancellationToken) ?? 0;
        var added = 0;
        foreach (var source in quotationLines)
        {
            var quantity = command.Quantities.Count == 0
                ? source.AcceptedQuantity
                : command.Quantities.GetValueOrDefault(source.Id);
            if (quantity < 0m || quantity > source.AcceptedQuantity)
            {
                return DocumentFlowResult.Failure(
                    $"Quantity Quotation line {source.LineNumber} tidak valid.");
            }
            if (quantity == 0m) continue;

            var gross = quantity * source.BaseUnitPrice;
            var discount = Math.Round(
                gross * source.DiscountPercent / 100m, 2);
            var net = gross - discount;
            var tax = Math.Round(net * source.TaxPercent / 100m, 2);
            db.SalesOrderLines.Add(new SalesOrderLine
            {
                SalesOrderId = order.Id,
                QuotationLineId = source.Id,
                ProductId = source.ProductId,
                UnitOfMeasureId = source.UnitOfMeasureId,
                WarehouseId = await db.SalesOrderLines.AsNoTracking()
                    .Where(x => x.SalesOrderId == order.Id)
                    .Select(x => x.WarehouseId)
                    .FirstOrDefaultAsync(cancellationToken),
                LineNumber = ++nextLine,
                Description = source.Description,
                FulfillmentStatus = "Open",
                Quantity = quantity,
                BaseUnitPrice = source.BaseUnitPrice,
                UnitPrice = source.UnitPrice,
                DiscountPercent = source.DiscountPercent,
                DiscountAmount = discount,
                TaxPercent = source.TaxPercent,
                TaxAmount = tax,
                LineTotal = net + tax
            });
            added++;
        }
        if (added == 0)
        {
            return DocumentFlowResult.Failure(
                "Minimal satu product line Quotation harus dipilih.");
        }

        db.SalesOrderQuotations.Add(new SalesOrderQuotation
        {
            SalesOrderId = order.Id,
            QuotationId = quotation.Id,
            LinkedBy = actorId.Value
        });
        var trackedLines = db.ChangeTracker.Entries<SalesOrderLine>()
            .Where(x => x.Entity.SalesOrderId == order.Id)
            .Select(x => x.Entity)
            .ToList();
        var storedLines = await db.SalesOrderLines.AsNoTracking()
            .Where(x => x.SalesOrderId == order.Id)
            .ToListAsync(cancellationToken);
        var allLines = storedLines.Concat(trackedLines).ToList();
        order.Subtotal = allLines.Sum(x =>
            x.Quantity * x.UnitPrice - x.DiscountAmount);
        order.TaxAmount = allLines.Sum(x => x.TaxAmount);
        order.GrandTotal =
            order.Subtotal - order.HeaderDiscountAmount + order.TaxAmount;
        order.UpdatedAt = DateTime.UtcNow;
        order.UpdatedBy = actorId.Value;
        order.Version++;
        await db.SaveChangesAsync(cancellationToken);

        await WriteAuditAsync(
            principal, PermissionResources.SalesOrder, order.Id,
            $"menambahkan Quotation {quotation.Number} ke Sales Order {order.Number}.",
            cancellationToken);
        return DocumentFlowResult.Success(order.Id, order.Number);
    }

    public async Task<DocumentFlowResult> LinkSalesOrdersToPurchaseRequestAsync(
        LinkSalesOrdersToPurchaseRequestCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default)
    {
        var actorId = ActorId(principal);
        if (!actorId.HasValue || !await CanAsync(
                principal, PermissionResources.Purchasing,
                PermissionActions.Edit))
        {
            return DocumentFlowResult.Failure(
                "Tidak memiliki akses menghubungkan Sales Order dan Purchase Request.");
        }
        var ids = DistinctIds(command.SalesOrderIds);
        if (ids.Length == 0)
        {
            return DocumentFlowResult.Failure("Sales Order wajib dipilih.");
        }
        var request = await db.PurchaseRequests.AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == command.PurchaseRequestId,
                cancellationToken);
        var orders = await db.SalesOrders.AsNoTracking()
            .Where(x => ids.Contains(x.Id) && !x.IsDeleted &&
                        x.Status != SalesOrderStatuses.Cancelled)
            .ToListAsync(cancellationToken);
        if (request is null || orders.Count != ids.Length)
        {
            return DocumentFlowResult.Failure(
                "Purchase Request atau Sales Order tidak valid.");
        }
        if (orders.Any(x => x.CurrencyId != request.CurrencyId))
        {
            return DocumentFlowResult.Failure(
                "Currency Sales Order harus sama dengan Purchase Request.");
        }
        await AddMissingAsync(
            db.SalesOrderPurchaseRequests,
            ids,
            x => x.SalesOrderId,
            id => new SalesOrderPurchaseRequest
            {
                SalesOrderId = id,
                PurchaseRequestId = request.Id,
                LinkedBy = actorId.Value
            },
            x => x.PurchaseRequestId == request.Id,
            cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        await WriteAuditAsync(
            principal, PermissionResources.Purchasing, request.Id,
            $"menghubungkan {ids.Length} Sales Order ke Purchase Request {request.Number}.",
            cancellationToken);
        return DocumentFlowResult.Success(request.Id, request.Number);
    }

    public async Task<DocumentFlowResult> LinkPurchaseRequestsToPurchaseOrderAsync(
        LinkPurchaseRequestsToPurchaseOrderCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default)
    {
        var actorId = ActorId(principal);
        if (!actorId.HasValue || !await CanAsync(
                principal, PermissionResources.Purchasing,
                PermissionActions.Edit))
        {
            return DocumentFlowResult.Failure(
                "Tidak memiliki akses menghubungkan Purchase Request dan Purchase Order.");
        }
        var ids = DistinctIds(command.PurchaseRequestIds);
        var order = await db.PurchaseOrders.AsNoTracking().SingleOrDefaultAsync(
            x => x.Id == command.PurchaseOrderId, cancellationToken);
        var requests = await db.PurchaseRequests.AsNoTracking()
            .Where(x => ids.Contains(x.Id))
            .ToListAsync(cancellationToken);
        if (ids.Length == 0 || order is null || requests.Count != ids.Length)
        {
            return DocumentFlowResult.Failure(
                "Purchase Request atau Purchase Order tidak valid.");
        }
        if (requests.Any(x => x.BranchId != order.BranchId ||
                              x.CurrencyId != order.CurrencyId))
        {
            return DocumentFlowResult.Failure(
                "Branch dan currency Purchase Request harus sama dengan Purchase Order.");
        }
        await AddMissingAsync(
            db.PurchaseRequestPurchaseOrders,
            ids,
            x => x.PurchaseRequestId,
            id => new PurchaseRequestPurchaseOrder
            {
                PurchaseRequestId = id,
                PurchaseOrderId = order.Id,
                LinkedBy = actorId.Value
            },
            x => x.PurchaseOrderId == order.Id,
            cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        await WriteAuditAsync(
            principal, PermissionResources.Purchasing, order.Id,
            $"menghubungkan {ids.Length} Purchase Request ke Purchase Order {order.Number}.",
            cancellationToken);
        return DocumentFlowResult.Success(order.Id, order.Number);
    }

    public async Task<DocumentFlowResult> LinkPurchaseOrdersToReceiptAsync(
        LinkPurchaseOrdersToReceiptCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default)
    {
        var actorId = ActorId(principal);
        if (!actorId.HasValue || !await CanAsync(
                principal, PermissionResources.Purchasing,
                PermissionActions.Edit))
        {
            return DocumentFlowResult.Failure(
                "Tidak memiliki akses menghubungkan Purchase Order dan Goods Receive.");
        }
        var ids = DistinctIds(command.PurchaseOrderIds);
        var receipt = await db.PurchaseReceipts.AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == command.PurchaseReceiptId,
                cancellationToken);
        var orders = await db.PurchaseOrders.AsNoTracking()
            .Where(x => ids.Contains(x.Id))
            .ToListAsync(cancellationToken);
        if (ids.Length == 0 || receipt is null || orders.Count != ids.Length)
        {
            return DocumentFlowResult.Failure(
                "Purchase Order atau Goods Receive tidak valid.");
        }
        if (orders.Any(x => x.SupplierId != receipt.SupplierId ||
                            x.BranchId != receipt.BranchId ||
                            x.CurrencyId != receipt.CurrencyId))
        {
            return DocumentFlowResult.Failure(
                "Supplier, branch, dan currency PO harus sama dengan Goods Receive.");
        }
        await AddMissingAsync(
            db.PurchaseOrderReceipts,
            ids,
            x => x.PurchaseOrderId,
            id => new PurchaseOrderReceipt
            {
                PurchaseOrderId = id,
                PurchaseReceiptId = receipt.Id,
                LinkedBy = actorId.Value
            },
            x => x.PurchaseReceiptId == receipt.Id,
            cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        await WriteAuditAsync(
            principal, PermissionResources.Purchasing, receipt.Id,
            $"menghubungkan {ids.Length} Purchase Order ke Goods Receive {receipt.Number}.",
            cancellationToken);
        return DocumentFlowResult.Success(receipt.Id, receipt.Number);
    }

    public Task<DocumentFlowResult> LinkPurchaseOrdersToPaymentAsync(
        LinkPurchaseOrdersToPaymentCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default) =>
        LinkPurchasePaymentAsync(command, principal, cancellationToken);

    public async Task<DocumentFlowResult> CreateOrderDeliveryAsync(
        CreateOrderDeliveryCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default)
    {
        var actorId = ActorId(principal);
        if (!actorId.HasValue || !await CanAsync(
                principal, PermissionResources.SalesOrder,
                command.SalesOrderIds.Count == 0 ? PermissionActions.Create : PermissionActions.Edit))
        {
            return DocumentFlowResult.Failure(
                "Tidak memiliki akses membuat Order Delivery.");
        }
        if (command.SalesOrderIds.Count == 0)
            return await CreateDirectDeliveryAsync(command, principal, cancellationToken);
        var idempotencyKey = Clean(command.IdempotencyKey, 100);
        if (idempotencyKey is not null)
        {
            var existing = await db.OrderDeliveries.AsNoTracking()
                .SingleOrDefaultAsync(
                    x => x.IdempotencyKey == idempotencyKey,
                    cancellationToken);
            if (existing is not null)
            {
                return DocumentFlowResult.Success(existing.Id, existing.Number);
            }
        }
        var orderIds = DistinctIds(command.SalesOrderIds);
        var lineCommands = command.Lines.ToArray();
        var lineIds = lineCommands.Select(x => x.SalesOrderLineId).Distinct().ToArray();
        if (orderIds.Length == 0 || lineCommands.Length == 0 ||
            lineIds.Length != lineCommands.Length ||
            lineCommands.Any(x => x.Quantity <= 0m))
        {
            return DocumentFlowResult.Failure(
                "Sales Order dan line delivery wajib valid dan tidak boleh duplikat.");
        }
        var orders = await db.SalesOrders.AsNoTracking()
            .Where(x => orderIds.Contains(x.Id) && !x.IsDeleted)
            .ToListAsync(cancellationToken);
        if (orders.Count != orderIds.Length ||
            orders.Any(x => x.Status is not SalesOrderStatuses.Confirmed and
                            not SalesOrderStatuses.Processing and
                            not SalesOrderStatuses.PartiallyFulfilled))
        {
            return DocumentFlowResult.Failure(
                "Order Delivery hanya dapat dibuat dari Sales Order aktif yang sudah Confirmed.");
        }
        var customerId = orders[0].CustomerId;
        if (orders.Any(x => x.CustomerId != customerId || x.BranchId != orders[0].BranchId) ||
            command.DeliveryDate < orders.Max(x => DateOnly.FromDateTime(x.OrderDate)))
        {
            return DocumentFlowResult.Failure(
                "Semua Sales Order harus untuk customer dan cabang yang sama, dengan tanggal pengiriman yang valid.");
        }
        var lines = await db.SalesOrderLines
            .Where(x => lineIds.Contains(x.Id) && orderIds.Contains(x.SalesOrderId))
            .ToDictionaryAsync(x => x.Id, cancellationToken);
        if (lines.Count != lineCommands.Length)
        {
            return DocumentFlowResult.Failure(
                "Line Order Delivery bukan milik Sales Order yang dipilih.");
        }
        var alreadyPlanned = await db.OrderDeliveryLines.AsNoTracking()
            .Where(x => x.SalesOrderLineId.HasValue && lineIds.Contains(x.SalesOrderLineId.Value))
            .GroupBy(x => x.SalesOrderLineId)
            .Select(x => new { SalesOrderLineId = x.Key!.Value, Quantity = x.Sum(y => y.Quantity) })
            .ToDictionaryAsync(x => x.SalesOrderLineId, x => x.Quantity,
                cancellationToken);
        foreach (var item in lineCommands)
        {
            var source = lines[item.SalesOrderLineId];
            var remaining = source.Quantity - source.CancelledQuantity -
                alreadyPlanned.GetValueOrDefault(source.Id);
            if (item.Quantity > remaining)
            {
                return DocumentFlowResult.Failure(
                    $"Quantity delivery line {source.LineNumber} melebihi sisa {remaining:N4}.");
            }
        }

        var now = DateTime.UtcNow;
        var delivery = new OrderDelivery
        {
            Number = await numberService.NextAsync(
                OrderDeliveryDocumentType, "OD", 5),
            CustomerId = customerId,
            BranchId = orders[0].BranchId,
            DeliveryDate = command.DeliveryDate,
            Status = OrderDeliveryStatuses.Ready,
            IdempotencyKey = idempotencyKey,
            Note = Clean(command.Note, 1000),
            CreatedAt = now,
            CreatedBy = actorId.Value,
            UpdatedAt = now,
            UpdatedBy = actorId.Value
        };
        db.OrderDeliveries.Add(delivery);
        foreach (var orderId in orderIds)
        {
            db.SalesOrderDeliveries.Add(new SalesOrderDelivery
            {
                SalesOrderId = orderId,
                OrderDeliveryId = delivery.Id,
                LinkedBy = actorId.Value
            });
        }
        var lineNumber = 0;
        foreach (var item in lineCommands)
        {
            var source = lines[item.SalesOrderLineId];
            db.OrderDeliveryLines.Add(new OrderDeliveryLine
            {
                OrderDeliveryId = delivery.Id,
                SalesOrderLineId = source.Id,
                ProductId = source.ProductId,
                LineNumber = ++lineNumber,
                Quantity = item.Quantity,
                CreatedAt = now
            });
        }
        await db.SaveChangesAsync(cancellationToken);
        await WriteAuditAsync(
            principal, PermissionResources.SalesOrder, delivery.Id,
            $"membuat Order Delivery {delivery.Number} dari {orderIds.Length} Sales Order.",
            cancellationToken);
        return DocumentFlowResult.Success(delivery.Id, delivery.Number);
    }

    public async Task<DocumentFlowResult> LinkOrderDeliveriesToGoodsIssueAsync(
        LinkOrderDeliveriesToGoodsIssueCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default)
    {
        var actorId = ActorId(principal);
        if (!actorId.HasValue || !await CanAsync(
                principal, PermissionResources.SalesOrder,
                PermissionActions.Edit))
        {
            return DocumentFlowResult.Failure(
                "Tidak memiliki akses menghubungkan Order Delivery dan Goods Issue.");
        }
        var deliveryIds = DistinctIds(command.OrderDeliveryIds);
        var issue = await db.SalesGoodsIssues.AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == command.SalesGoodsIssueId,
                cancellationToken);
        var deliveries = await db.OrderDeliveries
            .Where(x => deliveryIds.Contains(x.Id) &&
                        x.Status != OrderDeliveryStatuses.Cancelled)
            .ToListAsync(cancellationToken);
        if (deliveryIds.Length == 0 || issue is null ||
            deliveries.Count != deliveryIds.Length ||
            deliveries.Any(x => x.CustomerId != issue.CustomerId ||
                (x.BranchId.HasValue && issue.BranchId.HasValue && x.BranchId != issue.BranchId)))
        {
            return DocumentFlowResult.Failure(
                "Order Delivery atau Goods Issue tidak valid.");
        }
        var existingLinks = await db.OrderDeliveryGoodsIssues.AsNoTracking()
            .Where(x => x.SalesGoodsIssueId == issue.Id)
            .Select(x => x.OrderDeliveryId)
            .ToListAsync(cancellationToken);
        if (existingLinks.Count > 0)
        {
            return existingLinks.Order().SequenceEqual(deliveryIds.Order())
                ? DocumentFlowResult.Success(issue.Id, issue.Number)
                : DocumentFlowResult.Failure(
                    "Goods Issue sudah dialokasikan ke Order Delivery lain.");
        }

        var issueLines = await db.SalesGoodsIssueLines.AsNoTracking()
            .Where(x => x.SalesGoodsIssueId == issue.Id)
            .OrderBy(x => x.LineNumber)
            .ToListAsync(cancellationToken);
        var deliveryLines = await db.OrderDeliveryLines
            .Where(x => deliveryIds.Contains(x.OrderDeliveryId))
            .ToListAsync(cancellationToken);
        deliveryLines = deliveryLines
            .OrderBy(x => Array.IndexOf(deliveryIds, x.OrderDeliveryId))
            .ThenBy(x => x.LineNumber)
            .ToList();
        foreach (var issueLine in issueLines)
        {
            var remaining = issueLine.Quantity;
            foreach (var deliveryLine in deliveryLines.Where(x =>
                         x.SalesOrderLineId == issueLine.SalesOrderLineId &&
                         x.ProductId == issueLine.ProductId &&
                         x.IssuedQuantity < x.Quantity))
            {
                var allocated = Math.Min(
                    deliveryLine.Quantity - deliveryLine.IssuedQuantity,
                    remaining);
                deliveryLine.IssuedQuantity += allocated;
                remaining -= allocated;
                if (remaining <= 0m) break;
            }
            if (remaining > 0m)
            {
                return DocumentFlowResult.Failure(
                    $"Quantity Goods Issue line {issueLine.LineNumber} melebihi Order Delivery terpilih.");
            }
        }
        foreach (var delivery in deliveries)
        {
            var lines = deliveryLines.Where(x => x.OrderDeliveryId == delivery.Id)
                .ToArray();
            delivery.Status = lines.All(x => x.IssuedQuantity >= x.Quantity)
                ? OrderDeliveryStatuses.Issued
                : OrderDeliveryStatuses.PartiallyIssued;
            delivery.UpdatedAt = DateTime.UtcNow;
            delivery.UpdatedBy = actorId.Value;
            delivery.Version++;
            db.OrderDeliveryGoodsIssues.Add(new OrderDeliveryGoodsIssue
            {
                OrderDeliveryId = delivery.Id,
                SalesGoodsIssueId = issue.Id,
                LinkedBy = actorId.Value
            });
        }
        await db.SaveChangesAsync(cancellationToken);
        await WriteAuditAsync(
            principal, PermissionResources.SalesOrder, issue.Id,
            $"menghubungkan Goods Issue {issue.Number} ke {deliveryIds.Length} Order Delivery.",
            cancellationToken);
        return DocumentFlowResult.Success(issue.Id, issue.Number);
    }

    public Task<DocumentFlowResult> LinkSalesOrdersToPaymentAsync(
        LinkSalesOrdersToPaymentCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default) =>
        LinkSalesPaymentAsync(command, principal, cancellationToken);

    private async Task<DocumentFlowResult> LinkPurchasePaymentAsync(
        LinkPurchaseOrdersToPaymentCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken)
    {
        var actorId = ActorId(principal);
        if (!actorId.HasValue || !await CanAsync(
                principal, PermissionResources.Payment,
                PermissionActions.Edit))
        {
            return DocumentFlowResult.Failure(
                "Tidak memiliki akses menghubungkan Purchase Payment.");
        }
        var payment = await db.Payments.AsNoTracking().SingleOrDefaultAsync(
            x => x.Id == command.PaymentId, cancellationToken);
        var ids = command.PurchaseOrderAllocations.Keys.Distinct().ToArray();
        var orders = await db.PurchaseOrders.AsNoTracking()
            .Where(x => ids.Contains(x.Id))
            .ToListAsync(cancellationToken);
        if (payment is null || ids.Length == 0 || orders.Count != ids.Length ||
            payment.Direction != PaymentDirections.Outbound ||
            command.PurchaseOrderAllocations.Values.Any(x => x <= 0m) ||
            orders.Any(x => x.SupplierId != payment.BusinessPartnerId ||
                            x.BranchId != payment.BranchId ||
                            x.CurrencyId != payment.CurrencyId))
        {
            return DocumentFlowResult.Failure(
                "Payment outbound dan Purchase Order harus memiliki supplier, branch, currency, serta allocation yang sama/valid.");
        }
        var existing = await TotalDocumentAllocationsAsync(payment.Id,
            cancellationToken);
        var newAmount = command.PurchaseOrderAllocations.Sum(x => x.Value);
        if (existing + newAmount > payment.Amount)
        {
            return DocumentFlowResult.Failure(
                "Total allocation Purchase Payment melebihi amount Payment.");
        }
        foreach (var item in command.PurchaseOrderAllocations)
        {
            if (!await db.PurchaseOrderPayments.AnyAsync(
                    x => x.PaymentId == payment.Id &&
                         x.PurchaseOrderId == item.Key,
                    cancellationToken))
            {
                db.PurchaseOrderPayments.Add(new PurchaseOrderPayment
                {
                    PaymentId = payment.Id,
                    PurchaseOrderId = item.Key,
                    AllocatedAmount = item.Value,
                    LinkedBy = actorId.Value
                });
            }
        }
        await db.SaveChangesAsync(cancellationToken);
        await WriteAuditAsync(
            principal, PermissionResources.Payment, payment.Id,
            $"menghubungkan Purchase Payment {payment.Number} ke {ids.Length} Purchase Order.",
            cancellationToken);
        return DocumentFlowResult.Success(payment.Id, payment.Number);
    }

    private async Task<DocumentFlowResult> LinkSalesPaymentAsync(
        LinkSalesOrdersToPaymentCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken)
    {
        var actorId = ActorId(principal);
        if (!actorId.HasValue || !await CanAsync(
                principal, PermissionResources.Payment,
                PermissionActions.Edit))
        {
            return DocumentFlowResult.Failure(
                "Tidak memiliki akses menghubungkan Sales Payment.");
        }
        var payment = await db.Payments.AsNoTracking().SingleOrDefaultAsync(
            x => x.Id == command.PaymentId, cancellationToken);
        var ids = command.SalesOrderAllocations.Keys.Distinct().ToArray();
        var orders = await db.SalesOrders.AsNoTracking()
            .Where(x => ids.Contains(x.Id) && !x.IsDeleted)
            .ToListAsync(cancellationToken);
        if (payment is null || ids.Length == 0 || orders.Count != ids.Length ||
            payment.Direction != PaymentDirections.Inbound ||
            command.SalesOrderAllocations.Values.Any(x => x <= 0m) ||
            orders.Any(x => x.CustomerId != payment.BusinessPartnerId ||
                            x.CurrencyId != payment.CurrencyId))
        {
            return DocumentFlowResult.Failure(
                "Payment inbound dan Sales Order harus memiliki customer, currency, serta allocation yang sama/valid.");
        }
        var existing = await TotalDocumentAllocationsAsync(payment.Id,
            cancellationToken);
        var newAmount = command.SalesOrderAllocations.Sum(x => x.Value);
        if (existing + newAmount > payment.Amount)
        {
            return DocumentFlowResult.Failure(
                "Total allocation Sales Payment melebihi amount Payment.");
        }
        foreach (var item in command.SalesOrderAllocations)
        {
            if (!await db.SalesOrderPayments.AnyAsync(
                    x => x.PaymentId == payment.Id &&
                         x.SalesOrderId == item.Key,
                    cancellationToken))
            {
                db.SalesOrderPayments.Add(new SalesOrderPayment
                {
                    PaymentId = payment.Id,
                    SalesOrderId = item.Key,
                    AllocatedAmount = item.Value,
                    LinkedBy = actorId.Value
                });
            }
        }
        await db.SaveChangesAsync(cancellationToken);
        await WriteAuditAsync(
            principal, PermissionResources.Payment, payment.Id,
            $"menghubungkan Sales Payment {payment.Number} ke {ids.Length} Sales Order.",
            cancellationToken);
        return DocumentFlowResult.Success(payment.Id, payment.Number);
    }

    private async Task<decimal> TotalDocumentAllocationsAsync(
        Guid paymentId,
        CancellationToken cancellationToken) =>
        (await db.PurchaseOrderPayments.AsNoTracking()
            .Where(x => x.PaymentId == paymentId)
            .SumAsync(x => (decimal?)x.AllocatedAmount, cancellationToken) ?? 0m)
        + (await db.SalesOrderPayments.AsNoTracking()
            .Where(x => x.PaymentId == paymentId)
            .SumAsync(x => (decimal?)x.AllocatedAmount, cancellationToken) ?? 0m);

    private async Task WriteAuditAsync(
        ClaimsPrincipal principal,
        string resource,
        Guid recordId,
        string description,
        CancellationToken cancellationToken) =>
        await audit.WriteAsync(
            principal,
            "LINK_DOCUMENT",
            resource,
            recordId.ToString(),
            description,
            cancellationToken: cancellationToken);

    private Task<bool> CanAsync(
        ClaimsPrincipal principal,
        string resource,
        string action) =>
        permissionChecker.HasPermissionAsync(principal, resource, action);

    private static Guid? ActorId(ClaimsPrincipal principal)
    {
        var value = principal.FindFirstValue(ClaimTypes.NameIdentifier);
        return Guid.TryParse(value, out var id) ? id : null;
    }

    private static Guid[] DistinctIds(IEnumerable<Guid> ids) =>
        ids.Where(x => x != Guid.Empty).Distinct().ToArray();

    private static string? Clean(string? value, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        var trimmed = value.Trim();
        return trimmed.Length <= maxLength ? trimmed : trimmed[..maxLength];
    }

    private static async Task AddMissingAsync<T>(
        DbSet<T> set,
        Guid[] ids,
        Func<T, Guid> idSelector,
        Func<Guid, T> factory,
        System.Linq.Expressions.Expression<Func<T, bool>> scope,
        CancellationToken cancellationToken)
        where T : class
    {
        var existing = (await set.AsNoTracking().Where(scope)
                .ToListAsync(cancellationToken))
            .Select(idSelector)
            .ToHashSet();
        foreach (var id in ids.Where(x => !existing.Contains(x)))
        {
            set.Add(factory(id));
        }
    }
}
