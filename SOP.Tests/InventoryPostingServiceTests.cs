using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Inventory;
using SOPDB.Inventory;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Core;
using SOPMODEL.Entities.Inventory;
using SOPMODEL.Entities.MasterData;

namespace SOP.Tests;

public sealed partial class InventoryPostingServiceTests
{
    [Fact]
    public async Task Update_draft_transfer_changes_header_and_rejects_stale_version()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db, allowNegativeStock: false);
        var alternateWarehouse = new Warehouse
        {
            BranchId = seed.Warehouse.BranchId,
            Code = "WHALT",
            Name = "Alternate Warehouse",
            IsActive = true
        };
        db.Warehouses.Add(alternateWarehouse);
        var transfer = SeedTransfer(
            db,
            seed,
            InventoryTransferStatuses.Draft,
            version: 1);
        await db.SaveChangesAsync();
        var service = Service(db);

        var updated = await service.UpdateRecordAsync(
            new UpdateInventoryRecordCommand(
                "transfer",
                transfer.Id,
                1,
                null,
                seed.Warehouse.Id,
                alternateWarehouse.Id,
                null,
                new DateOnly(2026, 8, 10),
                null,
                null,
                null,
                "Updated transfer",
                0,
                0,
                0,
                0,
                1,
                0,
                false,
                false),
            Principal(seed.User));

        Assert.True(updated.Succeeded, string.Join("; ", updated.Errors ?? []));
        Assert.Equal(2, updated.Version);
        Assert.Equal(alternateWarehouse.Id, transfer.DestinationWarehouseId);
        Assert.Equal(new DateOnly(2026, 8, 10), transfer.TransferDate);
        Assert.Equal("Updated transfer", transfer.Note);
        Assert.Equal(1, await db.AuditLogs.CountAsync(x => x.Action == "UPDATE"));

        var stale = await service.UpdateRecordAsync(
            new UpdateInventoryRecordCommand(
                "transfer",
                transfer.Id,
                1,
                null,
                seed.Warehouse.Id,
                seed.DestinationWarehouse.Id,
                null,
                new DateOnly(2026, 8, 11),
                null,
                null,
                null,
                null,
                0,
                0,
                0,
                0,
                1,
                0,
                false,
                false),
            Principal(seed.User));

        Assert.False(stale.Succeeded);
        Assert.Contains(stale.Errors!, x =>
            x.Contains("versi", StringComparison.OrdinalIgnoreCase));
        Assert.Equal(alternateWarehouse.Id, transfer.DestinationWarehouseId);
        Assert.Equal(2, transfer.Version);
    }

    [Fact]
    public async Task Submit_approve_post_adjustment_updates_balance_and_ledger()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db, allowNegativeStock: false);
        var reason = SeedReason(
            db,
            InventoryAdjustmentTypes.Decrease,
            requiresApproval: true);
        var adjustment = SeedAdjustment(
            db,
            seed,
            reason,
            InventoryAdjustmentStatuses.Draft,
            version: 1);
        SeedBalance(db, seed, onHand: 10m);
        SeedAdjustmentLine(
            db,
            adjustment,
            seed.Product,
            systemQuantity: 10m,
            adjustedQuantity: 7m);
        await db.SaveChangesAsync();
        var service = Service(db);

        var submitted = await service.SubmitAdjustmentAsync(
            adjustment.Id,
            1,
            Principal(seed.User));
        Assert.True(submitted.Succeeded, string.Join("; ", submitted.Errors ?? []));
        Assert.Equal(2, submitted.Version);
        Assert.Equal(InventoryAdjustmentStatuses.PendingApproval, adjustment.Status);

        var approved = await service.ApproveAdjustmentAsync(
            adjustment.Id,
            2,
            Principal(seed.User));
        Assert.True(approved.Succeeded, string.Join("; ", approved.Errors ?? []));
        Assert.Equal(3, approved.Version);
        Assert.Equal(InventoryAdjustmentStatuses.Approved, adjustment.Status);

        var posted = await service.PostAdjustmentAsync(
            adjustment.Id,
            3,
            Principal(seed.User));

        Assert.True(posted.Succeeded, string.Join("; ", posted.Errors ?? []));
        Assert.Equal(4, posted.Version);
        Assert.Equal(InventoryAdjustmentStatuses.Posted, adjustment.Status);
        var balance = await db.StockBalances.SingleAsync();
        Assert.Equal(7m, balance.OnHandQuantity);
        Assert.Equal(2, balance.Version);
        var ledger = await db.StockLedgerEntries.SingleAsync();
        Assert.Equal("AdjustmentDecrease", ledger.MovementType);
        Assert.Equal("InventoryAdjustment", ledger.SourceType);
        Assert.Equal("ADJ-POST-001", ledger.SourceNumber);
        Assert.Equal(-3m, ledger.Quantity);
        Assert.Equal(1, await db.AuditLogs.CountAsync(x => x.Action == "SUBMIT"));
        Assert.Equal(1, await db.AuditLogs.CountAsync(x => x.Action == "APPROVE"));
        Assert.Equal(1, await db.AuditLogs.CountAsync(x => x.Action == "POST"));
    }

    [Fact]
    public async Task Post_adjustment_rejects_negative_stock_without_mutating_projection()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db, allowNegativeStock: false);
        var reason = SeedReason(
            db,
            InventoryAdjustmentTypes.Decrease,
            requiresApproval: false);
        var adjustment = SeedAdjustment(
            db,
            seed,
            reason,
            InventoryAdjustmentStatuses.Approved,
            version: 2);
        SeedBalance(db, seed, onHand: 2m);
        SeedAdjustmentLine(
            db,
            adjustment,
            seed.Product,
            systemQuantity: 2m,
            adjustedQuantity: -1m);
        await db.SaveChangesAsync();

        var result = await Service(db).PostAdjustmentAsync(
            adjustment.Id,
            2,
            Principal(seed.User));

        Assert.False(result.Succeeded);
        Assert.Contains(
            result.Errors!,
            x => x.Contains("stock balance negatif", StringComparison.OrdinalIgnoreCase));
        Assert.Equal(InventoryAdjustmentStatuses.Approved, adjustment.Status);
        Assert.Equal(2, adjustment.Version);
        Assert.Equal(2m, await db.StockBalances.Select(x => x.OnHandQuantity).SingleAsync());
        Assert.Equal(0, await db.StockLedgerEntries.CountAsync());
        Assert.Equal(0, await db.AuditLogs.CountAsync());
    }

    [Fact]
    public async Task Submit_adjustment_without_approval_moves_directly_to_approved()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db, allowNegativeStock: true);
        var reason = SeedReason(
            db,
            InventoryAdjustmentTypes.Increase,
            requiresApproval: false);
        var adjustment = SeedAdjustment(
            db,
            seed,
            reason,
            InventoryAdjustmentStatuses.Draft,
            version: 1);
        SeedAdjustmentLine(
            db,
            adjustment,
            seed.Product,
            systemQuantity: 0m,
            adjustedQuantity: 5m);
        await db.SaveChangesAsync();

        var result = await Service(db).SubmitAdjustmentAsync(
            adjustment.Id,
            1,
            Principal(seed.User));

        Assert.True(result.Succeeded, string.Join("; ", result.Errors ?? []));
        Assert.Equal(InventoryAdjustmentStatuses.Approved, adjustment.Status);
        Assert.Equal(2, adjustment.Version);
    }

    [Fact]
    public async Task Ship_receive_transfer_moves_stock_through_in_transit()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db, allowNegativeStock: false);
        SeedBalance(db, seed, onHand: 10m);
        var transfer = SeedTransfer(
            db,
            seed,
            InventoryTransferStatuses.Draft,
            version: 1);
        SeedTransferLine(db, transfer, seed.Product, requestedQuantity: 4m);
        await db.SaveChangesAsync();
        var service = Service(db);

        var shipped = await service.ShipTransferAsync(
            transfer.Id,
            1,
            Principal(seed.User));

        Assert.True(shipped.Succeeded, string.Join("; ", shipped.Errors ?? []));
        Assert.Equal(2, shipped.Version);
        Assert.Equal(InventoryTransferStatuses.InTransit, transfer.Status);
        var source = await db.StockBalances.SingleAsync(
            x => x.WarehouseId == seed.Warehouse.Id);
        var destination = await db.StockBalances.SingleAsync(
            x => x.WarehouseId == seed.DestinationWarehouse.Id);
        Assert.Equal(6m, source.OnHandQuantity);
        Assert.Equal(0m, source.InTransitQuantity);
        Assert.Equal(0m, destination.OnHandQuantity);
        Assert.Equal(4m, destination.InTransitQuantity);
        var line = await db.InventoryTransferLines.SingleAsync();
        Assert.Equal(4m, line.ShippedQuantity);
        Assert.Equal(0m, line.ReceivedQuantity);

        var received = await service.ReceiveTransferAsync(
            transfer.Id,
            2,
            Principal(seed.User));

        Assert.True(received.Succeeded, string.Join("; ", received.Errors ?? []));
        Assert.Equal(3, received.Version);
        Assert.Equal(InventoryTransferStatuses.Received, transfer.Status);
        Assert.Equal(6m, source.OnHandQuantity);
        Assert.Equal(4m, destination.OnHandQuantity);
        Assert.Equal(0m, destination.InTransitQuantity);
        Assert.Equal(4m, line.ReceivedQuantity);
        Assert.Equal(2, await db.StockLedgerEntries.CountAsync());
        Assert.Equal(1, await db.AuditLogs.CountAsync(x => x.Action == "SHIP"));
        Assert.Equal(1, await db.AuditLogs.CountAsync(x => x.Action == "RECEIVE"));
    }

    [Fact]
    public async Task Ship_transfer_rejects_negative_source_stock_without_mutating()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db, allowNegativeStock: false);
        SeedBalance(db, seed, onHand: 2m);
        var transfer = SeedTransfer(
            db,
            seed,
            InventoryTransferStatuses.Draft,
            version: 1);
        SeedTransferLine(db, transfer, seed.Product, requestedQuantity: 5m);
        await db.SaveChangesAsync();

        var result = await Service(db).ShipTransferAsync(
            transfer.Id,
            1,
            Principal(seed.User));

        Assert.False(result.Succeeded);
        Assert.Contains(
            result.Errors!,
            x => x.Contains("source stock balance negatif", StringComparison.OrdinalIgnoreCase));
        Assert.Equal(InventoryTransferStatuses.Draft, transfer.Status);
        Assert.Equal(1, transfer.Version);
        Assert.Equal(2m, await db.StockBalances.Select(x => x.OnHandQuantity).SingleAsync());
        Assert.Equal(0, await db.StockLedgerEntries.CountAsync());
        Assert.Equal(0, await db.AuditLogs.CountAsync());
    }

    [Fact]
    public async Task Receive_transfer_keeps_unreceived_quantity_in_transit_until_the_next_receipt()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db, allowNegativeStock: false);
        SeedBalance(db, seed, onHand: 10m);
        var transfer = SeedTransfer(
            db,
            seed,
            InventoryTransferStatuses.Draft,
            version: 1);
        var line = SeedTransferLine(
            db,
            transfer,
            seed.Product,
            requestedQuantity: 5m);
        await db.SaveChangesAsync();
        var service = Service(db);
        var shipped = await service.ShipTransferAsync(
            transfer.Id,
            1,
            Principal(seed.User));
        Assert.True(shipped.Succeeded, string.Join("; ", shipped.Errors ?? []));
        var received = await service.ReceiveTransferAsync(
            new ReceiveInventoryTransferCommand(transfer.Id, 2, [new(line.Id, 3m)], Guid.NewGuid()),
            Principal(seed.User));

        Assert.True(received.Succeeded, string.Join("; ", received.Errors ?? []));
        var destination = await db.StockBalances.SingleAsync(
            x => x.WarehouseId == seed.DestinationWarehouse.Id);
        Assert.Equal(3m, destination.OnHandQuantity);
        Assert.Equal(2m, destination.InTransitQuantity);
        Assert.Equal(InventoryTransferStatuses.PartiallyReceived, transfer.Status);
        Assert.Equal(5m, line.ShippedQuantity);
        Assert.Equal(3m, line.ReceivedQuantity);
        var ledger = await db.StockLedgerEntries
            .ToDictionaryAsync(x => x.MovementType, x => x.Quantity);
        Assert.Equal(-5m, ledger["TransferShip"]);
        Assert.Equal(3m, ledger["TransferReceive"]);
        var completed = await service.ReceiveTransferAsync(transfer.Id, 3, Principal(seed.User));
        Assert.True(completed.Succeeded, string.Join("; ", completed.Errors ?? []));
        Assert.Equal(InventoryTransferStatuses.Received, transfer.Status);
        Assert.Equal(0m, destination.InTransitQuantity);
        Assert.Equal(5m, destination.OnHandQuantity);
        Assert.Equal(5m, line.ReceivedQuantity);
    }

    [Fact]
    public async Task Post_stock_count_updates_balance_and_ledger()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db, allowNegativeStock: false);
        SeedBalance(db, seed, onHand: 10m);
        var stockCount = SeedStockCount(
            db,
            seed,
            InventoryStockCountStatuses.Draft,
            version: 1);
        SeedStockCountLine(
            db,
            stockCount,
            seed.Product,
            systemQuantity: 10m,
            countedQuantity: 12m);
        await db.SaveChangesAsync();

        var result = await Service(db).PostStockCountAsync(
            stockCount.Id,
            1,
            Principal(seed.User));

        Assert.True(result.Succeeded, string.Join("; ", result.Errors ?? []));
        Assert.Equal(2, result.Version);
        Assert.Equal(InventoryStockCountStatuses.Posted, stockCount.Status);
        var balance = await db.StockBalances.SingleAsync(
            x => x.WarehouseId == seed.Warehouse.Id);
        Assert.Equal(12m, balance.OnHandQuantity);
        var ledger = await db.StockLedgerEntries.SingleAsync();
        Assert.Equal("StockCountIncrease", ledger.MovementType);
        Assert.Equal("InventoryStockCount", ledger.SourceType);
        Assert.Equal("SC-POST-001", ledger.SourceNumber);
        Assert.Equal(2m, ledger.Quantity);
        Assert.Equal(1, await db.AuditLogs.CountAsync(x => x.Action == "POST"));
    }

    [Fact]
    public async Task Recount_stock_count_updates_counted_quantity_and_recount_number()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db, allowNegativeStock: false);
        SeedBalance(db, seed, onHand: 10m);
        var stockCount = SeedStockCount(
            db,
            seed,
            InventoryStockCountStatuses.Draft,
            version: 1);
        var line = SeedStockCountLine(
            db,
            stockCount,
            seed.Product,
            systemQuantity: 10m,
            countedQuantity: 8m);
        await db.SaveChangesAsync();

        var result = await Service(db).RecountStockCountAsync(
            stockCount.Id,
            1,
            [
                new RecountStockCountLineCommand(line.Id, 9m)
            ],
            Principal(seed.User));

        Assert.True(result.Succeeded, string.Join("; ", result.Errors ?? []));
        Assert.Equal(2, result.Version);
        Assert.Equal(2, stockCount.Version);
        Assert.Equal(9m, line.CountedQuantity);
        Assert.Equal(1, line.RecountNo);
        Assert.Equal(10m, await db.StockBalances.Select(x => x.OnHandQuantity).SingleAsync());
        Assert.Equal(0, await db.StockLedgerEntries.CountAsync());
        Assert.Equal(1, await db.AuditLogs.CountAsync(x => x.Action == "RECOUNT"));
    }

    [Fact]
    public async Task Post_stock_count_uses_recounted_quantity()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db, allowNegativeStock: false);
        SeedBalance(db, seed, onHand: 10m);
        var stockCount = SeedStockCount(
            db,
            seed,
            InventoryStockCountStatuses.Draft,
            version: 1);
        var line = SeedStockCountLine(
            db,
            stockCount,
            seed.Product,
            systemQuantity: 10m,
            countedQuantity: 8m);
        await db.SaveChangesAsync();
        var service = Service(db);
        var recounted = await service.RecountStockCountAsync(
            stockCount.Id,
            1,
            [
                new RecountStockCountLineCommand(line.Id, 12m)
            ],
            Principal(seed.User));
        Assert.True(recounted.Succeeded, string.Join("; ", recounted.Errors ?? []));

        var posted = await service.PostStockCountAsync(
            stockCount.Id,
            stockCount.Version,
            Principal(seed.User));

        Assert.True(posted.Succeeded, string.Join("; ", posted.Errors ?? []));
        Assert.Equal(12m, await db.StockBalances.Select(x => x.OnHandQuantity).SingleAsync());
        Assert.Equal(2m, await db.StockLedgerEntries.Select(x => x.Quantity).SingleAsync());
        Assert.Equal(1, line.RecountNo);
    }

    [Fact]
    public async Task Recount_stock_count_rejects_posted_or_negative_without_mutating()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db, allowNegativeStock: false);
        var stockCount = SeedStockCount(
            db,
            seed,
            InventoryStockCountStatuses.Posted,
            version: 3);
        var line = SeedStockCountLine(
            db,
            stockCount,
            seed.Product,
            systemQuantity: 10m,
            countedQuantity: 10m);
        await db.SaveChangesAsync();

        var postedResult = await Service(db).RecountStockCountAsync(
            stockCount.Id,
            3,
            [
                new RecountStockCountLineCommand(line.Id, 11m)
            ],
            Principal(seed.User));
        var draftStockCount = SeedStockCount(
            db,
            seed,
            InventoryStockCountStatuses.Draft,
            version: 1);
        draftStockCount.Number = "SC-POST-002";
        var draftLine = SeedStockCountLine(
            db,
            draftStockCount,
            seed.Product,
            systemQuantity: 10m,
            countedQuantity: 10m);
        await db.SaveChangesAsync();
        var negativeResult = await Service(db).RecountStockCountAsync(
            draftStockCount.Id,
            1,
            [
                new RecountStockCountLineCommand(draftLine.Id, -1m)
            ],
            Principal(seed.User));

        Assert.False(postedResult.Succeeded);
        Assert.Contains("Draft", string.Join("; ", postedResult.Errors ?? []));
        Assert.False(negativeResult.Succeeded);
        Assert.Contains("negatif", string.Join("; ", negativeResult.Errors ?? []));
        Assert.Equal(10m, line.CountedQuantity);
        Assert.Equal(0, line.RecountNo);
        Assert.Equal(10m, draftLine.CountedQuantity);
        Assert.Equal(0, draftLine.RecountNo);
    }

    [Fact]
    public async Task Post_stock_count_rejects_changed_system_quantity_without_mutating()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db, allowNegativeStock: false);
        SeedBalance(db, seed, onHand: 10m);
        var stockCount = SeedStockCount(
            db,
            seed,
            InventoryStockCountStatuses.Draft,
            version: 1);
        SeedStockCountLine(
            db,
            stockCount,
            seed.Product,
            systemQuantity: 8m,
            countedQuantity: 9m);
        await db.SaveChangesAsync();

        var result = await Service(db).PostStockCountAsync(
            stockCount.Id,
            1,
            Principal(seed.User));

        Assert.False(result.Succeeded);
        Assert.Contains(
            result.Errors!,
            x => x.Contains("system quantity stock balance sudah berubah", StringComparison.OrdinalIgnoreCase));
        Assert.Equal(InventoryStockCountStatuses.Draft, stockCount.Status);
        Assert.Equal(1, stockCount.Version);
        Assert.Equal(10m, await db.StockBalances.Select(x => x.OnHandQuantity).SingleAsync());
        Assert.Equal(0, await db.StockLedgerEntries.CountAsync());
        Assert.Equal(0, await db.AuditLogs.CountAsync());
    }

    private static InventoryPostingService Service(ApplicationDbContext db) =>
        new(
            db,
            new AllowAllPermissionChecker(),
            new AuditService(db));

    private static ApplicationDbContext CreateDatabase()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;
        return new ApplicationDbContext(options);
    }

    private static async Task<SeedState> SeedAsync(
        ApplicationDbContext db,
        bool allowNegativeStock)
    {
        var user = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            UserName = "inventory-posting",
            NormalizedUserName = "INVENTORY-POSTING",
            Email = "inventory-posting@example.test",
            NormalizedEmail = "INVENTORY-POSTING@EXAMPLE.TEST",
            EmailCanonical = "inventory-posting@example.test",
            FullName = "Inventory Posting",
            Status = UserStatuses.Active
        };
        var currency = new Currency { Code = "IDR", CurrencyCode = "IDR", IsoCode = "IDR", Name = "Rupiah", Symbol = "Rp" };
        var company = new Company
        {
            Code = "CMPINV",
            BaseCurrencyId = currency.Id,
            LegalName = "Inventory Company",
            DisplayName = "Inventory Company"
        };
        var branch = new Branch
        {
            CompanyId = company.Id,
            Code = "BRINV",
            Name = "Inventory Branch",
            IsActive = true
        };
        var warehouse = new Warehouse
        {
            BranchId = branch.Id,
            Code = "WHINV",
            Name = "Inventory Warehouse",
            AllowNegativeStock = allowNegativeStock,
            IsActive = true
        };
        var destinationWarehouse = new Warehouse
        {
            BranchId = branch.Id,
            Code = "WHDEST",
            Name = "Destination Warehouse",
            AllowNegativeStock = allowNegativeStock,
            IsActive = true
        };
        var product = new Product
        {
            Code = "PRINV",
            Name = "Inventory Product",
            ProductType = "Stock",
            DefaultUom = "PCS",
            IsInventoryItem = true,
            IsActive = true
        };
        db.Users.Add(user);
        db.Currencies.Add(currency);
        db.Companies.Add(company);
        db.Branches.Add(branch);
        db.Warehouses.Add(warehouse);
        db.Warehouses.Add(destinationWarehouse);
        db.Products.Add(product);
        await db.SaveChangesAsync();
        return new SeedState(user, warehouse, destinationWarehouse, product);
    }

    private static InventoryAdjustmentReason SeedReason(
        ApplicationDbContext db,
        string allowedType,
        bool requiresApproval)
    {
        var reason = new InventoryAdjustmentReason
        {
            Code = "ADR-POST",
            Name = "Adjustment Posting",
            AllowedType = allowedType,
            RequiresApproval = requiresApproval,
            IsActive = true
        };
        db.InventoryAdjustmentReasons.Add(reason);
        return reason;
    }

    private static InventoryAdjustment SeedAdjustment(
        ApplicationDbContext db,
        SeedState seed,
        InventoryAdjustmentReason reason,
        string status,
        long version)
    {
        var adjustment = new InventoryAdjustment
        {
            Number = "ADJ-POST-001",
            WarehouseId = seed.Warehouse.Id,
            ReasonId = reason.Id,
            AdjustmentDate = new DateOnly(2026, 8, 1),
            AdjustmentType = reason.AllowedType,
            Status = status,
            Version = version
        };
        db.InventoryAdjustments.Add(adjustment);
        return adjustment;
    }

    private static StockBalance SeedBalance(
        ApplicationDbContext db,
        SeedState seed,
        decimal onHand)
    {
        var balance = new StockBalance
        {
            ProductId = seed.Product.Id,
            WarehouseId = seed.Warehouse.Id,
            OnHandQuantity = onHand
        };
        db.StockBalances.Add(balance);
        return balance;
    }

    private static InventoryAdjustmentLine SeedAdjustmentLine(
        ApplicationDbContext db,
        InventoryAdjustment adjustment,
        Product product,
        decimal systemQuantity,
        decimal adjustedQuantity)
    {
        var line = new InventoryAdjustmentLine
        {
            InventoryAdjustmentId = adjustment.Id,
            LineNumber = 1,
            ProductId = product.Id,
            SystemQuantity = systemQuantity,
            AdjustedQuantity = adjustedQuantity,
            UnitCost = 10m
        };
        db.InventoryAdjustmentLines.Add(line);
        return line;
    }

    private static InventoryTransfer SeedTransfer(
        ApplicationDbContext db,
        SeedState seed,
        string status,
        long version)
    {
        // Transfer posting exercises the explicit warehouse scope boundary.
        // Tests for ordinary roles supply their own grants instead.
        seed.User.IsBuiltinAdmin = true;
        var transfer = new InventoryTransfer
        {
            Number = "TR-POST-001",
            SourceWarehouseId = seed.Warehouse.Id,
            DestinationWarehouseId = seed.DestinationWarehouse.Id,
            TransferDate = new DateOnly(2026, 8, 2),
            Status = status,
            Version = version
        };
        db.InventoryTransfers.Add(transfer);
        return transfer;
    }

    private static InventoryTransferLine SeedTransferLine(
        ApplicationDbContext db,
        InventoryTransfer transfer,
        Product product,
        decimal requestedQuantity)
    {
        var line = new InventoryTransferLine
        {
            InventoryTransferId = transfer.Id,
            LineNumber = 1,
            ProductId = product.Id,
            Uom = product.DefaultUom,
            RequestedQuantity = requestedQuantity
        };
        db.InventoryTransferLines.Add(line);
        return line;
    }

    private static InventoryStockCount SeedStockCount(
        ApplicationDbContext db,
        SeedState seed,
        string status,
        long version)
    {
        var stockCount = new InventoryStockCount
        {
            Number = "SC-POST-001",
            WarehouseId = seed.Warehouse.Id,
            CountDate = new DateOnly(2026, 8, 3),
            CountType = "Cycle",
            FreezePolicy = "Snapshot",
            IsBlindCount = true,
            Status = status,
            Version = version
        };
        db.InventoryStockCounts.Add(stockCount);
        return stockCount;
    }

    private static InventoryStockCountLine SeedStockCountLine(
        ApplicationDbContext db,
        InventoryStockCount stockCount,
        Product product,
        decimal systemQuantity,
        decimal countedQuantity)
    {
        var line = new InventoryStockCountLine
        {
            InventoryStockCountId = stockCount.Id,
            LineNumber = 1,
            ProductId = product.Id,
            SystemQuantity = systemQuantity,
            CountedQuantity = countedQuantity
        };
        db.InventoryStockCountLines.Add(line);
        return line;
    }

    private static ClaimsPrincipal Principal(ApplicationUser user) =>
        new(new ClaimsIdentity(
            [
                new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
                new Claim(ClaimTypes.Name, user.UserName!)
            ],
            "Test"));

    private sealed class AllowAllPermissionChecker : IPermissionChecker
    {
        public Task<bool> HasPermissionAsync(
            ClaimsPrincipal principal,
            string resource,
            string action) =>
            Task.FromResult(true);
    }

    private sealed record SeedState(
        ApplicationUser User,
        Warehouse Warehouse,
        Warehouse DestinationWarehouse,
        Product Product);
}
