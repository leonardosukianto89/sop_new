using System.Security.Claims;
using System.Text;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Core;
using SOPAPPLICATION.Inventory;
using SOPAPPLICATION.Purchasing;
using SOPDB.Inventory;
using SOPDB.Security;
using SOPMODEL.Entities.Distribution;
using SOPMODEL.Entities.Finance;
using SOPMODEL.Entities.Inventory;
using SOPMODEL.Entities.MasterData;
using SOPMODEL.Entities.Purchasing;
using SOPMODEL.Entities.Sales;

namespace SOPDB.Services;

public sealed partial class StandaloneTransactionService
{
    private sealed record Plan(StandaloneTransactionLine Input, Product Product, string Shelf,
        StockBalance? Balance, List<StockLotSerial> Units, List<PreparedSerialUnit> NewUnits);
    private async Task<DocumentFlowResult> StockAsync(StandaloneTransactionCommand c, Guid actor, Guid branch,
        Guid? company, string hash, Dictionary<Guid, Product> products, int digits, ClaimsPrincipal user, CancellationToken token, PurchaseReceipt? draft)
    {
        var incoming = c.Kind is "receipt" or "customer-return";
        var isReturn = c.Kind is "customer-return" or "supplier-return";
        if (!await permissions.HasPermissionAsync(user, PermissionResources.Inventory, PermissionActions.Post) ||
            !await permissions.HasPermissionAsync(user, Resource(c.Kind), PermissionActions.Post) ||
            !await RecordScopeGuard.AllowsAsync(db, user, Resource(c.Kind), PermissionActions.Post, branch, c.WarehouseId, token: token) ||
            !await RecordScopeGuard.AllowsAsync(db, user, PermissionResources.Inventory, PermissionActions.Post, branch, c.WarehouseId, token: token) ||
            !await db.Warehouses.AnyAsync(x => x.Id == c.WarehouseId && x.BranchId == branch && x.IsActive, token))
            return Fail("Pilih gudang aktif pada cabang yang diizinkan untuk posting.");
        if (isReturn && string.IsNullOrWhiteSpace(c.Note)) return Fail("Isi alasan retur pada catatan.");
        var plans = new List<Plan>();
        var serialNames = new HashSet<string>(StringComparer.Ordinal);
        var serialPosting = new SerialUnitPosting(db);
        foreach (var row in c.Lines)
        {
            var product = products[row.ProductId];
            if (!product.IsInventoryItem) return Fail("Pergerakan barang hanya untuk produk inventory.");
            var location = await db.WarehouseProductLocations.AsNoTracking().SingleOrDefaultAsync(x =>
                x.ProductId == product.Id && x.WarehouseId == c.WarehouseId && x.IsActive &&
                (incoming ? x.IsDefaultReceipt : x.IsDefaultIssue), token);
            if (location is null) return Fail("Atur lokasi penerimaan/pengeluaran default untuk produk di gudang.");
            var balance = await db.StockBalances.SingleOrDefaultAsync(x => x.ProductId == product.Id && x.WarehouseId == c.WarehouseId, token);
            if (!incoming && (balance is null || balance.AvailableQuantity < row.Quantity)) return Fail("Stok tersedia tidak mencukupi.");
            if (c.Kind != "receipt" && row.RejectedQuantity != 0) return Fail("Jumlah ditolak hanya berlaku untuk penerimaan.");
            var accepted = row.Quantity - row.RejectedQuantity;
            if (accepted <= 0) return Fail("Jumlah diterima baik harus positif.");
            var units = new List<StockLotSerial>(); var prepared = new List<PreparedSerialUnit>();
            var names = (row.SerialNumbers ?? "").Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            if (product.TrackingType == "Serial")
            {
                if (accepted != names.Length || names.Distinct(StringComparer.Ordinal).Count() != names.Length ||
                    names.Any(x => x.EnumerateRunes().Count() is < 3 or > 50 || !serialNames.Add(x)))
                    return Fail("Isi satu serial unik per unit diterima baik, masing-masing 3–50 karakter.");
                if (incoming && c.Kind == "receipt")
                {
                    // Reuse the same identity and condition validation as PO receipts; these
                    // temporary source descriptions are never persisted as order documents.
                    var source = new PurchaseOrderLine { Id = product.Id, ProductId = product.Id, NeedType = PurchaseNeedTypes.Stock };
                    try {
                        var command = new CreatePurchaseReceiptCommand(Guid.Empty, PurchaseReceiptTypes.Goods, c.Date, c.Note, null,
                            [new(product.Id, row.Quantity, accepted, row.RejectedQuantity, row.UnitCost, null, null,
                                SerialUnits: names.Select(x => new ReceivedSerialUnit(x, null, null, null, null, null)).ToList())]);
                        var result = await serialPosting.PrepareReceiptAsync(command, new Dictionary<Guid, PurchaseOrderLine> { [product.Id] = source }, token);
                        prepared = result[product.Id];
                    } catch (InvalidOperationException ex) { return Fail(ex.Message); }
                }
                else
                {
                    units = await db.StockLotSerials.Where(x => x.ProductId == product.Id && names.Contains(x.Number)).ToListAsync(token);
                    foreach (var name in names)
                    {
                        var unit = units.SingleOrDefault(x => x.Number == name);
                        if (incoming)
                        {
                            if (unit is null) {
                                if (await db.StockSerialIdentifiers.IgnoreQueryFilters().AnyAsync(x => x.Value == name, token) || await db.StockLotSerials.IgnoreQueryFilters().AnyAsync(x => x.ProductId == product.Id && x.Number == name, token)) return Fail("Identitas serial sudah terdaftar.");
                                prepared.Add(new(new StockLotSerial { ProductId = product.Id, WarehouseId = c.WarehouseId!.Value,
                                    TrackingType = "Serial", Number = name, Quantity = 1, UnitCost = row.UnitCost, Shelf = location.Shelf }, []));
                            }
                            else if (unit.Quantity != 0 || unit.Status != "Sold" || await db.StockUnitEvents.Where(x => x.StockLotSerialId == unit.Id && x.EventType == "Sale").OrderByDescending(x => x.EffectiveAt).ThenByDescending(x => x.CreatedAt).Select(x => x.BusinessPartnerId).FirstOrDefaultAsync(token) != c.PartnerId)
                                return Fail("Serial retur harus unit terjual kepada customer yang dipilih.");
                        }
                        else if (unit is null || unit.WarehouseId != c.WarehouseId || unit.Quantity != 1 || unit.Status != "Available" ||
                            c.Kind == "supplier-return" && unit.SupplierId != c.PartnerId ||
                            unit.ConditionId.HasValue && !await db.DistributionReferences.AnyAsync(x => x.Id == unit.ConditionId && x.IsActive && x.CanSell, token))
                            return Fail("Serial tidak tersedia atau supplier/kondisi tidak sesuai.");
                    }
                }
            }
            else if (names.Length > 0) return Fail("Serial hanya diisi pada produk dengan tracking Serial.");
            if (product.TrackingType == "Lot")
            {
                if (string.IsNullOrWhiteSpace(row.LotNumber) || row.LotNumber.Length > 100) return Fail("Nomor lot wajib diisi, maksimal 100 karakter.");
                var lot = await db.StockLotSerials.SingleOrDefaultAsync(x => x.ProductId == product.Id && x.WarehouseId == c.WarehouseId && x.TrackingType == "Lot" && x.Number == row.LotNumber.Trim(), token);
                if (!incoming && (lot is null || lot.Quantity < row.Quantity || lot.Status != "Available")) return Fail("Saldo lot tidak mencukupi.");
                if (lot is not null) units.Add(lot);
                else prepared.Add(new(new StockLotSerial { ProductId = product.Id, WarehouseId = c.WarehouseId!.Value, Number = row.LotNumber.Trim(), TrackingType = "Lot", UnitCost = row.UnitCost, Shelf = location.Shelf, SupplierId = c.Kind == "receipt" ? c.PartnerId : null }, []));
            }
            var unitIds = units.Select(x => x.Id).ToArray();
            var effectiveAt = c.Date.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
            if (await db.StockUnitEvents.AnyAsync(x => unitIds.Contains(x.StockLotSerialId) && x.EffectiveAt > effectiveAt, token))
                return Fail("Tanggal transaksi mendahului histori unit/lot.");
            plans.Add(new(row, product, location.Shelf, balance, units, prepared));
        }
        decimal Money(decimal value) => decimal.Round(value, digits, MidpointRounding.AwayFromZero);
        var total = c.Lines.Sum(x => Money(x.Quantity * x.UnitPrice) + Money(x.TaxAmount));
        if (isReturn && total <= 0) return Fail("Nilai kredit retur harus positif.");
        var now = DateTime.UtcNow; var effective = c.Date.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
        var number = draft?.Number ?? await numbers.NextAsync(c.Kind == "issue" ? "SALES_GOODS_ISSUE" : c.Kind == "receipt" ? "PURCHASE_RECEIPT" : incoming ? "CUSTOMER_RETURN" : "SUPPLIER_RETURN",
            c.Kind == "issue" ? "GI" : c.Kind == "receipt" ? "GR" : c.Kind == "customer-return" ? "SR" : "PRT", 6);
        SalesGoodsIssue? issue = null; PurchaseReceipt? receipt = null; TradeReturn? trade = null;
        if (c.Kind == "issue") { issue = new SalesGoodsIssue { Id = c.RequestId, Number = number, CompanyId = company, BranchId = branch, CustomerId = c.PartnerId, IssueDate = c.Date, CreatedBy = actor, PostedBy = actor, StandaloneHash = hash, Note = c.Note }; db.SalesGoodsIssues.Add(issue); }
        else if (c.Kind == "receipt")
        {
            receipt = draft ?? new PurchaseReceipt
            {
                Id = c.RequestId, Number = number, CompanyId = company, BranchId = branch, CreatedBy = actor
            };
            receipt.WarehouseId = c.WarehouseId;
            receipt.SupplierId = c.PartnerId;
            receipt.CurrencyId = c.CurrencyId;
            receipt.ReceiptDate = c.Date;
            receipt.PostedBy = actor;
            receipt.PostedAt = now;
            receipt.StandaloneHash = hash;
            receipt.Note = c.Note;
            receipt.CustomData = "{}";
            receipt.Status = PurchaseReceiptStatuses.Posted;
            if (draft is null) db.PurchaseReceipts.Add(receipt);
            else receipt.Version++;
        }
        else {
            trade = new TradeReturn { Id = c.RequestId, Number = number, Direction = incoming ? "Sales" : "Purchase", CompanyId = company,
                BranchId = branch, WarehouseId = c.WarehouseId!.Value, BusinessPartnerId = c.PartnerId, CurrencyId = c.CurrencyId,
                ReturnDate = c.Date, Status = "Posted", Reason = c.Note!, Note = c.Note, ReferenceNumber = c.Reference,
                SubtotalAmount = c.Lines.Sum(x => Money(x.Quantity * x.UnitPrice)), TaxAmount = c.Lines.Sum(x => Money(x.TaxAmount)),
                TotalAmount = total, CreatedBy = actor, PostedBy = actor, PostedAt = now, StandaloneHash = hash };
            var credit = new OpenItem { CompanyId = company, BranchId = branch, Number = await numbers.NextAsync("RETURN_CREDIT", "RC", 6),
                ItemType = incoming ? OpenItemTypes.CreditNote : OpenItemTypes.DebitNote, BusinessPartnerId = c.PartnerId, CurrencyId = c.CurrencyId,
                SourceType = "TradeReturn", SourceId = trade.Id, SourceNumber = number, DocumentDate = c.Date, DueDate = c.Date, OriginalAmount = total, CreatedBy = actor, Note = c.Note };
            trade.CreditOpenItemId = credit.Id; db.OpenItems.Add(credit); db.TradeReturns.Add(trade);
        }
        var index = 0;
        foreach (var p in plans)
        {
            var row = p.Input; var quantity = receipt is null ? row.Quantity : row.Quantity - row.RejectedQuantity;
            var lineId = Guid.NewGuid(); ++index;
            if (issue is not null) db.SalesGoodsIssueLines.Add(new SalesGoodsIssueLine { Id = lineId, SalesGoodsIssueId = issue.Id, LineNumber = index, ProductId = row.ProductId, WarehouseId = c.WarehouseId!.Value, Shelf = p.Shelf, Uom = p.Product.DefaultUom, Quantity = quantity });
            PurchaseReceiptLine? receiptLine = null;
            if (receipt is not null) {
                receiptLine = new PurchaseReceiptLine { Id = lineId, PurchaseReceiptId = receipt.Id, LineNumber = index, ProductId = row.ProductId,
                    Uom = p.Product.DefaultUom, Shelf = p.Shelf, ReceivedQuantity = row.Quantity, AcceptedQuantity = quantity, RejectedQuantity = row.RejectedQuantity,
                    UnitCost = row.UnitCost, LineAmount = Money(quantity * row.UnitCost), CreatedBy = actor };
                receipt.AcceptedAmount += receiptLine.LineAmount; db.PurchaseReceiptLines.Add(receiptLine);
            }
            if (trade is not null) db.TradeReturnLines.Add(new TradeReturnLine { Id = lineId, TradeReturnId = trade.Id, ProductId = row.ProductId, Quantity = quantity,
                UnitPrice = row.UnitPrice, DirectUnitCost = row.UnitCost, TaxAmount = Money(row.TaxAmount), TotalAmount = Money(quantity * row.UnitPrice) + Money(row.TaxAmount) });
            var balance = p.Balance ?? new StockBalance { ProductId = row.ProductId, WarehouseId = c.WarehouseId!.Value };
            if (p.Balance is null) db.StockBalances.Add(balance);
            balance.OnHandQuantity += incoming ? quantity : -quantity; balance.UpdatedAt = now; balance.Version++;
            if (receipt is not null && p.Product.TrackingType == "Serial") { serialPosting.Receive(receipt, receiptLine!, p.NewUnits, actor, balance); continue; }
            if (issue is not null && p.Product.TrackingType == "Serial") {
                var line = db.ChangeTracker.Entries<SalesGoodsIssueLine>().Single(x => x.Entity.Id == lineId).Entity;
                await serialPosting.IssueAsync(issue, line, p.Units, actor, token); continue;
            }
            foreach (var prepared in p.NewUnits) {
                db.StockLotSerials.Add(prepared.Unit); p.Units.Add(prepared.Unit);
                if (prepared.Unit.TrackingType == "Serial") db.StockSerialIdentifiers.Add(new StockSerialIdentifier { StockLotSerialId = prepared.Unit.Id, IdentifierType = "Serial", Value = prepared.Unit.Number, IsPrimary = true });
            }
            if (p.Units.Count == 0) Ledger(null, incoming ? quantity : -quantity, row.UnitCost);
            foreach (var unit in p.Units)
            {
                var amount = p.Product.TrackingType == "Serial" ? 1 : quantity;
                unit.Quantity += incoming ? amount : -amount;
                // New serials start with quantity one; receiving sets its final state.
                if (p.Product.TrackingType == "Serial") unit.Quantity = incoming ? 1 : 0;
                unit.Status = incoming || unit.Quantity > 0 ? "Available" : "ReturnedToSupplier"; unit.Version++;
                if (incoming) unit.UnitCost = row.UnitCost;
                unit.WarehouseId = c.WarehouseId!.Value; unit.Shelf = p.Shelf;
                if (receipt is not null) { unit.PurchaseReceiptLineId = lineId; unit.SupplierId = c.PartnerId; unit.ReceivedAt = effective; }
                if (trade is not null) db.TradeReturnUnits.Add(new TradeReturnUnit { TradeReturnLineId = lineId, StockLotSerialId = unit.Id });
                if (incoming && p.Product.TrackingType == "Serial")
                    foreach (var sale in await db.StockUnitSales.Where(x => x.StockLotSerialId == unit.Id && !x.IsReturned).ToListAsync(token)) sale.IsReturned = true;
                Ledger(unit.Id, incoming ? amount : -amount, incoming ? row.UnitCost : unit.UnitCost);
                db.StockUnitEvents.Add(new StockUnitEvent { StockLotSerialId = unit.Id, ProductId = row.ProductId, BranchId = branch,
                    FromWarehouseId = incoming ? null : c.WarehouseId, ToWarehouseId = incoming ? c.WarehouseId : null,
                    EventType = receipt is not null ? "Receipt" : incoming ? "SalesReturn" : "PurchaseReturn", SourceType = receipt is not null ? "PurchaseReceipt" : "TradeReturn",
                    SourceId = c.RequestId, SourceLineId = lineId, SourceNumber = number, BusinessPartnerId = c.PartnerId, Condition = unit.Condition, EffectiveAt = effective, CreatedBy = actor });
            }
            void Ledger(Guid? unitId, decimal qty, decimal cost) => db.StockLedgerEntries.Add(new StockLedgerEntry {
                CompanyId = company, BranchId = branch, ProductId = row.ProductId, WarehouseId = c.WarehouseId!.Value, Shelf = p.Shelf,
                StockLotSerialId = unitId, MovementType = receipt is not null ? "PurchaseReceipt" : issue is not null ? "SalesGoodsIssue" : incoming ? "SalesReturn" : "PurchaseReturn",
                SourceType = receipt is not null ? "PurchaseReceipt" : issue is not null ? "SalesGoodsIssue" : "TradeReturn", SourceNumber = number,
                Quantity = qty, UnitCost = cost, PostedAt = effective, IdempotencyKey = $"direct:{lineId:N}:{unitId}" });
        }
        return await FinishAsync(c, number, user, token);
    }
}
