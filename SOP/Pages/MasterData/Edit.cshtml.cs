using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.MasterData;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPMODEL.Entities.Finance;
using SOPDB.Configuration;
using System.Text.Json;

namespace SOP.Pages.MasterData;

public sealed class EditModel(
    ApplicationDbContext db,
    IPermissionChecker permissionChecker,
    IOperationalMasterService service,
    RuntimeFormFields? runtimeFields = null) : PageModel
{
    [BindProperty(SupportsGet = true)] public string Type { get; set; } = string.Empty;
    [BindProperty(SupportsGet = true)] public Guid Id { get; set; }
    [BindProperty] public long ExpectedVersion { get; set; }
    [BindProperty] public InputModel Input { get; set; } = new();
    [BindProperty] public Dictionary<string, string[]> CustomFields { get; set; } = new();
    public RuntimeFieldPanel? PartnerFields { get; private set; }
    public RuntimeFieldPanel? ProductFields { get; private set; }

    public string TypeLabel { get; private set; } = string.Empty;
    public string Resource => ResourceFor(Type);
    public string Code { get; private set; } = string.Empty;
    public IReadOnlyList<Option> Companies { get; private set; } = [];
    public IReadOnlyList<BranchOption> Branches { get; private set; } = [];
    public IReadOnlyList<Option> Categories { get; private set; } = [];
    public IReadOnlyList<Option> Brands { get; private set; } = [];
    public IReadOnlyList<Option> ProductTypes { get; private set; } = [];
    public IReadOnlyList<Option> Units { get; private set; } = [];
    public IReadOnlyList<string> MethodTypes { get; } = PaymentMethodTypes.All;

    public async Task<IActionResult> OnGetAsync()
    {
        NormalizeType();
        if (!await CanEditAsync()) return Forbid();
        await LoadOptionsAsync();
        return await LoadItemAsync() ? Page() : NotFound();
    }

    public async Task<IActionResult> OnPostCoordinatesAsync()
    {
        NormalizeType();
        if (Type != "branch") return NotFound();
        if (!await CanEditAsync()) return Forbid();
        var branch = await db.Branches.AsNoTracking().SingleOrDefaultAsync(x => x.Id == Id);
        if (branch is null) return NotFound();

        var latitude = Input.Latitude;
        var longitude = Input.Longitude;
        if (ModelState.IsValid)
        {
            var result = await service.UpdateBranchAsync(new UpdateBranchCommand(
                branch.Id, branch.CompanyId, branch.Name, branch.Address, branch.Phone,
                branch.Email, branch.IsHeadOffice, branch.IsActive, ExpectedVersion,
                UpdateCoordinates: true, Latitude: latitude, Longitude: longitude), User);
            if (result.Succeeded)
                return RedirectToPage("/MasterData/Overview", new { type = Type, id = Id });
            foreach (var error in result.Errors ?? [])
                ModelState.AddModelError(string.Empty, error);
        }

        await LoadOptionsAsync();
        if (!await LoadItemAsync()) return NotFound();
        Input.Latitude = latitude;
        Input.Longitude = longitude;
        ModelState.Remove(nameof(ExpectedVersion));
        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        NormalizeType();
        if (!await CanEditAsync()) return Forbid();
        await LoadOptionsAsync();
        if (ExpectedVersion <= 0) return BadRequest("ExpectedVersion wajib diisi.");
        string? customPatch = null;
        if (Type == "business-partner")
        {
            var current = await db.BusinessPartners.AsNoTracking().SingleOrDefaultAsync(x => x.Id == Id);
            if (current is null) return NotFound();
            var policy = await new FieldAccessService(db).GetPolicyAsync(User, Resource);
            var form = Request.HasFormContentType ? await Request.ReadFormAsync() : null;
            foreach (var key in form?.Keys.Where(x => x.StartsWith("Input.", StringComparison.Ordinal)) ?? [])
            {
                if (key.Length <= 6) { ModelState.AddModelError("", "Field Business Partner tidak valid."); continue; }
                var field = char.ToLowerInvariant(key[6]) + key[7..];
                if (!policy.CanEdit(field)) ModelState.AddModelError("", "Satu atau lebih field Business Partner tidak dapat diedit.");
            }
            if (form?.ContainsKey("Input.Name") != true) Input.Name = current.Name;
            if (form?.ContainsKey("Input.PartnerType") != true) Input.PartnerType = current.PartnerType;
            if (form?.ContainsKey("Input.TaxId") != true) Input.TaxId = current.TaxId;
            if (form?.ContainsKey("Input.Phone") != true) Input.Phone = current.Phone;
            if (form?.ContainsKey("Input.Email") != true) Input.Email = current.Email;
            if (form?.ContainsKey("Input.Address") != true) Input.Address = current.Address;
            if (form?.ContainsKey("Input.IsActive") != true) Input.IsActive = current.IsActive;
            var bound = await Runtime.BindAsync(User, Resource, CustomFields);
            if (!bound.Succeeded || !ModelState.IsValid)
            {
                foreach (var error in bound.Errors) ModelState.AddModelError("", error);
                await LoadIdentityAsync(); await LoadPartnerFieldsAsync(); return Page();
            }
            customPatch = bound.Json;
        }
        if (Type == "product")
        {
            var bound = await Runtime.BindAsync(User, Resource, CustomFields);
            foreach (var error in bound.Errors) ModelState.AddModelError("", error);
            if (!ModelState.IsValid)
            {
                if (!await LoadIdentityAsync()) return NotFound();
                await LoadProductFieldsAsync();
                return Page();
            }
            customPatch = bound.Json;
        }
        var result = Type switch
        {
            "branch" => await service.UpdateBranchAsync(
                new UpdateBranchCommand(
                    Id, Input.CompanyId, Input.Name, Input.Address ?? string.Empty,
                    Input.Phone, Input.Email, Input.IsHeadOffice, Input.IsActive, ExpectedVersion,
                    UpdateCoordinates: Request.HasFormContentType && Request.Form.ContainsKey("Input.Latitude") &&
                        Request.Form.ContainsKey("Input.Longitude"),
                    Latitude: Input.Latitude, Longitude: Input.Longitude), User),
            "warehouse" => await service.UpdateWarehouseAsync(
                new UpdateWarehouseCommand(
                    Id, Input.BranchId, Input.Name, Input.WarehouseType,
                    Input.Address ?? string.Empty, Input.AllowNegativeStock,
                    Input.IsDefaultReceipt, Input.IsDefaultIssue, Input.IsActive, ExpectedVersion), User),
            "department" => await service.UpdateDepartmentAsync(
                new UpdateDepartmentCommand(
                    Id, Input.CompanyId, Input.OptionalBranchId, Input.Name,
                    Input.InternalNote, Input.IsActive, ExpectedVersion), User),
            "business-partner" => await service.UpdateBusinessPartnerAsync(
                new UpdateBusinessPartnerCommand(
                    Id, ExpectedVersion, Input.Name, Input.PartnerType,
                    Input.TaxId, Input.Phone, Input.Email, Input.Address,
                    Input.IsActive, customPatch), User),
            "product" => await service.UpdateProductAsync(
                new UpdateProductCommand(
                    Id, ExpectedVersion, Input.Name, Input.CategoryId,
                    Input.BrandId, Input.ProductTypeMasterId, Input.BaseUomId,
                    Input.ProductType, Input.TrackingType, Input.ValuationMethod,
                    Input.PickingStrategy, Input.Description, Input.UnitPrice,
                    Input.IsSellable, Input.IsPurchasable, Input.IsInventoryItem,
                    Input.IsActive, customPatch), User),
            "payment-method" => await service.UpdatePaymentMethodAsync(
                new UpdatePaymentMethodCommand(
                    Id, ExpectedVersion, Input.ReferenceCode, Input.Name,
                    Input.MethodType, Input.SupportsInbound, Input.SupportsOutbound,
                    Input.RequiresBankAccount, Input.RequiresInstrument,
                    Input.SupportsGateway, Input.ClearingDays, Input.IsActive,
                    Input.InternalNote), User),
            _ => OperationalMasterResult.Failure("Tipe master tidak mendukung edit.")
        };
        if (!result.Succeeded)
        {
            foreach (var error in result.Errors ?? [])
                ModelState.AddModelError(string.Empty, error);
            if (!await LoadIdentityAsync()) return NotFound();
            if (Type == "business-partner") await LoadPartnerFieldsAsync();
            if (Type == "product") await LoadProductFieldsAsync();
            return Page();
        }

        TempData["Success"] = SOP.Localization.UiText.Get("{0} {1} updated.", SOP.Localization.UiText.Get(TypeLabel), result.Code);
        return RedirectToPage("/MasterData/Overview", new { type = Type, id = Id });
    }

    private async Task<bool> LoadItemAsync()
    {
        var found = Type switch
        {
            "branch" => await LoadBranchAsync(),
            "warehouse" => await LoadWarehouseAsync(),
            "department" => await LoadDepartmentAsync(),
            "business-partner" => await LoadBusinessPartnerAsync(),
            "product" => await LoadProductAsync(),
            "payment-method" => await LoadPaymentMethodAsync(),
            _ => false
        };
        return found;
    }

    private async Task<bool> LoadIdentityAsync()
    {
        var identity = Type switch
        {
            "branch" => await db.Branches.AsNoTracking().Where(x => x.Id == Id)
                .Select(x => new { x.Code }).SingleOrDefaultAsync(),
            "warehouse" => await db.Warehouses.AsNoTracking().Where(x => x.Id == Id)
                .Select(x => new { x.Code }).SingleOrDefaultAsync(),
            "department" => await db.Departments.AsNoTracking().Where(x => x.Id == Id)
                .Select(x => new { x.Code }).SingleOrDefaultAsync(),
            "business-partner" => await db.BusinessPartners.AsNoTracking().Where(x => x.Id == Id)
                .Select(x => new { x.Code }).SingleOrDefaultAsync(),
            "product" => await db.Products.AsNoTracking().Where(x => x.Id == Id)
                .Select(x => new { x.Code }).SingleOrDefaultAsync(),
            "payment-method" => await db.PaymentMethods.AsNoTracking().Where(x => x.Id == Id)
                .Select(x => new { x.Code }).SingleOrDefaultAsync(),
            _ => null
        };
        if (identity is null) return false;
        Code = identity.Code;
        return true;
    }

    private async Task<bool> LoadBranchAsync()
    {
        var item = await db.Branches.AsNoTracking().SingleOrDefaultAsync(x => x.Id == Id);
        if (item is null) return false;
        Code = item.Code;
        ExpectedVersion = item.Version;
        Input = new InputModel
        {
            CompanyId = item.CompanyId, Name = item.Name, Address = item.Address,
            Phone = item.Phone, Email = item.Email, IsHeadOffice = item.IsHeadOffice,
            Latitude = item.Latitude, Longitude = item.Longitude,
            IsActive = item.IsActive
        };
        return true;
    }

    private async Task<bool> LoadWarehouseAsync()
    {
        var item = await db.Warehouses.AsNoTracking().SingleOrDefaultAsync(x => x.Id == Id);
        if (item is null) return false;
        Code = item.Code;
        ExpectedVersion = item.Version;
        Input = new InputModel
        {
            BranchId = item.BranchId, Name = item.Name, WarehouseType = item.WarehouseType,
            Address = item.Address, AllowNegativeStock = item.AllowNegativeStock,
            IsDefaultReceipt = item.IsDefaultReceipt, IsDefaultIssue = item.IsDefaultIssue,
            IsActive = item.IsActive
        };
        return true;
    }

    private async Task<bool> LoadDepartmentAsync()
    {
        var item = await db.Departments.AsNoTracking().SingleOrDefaultAsync(x => x.Id == Id);
        if (item is null) return false;
        Code = item.Code;
        ExpectedVersion = item.Version;
        Input = new InputModel
        {
            CompanyId = item.CompanyId, OptionalBranchId = item.BranchId,
            Name = item.Name, InternalNote = item.InternalNote,
            IsActive = item.IsActive
        };
        return true;
    }

    private async Task<bool> LoadBusinessPartnerAsync()
    {
        var item = await db.BusinessPartners.AsNoTracking().SingleOrDefaultAsync(x => x.Id == Id);
        if (item is null) return false;
        Code = item.Code;
        ExpectedVersion = item.Version;
        Input = new InputModel
        {
            Name = item.Name, PartnerType = item.PartnerType, TaxId = item.TaxId,
            Phone = item.Phone, Email = item.Email, Address = item.Address,
            IsActive = item.IsActive
        };
        await LoadPartnerFieldsAsync(item.CustomData);
        return true;
    }

    private RuntimeFormFields Runtime => runtimeFields ?? RuntimeFormFields.CreateDefault(db, permissionChecker);
    private async Task LoadPartnerFieldsAsync(string? existing = null)
    {
        existing ??= await db.BusinessPartners.AsNoTracking().Where(x => x.Id == Id).Select(x => x.CustomData).SingleOrDefaultAsync();
        PartnerFields = await Runtime.BuildBusinessPartnerAsync(User, "Edit",
            new Dictionary<string, string?> { ["code"] = Code, ["name"] = Input.Name, ["partnerType"] = Input.PartnerType,
                ["taxId"] = Input.TaxId, ["phone"] = Input.Phone, ["email"] = Input.Email, ["address"] = Input.Address,
                ["isActive"] = Input.IsActive ? "true" : "false" }, existing, Id, CustomFields);
    }

    private async Task<bool> LoadProductAsync()
    {
        var item = await db.Products.AsNoTracking().SingleOrDefaultAsync(x => x.Id == Id);
        if (item is null) return false;
        var baseUomId = await db.ProductUoms.AsNoTracking()
            .Where(x => x.ProductId == Id && x.IsCurrent && x.IsBaseUom)
            .Select(x => (Guid?)x.UnitOfMeasureId).SingleOrDefaultAsync();
        Code = item.Code;
        ExpectedVersion = item.Version;
        Input = new InputModel
        {
            Name = item.Name, CategoryId = item.CategoryId ?? Guid.Empty,
            BrandId = item.BrandId ?? Guid.Empty,
            ProductTypeMasterId = item.ProductTypeMasterId ?? Guid.Empty,
            BaseUomId = baseUomId ?? Guid.Empty, ProductType = item.ProductType,
            TrackingType = item.TrackingType, ValuationMethod = item.ValuationMethod,
            PickingStrategy = item.PickingStrategy, Description = item.Description,
            UnitPrice = item.UnitPrice, IsSellable = item.IsSellable,
            IsPurchasable = item.IsPurchasable, IsInventoryItem = item.IsInventoryItem,
            IsActive = item.IsActive
        };
        await LoadProductFieldsAsync(item.CustomData);
        return true;
    }

    private async Task LoadProductFieldsAsync(string? existing = null)
    {
        existing ??= await db.Products.AsNoTracking().Where(x => x.Id == Id).Select(x => x.CustomData).SingleOrDefaultAsync();
        ProductFields = await Runtime.BuildCustomAsync(User, Resource, "Edit", existing, Id,
            JsonSerializer.SerializeToNode(Input, new JsonSerializerOptions(JsonSerializerDefaults.Web))!.AsObject(), CustomFields);
    }

    private async Task<bool> LoadPaymentMethodAsync()
    {
        var item = await db.PaymentMethods.AsNoTracking().SingleOrDefaultAsync(x => x.Id == Id && !x.IsDeleted);
        if (item is null) return false;
        Code = item.Code;
        ExpectedVersion = item.Version;
        Input = new InputModel
        {
            ReferenceCode = item.ReferenceCode, Name = item.Name, MethodType = item.MethodType,
            SupportsInbound = item.SupportsInbound, SupportsOutbound = item.SupportsOutbound,
            RequiresBankAccount = item.RequiresBankAccount,
            RequiresInstrument = item.RequiresInstrument, SupportsGateway = item.SupportsGateway,
            ClearingDays = item.ClearingDays, IsActive = item.IsActive,
            InternalNote = item.InternalNote
        };
        return true;
    }

    private async Task LoadOptionsAsync()
    {
        Companies = await db.Companies.AsNoTracking().Where(x => !x.IsDeleted).OrderBy(x => x.Code)
            .Select(x => new Option(x.Id, x.Code, x.DisplayName)).ToListAsync();
        Branches = await db.Branches.AsNoTracking().Where(x => x.IsActive).OrderBy(x => x.Code)
            .Select(x => new BranchOption(x.Id, x.CompanyId, x.Code, x.Name)).ToListAsync();
        Categories = await db.ProductCategories.AsNoTracking().Where(x => x.IsActive).OrderBy(x => x.Code)
            .Select(x => new Option(x.Id, x.Code, x.Name)).ToListAsync();
        Brands = await db.ProductBrands.AsNoTracking().Where(x => x.IsActive).OrderBy(x => x.Code)
            .Select(x => new Option(x.Id, x.Code, x.Name)).ToListAsync();
        ProductTypes = await db.ProductTypes.AsNoTracking().Where(x => x.IsActive).OrderBy(x => x.Code)
            .Select(x => new Option(x.Id, x.Code, x.Name)).ToListAsync();
        Units = await db.UnitsOfMeasure.AsNoTracking().Where(x => x.IsActive).OrderBy(x => x.Code)
            .Select(x => new Option(x.Id, x.Code, x.Name)).ToListAsync();
    }

    private Task<bool> CanEditAsync() => permissionChecker.HasPermissionAsync(
        User, ResourceFor(Type), PermissionActions.Edit);

    private void NormalizeType()
    {
        Type = Type.Trim().ToLowerInvariant();
        TypeLabel = Type switch
        {
            "branch" => "Branch", "warehouse" => "Warehouse",
            "department" => "Department", "business-partner" => "Business Partner",
            "product" => "Product", "payment-method" => "Payment Method",
            _ => "Master"
        };
    }

    private static string ResourceFor(string type) => type switch
    {
        "branch" => PermissionResources.Branch,
        "warehouse" => PermissionResources.Warehouse,
        "department" => PermissionResources.Department,
        "business-partner" => PermissionResources.BusinessPartner,
        "product" => PermissionResources.Product,
        "payment-method" => PermissionResources.PaymentMethod,
        _ => string.Empty
    };

    public sealed class InputModel
    {
        public Guid CompanyId { get; set; }
        public Guid BranchId { get; set; }
        public Guid? OptionalBranchId { get; set; }
        public string Name { get; set; } = string.Empty;
        public string? Address { get; set; }
        public string? Phone { get; set; }
        public double? Latitude { get; set; }
        public double? Longitude { get; set; }
        public string? Email { get; set; }
        public bool IsHeadOffice { get; set; }
        public string WarehouseType { get; set; } = "Physical";
        public bool AllowNegativeStock { get; set; }
        public bool IsDefaultReceipt { get; set; }
        public bool IsDefaultIssue { get; set; }
        public string? InternalNote { get; set; }
        public string PartnerType { get; set; } = "Customer";
        public string? TaxId { get; set; }
        public Guid CategoryId { get; set; }
        public Guid BrandId { get; set; }
        public Guid ProductTypeMasterId { get; set; }
        public Guid BaseUomId { get; set; }
        public string ProductType { get; set; } = "Stock";
        public string TrackingType { get; set; } = "None";
        public string ValuationMethod { get; set; } = "FIFO";
        public string PickingStrategy { get; set; } = "FIFO";
        public string? Description { get; set; }
        public decimal UnitPrice { get; set; }
        public bool IsSellable { get; set; }
        public bool IsPurchasable { get; set; }
        public bool IsInventoryItem { get; set; }
        public string? ReferenceCode { get; set; }
        public string MethodType { get; set; } = PaymentMethodTypes.BankTransfer;
        public bool SupportsInbound { get; set; }
        public bool SupportsOutbound { get; set; }
        public bool RequiresBankAccount { get; set; }
        public bool RequiresInstrument { get; set; }
        public bool SupportsGateway { get; set; }
        public int ClearingDays { get; set; }
        public bool IsActive { get; set; }
    }

    public sealed record Option(Guid Id, string Code, string Name);
    public sealed record BranchOption(Guid Id, Guid CompanyId, string Code, string Name);
}
