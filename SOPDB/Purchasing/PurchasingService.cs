using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Purchasing;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;
using SOPDB.Finance;
using SOPMODEL.Entities.Core;
using SOPMODEL.Entities.Finance;
using SOPMODEL.Entities.Inventory;
using SOPMODEL.Entities.MasterData;
using SOPMODEL.Entities.Purchasing;
using SOPMODEL.Entities.Sales;

namespace SOPDB.Purchasing;

public sealed partial class PurchasingService(
    ApplicationDbContext db,
    IPermissionChecker permissionChecker,
    TransactionNumberService numberService,
    AuditService audit,
    SOPDB.Workflow.DocumentWorkflowBridge? workflows = null) : IPurchasingService
{
    public const string PurchaseRequestDocumentType = "PURCHASE_REQUEST";
    public const string PurchaseOrderDocumentType = "PURCHASE_ORDER";
    public const string PurchaseReceiptDocumentType = "PURCHASE_RECEIPT";
    public const string SupplierInvoiceDocumentType = "SUPPLIER_INVOICE";

    public async Task<PurchasingResult> CreatePurchaseRequestAsync(
        CreatePurchaseRequestCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default)
    {
        if (!await CanAsync(principal, PermissionActions.Create))
        {
            return PurchasingResult.Failure(
                "Tidak memiliki akses membuat Purchase Request.");
        }
        var actorId = ActorId(principal);
        if (!actorId.HasValue)
        {
            return PurchasingResult.Failure("Identitas actor tidak valid.");
        }

        using var entry = db.BeginTransactionEntry();
        var entryBranch = await db.ResolveTransactionEntryBranchAsync(command.BranchId, principal,
            PermissionResources.Purchasing, cancellationToken);
        if (entryBranch == Guid.Empty)
            return PurchasingResult.Failure("Pilih Branch yang diizinkan atau atur Default Branch pada profil User.");
        command = command with { BranchId = entryBranch };

        if (!string.IsNullOrWhiteSpace(command.IdempotencyKey))
        {
            var existing = await db.PurchaseRequests.AsNoTracking()
                .Where(x => x.IdempotencyKey == command.IdempotencyKey)
                .Select(x => new { x.Id, x.Number })
                .SingleOrDefaultAsync(cancellationToken);
            if (existing is not null)
            {
                return PurchasingResult.Success(existing.Id, existing.Number);
            }
        }

        try
        {
            await ValidatePurchaseRequestHeaderAsync(
                command,
                actorId.Value,
                cancellationToken);
        }
        catch (InvalidOperationException exception)
        {
            return PurchasingResult.Failure(exception.Message);
        }

        var sourceSalesOrderIds = command.SalesOrderIds?
            .Where(x => x != Guid.Empty)
            .Distinct()
            .ToArray() ?? [];
        var sourceSalesOrders = sourceSalesOrderIds.Length == 0
            ? []
            : await db.SalesOrders.AsNoTracking()
                .Where(x => sourceSalesOrderIds.Contains(x.Id) && !x.IsDeleted)
                .ToArrayAsync(cancellationToken);
        if (sourceSalesOrders.Length != sourceSalesOrderIds.Length ||
            sourceSalesOrders.Any(x =>
                x.CurrencyId != command.CurrencyId ||
                x.Status is SalesOrderStatuses.Draft or
                    SalesOrderStatuses.PendingApproval or
                    SalesOrderStatuses.Cancelled or
                    SalesOrderStatuses.Closed))
        {
            return PurchasingResult.Failure(
                "Purchase Request hanya dapat dibuat dari Sales Order aktif dengan currency yang sama.");
        }

        var now = DateTime.UtcNow;
        var request = new PurchaseRequest
        {
            Number = await numberService.NextAsync(
                PurchaseRequestDocumentType,
                "PRQ",
                5),
            RevisionNo = 0,
            RequestDate = command.RequestDate,
            RequiredDate = command.RequiredDate,
            RequesterUserId = command.RequesterUserId ?? actorId.Value,
            BranchId = command.BranchId,
            DepartmentId = command.DepartmentId,
            WarehouseId = command.WarehouseId,
            CurrencyId = command.CurrencyId,
            SourceType = Clean(command.SourceType, 30) ?? "Manual",
            SourceReference = Clean(command.SourceReference, 100),
            Note = Clean(command.Note, 1000),
            IdempotencyKey = Clean(command.IdempotencyKey, 120),
            CreatedAt = now,
            CreatedBy = actorId.Value,
            UpdatedAt = now,
            UpdatedBy = actorId.Value
        };
        db.PurchaseRequests.Add(request);
        foreach (var salesOrderId in sourceSalesOrderIds)
        {
            db.SalesOrderPurchaseRequests.Add(
                new SalesOrderPurchaseRequest
                {
                    SalesOrderId = salesOrderId,
                    PurchaseRequestId = request.Id,
                    LinkedAt = now,
                    LinkedBy = actorId.Value
                });
        }
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (!DatabaseFailure.IsRetryable(exception))
        {
            return PurchasingResult.Failure(
                "Nomor Purchase Request atau idempotency key sudah digunakan.");
        }

        await audit.WriteAsync(
            principal,
            "CREATE",
            PermissionResources.Purchasing,
            request.Id.ToString(),
            $"membuat Purchase Request {request.Number}.",
            after: Snapshot(request),
            cancellationToken: cancellationToken);
        return PurchasingResult.Success(request.Id, request.Number);
    }

    public async Task<PurchasingResult> AddPurchaseRequestLineAsync(
        AddPurchaseRequestLineCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default)
    {
        if (!await CanAsync(principal, PermissionActions.Edit))
        {
            return PurchasingResult.Failure(
                "Tidak memiliki akses mengubah Purchase Request.");
        }
        var actorId = ActorId(principal);
        if (!actorId.HasValue)
        {
            return PurchasingResult.Failure("Identitas actor tidak valid.");
        }

        var request = await db.PurchaseRequests.SingleOrDefaultAsync(
            x => x.Id == command.PurchaseRequestId, cancellationToken);
        if (request is null)
        {
            return PurchasingResult.Failure("Purchase Request tidak ditemukan.");
        }
        if (request.Status != PurchaseRequestStatuses.Draft)
        {
            return PurchasingResult.Failure(
                "Line hanya dapat ditambah saat Purchase Request Draft.");
        }

        NormalizedPurchaseRequestLine normalized;
        try
        {
            normalized = await NormalizePurchaseRequestLineAsync(
                request,
                command,
                cancellationToken);
        }
        catch (InvalidOperationException exception)
        {
            return PurchasingResult.Failure(exception.Message);
        }

        var lineNo = await db.PurchaseRequestLines
            .Where(x => x.PurchaseRequestId == request.Id)
            .Select(x => (int?)x.LineNumber)
            .MaxAsync(cancellationToken) ?? 0;
        var line = new PurchaseRequestLine
        {
            PurchaseRequestId = request.Id,
            LineNumber = lineNo + 1,
            ProductId = normalized.ProductId,
            NeedType = normalized.NeedType,
            Uom = normalized.Uom,
            RequestedQuantity = normalized.RequestedQuantity,
            RequiredDate = normalized.RequiredDate,
            SuggestedSupplierId = normalized.SuggestedSupplierId,
            EstimatedUnitPrice = normalized.EstimatedUnitPrice,
            Note = normalized.Note,
            CreatedAt = DateTime.UtcNow,
            CreatedBy = actorId.Value
        };
        request.EstimatedTotal += line.EstimatedLineTotal;
        Touch(request, actorId.Value);
        db.PurchaseRequestLines.Add(line);
        await db.SaveChangesAsync(cancellationToken);

        await audit.WriteAsync(
            principal,
            "CREATE",
            PermissionResources.Purchasing,
            line.Id.ToString(),
            $"menambah line Purchase Request {request.Number}.",
            after: new
            {
                PurchaseRequest = Snapshot(request),
                Line = Snapshot(line)
            },
            cancellationToken: cancellationToken);
        return PurchasingResult.Success(request.Id, request.Number);
    }

    public async Task<PurchasingResult> SubmitPurchaseRequestAsync(
        Guid purchaseRequestId,
        long baseVersion,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default)
    {
        if (!await CanAsync(principal, PermissionActions.Submit))
        {
            return PurchasingResult.Failure(
                "Tidak memiliki akses submit Purchase Request.");
        }
        return await ChangePurchaseRequestStatusAsync(
            purchaseRequestId,
            baseVersion,
            PurchaseRequestStatuses.Draft,
            PurchaseRequestStatuses.PendingApproval,
            principal,
            "SUBMIT",
            cancellationToken);
    }

    public async Task<PurchasingResult> ApprovePurchaseRequestAsync(
        Guid purchaseRequestId,
        long baseVersion,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default)
    {
        if (!await CanAsync(principal, PermissionActions.Approve))
        {
            return PurchasingResult.Failure(
                "Tidak memiliki akses approve Purchase Request.");
        }
        return await ChangePurchaseRequestStatusAsync(
            purchaseRequestId,
            baseVersion,
            PurchaseRequestStatuses.PendingApproval,
            PurchaseRequestStatuses.Approved,
            principal,
            "APPROVE",
            cancellationToken);
    }

    public async Task<PurchasingResult> CreatePurchaseOrderFromRequestAsync(
        CreatePurchaseOrderFromRequestCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default)
    {
        if (!await CanAsync(principal, PermissionActions.Create))
        {
            return PurchasingResult.Failure(
                "Tidak memiliki akses membuat Purchase Order.");
        }
        var actorId = ActorId(principal);
        if (!actorId.HasValue)
        {
            return PurchasingResult.Failure("Identitas actor tidak valid.");
        }
        if (!string.IsNullOrWhiteSpace(command.IdempotencyKey))
        {
            var existing = await db.PurchaseOrders.AsNoTracking()
                .Where(x => x.IdempotencyKey == command.IdempotencyKey)
                .Select(x => new { x.Id, x.Number })
                .SingleOrDefaultAsync(cancellationToken);
            if (existing is not null)
            {
                return PurchasingResult.Success(existing.Id, existing.Number);
            }
        }

        var requestIds = new[] { command.PurchaseRequestId }.Concat(command.AdditionalPurchaseRequestIds ?? []).ToArray();
        if (requestIds.Length > 20 || requestIds.Contains(Guid.Empty) || requestIds.Distinct().Count() != requestIds.Length)
            return PurchasingResult.Failure("Select at most twenty distinct purchase requests.");
        var requests = await db.PurchaseRequests.Where(x => requestIds.Contains(x.Id)).OrderBy(x => x.Id).ToListAsync(cancellationToken);
        var request = requests.SingleOrDefault(x => x.Id == command.PurchaseRequestId);
        if (request is null || requests.Count != requestIds.Length)
        {
            return PurchasingResult.Failure("Purchase Request tidak ditemukan.");
        }
        if (requests.Any(x => x.Status is not PurchaseRequestStatuses.Approved and not PurchaseRequestStatuses.PartiallySourced))
        {
            return PurchasingResult.Failure(
                "Purchase Request harus Approved/PartiallySourced.");
        }
        if (requests.Any(x => x.BranchId != request.BranchId || x.DepartmentId != request.DepartmentId || x.WarehouseId != request.WarehouseId))
            return PurchasingResult.Failure("Combined purchase requests must use the same branch, department and warehouse.");
        var currencyId = command.CurrencyId ?? request.CurrencyId;
        if (!command.CurrencyId.HasValue && requests.Any(x => x.CurrencyId != currencyId))
            return PurchasingResult.Failure("Select the order currency when combining purchase requests in different currencies.");
        var orderCurrency = await db.Currencies.AsNoTracking().SingleOrDefaultAsync(x => x.Id == currencyId && !x.IsDeleted && x.IsActive && x.IsPurchaseEnabled, cancellationToken);
        if (orderCurrency is null) return PurchasingResult.Failure("The purchase order currency is unavailable.");
        if (command.RequiredDate < command.OrderDate)
        {
            return PurchasingResult.Failure(
                "Required date PO tidak boleh lebih awal dari order date.");
        }
        if (command.ExchangeRateSnapshot <= 0m)
        {
            return PurchasingResult.Failure("Exchange rate PO tidak valid.");
        }
        if (command.FreightAmount < 0m)
        {
            return PurchasingResult.Failure("Freight amount tidak boleh negatif.");
        }
        if (command.Lines.Count == 0)
        {
            return PurchasingResult.Failure("Purchase Order wajib memiliki line.");
        }
        var supplierEligibility = await new SupplierEligibilityService(db).CheckAsync(command.SupplierId, command.OrderDate, cancellationToken);
        if (!supplierEligibility.Eligible) return PurchasingResult.Failure(supplierEligibility.Message);
        if (command.PaymentTermId.HasValue &&
            !await db.PaymentTerms.AsNoTracking().AnyAsync(
                x => x.Id == command.PaymentTermId &&
                     x.IsActive &&
                     !x.IsDeleted,
                cancellationToken))
        {
            return PurchasingResult.Failure("Payment Term tidak valid.");
        }

        var requestLineIds = command.Lines
            .Select(line => line.PurchaseRequestLineId)
            .ToArray();
        var requestLines = await db.PurchaseRequestLines
            .Where(x =>
                requestIds.Contains(x.PurchaseRequestId) &&
                requestLineIds.Contains(x.Id))
            .ToListAsync(cancellationToken);
        if (requestLines.Count != command.Lines.Count)
        {
            return PurchasingResult.Failure(
                "Line Purchase Request tidak lengkap atau tidak valid.");
        }
        if (requests.Any(x => !requestLines.Any(line => line.PurchaseRequestId == x.Id)))
            return PurchasingResult.Failure("Every selected purchase request must contribute an order line.");

        var now = DateTime.UtcNow;
        var order = new PurchaseOrder
        {
            Number = await numberService.NextAsync(
                PurchaseOrderDocumentType,
                "PO",
                5),
            RevisionNo = 0,
            OrderDate = command.OrderDate,
            RequiredDate = command.RequiredDate,
            SupplierId = command.SupplierId,
            BranchId = request.BranchId,
            DepartmentId = request.DepartmentId,
            WarehouseId = request.WarehouseId,
            CurrencyId = currencyId,
            PaymentTermId = command.PaymentTermId,
            ExchangeRateSnapshot = command.ExchangeRateSnapshot,
            FreightAmount = command.FreightAmount,
            Note = Clean(command.Note, 1000),
            IdempotencyKey = Clean(command.IdempotencyKey, 120),
            CreatedAt = now,
            CreatedBy = actorId.Value,
            UpdatedAt = now,
            UpdatedBy = actorId.Value
        };

        var seenPrLines = new HashSet<Guid>();
        var lineNo = 0;
        foreach (var commandLine in command.Lines)
        {
            if (!seenPrLines.Add(commandLine.PurchaseRequestLineId))
            {
                return PurchasingResult.Failure(
                    "Line Purchase Request tidak boleh dipakai ganda pada PO yang sama.");
            }
            var requestLine = requestLines.Single(
                x => x.Id == commandLine.PurchaseRequestLineId);
            var remaining = requestLine.RequestedQuantity -
                requestLine.SourcedQuantity;
            if (commandLine.Quantity <= 0m ||
                commandLine.Quantity > remaining)
            {
                return PurchasingResult.Failure(
                    $"Quantity PO untuk line {requestLine.LineNumber} melebihi sisa PR {remaining:N2}.");
            }
            if (commandLine.UnitPrice < 0m ||
                commandLine.DiscountAmount < 0m ||
                commandLine.TaxAmount < 0m)
            {
                return PurchasingResult.Failure(
                    "Harga, diskon, atau pajak PO tidak valid.");
            }
            var gross = decimal.Round(commandLine.Quantity * commandLine.UnitPrice, orderCurrency.MinorUnitDigits, MidpointRounding.AwayFromZero);
            if (commandLine.DiscountAmount > gross)
            {
                return PurchasingResult.Failure(
                    "Diskon line PO tidak boleh melebihi nilai bruto.");
            }
            var lineTotal =
                gross - commandLine.DiscountAmount + commandLine.TaxAmount;
            order.SubtotalAmount += gross - commandLine.DiscountAmount;
            order.DiscountAmount += commandLine.DiscountAmount;
            order.TaxAmount += commandLine.TaxAmount;
            requestLine.SourcedQuantity += commandLine.Quantity;
            requestLine.Version++;
            db.PurchaseOrderLines.Add(new PurchaseOrderLine
            {
                PurchaseOrderId = order.Id,
                LineNumber = ++lineNo,
                PurchaseRequestLineId = requestLine.Id,
                ProductId = requestLine.ProductId,
                NeedType = requestLine.NeedType,
                Uom = requestLine.Uom,
                OrderedQuantity = commandLine.Quantity,
                UnitPrice = commandLine.UnitPrice,
                DiscountAmount = commandLine.DiscountAmount,
                TaxAmount = commandLine.TaxAmount,
                LineTotal = lineTotal,
                Note = Clean(commandLine.Note, 500),
                CreatedAt = now,
                CreatedBy = actorId.Value
            });
        }
        order.TotalAmount =
            order.SubtotalAmount + order.TaxAmount + order.FreightAmount;
        foreach (var sourceRequest in requests)
        {
            sourceRequest.Status = await EffectivePurchaseRequestStatusAsync(sourceRequest.Id,
                requestLines.Where(x => x.PurchaseRequestId == sourceRequest.Id).ToArray(), cancellationToken);
            Touch(sourceRequest, actorId.Value);
        }

        db.PurchaseOrders.Add(order);
        foreach (var sourceRequest in requests)
            db.PurchaseRequestPurchaseOrders.Add(new PurchaseRequestPurchaseOrder
            {
                PurchaseRequestId = sourceRequest.Id,
                PurchaseOrderId = order.Id,
                LinkedAt = now,
                LinkedBy = actorId.Value
            });
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (!DatabaseFailure.IsRetryable(exception))
        {
            return PurchasingResult.Failure(
                "Nomor Purchase Order atau idempotency key sudah digunakan.");
        }

        await audit.WriteAsync(
            principal,
            "CREATE",
            PermissionResources.Purchasing,
            order.Id.ToString(),
            $"membuat Purchase Order {order.Number} dari {string.Join(", ", requests.Select(x => x.Number))}.",
            after: Snapshot(order),
            cancellationToken: cancellationToken);
        return PurchasingResult.Success(order.Id, order.Number);
    }

    public async Task<PurchasingResult> ApprovePurchaseOrderAsync(
        Guid purchaseOrderId,
        long baseVersion,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default)
    {
        if (!await CanAsync(principal, PermissionActions.Approve))
        {
            return PurchasingResult.Failure(
                "Tidak memiliki akses approve Purchase Order.");
        }
        var actorId = ActorId(principal);
        if (!actorId.HasValue)
        {
            return PurchasingResult.Failure("Identitas actor tidak valid.");
        }
        var order = await db.PurchaseOrders.SingleOrDefaultAsync(
            x => x.Id == purchaseOrderId,
            cancellationToken);
        if (order is null)
        {
            return PurchasingResult.Failure("Purchase Order tidak ditemukan.");
        }
        if (order.Version != baseVersion)
        {
            return PurchasingResult.Failure(
                $"Purchase Order sudah berubah. Version saat ini {order.Version}.");
        }
        if (order.Status != PurchaseOrderStatuses.Draft)
        {
            return PurchasingResult.Failure(
                "Purchase Order harus Draft untuk approve awal.");
        }
        var supplierEligibility = await new SupplierEligibilityService(db).CheckAsync(order.SupplierId, order.OrderDate, cancellationToken);
        if (!supplierEligibility.Eligible) return PurchasingResult.Failure(supplierEligibility.Message);
        var orderLineNeedTypes = await db.PurchaseOrderLines.AsNoTracking()
            .Where(x => x.PurchaseOrderId == order.Id)
            .Select(x => x.NeedType)
            .ToListAsync(cancellationToken);
        if (orderLineNeedTypes.Count == 0)
        {
            return PurchasingResult.Failure(
                "Purchase Order wajib memiliki line.");
        }
        if (!order.WarehouseId.HasValue &&
            orderLineNeedTypes.Contains(PurchaseNeedTypes.Stock))
        {
            return PurchasingResult.Failure(
                "Warehouse wajib dipilih pada Purchase Order sebelum approval untuk kebutuhan Stock.");
        }

        var before = Snapshot(order);
        order.Status = PurchaseOrderStatuses.Approved;
        order.ApprovedAt = DateTime.UtcNow;
        order.ApprovedBy = actorId.Value;
        Touch(order, actorId.Value);
        await db.SaveChangesAsync(cancellationToken);

        await audit.WriteAsync(
            principal,
            "APPROVE",
            PermissionResources.Purchasing,
            order.Id.ToString(),
            $"approve Purchase Order {order.Number}.",
            before,
            Snapshot(order),
            cancellationToken: cancellationToken);
        return PurchasingResult.Success(order.Id, order.Number);
    }

    public async Task<PurchasingResult> CreatePurchaseReceiptAsync(
        CreatePurchaseReceiptCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default)
    {
        if (!await CanAsync(principal, command.DraftId.HasValue ? PermissionActions.Edit : PermissionActions.Create))
        {
            return PurchasingResult.Failure(
                "Tidak memiliki akses membuat Purchase Receipt.");
        }
        var actorId = ActorId(principal);
        if (!actorId.HasValue)
        {
            return PurchasingResult.Failure("Identitas actor tidak valid.");
        }
        if (!PurchaseReceiptTypes.All.Contains(command.ReceiptType))
        {
            return PurchasingResult.Failure("Receipt Type tidak valid.");
        }
        if (command.Lines.Count == 0)
        {
            return PurchasingResult.Failure("Purchase Receipt wajib memiliki line.");
        }
        if (!command.DraftId.HasValue && !string.IsNullOrWhiteSpace(command.IdempotencyKey))
        {
            var existing = await db.PurchaseReceipts.AsNoTracking()
                .Where(x => x.IdempotencyKey == command.IdempotencyKey)
                .Select(x => new { x.Id, x.Number, x.Status })
                .SingleOrDefaultAsync(cancellationToken);
            if (existing is not null)
            {
                return command.SaveAsDraft == (existing.Status == PurchaseReceiptStatuses.Draft)
                    ? PurchasingResult.Success(existing.Id, existing.Number)
                    : PurchasingResult.Failure("Form receipt sudah digunakan. Buka dokumen yang tersimpan dari daftar.");
            }
        }
        var order = await db.PurchaseOrders.SingleOrDefaultAsync(
            x => x.Id == command.PurchaseOrderId,
            cancellationToken);
        if (order is null)
        {
            return PurchasingResult.Failure("Purchase Order tidak ditemukan.");
        }
        if (order.Status is not PurchaseOrderStatuses.Approved and
            not PurchaseOrderStatuses.PartiallyReceived)
        {
            return PurchasingResult.Failure(
                "Purchase Order harus Approved/PartiallyReceived untuk receipt.");
        }
        if (command.ReceiptDate < order.OrderDate)
        {
            return PurchasingResult.Failure(
                "Receipt date tidak boleh lebih awal dari order date.");
        }

        var orderLineIds = command.Lines
            .Select(line => line.PurchaseOrderLineId)
            .ToArray();
        var allOrderLines = await db.PurchaseOrderLines
            .Where(x => x.PurchaseOrderId == order.Id)
            .ToListAsync(cancellationToken);
        var orderLines = allOrderLines
            .Where(x => orderLineIds.Contains(x.Id))
            .ToList();
        if (orderLines.Count != command.Lines.Count)
        {
            return PurchasingResult.Failure(
                "Line Purchase Order tidak lengkap atau tidak valid.");
        }

        var draft = command.DraftId is { } draftId
            ? await db.PurchaseReceipts.SingleOrDefaultAsync(x => x.Id == draftId &&
                x.PurchaseOrderId == order.Id, cancellationToken)
            : null;
        if (command.DraftId.HasValue && (draft is null ||
            draft.Status != PurchaseReceiptStatuses.Draft || draft.Version != command.DraftVersion))
            return PurchasingResult.Failure("Draft receipt tidak tersedia atau sudah berubah.");

        if (draft is not null && !await RecordScopeGuard.AllowsAsync(db, principal,
                PermissionResources.Purchasing, PermissionActions.Edit, order.BranchId, order.WarehouseId,
                token: cancellationToken))
            return PurchasingResult.Failure("Draft receipt di luar scope Edit Anda.");

        if (draft is not null && !command.SaveAsDraft && !await CanAsync(principal, PermissionActions.Create))
            return PurchasingResult.Failure("Tidak memiliki akses posting Purchase Receipt.");

        if (command.SaveAsDraft)
        {
            var receiptDraft = draft ?? new PurchaseReceipt
            {
                Number = await numberService.NextAsync(PurchaseReceiptDocumentType, "GR", 5),
                PurchaseOrderId = order.Id,
                SupplierId = order.SupplierId,
                BranchId = order.BranchId,
                WarehouseId = order.WarehouseId,
                CurrencyId = order.CurrencyId,
                CreatedBy = actorId.Value,
                IdempotencyKey = Clean(command.IdempotencyKey, 120),
                Status = PurchaseReceiptStatuses.Draft
            };
            receiptDraft.ReceiptType = command.ReceiptType;
            receiptDraft.ReceiptDate = command.ReceiptDate;
            receiptDraft.Note = Clean(command.Note, 1000);
            receiptDraft.CustomData = System.Text.Json.JsonSerializer.Serialize(new PurchaseReceiptDraftData(command.Lines));
            if (draft is null) db.PurchaseReceipts.Add(receiptDraft);
            else receiptDraft.Version++;
            try
            {
                await audit.WriteAsync(principal, draft is null ? "CREATE" : "EDIT",
                    PermissionResources.Purchasing, receiptDraft.Id.ToString(),
                    $"menyimpan draft Purchase Receipt {receiptDraft.Number}.",
                    after: Snapshot(receiptDraft), cancellationToken: cancellationToken);
            }
            catch (DbUpdateConcurrencyException)
            {
                return PurchasingResult.Failure("Draft receipt sudah berubah. Muat ulang halaman.");
            }
            return PurchasingResult.Success(receiptDraft.Id, receiptDraft.Number);
        }

        var orderLinesById = orderLines.ToDictionary(x => x.Id);
        var commandStockProductIds = command.Lines
            .Where(commandLine =>
                commandLine.AcceptedQuantity > 0m &&
                orderLinesById[commandLine.PurchaseOrderLineId].NeedType ==
                    PurchaseNeedTypes.Stock)
            .Select(commandLine =>
                orderLinesById[commandLine.PurchaseOrderLineId].ProductId)
            .Distinct()
            .ToArray();
        var receiptLocations = new Dictionary<Guid, WarehouseProductLocation>();
        if (commandStockProductIds.Length > 0)
        {
            if (command.ReceiptType != PurchaseReceiptTypes.Goods)
            {
                return PurchasingResult.Failure(
                    "Receipt Type Goods wajib untuk penerimaan stock inventory.");
            }
            if (!order.WarehouseId.HasValue)
            {
                return PurchasingResult.Failure(
                    "Warehouse wajib untuk posting stock receipt.");
            }
            var validInventoryProductCount = await db.Products.AsNoTracking()
                .CountAsync(
                    x => commandStockProductIds.Contains(x.Id) &&
                         x.IsActive &&
                         x.IsInventoryItem,
                    cancellationToken);
            if (validInventoryProductCount != commandStockProductIds.Length)
            {
                return PurchasingResult.Failure(
                    "Product inventory receipt tidak valid.");
            }
            receiptLocations = await db.WarehouseProductLocations.AsNoTracking()
                .Where(x =>
                    x.WarehouseId == order.WarehouseId.Value &&
                    commandStockProductIds.Contains(x.ProductId) &&
                    x.IsActive &&
                    x.IsDefaultReceipt)
                .ToDictionaryAsync(x => x.ProductId, cancellationToken);
            if (receiptLocations.Count != commandStockProductIds.Length)
            {
                var missingCodes = await db.Products.AsNoTracking()
                    .Where(x =>
                        commandStockProductIds.Contains(x.Id) &&
                        !receiptLocations.Keys.Contains(x.Id))
                    .OrderBy(x => x.Code)
                    .Select(x => x.Code)
                    .ToArrayAsync(cancellationToken);
                return PurchasingResult.Failure(
                    $"Shelf default Goods Receipt belum dikonfigurasi untuk: {string.Join(", ", missingCodes)}.");
            }
        }

        var unitPosting = new SOPDB.Inventory.SerialUnitPosting(db);
        Dictionary<Guid, List<SOPDB.Inventory.PreparedSerialUnit>> serialPlans;
        try { serialPlans = await unitPosting.PrepareReceiptAsync(command, orderLinesById, cancellationToken); }
        catch (InvalidOperationException ex) { return PurchasingResult.Failure(ex.Message); }

        var now = DateTime.UtcNow;
        var receipt = draft ?? new PurchaseReceipt
        {
            Number = await numberService.NextAsync(
                PurchaseReceiptDocumentType,
                "GR",
                5),
            ReceiptType = command.ReceiptType,
            PurchaseOrderId = order.Id,
            SupplierId = order.SupplierId,
            BranchId = order.BranchId,
            WarehouseId = order.WarehouseId,
            CurrencyId = order.CurrencyId,
            ReceiptDate = command.ReceiptDate,
            Status = PurchaseReceiptStatuses.Posted,
            Note = Clean(command.Note, 1000),
            IdempotencyKey = Clean(command.IdempotencyKey, 120),
            CreatedAt = now,
            CreatedBy = actorId.Value,
            PostedAt = now,
            PostedBy = actorId.Value
        };
        if (draft is not null)
        {
            receipt.ReceiptType = command.ReceiptType;
            receipt.ReceiptDate = command.ReceiptDate;
            receipt.Note = Clean(command.Note, 1000);
            receipt.Status = PurchaseReceiptStatuses.Posted;
            receipt.CustomData = "{}";
            receipt.PostedAt = now;
            receipt.PostedBy = actorId.Value;
            receipt.Version++;
        }
        var seenPoLines = new HashSet<Guid>();
        var receiptLines = new List<PurchaseReceiptLine>();
        var lineNo = 0;
        foreach (var commandLine in command.Lines)
        {
            if (!seenPoLines.Add(commandLine.PurchaseOrderLineId))
            {
                return PurchasingResult.Failure(
                    "Line PO tidak boleh diterima ganda pada receipt yang sama.");
            }
            var orderLine = orderLines.Single(
                x => x.Id == commandLine.PurchaseOrderLineId);
            var remaining = orderLine.OrderedQuantity -
                orderLine.ReceivedQuantity -
                orderLine.CancelledQuantity;
            if (commandLine.ReceivedQuantity <= 0m ||
                commandLine.AcceptedQuantity < 0m ||
                commandLine.RejectedQuantity < 0m ||
                commandLine.AcceptedQuantity +
                    commandLine.RejectedQuantity !=
                    commandLine.ReceivedQuantity)
            {
                return PurchasingResult.Failure(
                    "Quantity receipt tidak valid.");
            }
            if (commandLine.ReceivedQuantity > remaining)
            {
                return PurchasingResult.Failure(
                    $"Receipt melebihi sisa PO line {orderLine.LineNumber}. Sisa {remaining:N2}.");
            }
            if (commandLine.UnitCost < 0m)
            {
                return PurchasingResult.Failure(
                    "Unit cost receipt tidak valid.");
            }
            orderLine.ReceivedQuantity += commandLine.AcceptedQuantity;
            orderLine.Version++;
            var lineAmount = commandLine.AcceptedQuantity *
                commandLine.UnitCost;
            string? shelf = null;
            if (orderLine.NeedType == PurchaseNeedTypes.Stock &&
                commandLine.AcceptedQuantity > 0m)
            {
                shelf = receiptLocations[orderLine.ProductId].Shelf;
                if (!string.IsNullOrWhiteSpace(commandLine.Shelf) &&
                    !string.Equals(
                        commandLine.Shelf.Trim(), shelf,
                        StringComparison.OrdinalIgnoreCase))
                {
                    return PurchasingResult.Failure(
                        $"Shelf PO line {orderLine.LineNumber} berubah. Muat ulang form receipt.");
                }
            }
            receipt.AcceptedAmount += lineAmount;
            var receiptLine = new PurchaseReceiptLine
            {
                PurchaseReceiptId = receipt.Id,
                LineNumber = ++lineNo,
                PurchaseOrderLineId = orderLine.Id,
                ProductId = orderLine.ProductId,
                Shelf = shelf,
                Uom = orderLine.Uom,
                ReceivedQuantity = commandLine.ReceivedQuantity,
                AcceptedQuantity = commandLine.AcceptedQuantity,
                RejectedQuantity = commandLine.RejectedQuantity,
                UnitCost = commandLine.UnitCost,
                LineAmount = lineAmount,
                TrackingSnapshotJson = Clean(
                    commandLine.TrackingSnapshotJson,
                    1000),
                Note = Clean(commandLine.Note, 500),
                CreatedAt = now,
                CreatedBy = actorId.Value
            };
            receiptLines.Add(receiptLine);
            db.PurchaseReceiptLines.Add(receiptLine);
        }

        var stockReceiptLines = receiptLines
            .Where(line =>
                orderLinesById[line.PurchaseOrderLineId!.Value].NeedType ==
                    PurchaseNeedTypes.Stock &&
                line.AcceptedQuantity > 0m)
            .ToArray();
        if (stockReceiptLines.Length > 0)
        {
            var inventoryProductIds = stockReceiptLines
                .Select(x => x.ProductId)
                .Distinct()
                .ToArray();

            var warehouseId = receipt.WarehouseId!.Value;
            var stockBalances = await db.StockBalances
                .Where(x => inventoryProductIds.Contains(x.ProductId) &&
                            x.WarehouseId == warehouseId)
                .ToDictionaryAsync(x => x.ProductId, cancellationToken);
            foreach (var stockReceiptLine in stockReceiptLines)
            {
                if (!stockBalances.TryGetValue(
                        stockReceiptLine.ProductId,
                        out var balance))
                {
                    balance = new StockBalance
                    {
                        ProductId = stockReceiptLine.ProductId,
                        WarehouseId = warehouseId
                    };
                    stockBalances.Add(stockReceiptLine.ProductId, balance);
                    db.StockBalances.Add(balance);
                }

                balance.OnHandQuantity += stockReceiptLine.AcceptedQuantity;
                balance.Shelf = stockReceiptLine.Shelf;
                balance.UpdatedAt = now;
                balance.Version++;
                if (serialPlans.TryGetValue(stockReceiptLine.PurchaseOrderLineId!.Value, out var serialUnits))
                {
                    unitPosting.Receive(receipt, stockReceiptLine, serialUnits, actorId.Value, balance);
                    continue;
                }
                db.StockLedgerEntries.Add(new StockLedgerEntry
                {
                    ProductId = stockReceiptLine.ProductId,
                    WarehouseId = warehouseId,
                    Shelf = stockReceiptLine.Shelf,
                    MovementType = "PurchaseReceipt",
                    SourceType = "PurchaseReceipt",
                    SourceNumber = receipt.Number,
                    Quantity = stockReceiptLine.AcceptedQuantity,
                    UnitCost = stockReceiptLine.UnitCost,
                    PostedAt = receipt.ReceiptDate.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc),
                    IdempotencyKey =
                        $"purchase-receipt:{receipt.Id:N}:{stockReceiptLine.Id:N}"
                });
            }
        }

        order.ReceivedAmount += receipt.AcceptedAmount;
        order.Status = EffectivePurchaseOrderReceiptStatus(allOrderLines);
        Touch(order, actorId.Value);
        if (draft is null) db.PurchaseReceipts.Add(receipt);
        db.PurchaseOrderReceipts.Add(new PurchaseOrderReceipt
        {
            PurchaseOrderId = order.Id,
            PurchaseReceiptId = receipt.Id,
            LinkedAt = now,
            LinkedBy = actorId.Value
        });
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return PurchasingResult.Failure("Receipt atau Purchase Order sudah berubah. Muat ulang dan coba lagi.");
        }
        catch (DbUpdateException exception) when (!DatabaseFailure.IsRetryable(exception))
        {
            return PurchasingResult.Failure(
                "Nomor Purchase Receipt atau idempotency key sudah digunakan.");
        }

        await audit.WriteAsync(
            principal,
            "CREATE",
            PermissionResources.Purchasing,
            receipt.Id.ToString(),
            $"mencatat Purchase Receipt {receipt.Number} untuk {order.Number}.",
            after: new
            {
                Receipt = Snapshot(receipt),
                StockPostings = stockReceiptLines.Select(line => new
                {
                    line.Id,
                    line.ProductId,
                    receipt.WarehouseId,
                    line.Shelf,
                    Quantity = line.AcceptedQuantity,
                    line.UnitCost
                }).ToArray()
            },
            cancellationToken: cancellationToken);
        return PurchasingResult.Success(receipt.Id, receipt.Number);
    }

    public async Task<PurchasingResult> CreateSupplierInvoiceAsync(
        CreateSupplierInvoiceCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default)
    {
        if (!await CanAsync(principal, PermissionActions.Create))
        {
            return PurchasingResult.Failure(
                "Tidak memiliki akses membuat Supplier Invoice.");
        }
        var actorId = ActorId(principal);
        if (!actorId.HasValue)
        {
            return PurchasingResult.Failure("Identitas actor tidak valid.");
        }
        if (command.Lines.Count == 0)
        {
            return PurchasingResult.Failure(
                "Supplier Invoice wajib memiliki line.");
        }
        if (command.DueDate < command.InvoiceDate)
        {
            return PurchasingResult.Failure(
                "Due date invoice tidak boleh lebih awal dari invoice date.");
        }
        if (command.FreightAmount < 0m)
        {
            return PurchasingResult.Failure("Freight amount tidak boleh negatif.");
        }
        if (!string.IsNullOrWhiteSpace(command.IdempotencyKey))
        {
            var existing = await db.SupplierInvoices.AsNoTracking()
                .Where(x => x.IdempotencyKey == command.IdempotencyKey)
                .Select(x => new { x.Id, x.Number })
                .SingleOrDefaultAsync(cancellationToken);
            if (existing is not null)
            {
                return PurchasingResult.Success(existing.Id, existing.Number);
            }
        }
        var order = await db.PurchaseOrders.SingleOrDefaultAsync(
            x => x.Id == command.PurchaseOrderId,
            cancellationToken);
        if (order is null)
        {
            return PurchasingResult.Failure("Purchase Order tidak ditemukan.");
        }
        if (order.Status is not PurchaseOrderStatuses.Received and
            not PurchaseOrderStatuses.PartiallyReceived and
            not PurchaseOrderStatuses.PartiallyInvoiced)
        {
            return PurchasingResult.Failure(
                "PO harus sudah memiliki receipt sebelum invoice.");
        }

        var orderLineIds = command.Lines
            .Select(line => line.PurchaseOrderLineId)
            .ToArray();
        var allOrderLines = await db.PurchaseOrderLines
            .Where(x => x.PurchaseOrderId == order.Id)
            .ToListAsync(cancellationToken);
        var orderLines = allOrderLines
            .Where(x => orderLineIds.Contains(x.Id))
            .ToList();
        if (orderLines.Count != command.Lines.Count)
        {
            return PurchasingResult.Failure(
                "Line Purchase Order invoice tidak valid.");
        }
        var receiptLineIds = command.Lines
            .Where(x => x.PurchaseReceiptLineId.HasValue)
            .Select(x => x.PurchaseReceiptLineId!.Value)
            .ToArray();
        var receiptLines = await db.PurchaseReceiptLines
            .Where(x => receiptLineIds.Contains(x.Id))
            .ToListAsync(cancellationToken);
        if (receiptLineIds.Length != receiptLines.Count)
        {
            return PurchasingResult.Failure(
                "Line receipt invoice tidak valid.");
        }

        var invoiceSerialPlans = new Dictionary<Guid, List<StockLotSerial>>();
        var selectedInvoiceUnits = new HashSet<Guid>();
        foreach (var input in command.Lines)
        {
            var sourceLine = orderLines.Single(x => x.Id == input.PurchaseOrderLineId);
            var serialized = await db.Products.AnyAsync(x => x.Id == sourceLine.ProductId && x.TrackingType == "Serial", cancellationToken);
            var ids = input.SerialUnitIds ?? [];
            if (!serialized) { if (ids.Count > 0) return PurchasingResult.Failure("Unit serial tidak sesuai tipe produk."); continue; }
            if (input.Quantity != ids.Count || ids.Any(id => !selectedInvoiceUnits.Add(id))) return PurchasingResult.Failure("Pilih satu unit unik per quantity faktur pembelian serial.");
            var units = await (from unit in db.StockLotSerials join received in db.PurchaseReceiptLines on unit.PurchaseReceiptLineId equals received.Id
                where ids.Contains(unit.Id) && unit.ProductId == sourceLine.ProductId && received.PurchaseOrderLineId == sourceLine.Id && (!input.PurchaseReceiptLineId.HasValue || received.Id == input.PurchaseReceiptLineId)
                select unit).ToListAsync(cancellationToken);
            if (units.Count != ids.Count) return PurchasingResult.Failure("Unit faktur tidak sesuai penerimaan/pesanan pembelian.");
            if (await db.StockUnitEvents.AnyAsync(e => ids.Contains(e.StockLotSerialId) && e.SourceType == "SupplierInvoice" && e.EventType == "Invoice" && db.SupplierInvoices.Any(i => i.Id == e.SourceId && i.Status != "Cancelled"), cancellationToken)) return PurchasingResult.Failure("Unit sudah terhubung ke faktur pembelian lain.");
            invoiceSerialPlans[sourceLine.Id] = units;
        }

        var now = DateTime.UtcNow;
        var invoice = new SupplierInvoice
        {
            Number = await numberService.NextAsync(
                SupplierInvoiceDocumentType,
                "API",
                5),
            SupplierInvoiceNumber = Required(
                command.SupplierInvoiceNumber,
                "Supplier Invoice Number",
                80),
            SupplierId = order.SupplierId,
            BranchId = order.BranchId,
            PurchaseOrderId = order.Id,
            CurrencyId = order.CurrencyId,
            InvoiceDate = command.InvoiceDate,
            DueDate = command.DueDate,
            FreightAmount = command.FreightAmount,
            Note = Clean(command.Note, 1000),
            IdempotencyKey = Clean(command.IdempotencyKey, 120),
            CreatedAt = now,
            CreatedBy = actorId.Value,
            UpdatedAt = now,
            UpdatedBy = actorId.Value
        };
        var seenPoLines = new HashSet<Guid>();
        var lineNo = 0;
        var hasVariance = false;
        foreach (var commandLine in command.Lines)
        {
            if (!seenPoLines.Add(commandLine.PurchaseOrderLineId))
            {
                return PurchasingResult.Failure(
                    "Line PO tidak boleh diinvoicing ganda pada invoice yang sama.");
            }
            var orderLine = orderLines.Single(
                x => x.Id == commandLine.PurchaseOrderLineId);
            if (commandLine.Quantity <= 0m ||
                commandLine.UnitPrice < 0m ||
                commandLine.TaxAmount < 0m)
            {
                return PurchasingResult.Failure(
                    "Quantity, harga, atau pajak invoice tidak valid.");
            }
            var remaining = orderLine.ReceivedQuantity -
                orderLine.InvoicedQuantity;
            if (commandLine.Quantity > remaining)
            {
                return PurchasingResult.Failure(
                    $"Invoice quantity melebihi receipt PO line {orderLine.LineNumber}. Sisa diterima {remaining:N2}.");
            }
            PurchaseReceiptLine? receiptLine = null;
            if (commandLine.PurchaseReceiptLineId.HasValue)
            {
                receiptLine = receiptLines.Single(
                    x => x.Id == commandLine.PurchaseReceiptLineId);
                if (receiptLine.PurchaseOrderLineId != orderLine.Id)
                {
                    return PurchasingResult.Failure(
                        "Receipt line tidak sesuai dengan PO line invoice.");
                }
                if (commandLine.Quantity > receiptLine.AcceptedQuantity)
                {
                    return PurchasingResult.Failure(
                        "Invoice quantity melebihi accepted quantity receipt line.");
                }
            }
            var lineTotal =
                commandLine.Quantity * commandLine.UnitPrice +
                commandLine.TaxAmount;
            invoice.SubtotalAmount +=
                commandLine.Quantity * commandLine.UnitPrice;
            invoice.TaxAmount += commandLine.TaxAmount;
            orderLine.InvoicedQuantity += commandLine.Quantity;
            orderLine.Version++;
            var invoiceLine = new SupplierInvoiceLine
            {
                SupplierInvoiceId = invoice.Id,
                LineNumber = ++lineNo,
                PurchaseOrderLineId = orderLine.Id,
                PurchaseReceiptLineId = commandLine.PurchaseReceiptLineId,
                ProductId = orderLine.ProductId,
                Uom = orderLine.Uom,
                Quantity = commandLine.Quantity,
                UnitPrice = commandLine.UnitPrice,
                TaxAmount = commandLine.TaxAmount,
                LineTotal = lineTotal,
                Note = Clean(commandLine.Note, 500),
                CreatedAt = now,
                CreatedBy = actorId.Value
            };
            db.SupplierInvoiceLines.Add(invoiceLine);
            if (invoiceSerialPlans.TryGetValue(orderLine.Id, out var invoicedUnits))
                foreach (var unit in invoicedUnits)
                    db.StockUnitEvents.Add(new SOPMODEL.Entities.Distribution.StockUnitEvent { StockLotSerialId = unit.Id, ProductId = unit.ProductId, BranchId = invoice.BranchId, ToWarehouseId = unit.WarehouseId, EventType = "Invoice", SourceType = "SupplierInvoice", SourceId = invoice.Id, SourceLineId = invoiceLine.Id, SourceNumber = invoice.Number, BusinessPartnerId = invoice.SupplierId, Condition = unit.Condition, EffectiveAt = invoice.InvoiceDate.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc), CreatedBy = actorId.Value });
            var quantityVariance = commandLine.Quantity -
                (receiptLine?.AcceptedQuantity ?? commandLine.Quantity);
            var unitPriceVariance =
                commandLine.UnitPrice - orderLine.UnitPrice;
            var amountVariance =
                quantityVariance * commandLine.UnitPrice +
                unitPriceVariance * commandLine.Quantity;
            var matchStatus = quantityVariance == 0m &&
                unitPriceVariance == 0m &&
                amountVariance == 0m
                    ? ThreeWayMatchStatuses.Matched
                    : ThreeWayMatchStatuses.Variance;
            if (matchStatus != ThreeWayMatchStatuses.Matched)
            {
                hasVariance = true;
            }
            db.ThreeWayMatches.Add(new ThreeWayMatch
            {
                SupplierInvoiceId = invoice.Id,
                SupplierInvoiceLineId = invoiceLine.Id,
                PurchaseOrderId = order.Id,
                PurchaseOrderLineId = orderLine.Id,
                PurchaseReceiptId = receiptLine is null
                    ? null
                    : await db.PurchaseReceipts.AsNoTracking()
                        .Where(x => x.Id == receiptLine.PurchaseReceiptId)
                        .Select(x => (Guid?)x.Id)
                        .SingleAsync(cancellationToken),
                PurchaseReceiptLineId = receiptLine?.Id,
                OrderedQuantity = orderLine.OrderedQuantity,
                ReceivedQuantity = orderLine.ReceivedQuantity,
                InvoicedQuantity = commandLine.Quantity,
                QuantityVariance = quantityVariance,
                UnitPriceVariance = unitPriceVariance,
                AmountVariance = amountVariance,
                Status = matchStatus,
                Note = matchStatus == ThreeWayMatchStatuses.Matched
                    ? "Match otomatis sesuai PO dan receipt."
                    : "Variance membutuhkan review.",
                CreatedAt = now,
                CreatedBy = actorId.Value
            });
        }
        if (command.TaxCodeIds is not null)
        {
            try { await new InvoiceTaxSnapshotService(db, permissionChecker).ApplyAsync(invoice,
                db.SupplierInvoiceLines.Local.Where(x => x.SupplierInvoiceId == invoice.Id).ToArray(), command.TaxCodeIds, principal, cancellationToken); }
            catch (InvalidOperationException exception) { return PurchasingResult.Failure(exception.Message); }
            catch (UnauthorizedAccessException) { return PurchasingResult.Failure("Tax calculation is not permitted for this account."); }
        }
        invoice.TotalAmount =
            invoice.SubtotalAmount + invoice.TaxAmount + invoice.FreightAmount;
        invoice.Status = hasVariance
            ? SupplierInvoiceStatuses.Draft
            : SupplierInvoiceStatuses.Matched;
        order.InvoicedAmount += invoice.TotalAmount;
        order.Status = EffectivePurchaseOrderInvoiceStatus(allOrderLines);
        Touch(order, actorId.Value);
        db.SupplierInvoices.Add(invoice);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (!DatabaseFailure.IsRetryable(exception))
        {
            return PurchasingResult.Failure(
                "Nomor Supplier Invoice, nomor invoice supplier, atau idempotency key sudah digunakan.");
        }

        await audit.WriteAsync(
            principal,
            "CREATE",
            PermissionResources.Purchasing,
            invoice.Id.ToString(),
            $"mencatat Supplier Invoice {invoice.Number} untuk {order.Number}.",
            after: Snapshot(invoice),
            cancellationToken: cancellationToken);
        return PurchasingResult.Success(invoice.Id, invoice.Number);
    }

    public async Task<PurchasingResult> ApproveSupplierInvoiceAsync(
        Guid supplierInvoiceId,
        long baseVersion,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default)
    {
        if (!await CanAsync(principal, PermissionActions.Approve))
        {
            return PurchasingResult.Failure(
                "Tidak memiliki akses approve Supplier Invoice.");
        }
        var actorId = ActorId(principal);
        if (!actorId.HasValue)
        {
            return PurchasingResult.Failure("Identitas actor tidak valid.");
        }
        var invoice = await db.SupplierInvoices.SingleOrDefaultAsync(
            x => x.Id == supplierInvoiceId,
            cancellationToken);
        if (invoice is null)
        {
            return PurchasingResult.Failure("Supplier Invoice tidak ditemukan.");
        }
        if (invoice.Version != baseVersion)
        {
            return PurchasingResult.Failure(
                $"Supplier Invoice sudah berubah. Version saat ini {invoice.Version}.");
        }
        if (invoice.Status is not SupplierInvoiceStatuses.Matched and
            not SupplierInvoiceStatuses.PendingApproval)
        {
            return PurchasingResult.Failure(
                "Supplier Invoice harus Matched/PendingApproval sebelum approve.");
        }
        var varianceCount = await db.ThreeWayMatches.CountAsync(
            x => x.SupplierInvoiceId == invoice.Id &&
                 (x.Status == ThreeWayMatchStatuses.Variance ||
                  x.Status == ThreeWayMatchStatuses.Blocked),
            cancellationToken);
        if (varianceCount > 0)
        {
            return PurchasingResult.Failure(
                "Supplier Invoice masih memiliki variance three-way match.");
        }

        var openItemNumber = await numberService.NextAsync(
            SupplierInvoiceDocumentType + "_OPEN_ITEM",
            "OIAP",
            5);

        var before = Snapshot(invoice);
        invoice.Status = SupplierInvoiceStatuses.Approved;
        invoice.ApprovedAt = DateTime.UtcNow;
        invoice.ApprovedBy = actorId.Value;
        Touch(invoice, actorId.Value);

        var openItem = new OpenItem
        {
            Number = openItemNumber,
            ItemType = OpenItemTypes.Payable,
            BranchId = invoice.BranchId,
            BusinessPartnerId = invoice.SupplierId,
            CurrencyId = invoice.CurrencyId,
            SourceType = "SupplierInvoice",
            SourceId = invoice.Id,
            SourceNumber = invoice.Number,
            DocumentDate = invoice.InvoiceDate,
            DueDate = invoice.DueDate,
            OriginalAmount = invoice.TotalAmount,
            SettledAmount = 0m,
            Status = OpenItemStatuses.Open,
            Note = "Open Item AP otomatis dari Supplier Invoice approved.",
            CreatedAt = DateTime.UtcNow,
            CreatedBy = actorId.Value,
            UpdatedAt = DateTime.UtcNow,
            UpdatedBy = actorId.Value
        };
        invoice.OpenItemId = openItem.Id;
        db.OpenItems.Add(openItem);
        await db.SaveChangesAsync(cancellationToken);

        await audit.WriteAsync(
            principal,
            "APPROVE",
            PermissionResources.Purchasing,
            invoice.Id.ToString(),
            $"approve Supplier Invoice {invoice.Number} dan membuat Open Item AP.",
            before,
            new
            {
                SupplierInvoice = Snapshot(invoice),
                OpenItem = new { openItem.Id, openItem.Number }
            },
            cancellationToken: cancellationToken);
        return PurchasingResult.Success(invoice.Id, invoice.Number);
    }

    private async Task<PurchasingResult> ChangePurchaseRequestStatusAsync(
        Guid requestId,
        long baseVersion,
        string expectedStatus,
        string targetStatus,
        ClaimsPrincipal principal,
        string action,
        CancellationToken cancellationToken)
    {
        if (targetStatus == PurchaseRequestStatuses.Approved && workflows is not null &&
            await workflows.RequiresInboxAsync(PermissionResources.Purchasing, requestId, cancellationToken))
            return PurchasingResult.Failure("Use the Approval Inbox for this document.");
        var actorId = ActorId(principal);
        if (!actorId.HasValue)
        {
            return PurchasingResult.Failure("Identitas actor tidak valid.");
        }
        var request = await db.PurchaseRequests.SingleOrDefaultAsync(
            x => x.Id == requestId,
            cancellationToken);
        if (request is null)
        {
            return PurchasingResult.Failure("Purchase Request tidak ditemukan.");
        }
        if (request.Version != baseVersion)
        {
            return PurchasingResult.Failure(
                $"Purchase Request sudah berubah. Version saat ini {request.Version}.");
        }
        if (request.Status != expectedStatus)
        {
            return PurchasingResult.Failure(
                $"Purchase Request harus berstatus {expectedStatus}.");
        }
        if (targetStatus == PurchaseRequestStatuses.PendingApproval &&
            !await db.PurchaseRequestLines.AnyAsync(
                x => x.PurchaseRequestId == request.Id,
                cancellationToken))
        {
            return PurchasingResult.Failure(
                "Purchase Request wajib memiliki minimal satu line.");
        }

        var before = Snapshot(request);
        request.Status = targetStatus;
        Touch(request, actorId.Value);
        if (targetStatus == PurchaseRequestStatuses.PendingApproval)
        {
            request.SubmittedAt = DateTime.UtcNow;
            request.SubmittedBy = actorId.Value;
        }
        if (targetStatus == PurchaseRequestStatuses.Approved)
        {
            request.ApprovedAt = DateTime.UtcNow;
            request.ApprovedBy = actorId.Value;
        }
        if (targetStatus == PurchaseRequestStatuses.PendingApproval && workflows is not null)
        {
            var workflowError = await workflows.StartAsync(PermissionResources.Purchasing, request.Id, "purchase-request", request.Version,
                request.Number, request.EstimatedTotal, request.CreatedBy, principal, cancellationToken);
            if (workflowError is not null) return PurchasingResult.Failure(workflowError);
        }
        await db.SaveChangesAsync(cancellationToken);

        await audit.WriteAsync(
            principal,
            action,
            PermissionResources.Purchasing,
            request.Id.ToString(),
            $"{action.ToLowerInvariant()} Purchase Request {request.Number}.",
            before,
            Snapshot(request),
            cancellationToken: cancellationToken);
        return PurchasingResult.Success(request.Id, request.Number);
    }

    private async Task ValidatePurchaseRequestHeaderAsync(
        CreatePurchaseRequestCommand command,
        Guid actorId,
        CancellationToken cancellationToken)
    {
        if (command.RequiredDate < command.RequestDate)
        {
            throw new InvalidOperationException(
                "Required date tidak boleh lebih awal dari request date.");
        }
        if (!await db.Branches.AsNoTracking().AnyAsync(
                x => x.Id == command.BranchId &&
                     x.IsActive,
                cancellationToken))
        {
            throw new InvalidOperationException("Branch tidak valid.");
        }
        if (!await db.Departments.AsNoTracking().AnyAsync(
                x => x.Id == command.DepartmentId &&
                     x.IsActive,
                cancellationToken))
        {
            throw new InvalidOperationException("Department tidak valid.");
        }
        if (command.WarehouseId.HasValue &&
            !await db.Warehouses.AsNoTracking().AnyAsync(
                x => x.Id == command.WarehouseId &&
                     x.IsActive,
                cancellationToken))
        {
            throw new InvalidOperationException("Warehouse tidak valid.");
        }
        if (!await db.Currencies.AsNoTracking().AnyAsync(
                x => x.Id == command.CurrencyId &&
                     x.IsActive &&
                     x.IsPurchaseEnabled,
                cancellationToken))
        {
            throw new InvalidOperationException(
                "Currency purchase tidak valid.");
        }
        if (command.RequesterUserId.HasValue &&
            !await db.Users.AsNoTracking().AnyAsync(
                x => x.Id == command.RequesterUserId.Value &&
                     x.Status == "Active",
                cancellationToken))
        {
            throw new InvalidOperationException("Requester tidak valid.");
        }
        _ = actorId;
    }

    private async Task<NormalizedPurchaseRequestLine>
        NormalizePurchaseRequestLineAsync(
            PurchaseRequest request,
            AddPurchaseRequestLineCommand command,
            CancellationToken cancellationToken)
    {
        var needType = RequiredAllowed(
            command.NeedType,
            PurchaseNeedTypes.All,
            "Need Type");
        var uom = Required(command.Uom, "UOM", 30).ToUpperInvariant();
        if (command.RequestedQuantity <= 0m)
        {
            throw new InvalidOperationException(
                "Requested quantity wajib lebih dari 0.");
        }
        if (command.EstimatedUnitPrice < 0m)
        {
            throw new InvalidOperationException(
                "Estimated unit price tidak boleh negatif.");
        }
        var requiredDate = command.RequiredDate ?? request.RequiredDate;
        if (requiredDate < request.RequestDate)
        {
            throw new InvalidOperationException(
                "Required date line tidak boleh lebih awal dari request date.");
        }
        var product = await db.Products.AsNoTracking()
            .SingleOrDefaultAsync(
                x => x.Id == command.ProductId &&
                     x.IsActive &&
                     x.IsPurchasable,
                cancellationToken);
        if (product is null)
        {
            throw new InvalidOperationException(
                "Product tidak valid untuk purchasing.");
        }
        if (needType == PurchaseNeedTypes.Stock &&
            !product.IsInventoryItem)
        {
            throw new InvalidOperationException(
                "Need Type Stock membutuhkan Product inventory item.");
        }
        if (needType == PurchaseNeedTypes.Service &&
            product.IsInventoryItem)
        {
            throw new InvalidOperationException(
                "Need Type Service membutuhkan Product jasa/non inventory.");
        }
        if (command.SuggestedSupplierId.HasValue &&
            !await IsSupplierAsync(
                command.SuggestedSupplierId.Value,
                cancellationToken))
        {
            throw new InvalidOperationException(
                "Suggested Supplier tidak valid.");
        }

        return new NormalizedPurchaseRequestLine(
            command.ProductId,
            needType,
            uom,
            command.RequestedQuantity,
            requiredDate,
            command.SuggestedSupplierId,
            command.EstimatedUnitPrice,
            Clean(command.Note, 500));
    }

    private async Task<string> EffectivePurchaseRequestStatusAsync(
        Guid requestId,
        IReadOnlyCollection<PurchaseRequestLine> trackedLines,
        CancellationToken cancellationToken)
    {
        var lines = await db.PurchaseRequestLines.AsNoTracking()
            .Where(x => x.PurchaseRequestId == requestId)
            .ToListAsync(cancellationToken);
        foreach (var trackedLine in trackedLines)
        {
            var index = lines.FindIndex(x => x.Id == trackedLine.Id);
            if (index >= 0)
            {
                lines[index] = trackedLine;
            }
        }
        if (lines.Count > 0 &&
            lines.All(x => x.SourcedQuantity >= x.RequestedQuantity))
        {
            return PurchaseRequestStatuses.FullySourced;
        }
        return lines.Any(x => x.SourcedQuantity > 0m)
            ? PurchaseRequestStatuses.PartiallySourced
            : PurchaseRequestStatuses.Approved;
    }

    private static string EffectivePurchaseOrderReceiptStatus(
        IReadOnlyCollection<PurchaseOrderLine> lines)
    {
        if (lines.All(x =>
                x.ReceivedQuantity >=
                x.OrderedQuantity - x.CancelledQuantity))
        {
            return PurchaseOrderStatuses.Received;
        }
        return lines.Any(x => x.ReceivedQuantity > 0m)
            ? PurchaseOrderStatuses.PartiallyReceived
            : PurchaseOrderStatuses.Approved;
    }

    private static string EffectivePurchaseOrderInvoiceStatus(
        IReadOnlyCollection<PurchaseOrderLine> lines)
    {
        if (lines.All(x => x.InvoicedQuantity >= x.ReceivedQuantity) &&
            lines.All(x => x.ReceivedQuantity > 0m))
        {
            return PurchaseOrderStatuses.Invoiced;
        }
        return lines.Any(x => x.InvoicedQuantity > 0m)
            ? PurchaseOrderStatuses.PartiallyInvoiced
            : EffectivePurchaseOrderReceiptStatus(lines);
    }

    private async Task<bool> IsSupplierAsync(
        Guid supplierId,
        CancellationToken cancellationToken) =>
        await db.BusinessPartners.AsNoTracking().AnyAsync(
            x => x.Id == supplierId &&
                 x.IsActive &&
                 (x.PartnerType == "Supplier" ||
                  x.PartnerType == "Both"),
            cancellationToken);

    private async Task<bool> CanAsync(
        ClaimsPrincipal principal,
        string action) =>
        await permissionChecker.HasPermissionAsync(
            principal,
            PermissionResources.Purchasing,
            action);

    private static Guid? ActorId(ClaimsPrincipal principal)
    {
        var value = principal.FindFirstValue(ClaimTypes.NameIdentifier);
        return Guid.TryParse(value, out var id) ? id : null;
    }

    private static void Touch(PurchaseRequest request, Guid actorId)
    {
        request.UpdatedAt = DateTime.UtcNow;
        request.UpdatedBy = actorId;
        request.Version++;
    }

    private static void Touch(PurchaseOrder order, Guid actorId)
    {
        order.UpdatedAt = DateTime.UtcNow;
        order.UpdatedBy = actorId;
        order.Version++;
    }

    private static void Touch(SupplierInvoice invoice, Guid actorId)
    {
        invoice.UpdatedAt = DateTime.UtcNow;
        invoice.UpdatedBy = actorId;
        invoice.Version++;
    }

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
        var cleaned = Required(value, name, 30);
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
        return trimmed.Length <= maxLength
            ? trimmed
            : trimmed[..maxLength];
    }

    private static object Snapshot(PurchaseRequest request) => new
    {
        request.Id,
        request.Number,
        request.RevisionNo,
        request.RequestDate,
        request.RequiredDate,
        request.RequesterUserId,
        request.BranchId,
        request.DepartmentId,
        request.WarehouseId,
        request.CurrencyId,
        request.EstimatedTotal,
        request.Status,
        request.Version
    };

    private static object Snapshot(PurchaseRequestLine line) => new
    {
        line.Id,
        line.PurchaseRequestId,
        line.LineNumber,
        line.ProductId,
        line.NeedType,
        line.Uom,
        line.RequestedQuantity,
        line.SourcedQuantity,
        line.EstimatedUnitPrice,
        line.EstimatedLineTotal
    };

    private static object Snapshot(PurchaseOrder order) => new
    {
        order.Id,
        order.Number,
        order.SupplierId,
        order.BranchId,
        order.CurrencyId,
        order.SubtotalAmount,
        order.TaxAmount,
        order.FreightAmount,
        order.TotalAmount,
        order.ReceivedAmount,
        order.InvoicedAmount,
        order.Status,
        order.Version
    };

    private static object Snapshot(PurchaseReceipt receipt) => new
    {
        receipt.Id,
        receipt.Number,
        receipt.ReceiptType,
        receipt.PurchaseOrderId,
        receipt.SupplierId,
        receipt.AcceptedAmount,
        receipt.Status,
        receipt.Version
    };

    private static object Snapshot(SupplierInvoice invoice) => new
    {
        invoice.Id,
        invoice.Number,
        invoice.SupplierInvoiceNumber,
        invoice.SupplierId,
        invoice.PurchaseOrderId,
        invoice.TotalAmount,
        invoice.TaxAmount,
        invoice.TaxCalculationSnapshotJson,
        invoice.OpenItemId,
        invoice.Status,
        invoice.Version
    };

    private sealed record NormalizedPurchaseRequestLine(
        Guid ProductId,
        string NeedType,
        string Uom,
        decimal RequestedQuantity,
        DateOnly RequiredDate,
        Guid? SuggestedSupplierId,
        decimal EstimatedUnitPrice,
        string? Note);
}
