using System.Data;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using SOPDB.Inventory;
using SOPDB.Persistence;
using SOPDB.Services;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Distribution;
using SOPMODEL.Entities.Finance;
using SOPMODEL.Entities.Integration;
using SOPMODEL.Entities.Inventory;
using SOPMODEL.Entities.MasterData;
using SOPMODEL.Entities.Core;

namespace SOPMIGRATOR;

// Explicit administrator import for the legacy demo opening. Never called by
// startup, migrations or ordinary document commands. Existing posted facts stay intact.
public static class DemoInventoryOpeningMaintenance
{
    public sealed record OpeningFact(Guid Id, Guid BalanceId, Guid ProductId, Guid WarehouseId, decimal Quantity, decimal UnitCost);
    public sealed record UnitImport(Guid Id, bool IsNew, long Version, Guid ProductId, Guid WarehouseId, Guid? OriginalWarehouseId,
        string Number, string TrackingType, decimal Quantity, string Status, Guid LayerId, decimal UnitCost, DateTime ReceivedAt, string[] Imeis);
    public sealed record BalanceRepair(Guid Id, long Version, decimal InTransit, decimal Quarantine, decimal Blocked);
    public sealed record OpeningJournal(Guid Id, Guid BranchId, Guid PeriodId, decimal TargetValue, decimal BeforeValue, decimal Difference);
    public sealed record Plan(string Hash, Guid OperationId, Guid CompanyId, Guid CurrencyId, Guid InventoryAccountId, Guid EquityAccountId, DateOnly Date,
        decimal OnHand, decimal CarryingValue, OpeningFact[] OpeningFacts, UnitImport[] Units, BalanceRepair[] Balances, OpeningJournal[] Journals)
    {
        public bool HasChanges => OpeningFacts.Length + Units.Length + Balances.Length + Journals.Length > 0;
    }
    public sealed record Result(bool Changed, string PlanHash, Guid OperationId, int OpeningFacts, int NewUnits, int AllocatedUnits,
        int BalanceRepairs, Guid[] JournalIds, decimal OnHand, decimal CarryingValue);
    private sealed record State(Company Company, Product[] Products, Branch[] Branches, Warehouse[] Warehouses, StockBalance[] Balances,
        StockLotSerial[] Units, StockLedgerEntry[] Ledger, InventoryCostLayer[] Layers, InventoryCostAllocation[] Allocations,
        StockUnitEvent[] Events, StockUnitSale[] Sales, StockSerialIdentifier[] Identifiers, InventoryTransfer[] Transfers,
        InventoryTransferLine[] TransferLines, FinanceAccount Inventory, FinanceAccount Equity, FiscalPeriod[] Periods,
        JournalEntry[] Journals, JournalEntryLine[] JournalLines, FiscalPeriodModuleLock[] ModuleLocks);

    public static async Task<Plan> PreviewAsync(ApplicationDbContext db, Guid actor, Guid company, Guid equity, DateOnly date,
        CancellationToken token = default)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, token);
        await AdministratorAsync(db, actor, token);
        var result = Build(await ReadAsync(db, company, equity, date, token), date);
        await transaction.CommitAsync(token);return result;
    }

    public static async Task<Result> ApplyAsync(ApplicationDbContext db, Guid actor, Guid company, Guid equity, DateOnly date,
        string expectedHash, string reason, bool confirmed, CancellationToken token = default)
    {
        if (!confirmed || string.IsNullOrWhiteSpace(reason) || reason.Trim().Length is < 8 or > 400 || !Regex.IsMatch(expectedHash, "^[A-F0-9]{64}$"))
            throw new InvalidOperationException("A preview hash, an 8–400 character reason and explicit confirmation are required.");
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, token);
        var principal = await AdministratorAsync(db, actor, token);
        var key = "demo-inventory-opening:" + expectedHash;
        var replay = await db.IdempotencyKeys.AsNoTracking().SingleOrDefaultAsync(x => x.OwnerType == IntegrationOwnerTypes.User && x.OwnerId == actor.ToString() && x.Key == key, token);
        if (replay is not null)
        {
            if (replay.RequestHash != RequestHash(company, equity, date, expectedHash)) throw new InvalidOperationException("Opening import parameters differ from the recorded request.");
            var previous = JsonSerializer.Deserialize<Result>(replay.ResponseBodyJson!) ?? throw new InvalidOperationException("Recorded opening result is unavailable.");
            await transaction.CommitAsync(token);return previous with { Changed = false };
        }
        var state = await ReadAsync(db, company, equity, date, token);var plan = Build(state, date);
        if (plan.Hash != expectedHash) throw new InvalidOperationException("VERSION_CONFLICT: Opening preview is stale. Create a fresh preview before applying.");
        if (!plan.HasChanges) { await transaction.CommitAsync(token);return new(false, plan.Hash, plan.OperationId, 0, 0, 0, 0, [], plan.OnHand, plan.CarryingValue); }
        var now = DateTime.UtcNow;
        // These facts describe stock already present in the imported opening.
        // Adding them through operational receipt posting would double value it.
        // The narrow, parameterized insert and its signed audit share this transaction.
        foreach (var fact in plan.OpeningFacts) await InsertOpeningFactAsync(db, plan, fact, now, token);
        foreach (var import in plan.Units)
        {
            StockLotSerial unit;
            if (import.IsNew)
            {
                unit = new() { Id = import.Id, ProductId = import.ProductId, WarehouseId = import.WarehouseId, Number = import.Number,
                    TrackingType = import.TrackingType, Quantity = import.Quantity, Status = import.Status, UnitCost = import.UnitCost,
                    ReceivedAt = import.ReceivedAt, Note = "Synthetic demo opening import; not a supplier receipt or invoice." };
                db.StockLotSerials.Add(unit);
                db.StockSerialIdentifiers.Add(new() { StockLotSerialId = unit.Id, IdentifierType = "Serial", Value = unit.Number, IsPrimary = import.Imeis.Length == 0 });
                for (var i = 0; i < import.Imeis.Length; i++) db.StockSerialIdentifiers.Add(new() { StockLotSerialId = unit.Id, IdentifierType = "IMEI", SlotNo = i + 1, Value = import.Imeis[i], IsPrimary = i == 0 });
            }
            else
            {
                unit = await db.StockLotSerials.IgnoreQueryFilters().SingleAsync(x => x.Id == import.Id, token);
                if (unit.Version != import.Version) throw new InvalidOperationException("Opening unit changed during import.");
                unit.WarehouseId = import.WarehouseId;unit.UnitCost = import.UnitCost;unit.Version++;
            }
            var layer = db.InventoryCostLayers.Local.SingleOrDefault(x => x.Id == import.LayerId)
                ?? await db.InventoryCostLayers.SingleAsync(x => x.Id == import.LayerId, token);
            if (layer.RemainingQuantity < import.Quantity) throw new InvalidOperationException("Opening allocation exceeds its unconsumed layer.");
            layer.ReceivedQuantity -= import.Quantity;layer.RemainingQuantity -= import.Quantity;layer.Version++;
            db.InventoryCostLayers.Add(new() { ProductId = import.ProductId, WarehouseId = import.WarehouseId, StockLotSerialId = unit.Id,
                SourceKey = $"demo-opening-unit:{unit.Id:N}", ReceivedQuantity = import.Quantity, RemainingQuantity = import.Quantity,
                UnitCost = import.UnitCost, ReceivedAt = import.ReceivedAt });
            var warehouse = state.Warehouses.Single(x => x.Id == import.WarehouseId);
            db.StockUnitEvents.Add(new() { StockLotSerialId = unit.Id, ProductId = unit.ProductId, BranchId = warehouse.BranchId,
                FromWarehouseId = import.OriginalWarehouseId, ToWarehouseId = unit.WarehouseId, EventType = "OpeningReconciled",
                SourceType = "DemoOpeningImport", SourceId = plan.OperationId, SourceNumber = "DEMO-OPEN-" + date.ToString("yyyyMMdd"),
                EffectiveAt = plan.Date.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc), CreatedBy = actor, Note = "Opening identity/cost allocation; physical stock is unchanged. " + reason.Trim() });
        }
        foreach (var repair in plan.Balances)
        {
            var balance = await db.StockBalances.IgnoreQueryFilters().SingleAsync(x => x.Id == repair.Id, token);
            if (balance.Version != repair.Version) throw new InvalidOperationException("Opening balance changed during import.");
            balance.InTransitQuantity = repair.InTransit;balance.QuarantineQuantity = repair.Quarantine;balance.BlockedQuantity = repair.Blocked;
            balance.UpdatedAt = now;balance.Version++;
        }
        foreach (var journal in plan.Journals)
        {
            var amount = decimal.Abs(journal.Difference);var debit = journal.Difference > 0;
            var header = new JournalEntry { Id = journal.Id, Number = $"OPEN-{plan.Hash[..12]}-{Array.IndexOf(plan.Journals, journal) + 1:D2}",
                BranchId = journal.BranchId, FiscalPeriodId = journal.PeriodId, CurrencyId = plan.CurrencyId, DocumentDate = date, PostingDate = date,
                SourceType = JournalEntrySources.Opening, SourceId = plan.OperationId, SourceNumber = "DEMO-OPEN-" + date.ToString("yyyyMMdd"),
                ReferenceNumber = plan.Hash, Description = "Administrator demo opening reconciliation: " + reason.Trim(),
                Status = JournalEntryStatuses.Posted, TotalDebit = amount, TotalCredit = amount, IdempotencyKey = "demo-inventory-opening:" + journal.Id.ToString("N"),
                CreatedBy = actor, UpdatedBy = actor, ApprovedAt = now, ApprovedBy = actor, PostedAt = now, PostedBy = actor };
            db.JournalEntries.Add(header);
            foreach (var entry in new[] { (Account: plan.InventoryAccountId, Debit: debit), (Account: plan.EquityAccountId, Debit: !debit) })
                db.JournalEntryLines.Add(new() { JournalEntryId = header.Id, LineNumber = entry.Debit ? 1 : 2, FinanceAccountId = entry.Account,
                    CurrencyId = plan.CurrencyId, DebitAmount = entry.Debit ? amount : 0, CreditAmount = entry.Debit ? 0 : amount,
                    BaseDebitAmount = entry.Debit ? amount : 0, BaseCreditAmount = entry.Debit ? 0 : amount, ExchangeRateSnapshot = 1,
                    Description = "Opening inventory control reconciliation", CreatedBy = actor });
        }
        if (plan.Journals.Length > 0)
            foreach (var accountId in new[] { plan.InventoryAccountId, plan.EquityAccountId })
            {
                var account = await db.FinanceAccounts.SingleAsync(x => x.Id == accountId, token);
                if (!account.HasPostedActivity) { account.HasPostedActivity = true;account.FirstPostedAt = now;account.Version++; }
            }
        var result = new Result(true, plan.Hash, plan.OperationId, plan.OpeningFacts.Length, plan.Units.Count(x => x.IsNew), plan.Units.Length,
            plan.Balances.Length, plan.Journals.Select(x => x.Id).ToArray(), plan.OnHand, plan.CarryingValue);
        db.IdempotencyKeys.Add(new() { OwnerType = IntegrationOwnerTypes.User, OwnerId = actor.ToString(), Key = key, Method = "POST",
            RequestPath = "/maintenance/demo-inventory-opening", RequestHash = RequestHash(company, equity, date, expectedHash), Resource = "INVENTORY",
            EntityId = plan.OperationId.ToString(), Status = IdempotencyKeyStatuses.Completed, ResponseStatusCode = 200, ResponseBodyJson = JsonSerializer.Serialize(result),
            CreatedAt = now, LastSeenAt = now, CompletedAt = now, ExpiresAt = now.AddYears(10) });
        await new AuditService(db).WriteAsync(principal, "POST_DEMO_INVENTORY_OPENING", "INVENTORY", plan.OperationId.ToString(),
            "Explicit administrator opening import; stock quantity and carrying value are preserved. " + reason.Trim(),
            new { plan.Hash, plan.OnHand, plan.CarryingValue }, new { Plan = plan, Result = result }, cancellationToken: token);
        var after = await ReadAsync(db, company, equity, date, token);
        VerifyAfter(plan, after);
        await transaction.CommitAsync(token);return result;
    }

    private static async Task<ClaimsPrincipal> AdministratorAsync(ApplicationDbContext db, Guid actor, CancellationToken token)
    {
        if (!db.Database.IsRelational() || !await db.SystemSettings.AnyAsync(x => x.SettingKey == "setup.mode" && x.Value == "Demo", token))
            throw new InvalidOperationException("An explicitly configured relational demo database is required.");
        var user = await db.Users.AsNoTracking().SingleOrDefaultAsync(x => x.Id == actor && x.IsBuiltinAdmin && !x.IsDeleted && x.Status == "Active", token)
            ?? throw new InvalidOperationException("An active built-in administrator is required.");
        return new(new ClaimsIdentity([new(ClaimTypes.NameIdentifier, user.Id.ToString()), new(ClaimTypes.Name, user.UserName ?? user.FullName)], "DemoOpeningMaintenance"));
    }

    private static async Task<State> ReadAsync(ApplicationDbContext db, Guid companyId, Guid equityId, DateOnly date, CancellationToken token)
    {
        var company = await db.Companies.IgnoreQueryFilters().AsNoTracking().SingleOrDefaultAsync(x => x.Id == companyId && x.IsActive && !x.IsDeleted, token)
            ?? throw new InvalidOperationException("An active demo company is required.");
        if (date == default || date > DateOnly.FromDateTime(DateTime.UtcNow)) throw new InvalidOperationException("Opening date must be a current or historical working date.");
        var branches = await db.Branches.IgnoreQueryFilters().AsNoTracking().Where(x => x.CompanyId == companyId).OrderBy(x => x.Id).ToArrayAsync(token);
        var branchIds = branches.Select(x => x.Id).ToArray();
        var warehouses = await db.Warehouses.IgnoreQueryFilters().AsNoTracking().Where(x => branchIds.Contains(x.BranchId)).OrderBy(x => x.Id).ToArrayAsync(token);
        var warehouseIds = warehouses.Select(x => x.Id).ToArray();
        var balances = await db.StockBalances.IgnoreQueryFilters().AsNoTracking().Where(x => warehouseIds.Contains(x.WarehouseId)).OrderBy(x => x.Id).ToArrayAsync(token);
        var units = await db.StockLotSerials.IgnoreQueryFilters().AsNoTracking().Where(x => warehouseIds.Contains(x.WarehouseId)).OrderBy(x => x.Id).ToArrayAsync(token);
        var unitIds = units.Select(x => x.Id).ToArray();
        var layers = await db.InventoryCostLayers.AsNoTracking().Where(x => warehouseIds.Contains(x.WarehouseId)).OrderBy(x => x.Id).ToArrayAsync(token);
        var layerIds = layers.Select(x => x.Id).ToArray();
        var inventoryId = await db.OperationalAccountMappings.Where(x => x.Role == "INVENTORY").Select(x => x.FinanceAccountId).SingleAsync(token);
        var inventory = await db.FinanceAccounts.AsNoTracking().SingleAsync(x => x.Id == inventoryId && !x.IsDeleted && x.IsPostable && x.Status == "Active", token);
        var equity = await db.FinanceAccounts.AsNoTracking().SingleOrDefaultAsync(x => x.Id == equityId && x.Id != inventoryId && !x.IsDeleted && x.IsPostable && x.Status == "Active" &&
            db.FinanceAccountTypes.Any(t => t.Id == x.AccountTypeId && t.SystemType == "Equity"), token) ?? throw new InvalidOperationException("An active postable equity account is required.");
        if (inventory.CurrencyId.HasValue && inventory.CurrencyId != company.BaseCurrencyId || equity.CurrencyId.HasValue && equity.CurrencyId != company.BaseCurrencyId ||
            !await db.FinanceAccountTypes.AnyAsync(x => x.Id == inventory.AccountTypeId && x.SystemType == "Asset" && x.IsActive, token))
            throw new InvalidOperationException("Opening accounts must be asset/equity accounts in the company base currency.");
        var journals = await db.JournalEntries.IgnoreQueryFilters().AsNoTracking().Where(x => branchIds.Contains(x.BranchId) &&
            (x.Status == "Posted" || x.Status == "Reversed") && x.PostingDate <= date).OrderBy(x => x.Id).ToArrayAsync(token);
        var journalIds = journals.Select(x => x.Id).ToArray();
        return new(company, await db.Products.IgnoreQueryFilters().AsNoTracking().OrderBy(x => x.Id).ToArrayAsync(token), branches, warehouses, balances, units,
            await db.StockLedgerEntries.IgnoreQueryFilters().AsNoTracking().Where(x => warehouseIds.Contains(x.WarehouseId)).OrderBy(x => x.Id).ToArrayAsync(token), layers,
            await db.InventoryCostAllocations.AsNoTracking().Where(x => layerIds.Contains(x.CostLayerId)).OrderBy(x => x.Id).ToArrayAsync(token),
            await db.StockUnitEvents.IgnoreQueryFilters().AsNoTracking().Where(x => unitIds.Contains(x.StockLotSerialId)).OrderBy(x => x.Id).ToArrayAsync(token),
            await db.StockUnitSales.AsNoTracking().Where(x => unitIds.Contains(x.StockLotSerialId)).OrderBy(x => x.Id).ToArrayAsync(token),
            await db.StockSerialIdentifiers.AsNoTracking().Where(x => unitIds.Contains(x.StockLotSerialId)).OrderBy(x => x.Id).ToArrayAsync(token),
            await db.InventoryTransfers.IgnoreQueryFilters().AsNoTracking().Where(x => warehouseIds.Contains(x.SourceWarehouseId) || warehouseIds.Contains(x.DestinationWarehouseId)).OrderBy(x => x.Id).ToArrayAsync(token),
            await db.InventoryTransferLines.IgnoreQueryFilters().AsNoTracking().OrderBy(x => x.Id).ToArrayAsync(token), inventory, equity,
            await db.FiscalPeriods.AsNoTracking().Where(x => x.StartDate <= date && x.EndDate >= date && !x.IsDeleted).OrderBy(x => x.Id).ToArrayAsync(token), journals,
            await db.JournalEntryLines.IgnoreQueryFilters().AsNoTracking().Where(x => journalIds.Contains(x.JournalEntryId) && x.FinanceAccountId == inventoryId).OrderBy(x => x.Id).ToArrayAsync(token),
            await db.FiscalPeriodModuleLocks.AsNoTracking().Where(x => !x.IsDeleted && db.FiscalPeriods.Any(p => p.Id == x.FiscalPeriodId && p.StartDate <= date && p.EndDate >= date)).OrderBy(x => x.Id).ToArrayAsync(token));
    }

    private static Plan Build(State state, DateOnly date)
    {
        if (state.Balances.Length > 1000 || state.Units.Length > 5000 || state.Layers.Length > 5000 ||
            state.Ledger.Any(x => x.Status == "Posted" && DateOnly.FromDateTime(x.PostedAt) > date))
            throw new InvalidOperationException("Opening maintenance is bounded to the demo and cannot backdate its current carrying value.");
        if (state.ModuleLocks.Any(x => x.Module is "Finance" or "Inventory" && x.Status != "Open"))
            throw new InvalidOperationException("Opening import requires open inventory and finance modules.");
        var hash = Hash(new { Date = date, State = state });var operation = Id("operation:" + hash);
        var products = state.Products.ToDictionary(x => x.Id);var warehouses = state.Warehouses.ToDictionary(x => x.Id);
        var balances = state.Balances.ToDictionary(x => (x.ProductId, x.WarehouseId));
        var assignments = state.Units.ToDictionary(x => x.Id, x => x.WarehouseId);
        decimal Assigned(Guid product, Guid warehouse) => state.Units.Where(x => x.ProductId == product && assignments[x.Id] == warehouse).Sum(x => x.Quantity);
        foreach (var unit in state.Units.OrderBy(x => x.Number, StringComparer.Ordinal))
        {
            if (unit.Quantity == 0) continue;
            if (balances.TryGetValue((unit.ProductId, unit.WarehouseId), out var current) && current.OnHandQuantity >= Assigned(unit.ProductId, unit.WarehouseId)) continue;
            RequireUnusedSeed(unit, state);
            var target = state.Balances.Where(x => x.ProductId == unit.ProductId && x.OnHandQuantity - Assigned(unit.ProductId, x.WarehouseId) >= unit.Quantity)
                .OrderByDescending(x => x.OnHandQuantity - Assigned(unit.ProductId, x.WarehouseId)).ThenBy(x => warehouses[x.WarehouseId].Code, StringComparer.Ordinal).FirstOrDefault()
                ?? throw new InvalidOperationException("No existing opening balance can account for legacy unit " + unit.Number);
            assignments[unit.Id] = target.WarehouseId;
        }
        var facts = new List<OpeningFact>();var imports = new List<UnitImport>();var repairs = new List<BalanceRepair>();var journals = new List<OpeningJournal>();var serialSequence = 0;
        foreach (var balance in state.Balances.OrderBy(x => products[x.ProductId].Code, StringComparer.Ordinal).ThenBy(x => warehouses[x.WarehouseId].Code, StringComparer.Ordinal))
        {
            var product = products[balance.ProductId];var physical = Physical(state, balance.ProductId, balance.WarehouseId);
            var layers = state.Layers.Where(x => x.ProductId == product.Id && x.WarehouseId == balance.WarehouseId).ToArray();
            var value = layers.Sum(x => x.RemainingQuantity * x.UnitCost);
            if (!product.IsInventoryItem || balance.OnHandQuantity < 0 || balance.ReservedQuantity != 0 || layers.Sum(x => x.RemainingQuantity) != balance.OnHandQuantity)
                throw new InvalidOperationException("Opening stock/layers must already agree and have no live reservation; reconcile " + product.Code + " first.");
            if (physical.Quantity != balance.OnHandQuantity)
            {
                var delta = balance.OnHandQuantity - physical.Quantity;var cost = delta == 0 ? 0 : (value - physical.Value) / delta;
                if (delta <= 0 || cost < 0 || decimal.Round(cost, 6) != cost) throw new InvalidOperationException("Opening quantity/value needs a separate correction for " + product.Code);
                facts.Add(new(Id("ledger:" + hash + balance.Id), balance.Id, product.Id, balance.WarehouseId, delta, cost));
            }
            else if (decimal.Round(physical.Value - value, 2) != 0) throw new InvalidOperationException("Physical ledger value differs from existing layers; do not hide this with extra stock.");
            var inTransit = BackedTransit(state, balance.ProductId, balance.WarehouseId);
            var quarantine = balance.QuarantineQuantity;var blocked = balance.BlockedQuantity;
            if (product.TrackingType is "Serial" or "Lot")
            {
                var existing = state.Units.Where(x => x.ProductId == product.Id && assignments[x.Id] == balance.WarehouseId).ToArray();
                var missing = balance.OnHandQuantity - existing.Sum(x => x.Quantity);
                if (missing < 0 || product.TrackingType == "Serial" && missing != decimal.Truncate(missing)) throw new InvalidOperationException("Invalid tracked opening quantity.");
                var anonymous = layers.SingleOrDefault(x => x.StockLotSerialId == null && x.RemainingQuantity > 0);
                void Import(StockLotSerial? unit, decimal quantity, string status, int index)
                {
                    if (anonymous is null || anonymous.SourceKey != "opening:" + balance.Id.ToString("N") || anonymous.SourceLedgerId.HasValue ||
                        anonymous.ReceivedQuantity != anonymous.RemainingQuantity || anonymous.UnitCost <= 0 || state.Allocations.Any(x => x.CostLayerId == anonymous.Id))
                        throw new InvalidOperationException("Only an unconsumed anonymous demo opening layer can be allocated.");
                    if (unit is not null) RequireUnusedSeed(unit, state);
                    var number = unit?.Number ?? $"OPEN-{product.Code}-{warehouses[balance.WarehouseId].Code}-{index:D4}";
                    var id = unit?.Id ?? Id("unit:" + hash + number);string[] imeis = [];
                    if (unit is null && product.TrackingType == "Serial") imeis = [Imei(++serialSequence), Imei(++serialSequence)];
                    if (state.Identifiers.Any(x => imeis.Contains(x.Value)) || unit is null && state.Units.Any(x => x.Number == number)) throw new InvalidOperationException("Synthetic opening identity is already used.");
                    imports.Add(new(id, unit is null, unit?.Version ?? 1, product.Id, balance.WarehouseId,
                        unit is not null && unit.WarehouseId != balance.WarehouseId ? unit.WarehouseId : null, number, product.TrackingType, quantity, status, anonymous.Id, anonymous.UnitCost, anonymous.ReceivedAt, imeis));
                }
                foreach (var unit in existing)
                {
                    if (unit.TrackingType != product.TrackingType || unit.TrackingType == "Serial" && unit.Quantity is not 0 and not 1) throw new InvalidOperationException("Invalid legacy unit tracking.");
                    var bound = layers.Where(x => x.StockLotSerialId == unit.Id).Sum(x => x.RemainingQuantity);
                    if (bound == unit.Quantity && assignments[unit.Id] == unit.WarehouseId) continue;
                    if (bound != 0) throw new InvalidOperationException("Partially allocated legacy units need a separate correction.");
                    if (unit.Quantity > 0) Import(unit, unit.Quantity, unit.Status, 0);
                }
                var knownQuarantine = existing.Where(x => x.Status is "Quarantine" or "Service").Sum(x => x.Quantity);
                var knownBlocked = existing.Where(x => x.Status == "Blocked").Sum(x => x.Quantity);
                if (product.TrackingType == "Serial")
                {
                    for (var i = 1; i <= (int)missing; i++) Import(null, 1, "Available", i);
                    quarantine = knownQuarantine;blocked = knownBlocked;
                }
                else
                {
                    var neededQuarantine = quarantine - knownQuarantine;var neededBlocked = blocked - knownBlocked;
                    if (neededQuarantine < 0 || neededBlocked < 0 || neededQuarantine + neededBlocked > missing) throw new InvalidOperationException("Lot compartments need a separate correction.");
                    if (neededQuarantine > 0) Import(null, neededQuarantine, "Quarantine", 1);
                    if (neededBlocked > 0) Import(null, neededBlocked, "Blocked", 2);
                    if (missing - neededQuarantine - neededBlocked > 0) Import(null, missing - neededQuarantine - neededBlocked, "Available", 3);
                }
                if (imports.Where(x => x.ProductId == product.Id && x.WarehouseId == balance.WarehouseId).Sum(x => x.Quantity) != (anonymous?.RemainingQuantity ?? 0))
                    throw new InvalidOperationException("Tracked opening allocation does not exactly cover its existing anonymous layer.");
            }
            if (inTransit != balance.InTransitQuantity || quarantine != balance.QuarantineQuantity || blocked != balance.BlockedQuantity)
                repairs.Add(new(balance.Id, balance.Version, inTransit, quarantine, blocked));
        }
        if (imports.Count > 2000) throw new InvalidOperationException("Opening import exceeds the demo maintenance bound.");
        foreach (var branch in state.Branches)
        {
            var warehouseIds = state.Warehouses.Where(x => x.BranchId == branch.Id).Select(x => x.Id).ToHashSet();
            var target = decimal.Round(state.Layers.Where(x => warehouseIds.Contains(x.WarehouseId)).Sum(x => x.RemainingQuantity * x.UnitCost), 2);
            var journalIds = state.Journals.Where(x => x.BranchId == branch.Id).Select(x => x.Id).ToHashSet();
            var before = state.JournalLines.Where(x => journalIds.Contains(x.JournalEntryId)).Sum(x => x.BaseDebitAmount - x.BaseCreditAmount);
            var difference = target - before;
            if (difference == 0) continue;
            var period = state.Periods.SingleOrDefault() ?? throw new InvalidOperationException("Exactly one active fiscal period must cover the opening date.");
            if (period.Status != "Open") throw new InvalidOperationException("Opening posting period is closed.");
            journals.Add(new(Id("journal:" + hash + branch.Id), branch.Id, period.Id, target, before, difference));
        }
        return new(hash, operation, state.Company.Id, state.Company.BaseCurrencyId, state.Inventory.Id, state.Equity.Id, date,
            state.Balances.Sum(x => x.OnHandQuantity), state.Layers.Sum(x => x.RemainingQuantity * x.UnitCost), facts.ToArray(), imports.ToArray(), repairs.ToArray(), journals.ToArray());
    }

    private static void RequireUnusedSeed(StockLotSerial unit, State state)
    {
        if (!Regex.IsMatch(unit.Number, "^(SN|LOT)-PR[0-9]{4}-[0-9]{3}$") || unit.Quantity <= 0 || unit.PurchaseReceiptLineId.HasValue || unit.SupplierId.HasValue || unit.UnitCost != 0 ||
            !unit.Number.StartsWith((unit.TrackingType == "Serial" ? "SN-" : "LOT-") + state.Products.Single(x => x.Id == unit.ProductId).Code + "-", StringComparison.Ordinal) ||
            unit.Status is not "Available" and not "Quarantine" and not "Blocked" || state.Events.Any(x => x.StockLotSerialId == unit.Id) || state.Sales.Any(x => x.StockLotSerialId == unit.Id) ||
            state.Layers.Any(x => x.StockLotSerialId == unit.Id && x.RemainingQuantity > 0))
            throw new InvalidOperationException("Only unused, unallocated legacy demo opening units can be corrected: " + unit.Number);
    }

    private static (decimal Quantity, decimal Value) Physical(State state, Guid product, Guid warehouse)
    {
        var rows = state.Ledger.Where(x => x.ProductId == product && x.WarehouseId == warehouse && x.Status == "Posted" && !InventoryReconciliationService.NonPhysicalMovements.Contains(x.MovementType)).ToArray();
        return (rows.Sum(x => x.Quantity), rows.Sum(x => x.Quantity * x.UnitCost));
    }
    private static decimal BackedTransit(State state, Guid product, Guid warehouse) => state.Transfers.Where(x => x.DestinationWarehouseId == warehouse && x.Status != "Cancelled")
        .Sum(header => state.TransferLines.Where(line => line.InventoryTransferId == header.Id && line.ProductId == product && line.ShippedQuantity > line.ReceivedQuantity &&
            state.Ledger.Any(m => m.IdempotencyKey == $"inventory-transfer:ship:{header.Id:N}:{line.Id:N}" && m.ProductId == product && m.WarehouseId == header.SourceWarehouseId &&
                m.Status == "Posted" && m.MovementType == "TransferShip" && m.Quantity == -line.ShippedQuantity)).Sum(line => line.ShippedQuantity - line.ReceivedQuantity));

    private static void VerifyAfter(Plan plan, State after)
    {
        if (after.Balances.Sum(x => x.OnHandQuantity) != plan.OnHand || after.Layers.Sum(x => x.RemainingQuantity * x.UnitCost) != plan.CarryingValue)
            throw new InvalidOperationException("Opening import changed physical quantity or total carrying value.");
        foreach (var balance in after.Balances)
        {
            var product = after.Products.Single(x => x.Id == balance.ProductId);
            if (Physical(after, balance.ProductId, balance.WarehouseId).Quantity != balance.OnHandQuantity ||
                after.Layers.Where(x => x.ProductId == balance.ProductId && x.WarehouseId == balance.WarehouseId).Sum(x => x.RemainingQuantity) != balance.OnHandQuantity ||
                BackedTransit(after, balance.ProductId, balance.WarehouseId) != balance.InTransitQuantity) throw new InvalidOperationException("Opening physical, valuation or transit invariant failed.");
            if (product.TrackingType is "Serial" or "Lot" && (after.Units.Where(x => x.ProductId == product.Id && x.WarehouseId == balance.WarehouseId).Sum(x => x.Quantity) != balance.OnHandQuantity ||
                after.Layers.Any(x => x.ProductId == product.Id && x.WarehouseId == balance.WarehouseId && x.RemainingQuantity > 0 && x.StockLotSerialId == null)))
                throw new InvalidOperationException("Opening tracked units or valuation allocation invariant failed.");
        }
        foreach (var journal in plan.Journals)
        {
            var ids = after.Journals.Where(x => x.BranchId == journal.BranchId).Select(x => x.Id).ToHashSet();
            if (after.JournalLines.Where(x => ids.Contains(x.JournalEntryId)).Sum(x => x.BaseDebitAmount - x.BaseCreditAmount) != journal.TargetValue)
                throw new InvalidOperationException("Opening inventory control does not reconcile to carrying value.");
        }
    }

    private static Task<int> InsertOpeningFactAsync(ApplicationDbContext db, Plan plan, OpeningFact fact, DateTime now, CancellationToken token)
    {
        var quote = db.Database.IsNpgsql() ? '"' : '`';
        string Q(string name) => quote + name + quote;
        var names = new[] { "Id", "ProductId", "WarehouseId", "StockLotSerialId", "MovementType", "SourceType", "SourceNumber", "Quantity", "UnitCost", "Status", "PostedAt", "IdempotencyKey" };
        var sql = "INSERT INTO " + Q("StockLedgerEntries") + " (" + string.Join(",", names.Select(Q)) + ") VALUES (" + string.Join(",", Enumerable.Range(0, names.Length).Select(i => "{" + i + "}")) + ")";
        return db.Database.ExecuteSqlInterpolatedAsync(FormattableStringFactory.Create(sql, fact.Id, fact.ProductId, fact.WarehouseId, null!, "OpeningReconciliation", "DemoOpeningImport",
            "DEMO-OPEN-" + plan.Date.ToString("yyyyMMdd"), fact.Quantity, fact.UnitCost, "Posted", plan.Date.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc), $"demo-opening:{plan.Hash[..16]}:{fact.BalanceId:N}"), token);
    }
    private static string Hash(object value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(value))));
    private static string RequestHash(Guid company, Guid equity, DateOnly date, string hash) => Hash(new { company, equity, date, hash });
    private static Guid Id(string text) => new(SHA256.HashData(Encoding.UTF8.GetBytes(text))[..16]);
    private static string Imei(int sequence)
    {
        var digits = "999" + sequence.ToString("D11", CultureInfo.InvariantCulture);var sum = 0;
        for (var i = 0; i < digits.Length; i++) { var value = digits[i] - '0';if (i % 2 == 1) { value *= 2;if (value > 9) value -= 9; }sum += value; }
        return digits + ((10 - sum % 10) % 10).ToString(CultureInfo.InvariantCulture);
    }
}
