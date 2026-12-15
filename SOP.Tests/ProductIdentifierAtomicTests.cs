using System.Data.Common;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using SOPDB.Persistence;
using SOPDB.Services;
using SOPMODEL.Entities;
using SOPMODEL.Entities.MasterData;

namespace SOP.Tests;

public sealed partial class InventoryPostingServiceTests
{
    [ScratchDatabaseFact]
    [Trait("Category", "Relational")]
    public async Task Product_identifier_concurrent_whitespace_requests_keep_one_row_and_audit()
    {
        await using var db = SspRelationalTestDatabase.TryCreate()!;
        try
        {
            var seed = await ReservationSeedAsync(db); var uom = await IdentifierUomAsync(db, seed.Product);
            var gate = new IdentifierDuplicateGate();
            await using var one = SspRelationalTestDatabase.OpenExisting(db, gate); await using var two = SspRelationalTestDatabase.OpenExisting(db, gate);
            var first = IdentifierPage(one, seed, uom.Id, "1234567890"); var second = IdentifierPage(two, seed, uom.Id, "  1234567890  ");
            var results = await Task.WhenAll(first.OnPostAsync(), second.OnPostAsync());
            Assert.Single(results.OfType<RedirectToPageResult>()); Assert.Single(results.OfType<PageResult>());
            var rejected = results[0] is PageResult ? first : second;
            Assert.Contains(rejected.ModelState.Values.SelectMany(x => x.Errors), x => x.ErrorMessage == "Identifier sudah digunakan.");
            db.ChangeTracker.Clear(); var identifier = await db.ProductIdentifiers.SingleAsync(); Assert.Equal("1234567890", identifier.Value);
            var audit = await db.AuditLogs.SingleAsync(); Assert.Equal("CREATE", audit.Action); Assert.Equal(identifier.Id.ToString(), audit.EntityId); Assert.Equal(seed.User.Id, audit.ActorUserId);
        }
        finally { await db.Database.EnsureDeletedAsync(); }
    }

    [ScratchDatabaseFact]
    [Trait("Category", "Relational")]
    public async Task Product_identifier_audit_failure_rolls_back_insert()
    {
        await using var db = SspRelationalTestDatabase.TryCreate()!;
        try
        {
            var seed = await ReservationSeedAsync(db); var uom = await IdentifierUomAsync(db, seed.Product);
            await using var failure = SspRelationalTestDatabase.OpenExisting(db, new RejectProductRelationAudit());
            await Assert.ThrowsAsync<InvalidOperationException>(() => IdentifierPage(failure, seed, uom.Id, "QA-AUDIT-ROLLBACK").OnPostAsync());
            db.ChangeTracker.Clear(); Assert.Empty(await db.ProductIdentifiers.ToListAsync()); Assert.Empty(await db.AuditLogs.ToListAsync());
        }
        finally { await db.Database.EnsureDeletedAsync(); }
    }

    private static SOP.Pages.ProductCatalog.CreateRelationModel IdentifierPage(ApplicationDbContext db, SeedState seed, Guid uomId, string value) => new(db, new AllowAllPermissionChecker(), new AuditService(db))
    {
        ProductId = seed.Product.Id, Type = "identifier", Input = new() { RelatedId = uomId, Value = value },
        PageContext = new PageContext { HttpContext = new DefaultHttpContext { User = Principal(seed.User) } },
        TempData = new TempDataDictionary(new DefaultHttpContext(), new EmptyInventoryTemp())
    };
    private static async Task<ProductUom> IdentifierUomAsync(ApplicationDbContext db, Product product)
    {
        var category = new UomCategory { Code = "QA-UOM", Name = "QA units" };
        var unit = new UnitOfMeasure { Code = "PCS", Name = "Pieces", Symbol = "PCS", UomCategoryId = category.Id, IsReferenceUom = true, FactorToReference = 1 };
        var uom = new ProductUom { ProductId = product.Id, UnitOfMeasureId = unit.Id, IsBaseUom = true, IsInventoryUom = true };
        db.AddRange(category, unit, uom); await db.SaveChangesAsync(); return uom;
    }
    private sealed class IdentifierDuplicateGate : DbCommandInterceptor
    {
        private int arrivals;
        private readonly TaskCompletionSource ready = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public override async ValueTask<DbDataReader> ReaderExecutedAsync(DbCommand command, CommandExecutedEventData eventData, DbDataReader result, CancellationToken cancellationToken = default)
        {
            if (command.CommandText.Contains("SELECT EXISTS", StringComparison.Ordinal) && command.CommandText.Contains("FROM \"ProductIdentifiers\"", StringComparison.Ordinal))
            {
                if (Interlocked.Increment(ref arrivals) == 2) ready.TrySetResult();
                await ready.Task.WaitAsync(TimeSpan.FromSeconds(20), cancellationToken);
            }
            return result;
        }
    }
    private sealed class RejectProductRelationAudit : SaveChangesInterceptor
    {
        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            if (eventData.Context!.ChangeTracker.Entries<AuditLog>().Any(x => x.State == EntityState.Added && x.Entity.Resource == "PRODUCT")) throw new InvalidOperationException("Injected Product relation audit failure.");
            return ValueTask.FromResult(result);
        }
    }
}
