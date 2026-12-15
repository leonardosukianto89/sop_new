using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.MasterData;
using SOPMODEL.Entities.MasterData;

namespace SOP.Tests;

public sealed partial class PriceListServiceTests
{
    [Theory]
    [InlineData(PriceListKinds.Sales)]
    [InlineData(PriceListKinds.Purchase)]
    public async Task Archived_price_tier_retains_history_and_replacement_supplies_published_price(string kind)
    {
        await using var db = CreateDatabase();
        var data = await SeedBaseAsync(db);
        var service = Service(db);
        var principal = Principal(data.User);
        Assert.True((await service.CreateAsync(principal, CreateHeader(kind, data.Currency.Id))).Succeeded);
        var headerId = kind == PriceListKinds.Sales
            ? await db.SalesPriceLists.Select(x => x.Id).SingleAsync()
            : await db.PurchasePriceLists.Select(x => x.Id).SingleAsync();
        Assert.True((await service.CreateVersionAsync(principal, new(kind, headerId, new(2026, 1, 1), DateOnly.MaxValue, null))).Succeeded);
        var versionId = kind == PriceListKinds.Sales
            ? await db.SalesPriceListVersions.Select(x => x.Id).SingleAsync()
            : await db.PurchasePriceListVersions.Select(x => x.Id).SingleAsync();
        CreatePriceListItemCommand Tier(decimal price) => new(kind, versionId,
            kind == PriceListKinds.Sales ? data.Product.Id : null,
            kind == PriceListKinds.Purchase ? data.ProductSupplier.Id : null,
            data.Unit.Id, 0, price, "Retained pricing history", false);
        var created = await service.CreateItemAsync(principal, Tier(100));
        Assert.True(created.Succeeded, created.Error);
        var oldId = kind == PriceListKinds.Sales
            ? await db.SalesPriceListItems.Select(x => x.Id).SingleAsync()
            : await db.PurchasePriceListItems.Select(x => x.Id).SingleAsync();
        Assert.False((await service.DeleteItemAsync(principal, kind, oldId, 2)).Succeeded);
        Assert.True((await service.DeleteItemAsync(principal, kind, oldId, 1)).Succeeded);
        Assert.False((await service.DeleteItemAsync(principal, kind, oldId, 2)).Succeeded);
        if (kind == PriceListKinds.Sales)
        {
            Assert.Empty(await db.SalesPriceListItems.ToListAsync());
            var old = await db.SalesPriceListItems.IgnoreQueryFilters().SingleAsync();
            Assert.True(old.IsDeleted); Assert.NotNull(old.DeletedAt); Assert.Equal(data.User.Id, old.DeletedBy);
            Assert.Equal(old.Id, old.ArchiveKey); Assert.Equal(100, old.UnitPrice); Assert.Equal(2, old.Version);
        }
        else
        {
            Assert.Empty(await db.PurchasePriceListItems.ToListAsync());
            var old = await db.PurchasePriceListItems.IgnoreQueryFilters().SingleAsync();
            Assert.True(old.IsDeleted); Assert.NotNull(old.DeletedAt); Assert.Equal(data.User.Id, old.DeletedBy);
            Assert.Equal(old.Id, old.ArchiveKey); Assert.Equal(100, old.UnitPrice); Assert.Equal(2, old.Version);
        }
        var audit = await db.AuditLogs.SingleAsync(x => x.Action == "DELETE_ITEM");
        Assert.Equal(data.User.Id, audit.ActorUserId);
        Assert.Contains("\"IsDeleted\":true", audit.AfterJson!);
        Assert.True((await service.CreateItemAsync(principal, Tier(150))).Succeeded);
        var version = kind == PriceListKinds.Sales
            ? await db.SalesPriceListVersions.Select(x => x.Version).SingleAsync()
            : await db.PurchasePriceListVersions.Select(x => x.Version).SingleAsync();
        Assert.True((await service.PublishVersionAsync(principal, new(kind, versionId, version, false))).Succeeded);
        var resolved = kind == PriceListKinds.Sales
            ? await service.ResolveSalesPriceAsync(headerId, data.Product.Id, data.Unit.Id, 1, new(2026, 1, 15))
            : await service.ResolvePurchasePriceAsync(headerId, data.ProductSupplier.Id, data.Unit.Id, 1, new(2026, 1, 15));
        Assert.True(resolved.Succeeded, resolved.Error);
        Assert.Equal(150, resolved.UnitPrice);
        if (kind == PriceListKinds.Sales) Assert.Equal(2, await db.SalesPriceListItems.IgnoreQueryFilters().CountAsync());
        else Assert.Equal(2, await db.PurchasePriceListItems.IgnoreQueryFilters().CountAsync());
    }

    [Theory]
    [InlineData(PriceListKinds.Sales, "physical")]
    [InlineData(PriceListKinds.Purchase, "physical")]
    [InlineData(PriceListKinds.Sales, "restore")]
    [InlineData(PriceListKinds.Purchase, "restore")]
    [InlineData(PriceListKinds.Sales, "archive_content")]
    [InlineData(PriceListKinds.Purchase, "archive_content")]
    [InlineData(PriceListKinds.Sales, "archive_key_bypass")]
    [InlineData(PriceListKinds.Purchase, "archive_key_bypass")]
    public async Task Price_tier_archive_guards_prevent_history_mutation(string kind, string mutation)
    {
        await using var db = CreateDatabase();
        var data = await SeedBaseAsync(db); var service = Service(db); var principal = Principal(data.User);
        await service.CreateAsync(principal, CreateHeader(kind, data.Currency.Id));
        var headerId = kind == PriceListKinds.Sales ? await db.SalesPriceLists.Select(x => x.Id).SingleAsync() : await db.PurchasePriceLists.Select(x => x.Id).SingleAsync();
        await service.CreateVersionAsync(principal, new(kind, headerId, new(2026, 1, 1), DateOnly.MaxValue, null));
        var versionId = kind == PriceListKinds.Sales ? await db.SalesPriceListVersions.Select(x => x.Id).SingleAsync() : await db.PurchasePriceListVersions.Select(x => x.Id).SingleAsync();
        await service.CreateItemAsync(principal, new(kind, versionId, kind == PriceListKinds.Sales ? data.Product.Id : null, kind == PriceListKinds.Purchase ? data.ProductSupplier.Id : null, data.Unit.Id, 0, 100, null, false));
        object item = kind == PriceListKinds.Sales ? await db.SalesPriceListItems.SingleAsync() : await db.PurchasePriceListItems.SingleAsync();
        var entry = db.Entry(item); var id = (Guid)entry.Property("Id").CurrentValue!;
        if (mutation == "physical") db.Remove(item);
        else if (mutation == "restore")
        {
            Assert.True((await service.DeleteItemAsync(principal, kind, id, 1)).Succeeded);
            entry.Property("IsDeleted").CurrentValue = false;
            entry.Property("ArchiveKey").CurrentValue = Guid.Empty;
        }
        else if (mutation == "archive_key_bypass") entry.Property("ArchiveKey").CurrentValue = Guid.NewGuid();
        else
        {
            entry.Property("IsDeleted").CurrentValue = true;
            entry.Property("ArchiveKey").CurrentValue = id;
            entry.Property("DeletedAt").CurrentValue = DateTime.UtcNow;
            entry.Property("DeletedBy").CurrentValue = data.User.Id;
            entry.Property("UnitPrice").CurrentValue = 200m;
        }
        await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync());
    }
}
