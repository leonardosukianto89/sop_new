using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Sales;
using SOPDB.Finance;
using SOPDB.Security;
using SOPMODEL.Entities.Distribution;
using SOPMODEL.Entities.Inventory;
using SOPMODEL.Entities.Sales;

namespace SOPDB.Sales;

public sealed partial class SalesInvoiceService
{
    public async Task<SalesInvoiceResult> CreateDirectAsync(CreateDirectSalesInvoiceCommand command,
        ClaimsPrincipal principal, CancellationToken cancellationToken = default)
    {
        if (!await CanAsync(principal, PermissionActions.Create)) return SalesInvoiceResult.Failure("Tidak memiliki akses membuat Sales Invoice.");
        var actor = ActorId(principal);
        if (!actor.HasValue) return SalesInvoiceResult.Failure("Identitas actor tidak valid.");

        using var entry = db.BeginTransactionEntry();
        var entryBranch = await db.ResolveTransactionEntryBranchAsync(command.BranchId, principal,
            PermissionResources.SalesInvoice, cancellationToken);
        if (entryBranch == Guid.Empty)
            return SalesInvoiceResult.Failure("Pilih Branch yang diizinkan atau atur Default Branch pada profil User.");
        command = command with { BranchId = entryBranch };

        if (command.IdempotencyKey?.Length > 120 || command.Note?.Length > 1000 || command.FreightAmount < 0 || command.DueDate < command.InvoiceDate)
            return SalesInvoiceResult.Failure("Check the invoice dates, freight and note.");
        var key = Clean(command.IdempotencyKey, 120);
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(command with { IdempotencyKey = null }))));
        if (key is not null)
        {
            var existing = await db.SalesInvoices.AsNoTracking().SingleOrDefaultAsync(x => x.IdempotencyKey == key, cancellationToken);
            if (existing is not null) return existing.CreatedBy == actor && existing.CreateRequestHash == hash && existing.IsDirectSale
                ? SalesInvoiceResult.Success(existing.Id, existing.Number, existing.Version)
                : SalesInvoiceResult.Failure("This request key was already used for a different invoice. Reload the form.");
        }
        List<DirectSalesDraftLine> prepared;
        try { prepared = await DirectSalesDraft.BuildAsync(db, permissionChecker, audit, principal, PermissionResources.SalesInvoice,
            command.CustomerId, command.CurrencyId, command.SalesPriceListId, command.PaymentTermId, command.WarehouseId,
            command.BranchId, command.InvoiceDate, command.ExchangeRate, command.Lines, cancellationToken); }
        catch (InvalidOperationException e) { return SalesInvoiceResult.Failure(e.Message); }
        var invoice = new SalesInvoice
        {
            Number = await numberService.NextAsync(SalesInvoiceDocumentType, "SI", 5), IsDirectSale = true,
            BranchId = command.BranchId, CustomerId = command.CustomerId, CurrencyId = command.CurrencyId,
            SalesPriceListId = command.SalesPriceListId, PaymentTermId = command.PaymentTermId, InvoiceDate = command.InvoiceDate,
            DueDate = command.DueDate, ExchangeRateSnapshot = command.ExchangeRate, FreightAmount = command.FreightAmount,
            Note = Clean(command.Note, 1000), IdempotencyKey = key, CreateRequestHash = hash, CreatedBy = actor, UpdatedBy = actor,
            SubtotalAmount = prepared.Sum(x => x.Total - x.Tax + x.Discount), DiscountAmount = prepared.Sum(x => x.Discount),
            TaxAmount = prepared.Sum(x => x.Tax), TotalAmount = prepared.Sum(x => x.Total) + command.FreightAmount
        };
        if (invoice.TotalAmount <= 0) return SalesInvoiceResult.Failure("The invoice total must be greater than zero.");
        var number = 0;
        var lines = prepared.Select(x => new SalesInvoiceLine
        {
            SalesInvoiceId = invoice.Id, LineNumber = ++number, ProductId = x.Product.Id, UnitOfMeasureId = x.UomId,
            WarehouseId = x.Product.IsInventoryItem ? command.WarehouseId : null, Description = x.Product.Name,
            Quantity = x.Quantity, UnitPrice = x.Price, DiscountPercent = x.DiscountPercent, DiscountAmount = x.Discount,
            TaxPercent = x.TaxPercent, TaxAmount = x.Tax, LineTotal = x.Total, CreatedBy = actor,
            SerialUnitIdsJson = JsonSerializer.Serialize(x.SerialUnitIds), StockLotSerialId = x.LotId
        }).ToArray();
        if (command.TaxCodeIds?.Count > 0)
        {
            try { await new InvoiceTaxSnapshotService(db, permissionChecker).ApplyAsync(invoice, lines, command.TaxCodeIds, principal, cancellationToken); }
            catch (InvalidOperationException e) { return SalesInvoiceResult.Failure(e.Message); }
        }
        db.SalesInvoices.Add(invoice);
        db.SalesInvoiceLines.AddRange(lines);
        await db.SaveChangesAsync(cancellationToken);
        await audit.WriteAsync(principal, "CREATE", PermissionResources.SalesInvoice, invoice.Id.ToString(),
            $"Created direct Sales Invoice {invoice.Number}. Stock is issued on approval.", after: Snapshot(invoice), cancellationToken: cancellationToken);
        return SalesInvoiceResult.Success(invoice.Id, invoice.Number, invoice.Version);
    }

    private async Task<string?> IssueDirectInvoiceStockAsync(SalesInvoice invoice, ClaimsPrincipal principal, Guid actor, CancellationToken token)
    {
        var lines = await db.SalesInvoiceLines.Where(x => x.SalesInvoiceId == invoice.Id).OrderBy(x => x.LineNumber).ToListAsync(token);
        var seen = new HashSet<Guid>();
        foreach (var line in lines)
        {
            if (line.SalesOrderId.HasValue || line.SalesOrderLineId.HasValue) return "A direct invoice cannot contain source order lines.";
            var product = await db.Products.AsNoTracking().SingleOrDefaultAsync(x => x.Id == line.ProductId && x.IsActive && x.IsSellable, token);
            if (product is null) return "Product wajib aktif dan sellable.";
            if (!product.IsInventoryItem) continue;
            if (!line.WarehouseId.HasValue || !await db.Warehouses.AnyAsync(x => x.Id == line.WarehouseId && x.BranchId == invoice.BranchId && x.IsActive, token) ||
                !await RecordScopeGuard.AllowsAsync(db, principal, PermissionResources.SalesInvoice, PermissionActions.Approve,
                    invoice.BranchId, line.WarehouseId, invoice.CreatedBy, token)) return "The warehouse is outside your permitted scope.";
            var location = await db.WarehouseProductLocations.AsNoTracking().SingleOrDefaultAsync(x => x.WarehouseId == line.WarehouseId &&
                x.ProductId == line.ProductId && x.IsActive && x.IsDefaultIssue, token);
            if (location is null || string.IsNullOrWhiteSpace(location.Shelf)) return "Configure a default issue shelf for the product and warehouse.";
            // Scope has been checked on the invoice and warehouse; load the exact balance for the posting.
            var balance = await db.StockBalances.IgnoreQueryFilters().SingleOrDefaultAsync(x => x.WarehouseId == line.WarehouseId &&
                x.ProductId == line.ProductId, token);
            if (balance is null || balance.AvailableQuantity < line.Quantity) return $"Insufficient available stock for {product.Code}. Replenish stock or reduce the invoice quantity.";
            var effective = invoice.InvoiceDate.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
            void Ledger(decimal quantity, StockLotSerial? unit = null) => db.StockLedgerEntries.Add(new StockLedgerEntry
            {
                ProductId = line.ProductId, WarehouseId = line.WarehouseId.Value, StockLotSerialId = unit?.Id,
                Shelf = location.Shelf, MovementType = "DirectSalesInvoice", SourceType = "SalesInvoice", SourceNumber = invoice.Number,
                Quantity = -quantity, UnitCost = unit?.UnitCost ?? 0, PostedAt = effective,
                IdempotencyKey = $"direct-invoice:{line.Id:N}" + (unit is null ? "" : $":{unit.Id:N}")
            });
            if (product.TrackingType == "Serial")
            {
                var ids = JsonSerializer.Deserialize<Guid[]>(line.SerialUnitIdsJson) ?? [];
                if (ids.Length != line.Quantity || ids.Any(x => !seen.Add(x))) return "Select one distinct available serial unit per invoice quantity.";
                var units = await db.StockLotSerials.IgnoreQueryFilters().Where(x => ids.Contains(x.Id) && x.ProductId == line.ProductId &&
                    x.WarehouseId == line.WarehouseId && x.Shelf == location.Shelf && x.Status == "Available" && x.Quantity == 1).ToListAsync(token);
                if (units.Count != ids.Length) return "One or more selected serial units are no longer available.";
                foreach (var unit in units)
                {
                    if (unit.ExpiryDate.HasValue && unit.ExpiryDate < invoice.InvoiceDate || unit.ConditionId.HasValue &&
                        !await db.DistributionReferences.AnyAsync(x => x.Id == unit.ConditionId && x.IsActive && x.CanSell, token)) return "The selected unit cannot be sold due to its condition or expiry date.";
                    var imeis = await db.StockSerialIdentifiers.AsNoTracking().Where(x => x.StockLotSerialId == unit.Id && x.IdentifierType == "IMEI").ToListAsync(token);
                    unit.Quantity = 0; unit.Status = "Sold"; unit.Version++;
                    db.StockUnitSales.Add(new StockUnitSale { StockLotSerialId = unit.Id, SalesInvoiceLineId = line.Id, Number = unit.Number,
                        Imei1 = imeis.FirstOrDefault(x => x.SlotNo == 1)?.Value, Imei2 = imeis.FirstOrDefault(x => x.SlotNo == 2)?.Value,
                        EngineNumber = unit.EngineNumber, Condition = unit.Condition, Note = unit.Note });
                    db.StockUnitEvents.Add(new StockUnitEvent { StockLotSerialId = unit.Id, ProductId = line.ProductId,
                        BranchId = invoice.BranchId, FromWarehouseId = line.WarehouseId, EventType = "Sale", SourceType = "SalesInvoice",
                        SourceId = invoice.Id, SourceLineId = line.Id, SourceNumber = invoice.Number, BusinessPartnerId = invoice.CustomerId,
                        PreviousCondition = unit.Condition, Condition = unit.Condition, EffectiveAt = effective, CreatedBy = actor });
                    Ledger(1, unit);
                }
            }
            else if (product.TrackingType == "Lot")
            {
                var lot = await db.StockLotSerials.IgnoreQueryFilters().SingleOrDefaultAsync(x => x.Id == line.StockLotSerialId &&
                    x.ProductId == line.ProductId && x.WarehouseId == line.WarehouseId && x.Shelf == location.Shelf &&
                    x.Status == "Available" && x.Quantity >= line.Quantity, token);
                if (lot is null || lot.Quantity < line.Quantity || lot.Status != "Available" ||
                    lot.ExpiryDate.HasValue && lot.ExpiryDate < invoice.InvoiceDate) return "Select an available, unexpired lot with sufficient stock.";
                if (lot.ConditionId.HasValue && !await db.DistributionReferences.AnyAsync(x => x.Id == lot.ConditionId && x.IsActive && x.CanSell, token))
                    return "The selected unit cannot be sold due to its condition or expiry date.";
                lot.Quantity -= line.Quantity; lot.Version++;
                if (lot.Quantity == 0) lot.Status = "Sold";
                Ledger(line.Quantity, lot);
            }
            else Ledger(line.Quantity);
            balance.OnHandQuantity -= line.Quantity; balance.UpdatedAt = DateTime.UtcNow; balance.Version++;
        }
        return null;
    }
}
