using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using SOPDB.Persistence;
using SOPDB.Services;
using SOPMODEL.Entities.MasterData;

namespace SOP.Tests;

public sealed partial class InventoryPostingServiceTests
{
    [Theory]
    [InlineData("123456789")]
    [InlineData("  123456789  ")]
    public async Task Product_identifier_duplicate_is_normalized_before_duplicate_validation(string value)
    {
        await using var db=CreateDatabase();var seed=await SeedAsync(db,false);
        var unit=new UnitOfMeasure {Code="PCS",Name="Pieces",Symbol="PCS"};
        var productUom=new ProductUom {ProductId=seed.Product.Id,UnitOfMeasureId=unit.Id,IsBaseUom=true,IsInventoryUom=true};
        var existing=new ProductIdentifier {ProductId=seed.Product.Id,ProductUomId=productUom.Id,IdentifierType="Barcode",Value="123456789"};
        db.AddRange(unit,productUom,existing);await db.SaveChangesAsync();
        var page=new SOP.Pages.ProductCatalog.CreateRelationModel(db,new AllowAllPermissionChecker(),new AuditService(db))
        {
            ProductId=seed.Product.Id,Type="identifier",Input=new() {RelatedId=productUom.Id,Value=value},
            PageContext=new PageContext {HttpContext=new DefaultHttpContext {User=Principal(seed.User)}}
        };
        Assert.IsType<PageResult>(await page.OnPostAsync());
        Assert.False(page.ModelState.IsValid);Assert.Equal("123456789",page.Input.Value);
        Assert.Single(await db.ProductIdentifiers.ToListAsync());Assert.Empty(await db.AuditLogs.ToListAsync());
    }

    [Fact]
    public void Unique_database_conflict_is_distinguished_from_other_update_failures()
    {
        Assert.True(DatabaseFailure.IsUniqueViolation(new DbUpdateException("duplicate",new Npgsql.PostgresException("duplicate","ERROR","ERROR","23505"))));
        Assert.False(DatabaseFailure.IsUniqueViolation(new DbUpdateException("foreign key",new Npgsql.PostgresException("foreign key","ERROR","ERROR","23503"))));
    }
}
