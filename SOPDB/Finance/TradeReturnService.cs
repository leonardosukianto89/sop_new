using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Finance;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;
using SOPMODEL.Entities.Distribution;
using SOPMODEL.Entities.Finance;
using SOPMODEL.Entities.Inventory;

namespace SOPDB.Finance;

public sealed class TradeReturnService(ApplicationDbContext db, IPermissionChecker permissions, TransactionNumberService numbers, AuditService audit) : ITradeReturnService
{
    public async Task<PaymentResult> CreateAsync(CreateTradeReturnCommand command, ClaimsPrincipal user, CancellationToken token = default)
    {
        if (command.Direction is not "Sales" and not "Purchase") return Fail("Jenis retur tidak valid.");
        var resource = Resource(command.Direction);
        if (!await permissions.HasPermissionAsync(user, resource, PermissionActions.Create)) return Fail("Akses membuat retur tidak diberikan.");
        using var scope = new RecordCommandScope(db, resource, PermissionActions.View);
        var source = await SourceAsync(command.Direction, command.SourceInvoiceId, token);
        if (source is null) return Fail("Faktur sumber harus Approved/Posted dan dapat diakses.");
        if (command.Date < source.Date || string.IsNullOrWhiteSpace(command.Reason) || command.Reason.Length > 500 || command.Note?.Length > 1000 || command.ReferenceNumber?.Length > 100 || command.DeliveryNoteNumber?.Length > 100) return Fail("Tanggal, alasan atau referensi retur tidak valid.");
        if (!await db.Warehouses.AnyAsync(x => x.Id == command.WarehouseId && x.BranchId == source.BranchId && x.IsActive, token)) return Fail("Gudang retur harus aktif pada cabang faktur.");
        if (command.Lines.Count == 0 || command.Lines.Select(x => x.SourceInvoiceLineId).Distinct().Count() != command.Lines.Count) return Fail("Pilih baris retur yang unik.");
        var document = new TradeReturn { Direction = command.Direction, SourceInvoiceId = command.SourceInvoiceId, BranchId = source.BranchId, WarehouseId = command.WarehouseId, BusinessPartnerId = source.PartnerId, CurrencyId = source.CurrencyId, ExchangeRateSnapshot = source.Rate, ReturnDate = command.Date, Reason = command.Reason.Trim(), Note = command.Note?.Trim(), ReferenceNumber = command.ReferenceNumber?.Trim(), DeliveryNoteNumber = command.DeliveryNoteNumber?.Trim(), CreatedBy = Actor(user) };
        var lines = new List<TradeReturnLine>(); var selectedUnits = new HashSet<Guid>(); var links = new List<TradeReturnUnit>();
        foreach (var input in command.Lines)
        {
            var original = source.Lines.SingleOrDefault(x => x.Id == input.SourceInvoiceLineId);
            if (original is null || input.Quantity <= 0 || input.Quantity > original.Quantity || input.Note?.Length > 500) return Fail("Baris/quantity retur tidak valid.");
            var previous = await (from returnedLine in db.TradeReturnLines join head in db.TradeReturns on returnedLine.TradeReturnId equals head.Id where returnedLine.SourceInvoiceLineId == original.Id && head.Status == "Posted" select returnedLine.Quantity).SumAsync(token);
            if (previous + input.Quantity > original.Quantity) return Fail("Quantity retur melebihi quantity faktur yang belum diretur.");
            if (input.ConditionId.HasValue && !await db.DistributionReferences.AnyAsync(x => x.Id == input.ConditionId && x.Kind == "Condition" && x.IsActive, token)) return Fail("Kondisi retur tidak valid.");
            var product = await db.Products.AsNoTracking().SingleOrDefaultAsync(x => x.Id == original.ProductId && x.IsActive, token);
            if (product is null) return Fail("Produk retur tidak valid.");
            var ids = input.SerialUnitIds ?? [];
            if (product.TrackingType == "Serial" && (input.Quantity != ids.Count || ids.Any(id => !selectedUnits.Add(id)))) return Fail("Pilih satu unit unik per quantity retur serial.");
            if (product.TrackingType != "Serial" && ids.Count != 0) return Fail("Daftar unit tidak sesuai tipe produk.");
            foreach (var unitId in ids)
            {
                if (!await ValidReturnUnitAsync(command.Direction, original.Id, original.PurchaseOrderLineId, unitId, command.WarehouseId, source.PartnerId, token)) return Fail("Unit retur bukan milik faktur atau tidak berada pada status/lokasi yang sesuai.");
                if (await db.StockUnitEvents.AnyAsync(x => x.StockLotSerialId == unitId && x.EffectiveAt > command.Date.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc), token)) return Fail("Tanggal retur mendahului histori unit.");
            }
            var net = decimal.Round(original.NetAmount / original.Quantity * input.Quantity, 4);
            var tax = decimal.Round(original.Tax / original.Quantity * input.Quantity, 4);
            var line = new TradeReturnLine { TradeReturnId = document.Id, SourceInvoiceLineId = original.Id, ProductId = original.ProductId, Quantity = input.Quantity, UnitPrice = original.NetAmount / original.Quantity, TaxAmount = tax, TotalAmount = net + tax, ConditionId = input.ConditionId, Note = input.Note?.Trim() };
            lines.Add(line); foreach (var unitId in ids) links.Add(new TradeReturnUnit { TradeReturnLineId = line.Id, StockLotSerialId = unitId });
            document.SubtotalAmount += net; document.TaxAmount += tax;
        }
        document.TotalAmount = document.SubtotalAmount + document.TaxAmount;
        if (document.TotalAmount <= 0) return Fail("Nilai kredit retur wajib lebih dari nol.");
        document.Number = await numbers.NextAsync(command.Direction == "Sales" ? "CUSTOMER_RETURN" : "SUPPLIER_RETURN", command.Direction == "Sales" ? "SR" : "PRT", 6);
        db.TradeReturns.Add(document); db.TradeReturnLines.AddRange(lines); db.TradeReturnUnits.AddRange(links);
        await audit.WriteAsync(user, "CREATE_RETURN", resource, document.Id.ToString(), "membuat retur " + document.Number, after: new { document.Number, document.Direction, document.SourceInvoiceId, document.TotalAmount }, cancellationToken: token);
        return PaymentResult.Success(document.Id, document.Number);
    }

    public async Task<PaymentResult> PostAsync(Guid id, long version, ClaimsPrincipal user, CancellationToken token = default)
    {
        var document = await db.TradeReturns.SingleOrDefaultAsync(x => x.Id == id, token);
        if (document is null) return Fail("Retur tidak ditemukan.");
        if (!await permissions.HasPermissionAsync(user, Resource(document.Direction), PermissionActions.Post) || !await permissions.HasPermissionAsync(user, PermissionResources.Inventory, PermissionActions.Post)) return Fail("Akses posting retur/stock tidak diberikan.");
        if (document.Version != version || document.Status != "Draft") return Fail("Retur harus Draft dengan versi terbaru.");
        if (!await RecordScopeGuard.AllowsAsync(db, user, Resource(document.Direction), PermissionActions.Post, document.BranchId, ownerId: document.CreatedBy, token: token) ||
            !await RecordScopeGuard.AllowsAsync(db, user, PermissionResources.Inventory, PermissionActions.Post, document.BranchId, document.WarehouseId, token: token)) return Fail("Scope posting retur/gudang tidak diberikan.");
        var source = await SourceAsync(document.Direction, document.SourceInvoiceId, token);
        if (source is null) return Fail("Faktur sumber tidak tersedia.");
        var lines = await db.TradeReturnLines.Where(x => x.TradeReturnId == id).ToListAsync(token);
        if (lines.Count == 0) return Fail("Retur tidak memiliki rincian.");
        var unitLinks = await db.TradeReturnUnits.Where(x => lines.Select(l => l.Id).Contains(x.TradeReturnLineId)).ToListAsync(token);
        var plans = new List<ReturnStockPlan>();
        foreach (var line in lines)
        {
            var original = source.Lines.SingleOrDefault(x => x.Id == line.SourceInvoiceLineId);
            var returned = await (from other in db.TradeReturnLines join head in db.TradeReturns on other.TradeReturnId equals head.Id where other.SourceInvoiceLineId == line.SourceInvoiceLineId && head.Status == "Posted" select other.Quantity).SumAsync(token);
            if (original is null || returned + line.Quantity > original.Quantity) return Fail("Sisa quantity retur sudah berubah.");
            var product = await db.Products.AsNoTracking().SingleAsync(x => x.Id == line.ProductId, token);
            if (!product.IsInventoryItem) continue;
            var receipt = document.Direction == "Sales";
            var location = await db.WarehouseProductLocations.AsNoTracking().SingleOrDefaultAsync(x => x.ProductId == line.ProductId && x.WarehouseId == document.WarehouseId && x.IsActive && (receipt ? x.IsDefaultReceipt : x.IsDefaultIssue), token);
            if (location is null) return Fail("Lokasi produk pada gudang retur belum dikonfigurasi.");
            var units = new List<StockLotSerial>();
            foreach (var link in unitLinks.Where(x => x.TradeReturnLineId == line.Id))
            {
                if (!await ValidReturnUnitAsync(document.Direction, original.Id, original.PurchaseOrderLineId, link.StockLotSerialId, document.WarehouseId, document.BusinessPartnerId, token)) return Fail("Status unit retur sudah berubah.");
                if (await db.StockUnitEvents.AnyAsync(x => x.StockLotSerialId == link.StockLotSerialId && x.EffectiveAt > document.ReturnDate.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc), token)) return Fail("Tanggal retur mendahului histori unit.");
                units.Add(await db.StockLotSerials.SingleAsync(x => x.Id == link.StockLotSerialId, token));
            }
            if (product.TrackingType == "Serial" && units.Count != line.Quantity) return Fail("Jumlah unit retur tidak sesuai quantity.");
            var balance = await db.StockBalances.SingleOrDefaultAsync(x => x.ProductId == line.ProductId && x.WarehouseId == document.WarehouseId, token);
            if (document.Direction == "Purchase" && (balance is null || balance.AvailableQuantity + units.Count(x => x.Status == "Blocked") < line.Quantity)) return Fail("Stok tersedia tidak cukup untuk retur ke supplier.");
            var cost = units.Count > 0 ? units.Average(x => x.UnitCost) : original.NetAmount / original.Quantity;
            if (document.Direction == "Sales" && units.Count == 0)
            {
                var issueCosts = await (from issueLine in db.SalesGoodsIssueLines.AsNoTracking() join issue in db.SalesGoodsIssues.AsNoTracking() on issueLine.SalesGoodsIssueId equals issue.Id
                    join ledger in db.StockLedgerEntries.AsNoTracking() on issue.Number equals ledger.SourceNumber
                    where issueLine.SalesOrderLineId == original.SalesOrderLineId && issue.IssueDate <= document.ReturnDate && ledger.SourceType == "SalesOrder" && ledger.ProductId == line.ProductId && ledger.Quantity < 0
                    select new { IssueId = issue.Id, LineId = issueLine.Id, ledger.IdempotencyKey, ledger.Quantity, ledger.UnitCost }).ToListAsync(token);
                // One issue may contain several order lines for the same SKU. Its number alone
                // does not identify the cost of this invoice line.
                var costs = issueCosts.Where(x => x.IdempotencyKey == $"sales-goods-issue:{x.IssueId:N}:{x.LineId:N}")
                    .Select(x => new { x.Quantity, x.UnitCost }).ToList();
                if (!original.SalesOrderLineId.HasValue)
                {
                    var prefix = $"direct-invoice:{original.Id:N}";
                    costs = await db.StockLedgerEntries.AsNoTracking().Where(x => x.SourceType == "SalesInvoice" &&
                        x.ProductId == line.ProductId && x.Quantity < 0 && x.PostedAt <= document.ReturnDate.ToDateTime(TimeOnly.MaxValue, DateTimeKind.Utc) &&
                        x.IdempotencyKey != null && x.IdempotencyKey.StartsWith(prefix))
                        .Select(x => new { x.Quantity, x.UnitCost }).ToListAsync(token);
                }
                var otherReturned = await (from previousLine in db.TradeReturnLines join previousReturn in db.TradeReturns on previousLine.TradeReturnId equals previousReturn.Id
                    join invoiceLine in db.SalesInvoiceLines on previousLine.SourceInvoiceLineId equals invoiceLine.Id
                    where previousReturn.Direction == "Sales" && previousReturn.Status == "Posted" &&
                        (original.SalesOrderLineId.HasValue ? invoiceLine.SalesOrderLineId == original.SalesOrderLineId : invoiceLine.Id == original.Id)
                    select previousLine.Quantity).SumAsync(token);
                if (costs.Count == 0 || costs.Sum(x => -x.Quantity) < otherReturned + line.Quantity) return Fail("Quantity retur melebihi pengeluaran asal sampai tanggal retur.");
                cost = costs.Sum(x => -x.Quantity * x.UnitCost) / costs.Sum(x => -x.Quantity);
            }
            plans.Add(new(line, balance, units, location.Shelf, cost));
        }
        if (document.Direction == "Purchase")
            foreach (var group in plans.GroupBy(x => x.Line.ProductId))
                if (group.Sum(x => x.Line.Quantity) > group.First().Balance!.AvailableQuantity + group.Sum(x => x.Units.Count(u => u.Status == "Blocked"))) return Fail("Total retur produk melebihi stok tersedia.");
        var balancesByProduct = plans.Where(x => x.Balance is not null).GroupBy(x => x.Line.ProductId).ToDictionary(x => x.Key, x => x.First().Balance!);
        foreach (var plan in plans)
        {
            if (!balancesByProduct.TryGetValue(plan.Line.ProductId, out var balance)) { balance = new StockBalance { ProductId = plan.Line.ProductId, WarehouseId = document.WarehouseId }; db.StockBalances.Add(balance); balancesByProduct[plan.Line.ProductId] = balance; }
            var sign = document.Direction == "Sales" ? 1 : -1;
            balance.OnHandQuantity += sign * plan.Line.Quantity; balance.UpdatedAt = DateTime.UtcNow; balance.Version++;
            if (plan.Units.Count == 0) Ledger(document, plan.Line, null, sign * plan.Line.Quantity, plan.Cost, plan.Shelf);
            foreach (var unit in plan.Units)
            {
                var previous = unit.Condition;
                if (sign < 0 && unit.Status == "Blocked") balance.BlockedQuantity--;
                unit.Quantity = sign > 0 ? 1 : 0; unit.Status = sign > 0 ? "Available" : "ReturnedToSupplier"; unit.WarehouseId = document.WarehouseId; unit.Shelf = plan.Shelf; unit.Version++;
                if (plan.Line.ConditionId.HasValue)
                {
                    var condition = await db.DistributionReferences.SingleAsync(x => x.Id == plan.Line.ConditionId, token);
                    unit.ConditionId = condition.Id; unit.Condition = condition.Code;
                }
                if (sign > 0 && unit.ConditionId.HasValue && await db.DistributionReferences.AnyAsync(x => x.Id == unit.ConditionId && !x.CanSell, token)) { unit.Status = "Blocked"; balance.BlockedQuantity++; }
                if (sign > 0)
                    foreach (var sale in await db.StockUnitSales.Where(x => x.StockLotSerialId == unit.Id && x.SalesInvoiceLineId == plan.Line.SourceInvoiceLineId && !x.IsReturned).ToListAsync(token)) sale.IsReturned = true;
                Ledger(document, plan.Line, unit.Id, sign, unit.UnitCost, plan.Shelf);
                db.StockUnitEvents.Add(new StockUnitEvent { StockLotSerialId = unit.Id, ProductId = unit.ProductId, BranchId = document.BranchId, FromWarehouseId = sign < 0 ? document.WarehouseId : null, ToWarehouseId = sign > 0 ? document.WarehouseId : null, EventType = document.Direction + "Return", SourceType = "TradeReturn", SourceId = document.Id, SourceLineId = plan.Line.Id, SourceNumber = document.Number, BusinessPartnerId = document.BusinessPartnerId, PreviousCondition = previous, Condition = unit.Condition, EffectiveAt = document.ReturnDate.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc), CreatedBy = Actor(user) });
            }
        }
        var credit = new OpenItem { Number = await numbers.NextAsync("RETURN_CREDIT", "RC", 6), ItemType = document.Direction == "Sales" ? OpenItemTypes.CreditNote : OpenItemTypes.DebitNote, BranchId = document.BranchId, BusinessPartnerId = document.BusinessPartnerId, CurrencyId = document.CurrencyId, SourceType = "TradeReturn", SourceId = id, SourceNumber = document.Number, DocumentDate = document.ReturnDate, DueDate = document.ReturnDate, OriginalAmount = document.TotalAmount, CreatedBy = Actor(user), Note = document.Reason };
        db.OpenItems.Add(credit); document.CreditOpenItemId = credit.Id; document.Status = "Posted"; document.PostedAt = DateTime.UtcNow; document.PostedBy = Actor(user); document.Version++;
        await audit.WriteAsync(user, "POST_RETURN", Resource(document.Direction), id.ToString(), "memposting retur " + document.Number, after: new { document.CreditOpenItemId, document.TotalAmount, document.Version }, cancellationToken: token);
        return PaymentResult.Success(document.Id, document.Number);
    }

    public async Task<PaymentResult> OffsetAsync(Guid returnId, long version, Guid targetOpenItemId, DateOnly date, decimal amount, string? note, ClaimsPrincipal user, CancellationToken token = default)
    {
        if (!await permissions.HasPermissionAsync(user, PermissionResources.Payment, PermissionActions.Post)) return Fail("Akses offset pembayaran tidak diberikan.");
        using var scope = new RecordCommandScope(db, PermissionResources.Payment, PermissionActions.Post);
        var document = await db.TradeReturns.SingleOrDefaultAsync(x => x.Id == returnId, token);
        if (document is null || document.Status != "Posted" || document.Version != version || !document.CreditOpenItemId.HasValue) return Fail("Retur harus Posted dengan versi terbaru.");
        if (!await RecordScopeGuard.AllowsAsync(db, user, PermissionResources.Payment, PermissionActions.Post, document.BranchId, token: token)) return Fail("Scope offset cabang tidak diberikan.");
        if (!await permissions.HasPermissionAsync(user, Resource(document.Direction), PermissionActions.View)) return Fail("Akses retur tidak diberikan.");
        var credit = await db.OpenItems.SingleOrDefaultAsync(x => x.Id == document.CreditOpenItemId, token);
        var target = await db.OpenItems.SingleOrDefaultAsync(x => x.Id == targetOpenItemId, token);
        if (credit is null || target is null || target.BusinessPartnerId != document.BusinessPartnerId || target.BranchId != document.BranchId || target.CurrencyId != document.CurrencyId || target.ItemType != (document.Direction == "Sales" ? OpenItemTypes.Receivable : OpenItemTypes.Payable) || target.Status is OpenItemStatuses.Cancelled or OpenItemStatuses.OnHold) return Fail("Tagihan tujuan harus sesuai pihak, cabang dan mata uang retur.");
        if (date < document.ReturnDate || date < target.DocumentDate || amount <= 0 || decimal.Round(amount, 4) != amount || amount > credit.OutstandingAmount || note?.Length > 500) return Fail("Tanggal/nilai offset atau sisa kredit retur tidak valid.");
        var postingEnabled = await db.OperationalAccountMappings.AnyAsync(token);
        var reserved = await (from allocation in db.PaymentAllocations join payment in db.Payments.IgnoreQueryFilters() on allocation.PaymentId equals payment.Id
            where allocation.OpenItemId == target.Id && (payment.Status == PaymentStatuses.Draft || payment.Status == PaymentStatuses.PendingApproval || payment.Status == PaymentStatuses.Approved && (postingEnabled || db.PaymentMethods.Any(m => m.Id == payment.PaymentMethodId && m.RequiresInstrument) || db.PaymentInstruments.Any(i => i.PaymentId == payment.Id && i.Status != PaymentInstrumentStatuses.Cancelled)))
            select allocation.Amount + allocation.DiscountAmount + allocation.WriteOffAmount).SumAsync(token);
        if (amount + reserved > target.OutstandingAmount) return Fail("Offset melebihi sisa tagihan yang belum dialokasikan.");
        var reservedCredit = await (from allocation in db.PaymentAllocations join payment in db.Payments.IgnoreQueryFilters() on allocation.PaymentId equals payment.Id
            where allocation.OpenItemId == credit.Id && (payment.Status == PaymentStatuses.Draft || payment.Status == PaymentStatuses.PendingApproval || payment.Status == PaymentStatuses.Approved && (postingEnabled || db.PaymentMethods.Any(m => m.Id == payment.PaymentMethodId && m.RequiresInstrument) || db.PaymentInstruments.Any(i => i.PaymentId == payment.Id && i.Status != PaymentInstrumentStatuses.Cancelled)))
            select allocation.Amount + allocation.DiscountAmount + allocation.WriteOffAmount).SumAsync(token);
        if (amount + reservedCredit > credit.OutstandingAmount) return Fail("Kredit retur sudah dialokasikan untuk pembayaran/refund lain.");
        var offset = new ReturnOffset { Number = await numbers.NextAsync("RETURN_OFFSET", "ROF", 6), TradeReturnId = returnId, TargetOpenItemId = target.Id, OffsetDate = date, Amount = amount, Note = note?.Trim(), CreatedBy = Actor(user) };
        SettleNonCash(credit, amount); SettleNonCash(target, amount); document.Version++;
        SettlementEvent(credit.Id, offset, date, amount, user); SettlementEvent(target.Id, offset, date, amount, user);
        db.ReturnOffsets.Add(offset);
        await audit.WriteAsync(user, "RETURN_OFFSET", PermissionResources.Payment, offset.Id.ToString(), "memotong tagihan menggunakan retur " + document.Number, after: new { offset.Number, offset.TradeReturnId, offset.TargetOpenItemId, offset.Amount, offset.OffsetDate }, cancellationToken: token);
        return PaymentResult.Success(document.Id, offset.Number);
    }

    public async Task<PaymentResult> CancelOffsetAsync(Guid offsetId, long version, string reason, ClaimsPrincipal user, CancellationToken token = default)
    {
        if (!await permissions.HasPermissionAsync(user, PermissionResources.Payment, PermissionActions.Cancel)) return Fail("Akses membatalkan offset tidak diberikan.");
        using var scope = new RecordCommandScope(db, PermissionResources.Payment, PermissionActions.Cancel);
        var item = await db.ReturnOffsets.SingleOrDefaultAsync(x => x.Id == offsetId, token);
        if (item is null || item.Status != "Posted" || item.Version != version || string.IsNullOrWhiteSpace(reason) || reason.Length > 500) return Fail("Offset, versi atau alasan tidak valid.");
        var document = await db.TradeReturns.SingleOrDefaultAsync(x => x.Id == item.TradeReturnId, token);
        if (document is null) return Fail("Retur tidak ditemukan atau tidak dapat diakses.");
        if (!await RecordScopeGuard.AllowsAsync(db, user, PermissionResources.Payment, PermissionActions.Cancel, document.BranchId, token: token)) return Fail("Scope pembatalan offset tidak diberikan.");
        if (!await permissions.HasPermissionAsync(user, Resource(document.Direction), PermissionActions.View)) return Fail("Akses retur tidak diberikan.");
        var credit = await db.OpenItems.SingleAsync(x => x.Id == document.CreditOpenItemId, token);
        var target = await db.OpenItems.SingleAsync(x => x.Id == item.TargetOpenItemId, token);
        if (credit.NonCashSettledAmount < item.Amount || target.NonCashSettledAmount < item.Amount) return Fail("Saldo offset tidak konsisten.");
        SettleNonCash(credit, -item.Amount); SettleNonCash(target, -item.Amount);
        var cancellationDate = await BusinessDateClock.TodayAsync(db, document.BranchId, token);
        if (cancellationDate < item.OffsetDate) cancellationDate = item.OffsetDate;
        SettlementEvent(credit.Id, item, cancellationDate, -item.Amount, user); SettlementEvent(target.Id, item, cancellationDate, -item.Amount, user);
        item.Status = "Cancelled"; item.CancelledAt = DateTime.UtcNow; item.CancelledBy = Actor(user); item.Version++; document.Version++;
        await audit.WriteAsync(user, "CANCEL_RETURN_OFFSET", PermissionResources.Payment, item.Id.ToString(), "membatalkan offset " + item.Number, after: new { Reason = reason, item.Amount }, cancellationToken: token);
        return PaymentResult.Success(document.Id, item.Number);
    }

    private async Task<bool> ValidReturnUnitAsync(string direction, Guid invoiceLineId, Guid? purchaseOrderLineId, Guid unitId, Guid warehouseId, Guid partnerId, CancellationToken token)
    {
        var unit = await db.StockLotSerials.AsNoTracking().SingleOrDefaultAsync(x => x.Id == unitId, token);
        if (unit is null) return false;
        if (direction == "Sales") return unit.Status == "Sold" && unit.Quantity == 0 && await db.StockUnitSales.AnyAsync(x => x.StockLotSerialId == unitId && x.SalesInvoiceLineId == invoiceLineId && !x.IsReturned, token);
        return (unit.Status == "Available" || unit.Status == "Blocked") && unit.Quantity == 1 && unit.WarehouseId == warehouseId && unit.SupplierId == partnerId && await db.PurchaseReceiptLines.AnyAsync(x => x.Id == unit.PurchaseReceiptLineId && x.PurchaseOrderLineId == purchaseOrderLineId, token) && await db.StockUnitEvents.AnyAsync(x => x.StockLotSerialId == unit.Id && x.SourceType == "SupplierInvoice" && x.EventType == "Invoice" && x.SourceLineId == invoiceLineId, token);
    }
    private void Ledger(TradeReturn document, TradeReturnLine line, Guid? unitId, decimal quantity, decimal cost, string shelf) => db.StockLedgerEntries.Add(new StockLedgerEntry { ProductId = line.ProductId, WarehouseId = document.WarehouseId, StockLotSerialId = unitId, Shelf = shelf, MovementType = document.Direction + "Return", SourceType = "TradeReturn", SourceNumber = document.Number, Quantity = quantity, UnitCost = cost, PostedAt = document.ReturnDate.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc), IdempotencyKey = $"return:{line.Id:N}:{unitId}" });
    private static void SettleNonCash(OpenItem item, decimal amount) { item.NonCashSettledAmount += amount; item.SettledAmount += amount; item.Status = item.OutstandingAmount == 0 ? OpenItemStatuses.Settled : item.SettledAmount == 0 ? OpenItemStatuses.Open : OpenItemStatuses.PartiallySettled; item.UpdatedAt = DateTime.UtcNow; item.Version++; }
    private void SettlementEvent(Guid openItemId, ReturnOffset offset, DateOnly date, decimal amount, ClaimsPrincipal user) => db.OpenItemSettlementEvents.Add(new OpenItemSettlementEvent { OpenItemId = openItemId, SourceType = "ReturnOffset", SourceId = offset.Id, SourceNumber = offset.Number, EffectiveDate = date, Amount = amount, CreatedBy = Actor(user) });
    private async Task<ReturnSource?> SourceAsync(string direction, Guid? id, CancellationToken token)
    {
        if (direction == "Sales")
        {
            var invoice = await db.SalesInvoices.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id && (x.Status == "Approved" || x.Status == "Posted"), token);
            if (invoice is null) return null;
            var lines = await db.SalesInvoiceLines.AsNoTracking().Where(x => x.SalesInvoiceId == id).Select(x => new SourceLine(x.Id, x.ProductId, x.Quantity, x.Quantity * x.UnitPrice - x.DiscountAmount, x.TaxAmount, x.SalesOrderLineId, null)).ToListAsync(token);
            return new(invoice.BranchId, invoice.CustomerId, invoice.CurrencyId, invoice.InvoiceDate, invoice.ExchangeRateSnapshot, lines);
        }
        var purchase = await db.SupplierInvoices.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id && (x.Status == "Approved" || x.Status == "Posted"), token);
        if (purchase is null) return null;
        var rate = purchase.PurchaseOrderId.HasValue ? await db.PurchaseOrders.Where(x => x.Id == purchase.PurchaseOrderId).Select(x => x.ExchangeRateSnapshot).SingleAsync(token) : 1m;
        var purchaseLines = await db.SupplierInvoiceLines.AsNoTracking().Where(x => x.SupplierInvoiceId == id).Select(x => new SourceLine(x.Id, x.ProductId, x.Quantity, x.Quantity * x.UnitPrice, x.TaxAmount, null, x.PurchaseOrderLineId)).ToListAsync(token);
        return new(purchase.BranchId, purchase.SupplierId, purchase.CurrencyId, purchase.InvoiceDate, rate, purchaseLines);
    }
    public static string Resource(string direction) => direction == "Sales" ? PermissionResources.SalesInvoice : PermissionResources.Purchasing;
    private static Guid? Actor(ClaimsPrincipal user) => Guid.TryParse(user.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;
    private static PaymentResult Fail(string message) => PaymentResult.Failure(message);
    private sealed record SourceLine(Guid Id, Guid ProductId, decimal Quantity, decimal NetAmount, decimal Tax, Guid? SalesOrderLineId, Guid? PurchaseOrderLineId);
    private sealed record ReturnSource(Guid BranchId, Guid PartnerId, Guid CurrencyId, DateOnly Date, decimal Rate, IReadOnlyList<SourceLine> Lines);
    private sealed record ReturnStockPlan(TradeReturnLine Line, StockBalance? Balance, IReadOnlyList<StockLotSerial> Units, string Shelf, decimal Cost);
}
