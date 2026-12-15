using System.Data;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Integration;
using SOPAPPLICATION.Inventory;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Integration;

namespace SOPDB.Inventory;

// Administrator preparation only; every draft, shipment and receipt uses the
// ordinary domain service. Visitors continue the real documents with their role.
public sealed class InventoryTransferDemoService(ApplicationDbContext db, IPermissionChecker permissions,
    IInventoryPostingService posting, AuditService audit)
{
    private const string RequestPath = "/inventory/demo/transfer-batch";
    // The demo runs as one application process. Keep administrator preparation
    // outside competing serializable snapshots; database constraints/retries
    // still protect the persistent result if a separate maintenance tool runs.
    private static readonly SemaphoreSlim PreparationGate = new(1, 1);
    private static readonly string[] Scenarios = ["Ready to ship", "In transit", "Partial receipt", "Completed transfer"];
    private sealed record PreparedBatch(Guid ProductId, Guid SourceWarehouseId, Guid DestinationWarehouseId, Guid[] Transfers);

    public async Task<bool> CanPrepareAsync(ClaimsPrincipal user, CancellationToken token = default) =>
        !user.HasClaim(x => x.Type == IntegrationClaimTypes.ApiClientId) &&
        Guid.TryParse(user.FindFirstValue(ClaimTypes.NameIdentifier), out var actor) &&
        await db.Users.AnyAsync(x => x.Id == actor && x.IsBuiltinAdmin && !x.IsDeleted && x.Status == UserStatuses.Active, token) &&
        await db.SystemSettings.AnyAsync(x => x.SettingKey == "setup.mode" && x.Value == "Demo", token);

    public async Task<IReadOnlyList<TransferDemoSource>> SourcesAsync(ClaimsPrincipal user, CancellationToken token = default)
    {
        if (!await CanPrepareAsync(user, token) || !await permissions.HasPermissionAsync(user, "INVENTORY", "CREATE")) return [];
        using var scope = new RecordCommandScope(db, "INVENTORY", "CREATE");
        return await (from balance in db.StockBalances.AsNoTracking() join product in db.Products.AsNoTracking() on balance.ProductId equals product.Id
            join warehouse in db.Warehouses.AsNoTracking() on balance.WarehouseId equals warehouse.Id
            where product.IsActive && product.IsInventoryItem && product.TrackingType == "None" && product.ValuationMethod != "SpecificIdentification" &&
                warehouse.IsActive && balance.OnHandQuantity - balance.ReservedQuantity - balance.QuarantineQuantity - balance.BlockedQuantity >= 9 &&
                db.InventoryCostLayers.Where(x => x.ProductId == product.Id && x.WarehouseId == warehouse.Id).Sum(x => (decimal?)x.RemainingQuantity) >= 9
            orderby product.Code, warehouse.Code
            select new TransferDemoSource(balance.Id, balance.Version, product.Id, product.Code, warehouse.Id, warehouse.Code, warehouse.BranchId,
                balance.OnHandQuantity - balance.ReservedQuantity - balance.QuarantineQuantity - balance.BlockedQuantity)).Take(100).ToListAsync(token);
    }

    public async Task<IReadOnlyList<TransferDemoWarehouse>> DestinationsAsync(ClaimsPrincipal user, TransferDemoSource source, CancellationToken token = default)
    {
        if (!await CanPrepareAsync(user, token) || !await permissions.HasPermissionAsync(user, "INVENTORY", "CREATE")) return [];
        using var scope = new RecordCommandScope(db, "INVENTORY", "CREATE");
        return await db.Warehouses.AsNoTracking().Where(x => x.IsActive && x.BranchId == source.BranchId && x.Id != source.WarehouseId)
            .OrderBy(x => x.Code).Select(x => new TransferDemoWarehouse(x.Id, x.Version, x.Code, x.Name)).Take(100).ToListAsync(token);
    }

    public async Task<IReadOnlyList<TransferDemoExample>> ExamplesAsync(ClaimsPrincipal user, CancellationToken token = default)
    {
        if (!await permissions.HasPermissionAsync(user, "INVENTORY", "VIEW") || !await ReadFieldsAsync(user, token)) return [];
        using var scope = new RecordCommandScope(db, "INVENTORY", "VIEW");
        var batches = await db.IdempotencyKeys.AsNoTracking().Where(x => x.RequestPath == RequestPath && x.Status == "Completed")
            .OrderBy(x => x.CreatedAt).Take(30).Select(x => x.ResponseBodyJson).ToListAsync(token);
        var references = batches.Select(x => JsonSerializer.Deserialize<PreparedBatch>(x!)).Where(x => x is not null)
            .SelectMany(x => x!.Transfers.Select((id, index) => new { Id = id, Scenario = Scenarios[index] })).ToArray();
        var ids = references.Select(x => x.Id).Distinct().ToArray();
        var records = await (from transfer in db.InventoryTransfers.AsNoTracking() join source in db.Warehouses.AsNoTracking() on transfer.SourceWarehouseId equals source.Id
            join destination in db.Warehouses.AsNoTracking() on transfer.DestinationWarehouseId equals destination.Id
            where ids.Contains(transfer.Id) orderby transfer.CreatedAt
            select new { transfer.Id, transfer.Number, transfer.Status, transfer.SourceWarehouseId, transfer.DestinationWarehouseId,
                SourceBranch = source.BranchId, DestinationBranch = destination.BranchId, Source = source.Code, Destination = destination.Code,
                Shipped = db.InventoryTransferLines.Where(x => x.InventoryTransferId == transfer.Id).Sum(x => x.ShippedQuantity),
                Received = db.InventoryTransferLines.Where(x => x.InventoryTransferId == transfer.Id).Sum(x => x.ReceivedQuantity) }).ToListAsync(token);
        var allowed = new HashSet<Guid>();
        foreach (var warehouse in records.SelectMany(x => new[] { (Id: x.SourceWarehouseId, Branch: x.SourceBranch), (Id: x.DestinationWarehouseId, Branch: x.DestinationBranch) }).Distinct())
            if (await InventoryWarehouseScope.AllowsAsync(db, user, "VIEW", warehouse.Branch, warehouse.Id, token)) allowed.Add(warehouse.Id);
        var canReadCodes = await permissions.HasPermissionAsync(user, "WAREHOUSE", "VIEW");
        var warehousePolicy = await new FieldAccessService(db).GetPolicyAsync(user, "WAREHOUSE", cancellationToken: token);
        var builtinFallback = await CanPrepareAsync(user, token) && !await db.FieldDefinitions.AnyAsync(x => x.Resource == "WAREHOUSE", token);
        string Code(string value) => builtinFallback ? value : canReadCodes ? warehousePolicy.ProtectTable("code", value) ?? "Restricted warehouse" : "Restricted warehouse";
        return records.Where(x => allowed.Contains(x.SourceWarehouseId) && allowed.Contains(x.DestinationWarehouseId)).Select(x => new TransferDemoExample(x.Id, x.Number, x.Status, references.First(r => r.Id == x.Id).Scenario,
            x.Shipped, x.Received, Code(x.Source), Code(x.Destination))).ToArray();
    }

    public async Task<InventoryPostingResult> PrepareAsync(PrepareTransferDemoCommand command, ClaimsPrincipal user, CancellationToken token = default)
    {
        if (!await CanPrepareAsync(user, token) || !await permissions.HasPermissionAsync(user, "INVENTORY", "CREATE") ||
            !await permissions.HasPermissionAsync(user, "INVENTORY", "POST")) return InventoryPostingResult.Failure("Demo preparation requires an active built-in administrator and Inventory Create/Post access.");
        await PreparationGate.WaitAsync(token);
        try { return await PrepareBatchAsync(command, user, token); }
        finally { PreparationGate.Release(); }
    }

    private async Task<InventoryPostingResult> PrepareBatchAsync(PrepareTransferDemoCommand command, ClaimsPrincipal user, CancellationToken token)
    {
        for (var attempt = 0; ; attempt++)
        {
            await using var transaction = db.Database.IsRelational() && db.Database.CurrentTransaction is null
                ? await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, token) : null;
            try
            {
                using var scope = new RecordCommandScope(db, "INVENTORY", "CREATE");
                var balance = await db.StockBalances.SingleOrDefaultAsync(x => x.Id == command.SourceBalanceId, token);
                var source = balance is null ? null : await db.Warehouses.AsNoTracking().SingleOrDefaultAsync(x => x.Id == balance.WarehouseId && x.IsActive, token);
                var destination = await db.Warehouses.AsNoTracking().SingleOrDefaultAsync(x => x.Id == command.DestinationWarehouseId && x.IsActive, token);
                if (balance is null || source is null || destination is null || source.Id == destination.Id || source.BranchId != destination.BranchId)
                    throw new InvalidOperationException("Choose active, different warehouses in the same branch. Create a receiving warehouse through Master Data if needed.");
                foreach (var warehouse in new[] { source, destination })
                    if (!await RecordScopeGuard.AllowsAsync(db, user, "INVENTORY", "POST", warehouse.BranchId, warehouse.Id, token: token))
                        throw new InvalidOperationException("Warehouse is outside the administrator's current company/branch workspace.");
                var key = $"transfer-demo:{balance.Id:N}:{destination.Id:N}";
                var prior = await db.IdempotencyKeys.AsNoTracking().SingleOrDefaultAsync(x => x.RequestPath == RequestPath && x.Key == key && x.Status == "Completed", token);
                if (prior is not null)
                {
                    var saved = JsonSerializer.Deserialize<PreparedBatch>(prior.ResponseBodyJson!)!;
                    var first = await db.InventoryTransfers.SingleAsync(x => x.Id == saved.Transfers[0], token);
                    if (transaction is not null) await transaction.CommitAsync(token);
                    return InventoryPostingResult.Success(first.Id, first.Number, first.Version);
                }
                if (balance.Version != command.SourceVersion || destination.Version != command.DestinationVersion)
                    throw new InvalidOperationException("VERSION_CONFLICT: Stock or warehouse changed. Reload before preparing examples.");
                var product = await db.Products.AsNoTracking().SingleOrDefaultAsync(x => x.Id == balance.ProductId && x.IsActive && x.IsInventoryItem && x.TrackingType == "None" && x.ValuationMethod != "SpecificIdentification", token);
                if (product is null || balance.AvailableQuantity < 9) throw new InvalidOperationException("The demo requires at least nine available units of a non-tracked inventory product.");
                var today = await BusinessDateClock.CompanyTodayAsync(db, token);var ids = new List<Guid>();
                for (var index = 0; index < Scenarios.Length; index++)
                {
                    var request = StableGuid(key + ":" + index);
                    var created = await posting.CreateDraftAsync(new("transfer", source.Id, destination.Id, null, today,
                        "Guided demo: " + Scenarios[index] + ". Prepared through normal inventory commands.", "Cycle", "Snapshot", false,
                        [new(product.Id, 3, 0)], request), user, token);Require(created);ids.Add(created.Id!.Value);
                    if (index == 0) continue;
                    var shipped = await posting.ShipTransferAsync(created.Id.Value, created.Version!.Value, user, token);Require(shipped);
                    if (index is 2 or 3)
                    {
                        var line = await db.InventoryTransferLines.SingleAsync(x => x.InventoryTransferId == created.Id.Value, token);
                        Require(await posting.ReceiveTransferAsync(new(created.Id.Value, shipped.Version!.Value,
                            [new(line.Id, index == 2 ? 1 : 3)], StableGuid(key + ":receive:" + index)), user, token));
                    }
                }
                var savedBatch = new PreparedBatch(product.Id, source.Id, destination.Id, ids.ToArray());var now = DateTime.UtcNow;
                db.IdempotencyKeys.Add(new() { OwnerType = IntegrationOwnerTypes.User, OwnerId = user.FindFirstValue(ClaimTypes.NameIdentifier)!, Key = key,
                    Method = "POST", RequestPath = RequestPath, RequestHash = key, Resource = "INVENTORY", EntityId = ids[0].ToString(), Status = "Completed",
                    ResponseStatusCode = 200, ResponseBodyJson = JsonSerializer.Serialize(savedBatch), CreatedAt = now, LastSeenAt = now, CompletedAt = now, ExpiresAt = now.AddYears(10) });
                await audit.WriteAsync(user, "PREPARE_DEMO_TRANSFERS", "INVENTORY", ids[0].ToString(), "Prepared four real transfer scenarios; existing documents and permissions were preserved.",
                    after: savedBatch, cancellationToken: token);
                var firstRecord = await db.InventoryTransfers.SingleAsync(x => x.Id == ids[0], token);
                if (transaction is not null) await transaction.CommitAsync(token);
                return InventoryPostingResult.Success(firstRecord.Id, firstRecord.Number, firstRecord.Version);
            }
            catch (Exception error) when (transaction is not null && (DatabaseFailure.IsRetryable(error) || DatabaseFailure.IsUniqueViolation(error)) && attempt < 2)
            { await transaction.RollbackAsync(CancellationToken.None);db.ChangeTracker.Clear();await Task.Delay(40 * (attempt + 1), token); }
            catch (InvalidOperationException error)
            { if (transaction is not null) await transaction.RollbackAsync(CancellationToken.None);db.ChangeTracker.Clear();return InventoryPostingResult.Failure(error.Message); }
        }
    }

    private async Task<bool> ReadFieldsAsync(ClaimsPrincipal user, CancellationToken token)
    {
        if (!await db.FieldDefinitions.AnyAsync(x => x.Resource == "INVENTORY", token)) return await CanPrepareAsync(user, token);
        var policy = await new FieldAccessService(db).GetPolicyAsync(user, "INVENTORY", cancellationToken: token);
        return new[] { "warehouseId", "quantity" }.All(key => policy.Rules.TryGetValue(key, out var rule) && rule.FormVisible && (!rule.IsSensitive || rule.CanViewUnmasked));
    }
    private static Guid StableGuid(string value) => new(SHA256.HashData(Encoding.UTF8.GetBytes(value))[..16]);
    private static void Require(InventoryPostingResult result)
    { if (!result.Succeeded) throw new InvalidOperationException(string.Join("; ", result.Errors ?? [])); }
}
