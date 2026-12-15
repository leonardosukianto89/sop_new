using Microsoft.EntityFrameworkCore;
using SOPDB.Persistence;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Finance;
using SOPMODEL.Entities.Inventory;
using SOPMODEL.Entities.Sales;
using SOPMODEL.Entities.Purchasing;
using SOPMODEL.Entities.Distribution;
using SOPMODEL.Entities.MasterData;

namespace SOPDB.Finance;

public sealed class OperationalPostingProcessor(ApplicationDbContext db)
{
    public async Task ApplyAsync(CancellationToken token)
    {
        var changed = db.ChangeTracker.Entries().Where(x => x.State is EntityState.Added or EntityState.Modified).ToList();
        if (!changed.Any(x => x.Entity is StockLedgerEntry or SalesInvoice or SupplierInvoice or Payment or TradeReturn or AdvanceApplication or SupplierRefundOffset)) return;
        var mappings = await db.OperationalAccountMappings.AsNoTracking().ToDictionaryAsync(x => x.Role, x => x.FinanceAccountId, token);
        if (mappings.Count == 0)
        {
            if (changed.Any(x => x.State == EntityState.Added && x.Entity is (StockLedgerEntry { SourceType: "WorkOrderMaterial" } or SupplierRefundOffset)) || db.ScopeUserId != Guid.Empty && changed.Any(x =>
                x.Entity is StockLedgerEntry && x.State == EntityState.Added ||
                x.Entity is SalesInvoice { Status: SalesInvoiceStatuses.Approved } ||
                x.Entity is SupplierInvoice { Status: SupplierInvoiceStatuses.Approved } ||
                x.Entity is Payment { Status: PaymentStatuses.Posted }))
                throw new OperationalPostingException("Posting accounts are not configured. Ask an administrator to complete account mappings before posting.");
            return;
        }
        // A serial transfer's receiving leg carries exactly the cost consumed by its
        // issuing leg, even when the stored unit cost is stale or the method is FIFO.
        var unitTransfers = changed.Where(x => x.State == EntityState.Added && x.Entity is StockLedgerEntry m &&
            m.MovementType is "UnitTransferOut" or "UnitTransferIn").Select(x => (StockLedgerEntry)x.Entity).ToList();
        foreach (var group in unitTransfers.GroupBy(x => new { x.SourceType, x.SourceNumber, x.ProductId, x.StockLotSerialId }))
        {
            var outgoing = group.Where(x => x.MovementType == "UnitTransferOut").ToArray();
            var incoming = group.Where(x => x.MovementType == "UnitTransferIn").ToArray();
            if (outgoing.Length != 1 || incoming.Length != 1 || group.Key.SourceType != "StockUnitOperation" ||
                !group.Key.StockLotSerialId.HasValue || outgoing[0].Quantity != -1 || incoming[0].Quantity != 1 || outgoing[0].WarehouseId == incoming[0].WarehouseId)
                throw new OperationalPostingException("Serial transfer requires exactly one matching outgoing and incoming unit movement.");
        }
        var purchaseSwaps = changed.Where(x => x.State == EntityState.Added && x.Entity is StockLedgerEntry m &&
            m.SourceType == "StockUnitSwap" && (m.MovementType == "PurchaseSwapOut" || m.MovementType == "PurchaseSwapIn"))
            .Select(x => (StockLedgerEntry)x.Entity).ToArray();
        foreach (var group in purchaseSwaps.GroupBy(x => new { x.SourceNumber, x.ProductId, x.WarehouseId }))
            if (group.Count() != 2 || group.Count(x => x.MovementType == "PurchaseSwapOut" && x.Quantity == -1) != 1 ||
                group.Count(x => x.MovementType == "PurchaseSwapIn" && x.Quantity == 1) != 1)
                throw new OperationalPostingException("Supplier exchange requires one outgoing unit and one incoming replacement.");
        foreach (var entry in changed.OrderBy(x => x.Entity is StockLedgerEntry m ? m.MovementType is "UnitTransferOut" or "PurchaseSwapOut" ? -1 : m.MovementType is "UnitTransferIn" or "PurchaseSwapIn" ? 1 : 0 : 0))
        {
            if (entry.Entity is SupplierRefundOffset refundOffset && entry.State == EntityState.Added)
                await PostSupplierRefundOffsetAsync(refundOffset, mappings, token);
            if (entry.Entity is AdvanceApplication application && (entry.State == EntityState.Added || entry.Property(nameof(AdvanceApplication.Status)).IsModified))
            {
                var credit = await db.OpenItems.SingleAsync(x => x.Id == application.CreditOpenItemId, token);
                var source = await db.Payments.SingleAsync(x => x.Id == credit.SourceId, token);
                var customer = credit.ItemType == OpenItemTypes.CustomerAdvance;
                var cancel = application.Status == "Cancelled";
                var debit = customer ? "ADVANCE_RECEIVED" : "AP"; var creditRole = customer ? "AR" : "ADVANCE_PAID";
                await JournalAsync("advance-use:" + application.Id.ToString("N") + (cancel ? ":cancel" : ""), application.Id, application.Number, credit.BranchId,
                    cancel ? application.CancellationDate!.Value : application.ApplicationDate, source.ExchangeRateSnapshot, cancel ? application.CancelledBy!.Value : application.CreatedBy,
                    [(debit, cancel ? 0 : application.Amount, cancel ? application.Amount : 0), (creditRole, cancel ? application.Amount : 0, cancel ? 0 : application.Amount)], mappings, token, credit.BusinessPartnerId);
            }
            if (entry.Entity is StockLedgerEntry movement && entry.State == EntityState.Added)
            {
                await new SOPDB.Inventory.InventoryValuationService(db).ApplyAsync(movement, token);
                if (movement.StockLotSerialId.HasValue && movement.Quantity < 0 &&
                    movement.SourceType is "InventoryStockCount" or "InventoryAdjustment" or "SalesOrder" or "SalesGoodsIssue" or "SalesInvoice" or "StockUnitSwap")
                {
                    var countedUnit = db.StockLotSerials.Local.SingleOrDefault(x => x.Id == movement.StockLotSerialId);
                    if (countedUnit is not null) countedUnit.UnitCost = movement.UnitCost;
                }
                if (movement.SourceType == "StockUnitSwap" && movement.MovementType == "PurchaseSwapOut")
                {
                    var incoming = purchaseSwaps.Single(x => x.MovementType == "PurchaseSwapIn" && x.SourceNumber == movement.SourceNumber &&
                        x.ProductId == movement.ProductId && x.WarehouseId == movement.WarehouseId);
                    incoming.UnitCost = movement.UnitCost;
                    var replacement = db.StockLotSerials.Local.Single(x => x.Id == incoming.StockLotSerialId);
                    replacement.UnitCost = movement.UnitCost;
                }
                if (movement.SourceType == "InventoryTransfer" && movement.MovementType == "TransferShip")
                    movement.UnitCost = decimal.Round(movement.UnitCost, 6, MidpointRounding.ToEven);
                if (movement.SourceType == "WorkOrderMaterial")
                {
                    var material = db.WorkOrderLineItems.Local.SingleOrDefault(x => x.MaterialLedgerId == movement.Id)
                        ?? throw new OperationalPostingException("Material issue requires its matching Work Order line.");
                    material.MaterialActualUnitCost = decimal.Round(movement.UnitCost, 6, MidpointRounding.AwayFromZero);
                    material.ActualCost = decimal.Round(-movement.Quantity * movement.UnitCost, 2, MidpointRounding.AwayFromZero);
                }
                if (movement.MovementType == "UnitTransferOut")
                {
                    var receive = unitTransfers.Single(x => x.MovementType == "UnitTransferIn" && x.SourceNumber == movement.SourceNumber &&
                        x.SourceType == movement.SourceType && x.ProductId == movement.ProductId && x.StockLotSerialId == movement.StockLotSerialId);
                    receive.UnitCost = movement.UnitCost;
                    var unit = db.StockLotSerials.Local.SingleOrDefault(x => x.Id == movement.StockLotSerialId);
                    if (unit is not null) unit.UnitCost = movement.UnitCost;
                }
                var warehouse = await db.Warehouses.IgnoreQueryFilters().AsNoTracking().SingleAsync(x => x.Id == movement.WarehouseId, token);
                var value = decimal.Round(decimal.Abs(movement.Quantity) * movement.UnitCost, 2,
                    movement.SourceType == "WorkOrderMaterial" ? MidpointRounding.AwayFromZero : MidpointRounding.ToEven);
                if (movement.SourceType == "InventoryTransfer" && movement.MovementType == "TransferReceive")
                    value = await TransferReceiptValueAsync(movement, token);
                if (value == 0) continue;
                var offset = movement.SourceType is "InventoryStockCount" or "InventoryAdjustment" ? "ADJUSTMENT" :
                    movement.SourceType == "WorkOrderMaterial" ? "SERVICE_MATERIAL" : movement.MovementType.Contains("Transfer", StringComparison.OrdinalIgnoreCase) ? "IN_TRANSIT" :
                    movement.MovementType.Contains("PurchaseReceipt", StringComparison.OrdinalIgnoreCase) || movement.MovementType == "PurchaseReturn" || movement.MovementType.StartsWith("PurchaseSwap", StringComparison.Ordinal) ? "GRNI" :
                    movement.Quantity < 0 || movement.MovementType == "SalesReturn" || movement.MovementType.StartsWith("SalesSwap", StringComparison.Ordinal) ? "COGS" : "ADJUSTMENT";
                await JournalAsync("stock:" + movement.Id.ToString("N"), movement.Id, movement.SourceNumber,
                    warehouse.BranchId, DateOnly.FromDateTime(movement.PostedAt), 1m, db.ScopeUserId,
                    movement.Quantity > 0 ? [("INVENTORY", value, 0m), (offset, 0m, value)] : [(offset, value, 0m), ("INVENTORY", 0m, value)], mappings, token);
            }
            if (entry.Entity is SalesInvoice invoice && invoice.Status == SalesInvoiceStatuses.Approved &&
                (entry.State == EntityState.Added || entry.OriginalValues.GetValue<string>(nameof(SalesInvoice.Status)) != invoice.Status))
            {
                var (taxLines, taxMappings) = InvoiceTaxes(invoice.TaxCalculationSnapshotJson, invoice.TaxAmount, true, mappings);
                await JournalAsync("sales-invoice:" + invoice.Id.ToString("N"), invoice.Id, invoice.Number, invoice.BranchId,
                    invoice.InvoiceDate, invoice.ExchangeRateSnapshot, invoice.ApprovedBy ?? invoice.CreatedBy ?? db.ScopeUserId,
                    new[] { ("AR", invoice.TotalAmount, 0m), ("REVENUE", 0m, invoice.TotalAmount - invoice.TaxAmount) }.Concat(taxLines), taxMappings, token, invoice.CustomerId);
            }
            if (entry.Entity is SupplierInvoice supplier && supplier.Status == SupplierInvoiceStatuses.Approved &&
                (entry.State == EntityState.Added || entry.OriginalValues.GetValue<string>(nameof(SupplierInvoice.Status)) != supplier.Status))
            {
                var (taxLines, taxMappings) = InvoiceTaxes(supplier.TaxCalculationSnapshotJson, supplier.TaxAmount, false, mappings);
                await JournalAsync("supplier-invoice:" + supplier.Id.ToString("N"), supplier.Id, supplier.Number, supplier.BranchId,
                    supplier.InvoiceDate, 1m, supplier.ApprovedBy ?? supplier.CreatedBy ?? db.ScopeUserId,
                    new[] { ("GRNI", supplier.TotalAmount - supplier.TaxAmount, 0m), ("AP", 0m, supplier.TotalAmount) }.Concat(taxLines), taxMappings, token, supplier.SupplierId);
            }
            if (entry.Entity is TradeReturn returned && returned.Status == "Posted" &&
                (entry.State == EntityState.Added || entry.OriginalValues.GetValue<string>(nameof(TradeReturn.Status)) != "Posted"))
            {
                await JournalAsync("return:" + returned.Id.ToString("N"), returned.Id, returned.Number, returned.BranchId,
                    returned.ReturnDate, returned.ExchangeRateSnapshot, returned.PostedBy ?? db.ScopeUserId,
                    returned.Direction == "Sales"
                        ? [("REVENUE", returned.SubtotalAmount, 0m), ("OUTPUT_TAX", returned.TaxAmount, 0m), ("AR", 0m, returned.TotalAmount)]
                        : [("AP", returned.TotalAmount, 0m), ("GRNI", 0m, returned.SubtotalAmount), ("INPUT_TAX", 0m, returned.TaxAmount)], mappings, token, returned.BusinessPartnerId);
            }
            if (entry.Entity is Payment payment && payment.Status == PaymentStatuses.Posted &&
                (entry.State == EntityState.Added || entry.OriginalValues.GetValue<string>(nameof(Payment.Status)) != payment.Status))
            {
                if (payment.Direction == PaymentDirections.Transfer) throw new InvalidOperationException("Transfer kas memerlukan rekening lawan; gunakan jurnal transfer sampai rincian rekening tujuan tersedia.");
                var inbound = payment.IsCashInbound;
                var allocations = await db.PaymentAllocations.AsNoTracking().Where(x => x.PaymentId == payment.Id).ToListAsync(token);
                var settlement = allocations.Sum(x => x.Amount);
                var deductions = allocations.Sum(x => x.DiscountAmount + x.WriteOffAmount);
                var entries = new List<(string, decimal, decimal)>();
                if (payment.Direction == PaymentDirections.Refund)
                {
                    if (settlement != payment.Amount || deductions != 0) throw new InvalidOperationException("Refund harus seluruhnya dialokasikan tanpa diskon/write-off.");
                    entries.Add(("CASH", inbound ? payment.Amount : 0, inbound ? 0 : payment.Amount));
                    var itemIds = allocations.Select(x => x.OpenItemId).ToArray();
                    var items = await db.OpenItems.AsNoTracking().Where(x => itemIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, token);
                    foreach (var allocation in allocations)
                    {
                        var role = items[allocation.OpenItemId].ItemType switch { OpenItemTypes.CustomerAdvance => "ADVANCE_RECEIVED", OpenItemTypes.SupplierAdvance => "ADVANCE_PAID", OpenItemTypes.CreditNote => "AR", OpenItemTypes.DebitNote => "AP", _ => throw new InvalidOperationException("Sumber refund tidak valid.") };
                        entries.Add((role, inbound ? 0 : allocation.Amount, inbound ? allocation.Amount : 0));
                    }
                }
                else if (inbound)
                {
                    entries.Add(("CASH", payment.CashAmount, 0));
                    if (payment.FeeAmount > 0) entries.Add(("ADJUSTMENT", payment.FeeAmount, 0));
                    if (deductions > 0) entries.Add(("ADJUSTMENT", deductions, 0));
                    if (settlement + deductions > 0) entries.Add(("AR", 0, settlement + deductions - payment.WithholdingAmount));
                    if (payment.Amount > settlement) entries.Add(("ADVANCE_RECEIVED", 0, payment.Amount - settlement));
                }
                else
                {
                    if (settlement + deductions > 0) entries.Add(("AP", settlement + deductions - payment.WithholdingAmount, 0));
                    if (payment.Amount > settlement) entries.Add(("ADVANCE_PAID", payment.Amount - settlement, 0));
                    entries.Add(("CASH", 0, payment.CashAmount));
                    if (payment.FeeAmount > 0) entries.Add(("ADJUSTMENT", payment.FeeAmount, 0));
                    if (deductions > 0) entries.Add(("ADJUSTMENT", 0, deductions));
                }
                var paymentMappings = mappings.ToDictionary(x => x.Key, x => x.Value);
                if (payment.CashBankAccountId.HasValue) paymentMappings["CASH"] = payment.CashBankAccountId.Value;
                if (!paymentMappings.TryGetValue("CASH", out var cashAccountId))
                    throw new OperationalPostingException("Mapping akun CASH belum tersedia.");
                var cashAccountError = await CashBankAccountPolicy.ValidateAsync(db, cashAccountId, payment.CurrencyId, token);
                if (cashAccountError is not null) throw new OperationalPostingException(cashAccountError);
                await JournalAsync("payment:" + payment.Id.ToString("N"), payment.Id, payment.Number, payment.BranchId,
                    payment.TransactionDate, payment.ExchangeRateSnapshot, payment.UpdatedBy ?? db.ScopeUserId, entries, paymentMappings, token, payment.BusinessPartnerId);
                var withholdings = await db.PaymentWithholdings.Where(x => x.PaymentId == payment.Id && x.ArchiveKey == Guid.Empty).ToArrayAsync(token);
                if (withholdings.Sum(x => x.Amount) != payment.WithholdingAmount || allocations.Sum(x => x.WithholdingAmount) != payment.WithholdingAmount)
                    throw new OperationalPostingException("Payment withholding details and allocation totals must reconcile before posting.");
                foreach (var record in withholdings)
                {
                    if (record.Status != PaymentWithholdingStatuses.Posted || record.PostingJournalEntryId.HasValue)
                        throw new OperationalPostingException("Withholding must be posted once with its parent payment.");
                    var key = "payment-withholding:" + record.Id.ToString("N");
                    if (await db.JournalEntries.IgnoreQueryFilters().AnyAsync(x => x.IdempotencyKey == key, token))
                        throw new OperationalPostingException("Existing withholding posting requires reconciliation before retry.");
                    var taxMappings = paymentMappings.ToDictionary(x => x.Key, x => x.Value);
                    taxMappings["WITHHOLDING"] = record.FinanceAccountId;
                    await JournalAsync(key, record.Id, record.Number, payment.BranchId, record.TaxDate, record.ExchangeRateSnapshot,
                        payment.PostedBy ?? db.ScopeUserId, inbound ? [("WITHHOLDING", record.Amount, 0m), ("AR", 0m, record.Amount)] :
                            [("AP", record.Amount, 0m), ("WITHHOLDING", 0m, record.Amount)], taxMappings, token, payment.BusinessPartnerId);
                    record.PostingJournalEntryId = db.JournalEntries.Local.Single(x => x.IdempotencyKey == key).Id;
                }
            }
        }
    }

    private async Task PostSupplierRefundOffsetAsync(
        SupplierRefundOffset offset, IReadOnlyDictionary<string, Guid> mappings, CancellationToken token)
    {
        const string role = "SUPPLIER_REFUND";
        var accountId = await (
            from account in db.FinanceAccounts.AsNoTracking()
            join type in db.FinanceAccountTypes.AsNoTracking() on account.AccountTypeId equals type.Id
            where account.SystemAccountKey == role && account.IsPostable && !account.IsControlAccount &&
                !account.IsDeleted && account.Status == FinanceAccountStatuses.Active &&
                type.SystemType == FinanceAccountSystemTypes.Revenue
            select (Guid?)account.Id).SingleOrDefaultAsync(token);
        if (!accountId.HasValue || mappings.Any(x => x.Value == accountId.Value && x.Key is "AP" or "COGS" or "INVENTORY" or "REVENUE"))
            throw new OperationalPostingException("Konfigurasikan akun pendapatan refund supplier dengan System Account Key SUPPLIER_REFUND.");

        var refund = await db.SupplierRefunds.AsNoTracking().SingleAsync(x => x.Id == offset.SupplierRefundId, token);
        var target = db.OpenItems.Local.SingleOrDefault(x => x.Id == offset.TargetOpenItemId)
            ?? throw new OperationalPostingException("The refund offset requires its invoice settlement.");
        var financeLocked = await (
            from period in db.FiscalPeriods.AsNoTracking()
            join module in db.FiscalPeriodModuleLocks.AsNoTracking() on period.Id equals module.FiscalPeriodId
            where period.StartDate <= offset.OffsetDate && period.EndDate >= offset.OffsetDate &&
                module.Module == FiscalModules.Finance && module.Status != FiscalPeriodStatuses.Open
            select module.Id).AnyAsync(token);
        if (financeLocked)
            throw new OperationalPostingException("Finance posting period is closed.");
        var accounts = mappings.ToDictionary(x => x.Key, x => x.Value);
        accounts[role] = accountId.Value;
        await JournalAsync("supplier-refund-offset:" + offset.Id.ToString("N"), offset.Id, refund.Number,
            target.BranchId, offset.OffsetDate, 1m, offset.CreatedBy,
            [("AP", offset.Amount, 0), (role, 0, offset.Amount)], accounts, token, target.BusinessPartnerId);
    }

    private async Task<decimal> TransferReceiptValueAsync(StockLedgerEntry movement, CancellationToken token)
    {
        var source = await db.InventoryTransfers.AsNoTracking().SingleOrDefaultAsync(x => x.Number == movement.SourceNumber, token);
        if (source is null || source.DestinationWarehouseId != movement.WarehouseId || movement.Quantity <= 0)
            throw new OperationalPostingException("Transfer receipt requires its original shipment.");
        var shipments = await db.StockLedgerEntries.AsNoTracking().Where(x => x.SourceType == "InventoryTransfer" &&
            x.SourceNumber == source.Number && x.MovementType == "TransferShip" && x.Status == "Posted" &&
            x.WarehouseId == source.SourceWarehouseId && x.ProductId == movement.ProductId).ToListAsync(token);
        var prior = await db.StockLedgerEntries.AsNoTracking().Where(x => x.SourceType == "InventoryTransfer" &&
            x.SourceNumber == source.Number && x.MovementType == "TransferReceive" && x.Status == "Posted" &&
            x.WarehouseId == movement.WarehouseId && x.ProductId == movement.ProductId).ToListAsync(token);
        if (shipments.Count != 1 || shipments[0].Quantity >= 0 || shipments[0].UnitCost != movement.UnitCost ||
            prior.Any(x => x.Quantity <= 0 || x.UnitCost != movement.UnitCost) || prior.Sum(x => x.Quantity) + movement.Quantity > -shipments[0].Quantity)
            throw new OperationalPostingException("Transfer receipt quantities or costs do not reconcile with shipment evidence.");
        // Round the cumulative amount, then subtract the amount already posted.
        // Three partial receipts of 0.335 must clear 1.00, not post 0.34 each.
        var priorQuantity = prior.Sum(x => x.Quantity);
        return decimal.Round((priorQuantity + movement.Quantity) * movement.UnitCost, 2, MidpointRounding.ToEven) -
            decimal.Round(priorQuantity * movement.UnitCost, 2, MidpointRounding.ToEven);
    }

    private static (IEnumerable<(string Role, decimal Debit, decimal Credit)> Lines, IReadOnlyDictionary<string, Guid> Mappings) InvoiceTaxes(
        string? json, decimal amount, bool sales, IReadOnlyDictionary<string, Guid> mappings)
    {
        var snapshot = InvoiceTaxSnapshotService.Read(json);
        if (snapshot is null) return (new[] { (sales ? "OUTPUT_TAX" : "INPUT_TAX", sales ? 0m : amount, sales ? amount : 0m) }, mappings);
        if (snapshot.TaxAmount != amount || snapshot.Components.Any(x => x.Rule.Withholding)) throw new InvalidOperationException("Invoice tax snapshot does not reconcile.");
        var accounts = mappings.ToDictionary(x => x.Key, x => x.Value);
        var lines = new List<(string, decimal, decimal)>();
        foreach (var component in snapshot.Components)
        {
            var account = sales ? component.Rule.OutputAccountId : component.Rule.InputAccountId;
            var role = sales ? "OUTPUT_TAX" : "INPUT_TAX";
            if (account.HasValue) { role = "TAX:" + account.Value.ToString("N"); accounts[role] = account.Value; }
            lines.Add((role, sales ? 0 : component.Amount, sales ? component.Amount : 0));
        }
        return (lines, accounts);
    }

    private async Task JournalAsync(string key, Guid sourceId, string sourceNumber, Guid branchId, DateOnly date, decimal rate, Guid actor,
        IEnumerable<(string Role, decimal Debit, decimal Credit)> lines, IReadOnlyDictionary<string, Guid> mappings, CancellationToken token, Guid? partner = null)
    {
        if (db.JournalEntries.Local.Any(x => x.IdempotencyKey == key) || await db.JournalEntries.IgnoreQueryFilters().AnyAsync(x => x.IdempotencyKey == key, token)) return;
        var entries = lines.Where(x => x.Debit != 0 || x.Credit != 0).ToList();
        if (entries.Sum(x => x.Debit) != entries.Sum(x => x.Credit)) throw new InvalidOperationException("Operational journal must balance.");
        var period = await db.FiscalPeriods.AsNoTracking().SingleOrDefaultAsync(x => x.StartDate <= date && x.EndDate >= date, token)
            ?? throw new OperationalPostingException("No fiscal period covers this posting date.");
        if (period.Status != FiscalPeriodStatuses.Open) throw new OperationalPostingException("Posting period is closed. Reopen it through the approved fiscal workflow.");
        var journal = new JournalEntry
        {
            Number = "AUTO-" + Guid.NewGuid().ToString("N")[..16].ToUpperInvariant(), BranchId = branchId, FiscalPeriodId = period.Id,
            DocumentDate = date, PostingDate = date, SourceType = JournalEntrySources.Operational, SourceId = sourceId,
            SourceNumber = sourceNumber, Description = "Operational posting " + sourceNumber, IdempotencyKey = key,
            TotalDebit = entries.Sum(x => x.Debit * rate), TotalCredit = entries.Sum(x => x.Credit * rate), Status = JournalEntryStatuses.Posted,
            CreatedBy = actor, UpdatedBy = actor, ApprovedAt = DateTime.UtcNow, ApprovedBy = actor, PostedAt = DateTime.UtcNow, PostedBy = actor
        };
        db.JournalEntries.Add(journal);
        var lineNo = 0;
        foreach (var line in entries)
        {
            if (!mappings.TryGetValue(line.Role, out var accountId)) throw new OperationalPostingException("Missing posting account mapping: " + line.Role);
            var account = await db.FinanceAccounts.SingleOrDefaultAsync(x => x.Id == accountId && x.IsPostable && !x.IsDeleted && x.Status == "Active", token)
                ?? throw new OperationalPostingException("Posting account is not active and postable: " + line.Role);
            if (line.Role == "SERVICE_MATERIAL" && !await db.FinanceAccountTypes.AnyAsync(x => x.Id == account.AccountTypeId && x.SystemType == "Expense", token))
                throw new OperationalPostingException("The SERVICE_MATERIAL mapping must use an expense account.");
            account.HasPostedActivity = true;
            account.FirstPostedAt ??= DateTime.UtcNow;
            db.JournalEntryLines.Add(new JournalEntryLine
            {
                JournalEntryId = journal.Id, FinanceAccountId = accountId, LineNumber = ++lineNo, BusinessPartnerId = partner,
                DebitAmount = line.Debit * rate, CreditAmount = line.Credit * rate, BaseDebitAmount = line.Debit * rate,
                BaseCreditAmount = line.Credit * rate, ExchangeRateSnapshot = 1m, CreatedBy = actor, Description = line.Role
            });
        }
        db.AuditLogs.Add(new AuditLog { ActorUserId = actor == Guid.Empty ? null : actor, ActorName = "Posting engine", Action = "POST",
            Resource = "GENERAL_JOURNAL", EntityId = journal.Id.ToString(), Summary = "Posted " + journal.Number + " from " + sourceNumber });
    }
}
