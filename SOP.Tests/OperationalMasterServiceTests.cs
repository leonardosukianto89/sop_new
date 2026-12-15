using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.MasterData;
using SOPDB.MasterData;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Core;
using SOPMODEL.Entities.Finance;
using SOPMODEL.Entities.MasterData;

namespace SOP.Tests;

public sealed class OperationalMasterServiceTests
{
    [Fact]
    public async Task Updates_operational_masters_and_preserves_version_guards()
    {
        await using var db = CreateDatabase();
        var user = new ApplicationUser
        {
            Id = Guid.NewGuid(), UserName = "administrator",
            FullName = "Administrator", Status = UserStatuses.Active, IsBuiltinAdmin = true
        };
        var company = new Company
        {
            Code = "CMP0001", DisplayName = "Company", LegalName = "Company",
            BaseCurrencyId = Guid.NewGuid(), Timezone = "Asia/Jakarta",
            DefaultLanguage = "id-ID", CreatedBy = user.Id, UpdatedBy = user.Id
        };
        var branch = new Branch
        {
            CompanyId = company.Id, Code = "BR0001", Name = "Old Branch",
            Address = "Old Address"
        };
        var warehouse = new Warehouse
        {
            BranchId = branch.Id, Code = "WH0001", Name = "Old Warehouse",
            Address = "Old Address"
        };
        var department = new Department
        {
            CompanyId = company.Id, BranchId = branch.Id,
            Code = "DP0001", Name = "Old Department"
        };
        var partner = new BusinessPartner
        {
            Code = "BP0001", Name = "Old Partner", PartnerType = "Customer"
        };
        var category = new ProductCategory { Code = "PC0001", Name = "Category" };
        var brand = new ProductBrand { Code = "PB0001", Name = "Brand" };
        var productType = new ProductTypeMaster { Code = "PT0001", Name = "Type" };
        var uomCategory = new UomCategory { Code = "UC0001", Name = "Unit" };
        var unit = new UnitOfMeasure
        {
            UomCategoryId = uomCategory.Id, Code = "UOM001", Name = "Piece",
            Symbol = "PCS", IsReferenceUom = true, FactorToReference = 1
        };
        var product = new Product
        {
            Code = "PR0001", Name = "Old Product", CategoryId = category.Id,
            BrandId = brand.Id, ProductTypeMasterId = productType.Id,
            DefaultUom = unit.Code
        };
        var productUom = new ProductUom
        {
            ProductId = product.Id, UnitOfMeasureId = unit.Id,
            IsBaseUom = true, IsCurrent = true, IsActive = true
        };
        var method = new PaymentMethod
        {
            Code = "PM0001", Name = "Old Method",
            MethodType = PaymentMethodTypes.BankTransfer
        };
        db.AddRange(user, company, branch, warehouse, department, partner,
            category, brand, productType, uomCategory, unit, product, productUom, method);
        db.FieldDefinitions.AddRange(new[] { "name", "partnerType", "taxId", "phone", "email", "address", "isActive" }
            .Select(key => new FieldDefinition { Resource = PermissionResources.BusinessPartner, FieldKey = key, Name = key,
                DataType = "Text", SupportsForm = true, IsActive = true }));
        await db.SaveChangesAsync();
        var service = new OperationalMasterService(
            db, new AllowAllPermissionChecker(), new AuditService(db));
        var principal = Principal(user);

        Assert.True((await service.UpdateBranchAsync(
            new(branch.Id, company.Id, "Main Branch", "New Address", null, null, true),
            principal)).Succeeded);
        Assert.True((await service.UpdateWarehouseAsync(
            new(warehouse.Id, branch.Id, "Main Warehouse", "Physical", "New Address",
                false, true, true), principal)).Succeeded);
        Assert.True((await service.UpdateDepartmentAsync(
            new(department.Id, company.Id, branch.Id, "Finance", "Updated"),
            principal)).Succeeded);
        Assert.True((await service.UpdateBusinessPartnerAsync(
            new(partner.Id, 1, "Partner Baru", "Both", null, null,
                "partner@example.test", "Jakarta", false), principal)).Succeeded);
        Assert.True((await service.UpdateProductAsync(
            new(product.Id, 1, "Product Baru", category.Id, brand.Id,
                productType.Id, unit.Id, "Stock", "None", "FIFO", "FIFO",
                "Updated", 125m, true, true, true), principal)).Succeeded);
        Assert.True((await service.UpdatePaymentMethodAsync(
            new(method.Id, 1, "BANK", "Transfer Baru",
                PaymentMethodTypes.BankTransfer, true, true, true, false,
                false, 1, true, "Updated"), principal)).Succeeded);
        Assert.True((await service.UpdateProductCatalogAsync(
            new("category", category.Id, "Category Baru", null, "Updated",
                "Stock", true, true, true, null, 0, false, false, null),
            principal)).Succeeded);
        Assert.True((await service.UpdateProductCatalogAsync(
            new("brand", brand.Id, "Brand Baru", null, "Updated",
                "Stock", true, true, true, null, 0, false, false, null),
            principal)).Succeeded);
        Assert.True((await service.UpdateProductCatalogAsync(
            new("product-type", productType.Id, "Type Baru", null, null,
                "Stock", true, true, true, null, 0, false, false, null),
            principal)).Succeeded);
        Assert.True((await service.UpdateProductCatalogAsync(
            new("uom-category", uomCategory.Id, "Unit Baru", null, null,
                "Stock", true, true, true, null, 0, false, false, null),
            principal)).Succeeded);
        Assert.True((await service.UpdateProductCatalogAsync(
            new("uom", unit.Id, "Piece Baru", uomCategory.Id, null,
                "Stock", true, true, true, "PC", 2, true, true, 1),
            principal)).Succeeded);

        Assert.Equal("Main Branch", (await db.Branches.FindAsync(branch.Id))!.Name);
        Assert.Equal("Finance", (await db.Departments.FindAsync(department.Id))!.Name);
        Assert.Equal(2, (await db.Branches.FindAsync(branch.Id))!.Version);
        Assert.Equal(2, (await db.Warehouses.FindAsync(warehouse.Id))!.Version);
        Assert.Equal(2, (await db.Departments.FindAsync(department.Id))!.Version);
        Assert.Equal(2, (await db.BusinessPartners.FindAsync(partner.Id))!.Version);
        Assert.False((await db.BusinessPartners.FindAsync(partner.Id))!.IsActive);
        Assert.Equal(2, (await db.Products.FindAsync(product.Id))!.Version);
        Assert.Equal(2, (await db.PaymentMethods.FindAsync(method.Id))!.Version);
        Assert.Equal("Category Baru", (await db.ProductCategories.FindAsync(category.Id))!.Name);
        Assert.Equal("Brand Baru", (await db.ProductBrands.FindAsync(brand.Id))!.Name);
        Assert.Equal("Type Baru", (await db.ProductTypes.FindAsync(productType.Id))!.Name);
        Assert.Equal("Unit Baru", (await db.UomCategories.FindAsync(uomCategory.Id))!.Name);
        Assert.Equal("Piece Baru", (await db.UnitsOfMeasure.FindAsync(unit.Id))!.Name);
        Assert.Equal(2, (await db.ProductCategories.FindAsync(category.Id))!.Version);
        Assert.Equal(2, (await db.ProductBrands.FindAsync(brand.Id))!.Version);
        Assert.Equal(2, (await db.ProductTypes.FindAsync(productType.Id))!.Version);
        Assert.Equal(2, (await db.UomCategories.FindAsync(uomCategory.Id))!.Version);
        Assert.Equal(2, (await db.UnitsOfMeasure.FindAsync(unit.Id))!.Version);

        var staleDepartment = await service.UpdateDepartmentAsync(
            new(department.Id, company.Id, branch.Id, "Stale department", null, ExpectedVersion: 1), principal);
        Assert.False(staleDepartment.Succeeded);
        Assert.Equal("Finance", department.Name);
        var staleBranch = await service.UpdateBranchAsync(
            new(branch.Id, company.Id, "Stale Branch", "Address", null, null,
                false, ExpectedVersion: 1), principal);
        Assert.False(staleBranch.Succeeded);
        Assert.Equal("Main Branch", branch.Name);

        var stale = await service.UpdateBusinessPartnerAsync(
            new(partner.Id, 1, "Stale", "Customer", null, null, null, null),
            principal);
        Assert.False(stale.Succeeded);
        Assert.Contains("berubah", stale.Errors!.Single(), StringComparison.OrdinalIgnoreCase);
    }

    private static ApplicationDbContext CreateDatabase()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N")).Options;
        return new ApplicationDbContext(options);
    }

    private static ClaimsPrincipal Principal(ApplicationUser user) =>
        new(new ClaimsIdentity(
        [
            new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new Claim(ClaimTypes.Name, user.UserName!)
        ], "Test"));

    private sealed class AllowAllPermissionChecker : IPermissionChecker
    {
        public Task<bool> HasPermissionAsync(
            ClaimsPrincipal principal,
            string resource,
            string action) => Task.FromResult(true);
    }
}
