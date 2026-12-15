using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Inventory;
using SOPDB.Inventory;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Core;
using SOPMODEL.Entities.Finance;
using SOPMODEL.Entities.Inventory;
using SOPMODEL.Entities.MasterData;

namespace SOP.Tests;

public sealed class InventoryReconciliationTests
{
    private static ApplicationDbContext Memory() => new(new DbContextOptionsBuilder<ApplicationDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
    private static ClaimsPrincipal User(ApplicationUser user) => new(new ClaimsIdentity([new(ClaimTypes.NameIdentifier, user.Id.ToString()), new(ClaimTypes.Name, user.UserName!)], "Test"));

    [Fact]
    public async Task Reservation_ledger_is_not_a_physical_issue_and_unallocated_serial_costs_are_reported()
    {
        await using var db = Memory();await VerifyPhysicalAsync(db);
    }
    [ScratchDatabaseFact, Trait("Category", "Relational")]
    public async Task Native_reconciliation_uses_database_paging_and_grouped_physical_unit_and_valuation_quantities()
    {
        await using var db = SspRelationalTestDatabase.TryCreate()!;
        try { await VerifyPhysicalAsync(db); } finally { await db.Database.EnsureDeletedAsync(); }
    }
    private static async Task VerifyPhysicalAsync(ApplicationDbContext db)
    {
        var seed = await SeedAsync(db);
        var valuationOnly = new Warehouse { Code = "RECON-COST-ONLY", Name = "Unallocated value", BranchId = seed.Branch.Id };
        db.AddRange(valuationOnly, new InventoryCostLayer { ProductId = seed.Product.Id, WarehouseId = valuationOnly.Id, SourceKey = "RECON-ORPHAN-LAYER", ReceivedQuantity = 4, RemainingQuantity = 4, UnitCost = 12 });
        await db.SaveChangesAsync();
        var admin = User(seed.Admin);var service = new InventoryReconciliationService(db, new PermissionChecker(db));
        var before = await db.StockLedgerEntries.CountAsync();var result = await service.ReadAsync(admin);
        var main = result.Rows.Single(x => x.WarehouseId == seed.Warehouse.Id);
        Assert.Equal(2, main.OnHandQuantity);Assert.Equal(2, main.PhysicalLedgerQuantity);Assert.Equal(-1, main.ReservationLedgerQuantity);
        Assert.Equal(0, main.PhysicalDifference);Assert.Equal(2, main.TrackedQuantity);Assert.Equal(2, main.CostLayerQuantity);
        Assert.Equal(2, main.UnallocatedCostLayerQuantity);Assert.Single(main.Issues);Assert.Contains("without a lot/serial allocation", main.Issues[0]);
        var orphan = result.Rows.Single(x => x.WarehouseId == seed.Other.Id);Assert.False(orphan.HasBalance);Assert.Equal(1, orphan.TrackedQuantity);
        var unallocated = result.Rows.Single(x => x.WarehouseId == valuationOnly.Id);Assert.False(unallocated.HasBalance);Assert.Equal(4, unallocated.CostLayerQuantity);
        Assert.Equal(-4, unallocated.CostLayerDifference);Assert.False(unallocated.Reconciled);
        Assert.Contains(orphan.Issues, x => x.Contains("balance is missing"));Assert.Equal(before, await db.StockLedgerEntries.CountAsync());
        Assert.Empty(await db.AuditLogs.ToListAsync());Assert.Empty(await db.JournalEntries.ToListAsync());
        var filtered = await service.ReadAsync(admin, int.MaxValue, seed.Product.Id, seed.Warehouse.Id);
        Assert.Equal(1, filtered.TotalRows);Assert.Equal(1, filtered.PageNumber);Assert.Single(filtered.Rows);
    }

    [Fact]
    public async Task Stock_in_transit_requires_real_shipment_evidence_rather_than_only_a_legacy_header()
    {
        await using var db = Memory();var seed = await SeedAsync(db);var today = new DateOnly(2026, 11, 3);
        var transfer = new InventoryTransfer { Number = "RECON-TR", SourceWarehouseId = seed.Warehouse.Id, DestinationWarehouseId = seed.Other.Id, TransferDate = today, Status = "InTransit" };
        db.AddRange(transfer, new InventoryTransferLine { InventoryTransferId = transfer.Id, ProductId = seed.Product.Id, LineNumber = 1, RequestedQuantity = 1, ShippedQuantity = 1 },
            new StockBalance { ProductId = seed.Product.Id, WarehouseId = seed.Other.Id, InTransitQuantity = 1 });
        await db.SaveChangesAsync();var service = new InventoryReconciliationService(db, new PermissionChecker(db));
        var unsupported = (await service.ReadAsync(User(seed.Admin))).Rows.Single(x => x.WarehouseId == seed.Other.Id);
        Assert.Equal(0, unsupported.BackedInTransitQuantity);Assert.Equal(1, unsupported.InTransitDifference);
        // A separate fixture represents an already posted shipment. The read
        // service itself must never manufacture its missing ledger evidence.
        await using var posted = Memory();var second = await SeedAsync(posted);
        var shipped = new InventoryTransfer { Number = "RECON-SHIPPED", SourceWarehouseId = second.Warehouse.Id, DestinationWarehouseId = second.Other.Id, TransferDate = today, Status = "InTransit" };
        posted.AddRange(shipped, new InventoryTransferLine { InventoryTransferId = shipped.Id, ProductId = second.Product.Id, LineNumber = 1, RequestedQuantity = 1, ShippedQuantity = 1 },
            new StockBalance { ProductId = second.Product.Id, WarehouseId = second.Other.Id, InTransitQuantity = 1 },
            new StockLedgerEntry { ProductId = second.Product.Id, WarehouseId = second.Warehouse.Id, MovementType = "TransferShip", SourceType = "InventoryTransfer", SourceNumber = shipped.Number, Quantity = -1 });
        await posted.SaveChangesAsync();
        var backed = (await new InventoryReconciliationService(posted,new PermissionChecker(posted)).ReadAsync(User(second.Admin))).Rows.Single(x => x.WarehouseId == second.Other.Id);
        Assert.Equal(1, backed.BackedInTransitQuantity);Assert.Equal(0, backed.InTransitDifference);
    }

    [Fact]
    public async Task Masked_quantities_and_foreign_warehouse_units_cannot_leak_through_reconciliation()
    {
        await using var db = Memory();await VerifyScopeAsync(db);
    }
    [ScratchDatabaseFact,Trait("Category","Relational")]
    public async Task Native_masked_quantities_and_foreign_unit_only_keys_are_denied()
    {
        await using var db=SspRelationalTestDatabase.TryCreate()!;
        try{await VerifyScopeAsync(db);}finally{await db.Database.EnsureDeletedAsync();}
    }
    private static async Task VerifyScopeAsync(ApplicationDbContext db)
    {
        var seed = await SeedAsync(db);
        var role = new ApplicationRole { Id = Guid.NewGuid(), Code = "RECON-READER", Name = "Inventory reader" };
        var reader = SupplierQualificationTestSupport.Person("recon.reader");reader.PrimaryRoleId = role.Id;
        db.AddRange(role, reader);db.UserRoles.Add(new() { UserId = reader.Id, RoleId = role.Id });
        db.RolePermissions.Add(new() { RoleId = role.Id, Resource = PermissionResources.Inventory, Action = "VIEW", IsAllowed = true });
        foreach (var dimension in new[] { "BRANCH", "WAREHOUSE" })
        {
            var policy = new UserRoleScopePolicy { UserId = reader.Id, RoleId = role.Id, DimensionType = dimension, ScopeMode = "SELECTED" };
            db.UserRoleScopePolicies.Add(policy);db.UserRoleScopeValues.Add(new() { ScopePolicyId = policy.Id, ScopeId = dimension == "BRANCH" ? seed.Branch.Id : seed.Warehouse.Id });
        }
        foreach (var key in new[] { "warehouseId", "productId", "quantity", "lotSerial" })
        {
            var field = new FieldDefinition { Resource = PermissionResources.Inventory, FieldKey = key, Name = key, IsSensitive = key == "quantity" };db.FieldDefinitions.Add(field);
            db.RoleFieldAccesses.Add(new() { RoleId = role.Id, FieldDefinitionId = field.Id, FormVisible = true, TableVisible = true, IsReadOnly = true, CanViewUnmasked = false });
        }
        await db.SaveChangesAsync();var service = new InventoryReconciliationService(db, new PermissionChecker(db));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.ReadAsync(User(reader)));
        var quantityId = (await db.FieldDefinitions.SingleAsync(x => x.Resource == PermissionResources.Inventory && x.FieldKey == "quantity")).Id;
        (await db.RoleFieldAccesses.SingleAsync(x => x.RoleId == role.Id && x.FieldDefinitionId == quantityId)).CanViewUnmasked = true;await db.SaveChangesAsync();
        var result = await service.ReadAsync(User(reader));Assert.Single(result.Rows);Assert.Equal(seed.Warehouse.Id, result.Rows[0].WarehouseId);
        var foreign = await service.ReadAsync(User(reader), warehouseId: seed.Other.Id);Assert.Equal(0, foreign.TotalRows);Assert.Empty(foreign.Rows);
    }

    private static async Task<Seed> SeedAsync(ApplicationDbContext db)
    {
        var admin = SupplierQualificationTestSupport.Person("reconciliation.admin", true);
        var currency = new Currency { Code = "RECON-IDR", CurrencyCode = "IDR", Name = "Rupiah", Symbol = "Rp" };
        var company = new Company { Code = "RECON-C", DisplayName = "Reconciliation demo", LegalName = "Reconciliation demo", BaseCurrencyId = currency.Id, Timezone = "Asia/Jakarta" };
        var branch = new Branch { Code = "RECON-B", Name = "Main", CompanyId = company.Id };
        var warehouse = new Warehouse { Code = "RECON-W1", Name = "Main", BranchId = branch.Id };
        var other = new Warehouse { Code = "RECON-W2", Name = "Other", BranchId = branch.Id };
        var product = new Product { Code = "RECON-P", Name = "Serial product", TrackingType = "Serial" };
        db.AddRange(admin, currency, company, branch, warehouse, other, product,
            new StockBalance { ProductId = product.Id, WarehouseId = warehouse.Id, OnHandQuantity = 2 },
            new StockLedgerEntry { ProductId = product.Id, WarehouseId = warehouse.Id, MovementType = "Receipt", SourceType = "Opening", SourceNumber = "RECON-OPEN", Quantity = 2 },
            new StockLedgerEntry { ProductId = product.Id, WarehouseId = warehouse.Id, MovementType = "Reservation", SourceType = "Reservation", SourceNumber = "RECON-RES", Quantity = -1 },
            new StockLotSerial { ProductId = product.Id, WarehouseId = warehouse.Id, TrackingType = "Serial", Number = "RECON-S1", Quantity = 1 },
            new StockLotSerial { ProductId = product.Id, WarehouseId = warehouse.Id, TrackingType = "Serial", Number = "RECON-S2", Quantity = 1 },
            new StockLotSerial { ProductId = product.Id, WarehouseId = other.Id, TrackingType = "Serial", Number = "RECON-ORPHAN", Quantity = 1 },
            new InventoryCostLayer { ProductId = product.Id, WarehouseId = warehouse.Id, SourceKey = "RECON-LAYER", ReceivedQuantity = 2, RemainingQuantity = 2, UnitCost = 10 });
        await db.SaveChangesAsync();return new(admin, branch, warehouse, other, product);
    }
    private sealed record Seed(ApplicationUser Admin, Branch Branch, Warehouse Warehouse, Warehouse Other, Product Product);
}
