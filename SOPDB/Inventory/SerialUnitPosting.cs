using Microsoft.EntityFrameworkCore;
using System.Text;
using SOPAPPLICATION.Purchasing;
using SOPAPPLICATION.Sales;
using SOPDB.Persistence;
using SOPMODEL.Entities.Distribution;
using SOPMODEL.Entities.Inventory;
using SOPMODEL.Entities.Purchasing;
using SOPMODEL.Entities.Sales;

namespace SOPDB.Inventory;

public sealed record PreparedSerialUnit(StockLotSerial Unit, IReadOnlyList<StockSerialIdentifier> Identifiers);
public sealed class SerialUnitPosting(ApplicationDbContext db)
{
    public async Task<Dictionary<Guid, List<PreparedSerialUnit>>> PrepareReceiptAsync(CreatePurchaseReceiptCommand command, IReadOnlyDictionary<Guid, PurchaseOrderLine> lines, CancellationToken token)
    {
        var result = new Dictionary<Guid, List<PreparedSerialUnit>>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var line in command.Lines)
        {
            var source = lines[line.PurchaseOrderLineId];
            var product = await db.Products.AsNoTracking().SingleAsync(x => x.Id == source.ProductId, token);
            var units = line.SerialUnits ?? [];
            if (product.TrackingType != "Serial")
            {
                if (units.Count > 0) throw new InvalidOperationException("Daftar unit hanya untuk produk dengan tracking Serial.");
                continue;
            }
            if (source.NeedType != PurchaseNeedTypes.Stock || line.AcceptedQuantity != decimal.Truncate(line.AcceptedQuantity) || line.AcceptedQuantity != units.Count)
                throw new InvalidOperationException("Jumlah unit serial/IMEI harus sama dengan quantity diterima baik per baris.");
            var prepared = new List<PreparedSerialUnit>();
            foreach (var input in units)
            {
                var serial = Clean(input.SerialNumber);
                if (serial is not null && serial.EnumerateRunes().Count() is < 3 or > 50)
                    throw new InvalidOperationException("Serial number must contain 3 to 50 characters.");
                var number = serial ?? Clean(input.Imei1) ?? Clean(input.Imei2);
                if (number is null || number.Length > 100 || input.EngineNumber?.Length > 100 || input.Note?.Length > 500) throw new InvalidOperationException("Identitas atau catatan unit tidak valid.");
                var condition = product.ConditionId.HasValue ? await db.DistributionReferences.AsNoTracking().SingleOrDefaultAsync(x => x.Id == product.ConditionId && x.Kind == "Condition" && x.IsActive, token) : null;
                if (!string.IsNullOrWhiteSpace(input.Condition))
                {
                    var code = input.Condition.Trim().ToUpperInvariant();
                    condition = await db.DistributionReferences.AsNoTracking().SingleOrDefaultAsync(x => x.Kind == "Condition" && x.Code == code && x.IsActive, token)
                        ?? throw new InvalidOperationException("Kode kondisi unit tidak dikenal.");
                }
                var unit = new StockLotSerial { ProductId = product.Id, TrackingType = "Serial", Number = number, Quantity = 1, Status = condition?.CanSell == false ? "Blocked" : "Available", ConditionId = condition?.Id, Condition = condition?.Code ?? "BAIK", EngineNumber = Clean(input.EngineNumber), Note = Clean(input.Note), UnitCost = line.UnitCost };
                var identifiers = new List<StockSerialIdentifier>();
                void Identifier(string? value, string type, int? slot)
                {
                    value = Clean(value); if (value is null) return;
                    if (type == "IMEI" && (value.Length != 15 || value.Any(c => c is < '0' or > '9'))) throw new InvalidOperationException("IMEI harus terdiri dari 15 digit.");
                    if (!seen.Add(value)) throw new InvalidOperationException("Identitas serial/IMEI duplikat dalam penerimaan.");
                    identifiers.Add(new StockSerialIdentifier { StockLotSerialId = unit.Id, IdentifierType = type, SlotNo = slot, Value = value, IsPrimary = identifiers.Count == 0 });
                }
                Identifier(input.Imei1, "IMEI", 1); Identifier(input.Imei2, "IMEI", 2);
                if (serial is not null && !identifiers.Any(x => x.Value == serial)) Identifier(serial, "Serial", null);
                if (identifiers.Count == 0) Identifier(number, "Serial", null);
                if (await db.StockLotSerials.IgnoreQueryFilters().AnyAsync(x => x.ProductId == product.Id && x.Number == number, token)) throw new InvalidOperationException("Nomor serial sudah pernah terdaftar.");
                prepared.Add(new(unit, identifiers));
            }
            result[line.PurchaseOrderLineId] = prepared;
        }
        var values = seen.ToArray();
        if (await db.StockSerialIdentifiers.IgnoreQueryFilters().AnyAsync(x => values.Contains(x.Value), token)) throw new InvalidOperationException("Identitas serial/IMEI sudah terdaftar.");
        return result;
    }

    public void Receive(PurchaseReceipt receipt, PurchaseReceiptLine line, IReadOnlyList<PreparedSerialUnit> units, Guid actor, StockBalance? balance = null)
    {
        var effectiveAt = receipt.ReceiptDate.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
        foreach (var prepared in units)
        {
            var unit = prepared.Unit;
            unit.WarehouseId = receipt.WarehouseId!.Value; unit.Shelf = line.Shelf; unit.SupplierId = receipt.SupplierId;
            unit.PurchaseReceiptLineId = line.Id; unit.ReceivedAt = effectiveAt;
            if (unit.Status == "Blocked" && balance is not null) balance.BlockedQuantity++;
            db.StockLotSerials.Add(unit); db.StockSerialIdentifiers.AddRange(prepared.Identifiers);
            db.StockLedgerEntries.Add(new StockLedgerEntry { ProductId = unit.ProductId, WarehouseId = unit.WarehouseId, Shelf = unit.Shelf, StockLotSerialId = unit.Id, MovementType = "PurchaseReceipt", SourceType = "PurchaseReceipt", SourceNumber = receipt.Number, Quantity = 1, UnitCost = line.UnitCost, PostedAt = effectiveAt, IdempotencyKey = $"purchase-unit:{line.Id:N}:{unit.Id:N}" });
            db.StockUnitEvents.Add(new StockUnitEvent { StockLotSerialId = unit.Id, ProductId = unit.ProductId, BranchId = receipt.BranchId, ToWarehouseId = unit.WarehouseId, EventType = "Receipt", SourceType = "PurchaseReceipt", SourceId = receipt.Id, SourceLineId = line.Id, SourceNumber = receipt.Number, BusinessPartnerId = receipt.SupplierId, Condition = unit.Condition, EffectiveAt = effectiveAt, CreatedBy = actor });
        }
    }

    public async Task<Dictionary<Guid, List<StockLotSerial>>> PrepareIssueAsync(CreateSalesGoodsIssueCommand command, IReadOnlyDictionary<Guid, SalesOrderLine> lines, CancellationToken token)
    {
        var result = new Dictionary<Guid, List<StockLotSerial>>(); var seen = new HashSet<Guid>();
        foreach (var input in command.Lines)
        {
            var line = lines[input.SalesOrderLineId];
            var tracking = await db.Products.Where(x => x.Id == line.ProductId).Select(x => x.TrackingType).SingleAsync(token);
            var ids = input.SerialUnitIds ?? [];
            if (tracking != "Serial") { if (ids.Count > 0) throw new InvalidOperationException("Unit serial tidak sesuai produk."); continue; }
            if (input.Quantity != ids.Count || ids.Any(id => !seen.Add(id))) throw new InvalidOperationException("Pilih satu unit serial unik untuk setiap quantity barang.");
            // The calling Sales Order command checked branch, warehouse and owner
            // scope before this bounded unit lookup. Inventory list access is separate.
            var selected = await db.StockLotSerials.IgnoreQueryFilters().Where(x => ids.Contains(x.Id) && x.ProductId == line.ProductId && x.WarehouseId == line.WarehouseId && x.Quantity == 1 && x.Status == "Available").ToListAsync(token);
            if (selected.Count != ids.Count) throw new InvalidOperationException("Unit serial tidak tersedia pada gudang/barang yang dipilih.");
            foreach (var unit in selected)
                if (unit.ConditionId.HasValue && !await db.DistributionReferences.AnyAsync(x => x.Id == unit.ConditionId && x.IsActive && x.CanSell, token)) throw new InvalidOperationException("Kondisi unit tidak mengizinkan penjualan.");
            result[line.Id] = selected;
        }
        return result;
    }

    public async Task IssueAsync(SalesGoodsIssue issue, SalesGoodsIssueLine line, IReadOnlyList<StockLotSerial> units, Guid actor, CancellationToken token)
    {
        var effectiveAt = issue.IssueDate.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
        var branchId = await db.Warehouses.Where(x => x.Id == line.WarehouseId).Select(x => x.BranchId).SingleAsync(token);
        foreach (var unit in units)
        {
            var identifiers = await db.StockSerialIdentifiers.AsNoTracking().Where(x => x.StockLotSerialId == unit.Id && x.IdentifierType == "IMEI").ToListAsync(token);
            unit.Quantity = 0; unit.Status = "Sold"; unit.Version++;
            db.StockUnitSales.Add(new StockUnitSale { StockLotSerialId = unit.Id, SalesGoodsIssueLineId = line.Id, SalesOrderLineId = line.SalesOrderLineId, Number = unit.Number, Imei1 = identifiers.FirstOrDefault(x => x.SlotNo == 1)?.Value, Imei2 = identifiers.FirstOrDefault(x => x.SlotNo == 2)?.Value, EngineNumber = unit.EngineNumber, Condition = unit.Condition, Note = unit.Note });
            db.StockLedgerEntries.Add(new StockLedgerEntry { ProductId = unit.ProductId, WarehouseId = line.WarehouseId, Shelf = line.Shelf, StockLotSerialId = unit.Id, MovementType = "SalesGoodsIssue", SourceType = "SalesOrder", SourceNumber = issue.Number, Quantity = -1, UnitCost = unit.UnitCost, PostedAt = effectiveAt, IdempotencyKey = $"issue-unit:{line.Id:N}:{unit.Id:N}" });
            db.StockUnitEvents.Add(new StockUnitEvent { StockLotSerialId = unit.Id, ProductId = unit.ProductId, BranchId = branchId, FromWarehouseId = line.WarehouseId, EventType = "Sale", SourceType = "SalesGoodsIssue", SourceId = issue.Id, SourceLineId = line.Id, SourceNumber = issue.Number, BusinessPartnerId = issue.CustomerId, PreviousCondition = unit.Condition, Condition = unit.Condition, EffectiveAt = effectiveAt, CreatedBy = actor });
        }
    }
    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
