using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Purchasing;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;
using SOPMODEL.Entities.Distribution;
using SOPMODEL.Entities.Finance;
using SOPMODEL.Entities.Purchasing;

namespace SOPDB.Purchasing;

public sealed class SupplierRefundService(
    ApplicationDbContext db, IPermissionChecker permissions, TransactionNumberService numbers, AuditService audit)
    : ISupplierRefundService
{
    public async Task<IReadOnlyList<SupplierRefundSource>> GetSourcesAsync(
        ClaimsPrincipal user, Guid? supplierId = null, Guid? productId = null,
        Guid? receiptLineId = null, CancellationToken token = default)
    {
        if (!await CanViewAsync(user)) return [];

        var sources = await (
            from line in db.PurchaseReceiptLines.AsNoTracking()
            join receipt in db.PurchaseReceipts.AsNoTracking() on line.PurchaseReceiptId equals receipt.Id
            join supplier in db.BusinessPartners.AsNoTracking() on receipt.SupplierId equals supplier.Id
            join product in db.Products.AsNoTracking() on line.ProductId equals product.Id
            join currency in db.Currencies.AsNoTracking() on receipt.CurrencyId equals currency.Id
            where receipt.Status == PurchaseReceiptStatuses.Posted && receipt.WarehouseId != null &&
                product.IsInventoryItem && line.AcceptedQuantity > 0 && line.UnitCost > 0 &&
                !db.SupplierRefundLines.Any(r => db.SupplierInvoiceLines.Any(i => i.Id == r.SupplierInvoiceLineId && i.PurchaseReceiptLineId == line.Id)) &&
                (!supplierId.HasValue || receipt.SupplierId == supplierId) &&
                (!productId.HasValue || line.ProductId == productId) &&
                (!receiptLineId.HasValue || line.Id == receiptLineId)
            orderby receipt.ReceiptDate descending, receipt.Number, line.LineNumber
            select new
            {
                Line = line, ReceiptId = receipt.Id, receipt.Number, receipt.ReceiptDate, receipt.CompanyId, receipt.BranchId, WarehouseId = receipt.WarehouseId!.Value,
                receipt.SupplierId, Supplier = supplier.Code + " · " + supplier.Name,
                receipt.CurrencyId, currency.CurrencyCode, currency.MinorUnitDigits,
                Product = product.Code + " · " + product.Name, IsSerial = product.TrackingType == "Serial"
            }).ToListAsync(token);
        if (sources.Count == 0) return [];

        var ids = sources.Select(x => x.Line.Id).ToArray();
        var serialStock = await db.StockLotSerials.AsNoTracking()
            .Where(x => x.PurchaseReceiptLineId.HasValue && ids.Contains(x.PurchaseReceiptLineId.Value) &&
                x.TrackingType == "Serial" && x.Quantity > 0 &&
                (x.Status == "Available" || x.Status == "Reserved" || x.Status == "Blocked" || x.Status == "Quarantine"))
            .GroupBy(x => x.PurchaseReceiptLineId!.Value)
            .Select(x => new { Id = x.Key, Quantity = x.Sum(unit => unit.Quantity) })
            .ToDictionaryAsync(x => x.Id, x => x.Quantity, token);

        var receiptKeys = sources.Where(x => !x.IsSerial)
            .ToDictionary(x => x.Line.Id, x => $"purchase-receipt:{x.ReceiptId:N}:{x.Line.Id:N}");
        var keys = receiptKeys.Values.ToArray();
        // Untracked issues consume these layers. The receipt ledger key identifies the exact line.
        var bulkStock = await (
            from layer in db.InventoryCostLayers.AsNoTracking()
            join movement in db.StockLedgerEntries.AsNoTracking() on layer.SourceLedgerId equals movement.Id
            where keys.Contains(movement.IdempotencyKey) && layer.RemainingQuantity > 0
            group layer by movement.IdempotencyKey into layers
            select new { Key = layers.Key, Quantity = layers.Sum(x => x.RemainingQuantity) }
            ).ToDictionaryAsync(x => x.Key, x => x.Quantity, token);

        var claimed = await db.SupplierRefunds.AsNoTracking().Where(x => x.PurchaseReceiptLineId.HasValue && ids.Contains(x.PurchaseReceiptLineId.Value))
            .GroupBy(x => x.PurchaseReceiptLineId!.Value)
            .Select(x => new { Id = x.Key, Quantity = x.Sum(refund => refund.Quantity) })
            .ToDictionaryAsync(x => x.Id, x => x.Quantity, token);

        return sources.Select(x =>
        {
            var stock = x.IsSerial ? serialStock.GetValueOrDefault(x.Line.Id) : bulkStock.GetValueOrDefault(receiptKeys[x.Line.Id]);
            stock = Math.Min(stock, x.Line.AcceptedQuantity);
            return new SupplierRefundSource(x.ReceiptId, x.Line.Id, x.Number, x.ReceiptDate, x.SupplierId, x.Supplier,
                x.Line.ProductId, x.Product, x.CompanyId, x.BranchId, x.WarehouseId, x.CurrencyId, x.CurrencyCode, x.MinorUnitDigits,
                x.Line.Uom, x.IsSerial, x.Line.UnitCost, stock, Math.Max(0, stock - claimed.GetValueOrDefault(x.Line.Id)));
        }).Where(x => x.EligibleQuantity > 0).ToArray();
    }

    public async Task<PurchasingResult> CreateAsync(
        CreateSupplierRefundCommand command, ClaimsPrincipal user, CancellationToken token = default)
    {
        if (!TryActor(user, out var actor) || !await CanViewAsync(user) ||
            !await permissions.HasPermissionAsync(user, PermissionResources.Purchasing, PermissionActions.Create))
            return PurchasingResult.Failure("Akses membuat refund supplier tidak diberikan.");

        if (command.RequestId == Guid.Empty || command.ReceiptLineId == Guid.Empty ||
            command.Quantity <= 0 || decimal.Round(command.Quantity, 6) != command.Quantity ||
            command.NewUnitPrice < 0 || decimal.Round(command.NewUnitPrice, 4) != command.NewUnitPrice ||
            command.ReferenceNumber?.Length > 100 || command.Note?.Length > 500)
            return PurchasingResult.Failure("Quantity, harga baru, atau referensi refund tidak valid.");

        var existing = await db.SupplierRefunds.AsNoTracking().SingleOrDefaultAsync(x => x.Id == command.RequestId, token);
        if (existing is not null)
            return existing.CreatedBy == actor && existing.PurchaseReceiptLineId == command.ReceiptLineId &&
                existing.RefundDate == command.Date && existing.Quantity == command.Quantity &&
                existing.NewUnitPrice == command.NewUnitPrice && existing.ReferenceNumber == Clean(command.ReferenceNumber) &&
                existing.Note == Clean(command.Note)
                ? PurchasingResult.Success(existing.Id, existing.Number)
                : PurchasingResult.Failure("Permintaan refund ini sudah digunakan. Muat ulang form.");

        var source = (await GetSourcesAsync(user, receiptLineId: command.ReceiptLineId, token: token)).SingleOrDefault();
        if (source is null || command.Quantity > source.EligibleQuantity ||
            source.IsSerial && decimal.Truncate(command.Quantity) != command.Quantity)
            return PurchasingResult.Failure("Quantity melebihi sisa stok yang dapat diklaim dari penerimaan ini.");
        if (!await RecordScopeGuard.AllowsAsync(db, user, PermissionResources.Purchasing, PermissionActions.Create,
                source.BranchId, source.WarehouseId, token: token))
            return PurchasingResult.Failure("Akses membuat refund supplier tidak diberikan.");
        if (command.Date < source.ReceiptDate || command.NewUnitPrice >= source.OriginalUnitPrice)
            return PurchasingResult.Failure("Tanggal refund harus sesuai penerimaan dan harga baru harus lebih rendah dari harga lama.");

        var total = decimal.Round(command.Quantity * (source.OriginalUnitPrice - command.NewUnitPrice),
            Math.Clamp(source.CurrencyDigits, 0, 4), MidpointRounding.AwayFromZero);
        if (total <= 0 || total >= 1_000_000_000_000_000m)
            return PurchasingResult.Failure("Total refund di luar batas nominal yang dapat disimpan.");

        var refund = new SupplierRefund
        {
            Id = command.RequestId,
            Number = await numbers.NextAsync("SUPPLIER_REFUND", "SRF", 6),
            PurchaseReceiptLineId = source.ReceiptLineId,
            CompanyId = source.CompanyId,
            BranchId = source.BranchId,
            RefundDate = command.Date,
            Quantity = command.Quantity,
            OriginalUnitPrice = source.OriginalUnitPrice,
            NewUnitPrice = command.NewUnitPrice,
            TotalAmount = total,
            ReferenceNumber = Clean(command.ReferenceNumber),
            Note = Clean(command.Note),
            CreatedBy = actor
        };
        db.SupplierRefunds.Add(refund);
        await audit.WriteAsync(user, "CREATE_SUPPLIER_REFUND", PermissionResources.Purchasing, refund.Id.ToString(),
            "Mencatat klaim refund supplier " + refund.Number, after: refund, cancellationToken: token);
        return PurchasingResult.Success(refund.Id, refund.Number);
    }

    public async Task<PurchasingResult> ApplyAsync(
        ApplySupplierRefundCommand command, ClaimsPrincipal user, CancellationToken token = default)
    {
        if (!TryActor(user, out var actor) || !await CanViewAsync(user) ||
            !await permissions.HasPermissionAsync(user, PermissionResources.Payment, PermissionActions.Post))
            return PurchasingResult.Failure("Akses memotong invoice supplier tidak diberikan.");
        if (command.RequestId == Guid.Empty || command.Amount <= 0 || decimal.Round(command.Amount, 4) != command.Amount)
            return PurchasingResult.Failure("Nilai potongan invoice tidak valid.");

        var source = await (
            from refund in db.SupplierRefunds.AsNoTracking()
            join line0 in db.PurchaseReceiptLines.AsNoTracking() on refund.PurchaseReceiptLineId equals line0.Id into lineGroup
            from line in lineGroup.DefaultIfEmpty()
            join receipt0 in db.PurchaseReceipts.AsNoTracking() on line.PurchaseReceiptId equals receipt0.Id into receiptGroup
            from receipt in receiptGroup.DefaultIfEmpty()
            join currency in db.Currencies.AsNoTracking() on (refund.CurrencyId ?? receipt.CurrencyId) equals currency.Id
            where refund.Id == command.RefundId
            select new { Refund = refund, SupplierId = refund.SupplierId ?? receipt.SupplierId, CurrencyId = refund.CurrencyId ?? receipt.CurrencyId, currency.MinorUnitDigits }
            ).SingleOrDefaultAsync(token);
        if (source is null || !source.Refund.CompanyId.HasValue || !source.Refund.BranchId.HasValue ||
            !await RecordScopeGuard.AllowsAsync(db, user, PermissionResources.Payment,
                PermissionActions.Post, source.Refund.BranchId, token: token))
            return PurchasingResult.Failure("Klaim refund tidak ditemukan atau tidak dapat diakses.");
        if (decimal.Round(command.Amount, Math.Clamp(source.MinorUnitDigits, 0, 4)) != command.Amount)
            return PurchasingResult.Failure("Nilai potongan invoice tidak valid.");

        var existing = await db.SupplierRefundOffsets.AsNoTracking().SingleOrDefaultAsync(x => x.Id == command.RequestId, token);
        if (existing is not null)
            return existing.CreatedBy == actor && existing.SupplierRefundId == command.RefundId &&
                existing.TargetOpenItemId == command.TargetOpenItemId && existing.OffsetDate == command.Date &&
                existing.Amount == command.Amount
                ? PurchasingResult.Success(source.Refund.Id, source.Refund.Number)
                : PurchasingResult.Failure("Permintaan potongan ini sudah digunakan. Muat ulang form.");

        using var scope = new RecordCommandScope(db, PermissionResources.Payment, PermissionActions.Post);
        var target = await (
            from item in db.OpenItems
            join invoice in db.SupplierInvoices.AsNoTracking() on item.Id equals invoice.OpenItemId
            where item.Id == command.TargetOpenItemId && item.ItemType == OpenItemTypes.Payable &&
                item.BusinessPartnerId == source.SupplierId && item.BranchId == source.Refund.BranchId &&
                item.CompanyId == source.Refund.CompanyId && invoice.BranchId == source.Refund.BranchId &&
                invoice.CompanyId == source.Refund.CompanyId &&
                item.CurrencyId == source.CurrencyId && item.SourceType == "SupplierInvoice" &&
                item.SourceId == invoice.Id &&
                (invoice.Status == SupplierInvoiceStatuses.Approved || invoice.Status == SupplierInvoiceStatuses.Posted) &&
                (item.Status == OpenItemStatuses.Open || item.Status == OpenItemStatuses.PartiallySettled)
            select item).AsTracking().SingleOrDefaultAsync(token);
        if (target is null || command.Date < source.Refund.RefundDate || command.Date < target.DocumentDate)
            return PurchasingResult.Failure("Invoice harus terbuka, berasal dari supplier, cabang, dan mata uang yang sama, serta sesuai tanggal potongan.");

        var baseCurrency = await db.Companies.AsNoTracking().Where(x => x.Id == source.Refund.CompanyId)
            .Select(x => x.BaseCurrencyId).SingleOrDefaultAsync(token);
        if (baseCurrency != source.CurrencyId)
            return PurchasingResult.Failure("Potongan refund supplier hanya tersedia dalam mata uang dasar perusahaan.");

        var applied = await db.SupplierRefundOffsets.Where(x => x.SupplierRefundId == source.Refund.Id)
            .SumAsync(x => x.Amount, token);
        if (command.Amount > source.Refund.TotalAmount - applied)
            return PurchasingResult.Failure("Potongan melebihi sisa klaim refund supplier.");

        var reserved = await (
            from allocation in db.PaymentAllocations.IgnoreQueryFilters()
            join payment in db.Payments.IgnoreQueryFilters() on allocation.PaymentId equals payment.Id
            where allocation.OpenItemId == target.Id &&
                (payment.Status == PaymentStatuses.Draft || payment.Status == PaymentStatuses.PendingApproval ||
                    payment.Status == PaymentStatuses.Approved)
            select allocation.Amount + allocation.DiscountAmount + allocation.WriteOffAmount).SumAsync(token);
        if (command.Amount + reserved > target.OutstandingAmount)
            return PurchasingResult.Failure("Potongan melebihi sisa invoice yang belum dialokasikan.");

        var offset = new SupplierRefundOffset
        {
            Id = command.RequestId, SupplierRefundId = source.Refund.Id, TargetOpenItemId = target.Id,
            CompanyId = source.Refund.CompanyId, BranchId = source.Refund.BranchId,
            OffsetDate = command.Date, Amount = command.Amount, CreatedBy = actor
        };
        db.SupplierRefundOffsets.Add(offset);
        target.NonCashSettledAmount += command.Amount;
        target.SettledAmount += command.Amount;
        target.Status = target.OutstandingAmount == 0 ? OpenItemStatuses.Settled : OpenItemStatuses.PartiallySettled;
        target.UpdatedAt = DateTime.UtcNow;
        target.Version++;
        db.OpenItemSettlementEvents.Add(new OpenItemSettlementEvent
        {
            OpenItemId = target.Id, SourceType = "SupplierRefundOffset", SourceId = offset.Id,
            SourceNumber = source.Refund.Number, EffectiveDate = offset.OffsetDate, Amount = offset.Amount,
            BaseAmount = offset.Amount, CreatedBy = actor
        });
        await audit.WriteAsync(user, "APPLY_SUPPLIER_REFUND", PermissionResources.Payment, offset.Id.ToString(),
            "Memotong invoice dengan klaim " + source.Refund.Number, after: offset, cancellationToken: token);
        return PurchasingResult.Success(source.Refund.Id, source.Refund.Number);
    }

    private Task<bool> CanViewAsync(ClaimsPrincipal user) =>
        permissions.HasPermissionAsync(user, PermissionResources.Purchasing, PermissionActions.View);

    private static bool TryActor(ClaimsPrincipal user, out Guid id) =>
        Guid.TryParse(user.FindFirstValue(ClaimTypes.NameIdentifier), out id) && id != Guid.Empty;

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
