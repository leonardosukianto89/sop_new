using System.IO.Compression;
using System.Security.Claims;
using System.Text;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.MasterData;
using SOPDB.MasterData;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;
using SOPMODEL.Entities;
using SOPMODEL.Entities.MasterData;

namespace SOP.Tests;

public sealed partial class PriceListServiceTests
{
    [Fact]
    public async Task Sales_price_list_uses_draft_publish_and_immutable_correction()
    {
        await using var db = CreateDatabase();
        var data = await SeedBaseAsync(db);
        var service = Service(db);
        var principal = Principal(data.User);
        var headerResult = await service.CreateAsync(
            principal,
            CreateHeader(PriceListKinds.Sales, data.Currency.Id));
        Assert.True(headerResult.Succeeded, headerResult.Error);
        Assert.Equal("SPL0001", headerResult.Code);
        var header = await db.SalesPriceLists.SingleAsync();

        var versionResult = await service.CreateVersionAsync(
            principal,
            new CreatePriceListVersionCommand(
                PriceListKinds.Sales,
                header.Id,
                new DateOnly(2026, 1, 1),
                DateOnly.MaxValue,
                null));
        Assert.True(versionResult.Succeeded, versionResult.Error);
        var firstVersion = await db.SalesPriceListVersions.SingleAsync();
        var itemResult = await service.CreateItemAsync(
            principal,
            new CreatePriceListItemCommand(
                PriceListKinds.Sales,
                firstVersion.Id,
                data.Product.Id,
                null,
                data.Unit.Id,
                0,
                100m,
                null,
                false));
        Assert.True(itemResult.Succeeded, itemResult.Error);
        var published = await service.PublishVersionAsync(
            principal,
            new PublishPriceListVersionCommand(
                PriceListKinds.Sales,
                firstVersion.Id,
                firstVersion.Version,
                false));
        Assert.True(published.Succeeded, published.Error);

        var item = await db.SalesPriceListItems.SingleAsync();
        item.UnitPrice = 1m;
        var immutable = await Assert.ThrowsAsync<InvalidOperationException>(
            () => db.SaveChangesAsync());
        Assert.Contains("immutable", immutable.Message);
        db.Entry(item).CurrentValues.SetValues(
            await db.SalesPriceListItems.AsNoTracking()
                .SingleAsync(x => x.Id == item.Id));
        db.Entry(item).State = EntityState.Unchanged;

        var correctionResult = await service.CreateVersionAsync(
            principal,
            new CreatePriceListVersionCommand(
                PriceListKinds.Sales,
                header.Id,
                firstVersion.ValidFrom,
                firstVersion.ValidTo,
                firstVersion.Id));
        Assert.True(correctionResult.Succeeded, correctionResult.Error);
        var correction = await db.SalesPriceListVersions.SingleAsync(
            x => x.Id == correctionResult.EntityId);
        var duplicateCorrection = await service.CreateVersionAsync(
            principal,
            new CreatePriceListVersionCommand(
                PriceListKinds.Sales,
                header.Id,
                firstVersion.ValidFrom,
                firstVersion.ValidTo,
                firstVersion.Id));
        Assert.False(duplicateCorrection.Succeeded);
        Assert.Contains("Draft koreksi aktif", duplicateCorrection.Error);
        var correctedItem = await db.SalesPriceListItems.SingleAsync(
            x => x.SalesPriceListVersionId == correction.Id);
        var updateResult = await service.UpdateItemAsync(
            principal,
            new UpdatePriceListItemCommand(
                PriceListKinds.Sales,
                correctedItem.Id,
                correctedItem.Version,
                0,
                125m,
                "Correction",
                false));
        Assert.True(updateResult.Succeeded, updateResult.Error);
        var correctionPublish = await service.PublishVersionAsync(
            principal,
            new PublishPriceListVersionCommand(
                PriceListKinds.Sales,
                correction.Id,
                correction.Version,
                false));
        Assert.True(correctionPublish.Succeeded, correctionPublish.Error);

        Assert.Equal(
            PriceListVersionStatuses.Superseded,
            firstVersion.Status);
        Assert.Equal(
            PriceListVersionStatuses.Published,
            correction.Status);
        var correctionFromSuperseded = await service.CreateVersionAsync(
            principal,
            new CreatePriceListVersionCommand(
                PriceListKinds.Sales,
                header.Id,
                firstVersion.ValidFrom,
                firstVersion.ValidTo,
                firstVersion.Id));
        Assert.False(correctionFromSuperseded.Succeeded);
        Assert.Contains("harus Published", correctionFromSuperseded.Error);
        var resolution = await service.ResolveSalesPriceAsync(
            header.Id,
            data.Product.Id,
            data.Unit.Id,
            1,
            new DateOnly(2026, 7, 1));
        Assert.True(resolution.Succeeded, resolution.Error);
        Assert.Equal(125m, resolution.UnitPrice);
        Assert.Equal(correction.Id, resolution.PriceListVersionId);
    }

    [Fact]
    public async Task Purchase_correction_publishes_without_altering_old_prices()
    {
        await using var db = CreateDatabase();
        var data = await SeedBaseAsync(db);
        var service = Service(db);
        var principal = Principal(data.User);
        const string kind = PriceListKinds.Purchase;
        var versionId = await CreateDraftAsync(service, principal, kind, data.Currency.Id);
        var original = await db.PurchasePriceListVersions.SingleAsync(x => x.Id == versionId);
        var header = await db.PurchasePriceLists.SingleAsync();
        var created = await service.CreateItemAsync(principal,
            new(kind, versionId, null, data.ProductSupplier.Id, data.Unit.Id, 0, 80m, null, false));
        Assert.True(created.Succeeded, created.Error);
        var published = await service.PublishVersionAsync(principal, new(kind, versionId, original.Version, false));
        Assert.True(published.Succeeded, published.Error);

        var oldItem = await db.PurchasePriceListItems.SingleAsync();
        var edit = await service.UpdateItemAsync(principal,
            new(kind, oldItem.Id, oldItem.Version, 0, 1m, null, false));
        Assert.False(edit.Succeeded);
        var cloned = await service.CreateVersionAsync(principal,
            new(kind, header.Id, original.ValidFrom, original.ValidTo, original.Id));
        Assert.True(cloned.Succeeded, cloned.Error);
        var correction = await db.PurchasePriceListVersions.SingleAsync(x => x.Id == cloned.EntityId);
        var correctionItem = await db.PurchasePriceListItems.SingleAsync(x => x.Id != oldItem.Id);
        var updated = await service.UpdateItemAsync(principal,
            new(kind, correctionItem.Id, correctionItem.Version, 0, 95m, null, false));
        Assert.True(updated.Succeeded, updated.Error);
        var result = await service.PublishVersionAsync(principal, new(kind, correction.Id, correction.Version, false));
        Assert.True(result.Succeeded, result.Error);

        var historical = await db.PurchasePriceListItems.AsNoTracking().SingleAsync(x => x.Id == oldItem.Id);
        Assert.Equal(80m, historical.UnitPrice);
        Assert.Equal(PriceListVersionStatuses.Superseded, original.Status);
        var current = await service.ResolvePurchasePriceAsync(header.Id, data.ProductSupplier.Id, data.Unit.Id, 1, original.ValidFrom);
        Assert.True(current.Succeeded, current.Error);
        Assert.Equal(correction.Id, current.PriceListVersionId);
        Assert.Equal(95m, current.UnitPrice);
    }

    [Fact]
    public async Task Quantity_tier_selects_largest_threshold_not_above_quantity()
    {
        await using var db = CreateDatabase();
        var data = await SeedBaseAsync(db);
        var service = Service(db);
        var principal = Principal(data.User);
        var headerId = (await service.CreateAsync(
            principal,
            CreateHeader(PriceListKinds.Sales, data.Currency.Id))).EntityId!.Value;
        var versionId = (await service.CreateVersionAsync(
            principal,
            new CreatePriceListVersionCommand(
                PriceListKinds.Sales,
                headerId,
                new DateOnly(2026, 1, 1),
                DateOnly.MaxValue,
                null))).EntityId!.Value;
        foreach (var tier in new[]
                 {
                     (Quantity: 0m, Price: 100m),
                     (Quantity: 10m, Price: 90m),
                     (Quantity: 100m, Price: 75m)
                 })
        {
            var result = await service.CreateItemAsync(
                principal,
                new CreatePriceListItemCommand(
                    PriceListKinds.Sales,
                    versionId,
                    data.Product.Id,
                    null,
                    data.Unit.Id,
                    tier.Quantity,
                    tier.Price,
                    null,
                    false));
            Assert.True(result.Succeeded, result.Error);
        }
        var version = await db.SalesPriceListVersions.SingleAsync(
            x => x.Id == versionId);
        Assert.True((await service.PublishVersionAsync(
            principal,
            new PublishPriceListVersionCommand(
                PriceListKinds.Sales,
                version.Id,
                version.Version,
                false))).Succeeded);

        var low = await service.ResolveSalesPriceAsync(
            headerId,
            data.Product.Id,
            data.Unit.Id,
            9,
            new DateOnly(2026, 7, 1));
        var middle = await service.ResolveSalesPriceAsync(
            headerId,
            data.Product.Id,
            data.Unit.Id,
            50,
            new DateOnly(2026, 7, 1));
        var high = await service.ResolveSalesPriceAsync(
            headerId,
            data.Product.Id,
            data.Unit.Id,
            100,
            new DateOnly(2026, 7, 1));

        Assert.Equal(100m, low.UnitPrice);
        Assert.Equal(90m, middle.UnitPrice);
        Assert.Equal(75m, high.UnitPrice);
    }

    [Fact]
    public async Task Zero_price_needs_confirmation_and_publish_rechecks_it()
    {
        await using var db = CreateDatabase();
        var data = await SeedBaseAsync(db);
        var service = Service(db);
        var principal = Principal(data.User);
        var headerId = (await service.CreateAsync(
            principal,
            CreateHeader(PriceListKinds.Sales, data.Currency.Id))).EntityId!.Value;
        var versionId = (await service.CreateVersionAsync(
            principal,
            new CreatePriceListVersionCommand(
                PriceListKinds.Sales,
                headerId,
                new DateOnly(2026, 1, 1),
                DateOnly.MaxValue,
                null))).EntityId!.Value;

        var rejected = await service.CreateItemAsync(
            principal,
            new CreatePriceListItemCommand(
                PriceListKinds.Sales,
                versionId,
                data.Product.Id,
                null,
                data.Unit.Id,
                0,
                0,
                null,
                false));
        var accepted = await service.CreateItemAsync(
            principal,
            new CreatePriceListItemCommand(
                PriceListKinds.Sales,
                versionId,
                data.Product.Id,
                null,
                data.Unit.Id,
                0,
                0,
                null,
                true));
        Assert.False(rejected.Succeeded);
        Assert.Contains("konfirmasi", rejected.Error);
        Assert.True(accepted.Succeeded, accepted.Error);
        var version = await db.SalesPriceListVersions.SingleAsync();

        var rejectedPublish = await service.PublishVersionAsync(
            principal,
            new PublishPriceListVersionCommand(
                PriceListKinds.Sales,
                version.Id,
                version.Version,
                false));
        var acceptedPublish = await service.PublishVersionAsync(
            principal,
            new PublishPriceListVersionCommand(
                PriceListKinds.Sales,
                version.Id,
                version.Version,
                true));
        Assert.False(rejectedPublish.Succeeded);
        Assert.True(acceptedPublish.Succeeded, acceptedPublish.Error);
    }

    [Fact]
    public async Task Csv_import_has_preview_then_atomic_commit()
    {
        await using var db = CreateDatabase();
        var data = await SeedBaseAsync(db);
        var service = Service(db);
        var principal = Principal(data.User);
        var versionId = await CreateDraftAsync(
            service,
            principal,
            PriceListKinds.Sales,
            data.Currency.Id);
        var csv = """
                  ProductCode,UomCode,MinimumQuantity,UnitPrice,InternalNote
                  PR0001,PCS,0,100,Base
                  PR0001,PCS,10,0,Promo
                  """;
        await using var stream = new MemoryStream(
            Encoding.UTF8.GetBytes(csv));

        var preview = await service.PreviewImportAsync(
            principal,
            PriceListKinds.Sales,
            versionId,
            "prices.csv",
            stream);
        Assert.True(preview.Succeeded, preview.Error);
        Assert.Equal(2, preview.RowCount);
        Assert.Equal(0, preview.ErrorCount);
        Assert.Equal(1, preview.WarningCount);
        Assert.Empty(db.SalesPriceListItems);

        var withoutConfirmation = await service.CommitImportAsync(
            principal,
            preview.BatchId!.Value,
            preview.Version!.Value,
            false);
        Assert.False(withoutConfirmation.Succeeded);
        Assert.Empty(db.SalesPriceListItems);

        var committed = await service.CommitImportAsync(
            principal,
            preview.BatchId.Value,
            preview.Version.Value,
            true);
        Assert.True(committed.Succeeded, committed.Error);
        Assert.Equal(2, await db.SalesPriceListItems.CountAsync());
        Assert.Equal(
            PriceListImportStatuses.Committed,
            (await db.PriceListImportBatches.SingleAsync()).Status);
    }

    [Theory]
    [InlineData(PriceListKinds.Sales)]
    [InlineData(PriceListKinds.Purchase)]
    public async Task Import_with_one_invalid_row_never_saves_the_valid_row(string kind)
    {
        await using var db = CreateDatabase();
        var data = await SeedBaseAsync(db);
        var service = Service(db);
        var principal = Principal(data.User);
        var versionId = await CreateDraftAsync(service, principal, kind, data.Currency.Id);
        const string csv = "SupplierCode,ProductCode,UomCode,MinimumQuantity,UnitPrice\n"
            + "BP0001,PR0001,PCS,0,100\nBP0001,UNKNOWN-QA,PCS,0,80\n";
        await using var stream = new MemoryStream(Encoding.UTF8.GetBytes(csv));

        var preview = await service.PreviewImportAsync(principal, kind, versionId, "mixed.csv", stream);
        Assert.True(preview.Succeeded, preview.Error);
        Assert.Equal(2, preview.RowCount);
        Assert.Equal(1, preview.ErrorCount);
        Assert.Empty(preview.Rows[0].Errors);
        Assert.Contains("Product UNKNOWN-QA tidak ditemukan.", preview.Rows[1].Errors);

        var commit = await service.CommitImportAsync(principal, preview.BatchId!.Value, preview.Version!.Value, false);
        Assert.False(commit.Succeeded);
        Assert.Empty(await db.SalesPriceListItems.ToListAsync());
        Assert.Empty(await db.PurchasePriceListItems.ToListAsync());
    }

    [Fact]
    public async Task Xlsx_preview_validates_purchase_supplier_product_relation()
    {
        await using var db = CreateDatabase();
        var data = await SeedBaseAsync(db);
        var service = Service(db);
        var principal = Principal(data.User);
        var versionId = await CreateDraftAsync(
            service,
            principal,
            PriceListKinds.Purchase,
            data.Currency.Id);
        await using var workbook = Xlsx(
            ["SupplierCode", "ProductCode", "UomCode", "MinimumQuantity", "UnitPrice"],
            ["BP0001", "PR0001", "PCS", "0", "80"]);

        var preview = await service.PreviewImportAsync(
            principal,
            PriceListKinds.Purchase,
            versionId,
            "purchase.xlsx",
            workbook);
        Assert.True(preview.Succeeded, preview.Error);
        Assert.Equal(0, preview.ErrorCount);
        var committed = await service.CommitImportAsync(
            principal,
            preview.BatchId!.Value,
            preview.Version!.Value,
            false);
        Assert.True(committed.Succeeded, committed.Error);
        Assert.Single(db.PurchasePriceListItems);

        var version = await db.PurchasePriceListVersions.SingleAsync();
        Assert.True((await service.PublishVersionAsync(
            principal,
            new PublishPriceListVersionCommand(
                PriceListKinds.Purchase,
                version.Id,
                version.Version,
                false))).Succeeded);
        var resolved = await service.ResolvePurchasePriceAsync(
            (await db.PurchasePriceLists.SingleAsync()).Id,
            data.ProductSupplier.Id,
            data.Unit.Id,
            1,
            new DateOnly(2026, 7, 1));
        Assert.True(resolved.Succeeded, resolved.Error);
        Assert.Equal(80m, resolved.UnitPrice);
    }

    private static async Task<Guid> CreateDraftAsync(
        PriceListService service,
        ClaimsPrincipal principal,
        string kind,
        Guid currencyId)
    {
        var header = await service.CreateAsync(
            principal,
            CreateHeader(kind, currencyId));
        Assert.True(header.Succeeded, header.Error);
        var version = await service.CreateVersionAsync(
            principal,
            new CreatePriceListVersionCommand(
                kind,
                header.EntityId!.Value,
                new DateOnly(2026, 1, 1),
                DateOnly.MaxValue,
                null));
        Assert.True(version.Succeeded, version.Error);
        return version.EntityId!.Value;
    }

    private static CreatePriceListCommand CreateHeader(
        string kind,
        Guid currencyId) =>
        new(
            kind,
            null,
            $"{kind} Standard",
            currencyId,
            null,
            false,
            null);

    private static PriceListService Service(ApplicationDbContext db) =>
        new(
            db,
            new AllowAllPermissionChecker(),
            new MasterCodeService(db),
            new AuditService(db));

    private static ApplicationDbContext CreateDatabase()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;
        return new ApplicationDbContext(options);
    }

    private static async Task<SeedData> SeedBaseAsync(
        ApplicationDbContext db)
    {
        var user = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            UserName = "tester",
            NormalizedUserName = "TESTER",
            Email = "tester@example.test",
            NormalizedEmail = "TESTER@EXAMPLE.TEST",
            EmailCanonical = "tester@example.test",
            FullName = "Test User",
            Status = UserStatuses.Active
        };
        var currency = new Currency
        {
            Code = "CUR0001",
            CurrencyCode = "IDR",
            IsoCode = "IDR",
            IsoNumericCode = "360",
            Name = "Rupiah",
            Symbol = "Rp",
            IsSalesEnabled = true,
            IsPurchaseEnabled = true
        };
        var uomCategory = new UomCategory
        {
            Code = "UC0001",
            Name = "Quantity"
        };
        var unit = new UnitOfMeasure
        {
            Code = "PCS",
            Name = "Piece",
            Symbol = "pcs",
            UomCategoryId = uomCategory.Id,
            IsActive = true
        };
        var product = new Product
        {
            Code = "PR0001",
            Name = "Product One",
            IsActive = true,
            IsSellable = true,
            IsPurchasable = true
        };
        var productUom = new ProductUom
        {
            ProductId = product.Id,
            UnitOfMeasureId = unit.Id,
            IsCurrent = true,
            IsActive = true,
            IsSalesUom = true,
            IsPurchaseUom = true
        };
        var supplier = new BusinessPartner
        {
            Code = "BP0001",
            Name = "Supplier One",
            PartnerType = "Supplier",
            IsActive = true
        };
        var productSupplier = new ProductSupplier
        {
            ProductId = product.Id,
            BusinessPartnerId = supplier.Id,
            ProductUomId = productUom.Id,
            IsActive = true
        };
        db.AddRange(
            user,
            currency,
            uomCategory,
            unit,
            product,
            productUom,
            supplier,
            productSupplier);
        await db.SaveChangesAsync();
        return new SeedData(
            user,
            currency,
            product,
            unit,
            supplier,
            productSupplier);
    }

    private static ClaimsPrincipal Principal(ApplicationUser user) =>
        new(new ClaimsIdentity(
        [
            new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new Claim(ClaimTypes.Name, user.UserName!)
        ], "Test"));

    private static MemoryStream Xlsx(
        IReadOnlyList<string> headers,
        IReadOnlyList<string> row)
    {
        var stream = new MemoryStream();
        using (var archive = new ZipArchive(
                   stream,
                   ZipArchiveMode.Create,
                   leaveOpen: true))
        {
            var sheet = archive.CreateEntry(
                "xl/worksheets/sheet1.xml");
            using var writer = new StreamWriter(
                sheet.Open(),
                new UTF8Encoding(false));
            writer.Write(
                "<?xml version=\"1.0\" encoding=\"UTF-8\"?>" +
                "<worksheet xmlns=\"http://schemas.openxmlformats.org/" +
                "spreadsheetml/2006/main\"><sheetData>");
            writer.Write(RowXml(1, headers));
            writer.Write(RowXml(2, row));
            writer.Write("</sheetData></worksheet>");
        }
        stream.Position = 0;
        return stream;
    }

    private static string RowXml(
        int number,
        IReadOnlyList<string> values)
    {
        var cells = values.Select((value, index) =>
            $"<c r=\"{Column(index)}{number}\" t=\"inlineStr\"><is><t>" +
            System.Security.SecurityElement.Escape(value) +
            "</t></is></c>");
        return $"<row r=\"{number}\">{string.Concat(cells)}</row>";
    }

    private static string Column(int index)
    {
        var result = string.Empty;
        index++;
        while (index > 0)
        {
            index--;
            result = (char)('A' + index % 26) + result;
            index /= 26;
        }
        return result;
    }

    private sealed record SeedData(
        ApplicationUser User,
        Currency Currency,
        Product Product,
        UnitOfMeasure Unit,
        BusinessPartner Supplier,
        ProductSupplier ProductSupplier);

    private sealed class AllowAllPermissionChecker : IPermissionChecker
    {
        public Task<bool> HasPermissionAsync(
            ClaimsPrincipal principal,
            string resource,
            string action) => Task.FromResult(true);
    }
}
