using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;
using SOPAPPLICATION.Security;
using SOPAPPLICATION.MasterData;
using SOPAPPLICATION.Purchasing;
using SOPDB.Configuration;
using SOPMODEL.Entities.Core;
using SOPMODEL.Entities.Finance;
using SOPMODEL.Entities.MasterData;

namespace SOP.Pages.MasterData;

public sealed partial class OverviewModel(
    ApplicationDbContext db,
    IPermissionChecker permissionChecker,
    UiPreferenceService uiPreferences,
    IFieldAccessService? fieldAccessService = null,
    RuntimeFormFields? runtimeFields = null,
    ISupplierRefundService? supplierRefunds = null,
    IDistributionMasterService? distributionService = null) : PageModel
{
    [BindProperty(SupportsGet = true)] public string Type { get; set; } = string.Empty;
    public Guid Id { get; private set; }
    public string Title { get; private set; } = string.Empty;
    public string Code { get; private set; } = string.Empty;
    public string Resource { get; private set; } = string.Empty;
    public string TypeLabel { get; private set; } = string.Empty;
    public string StatusLabel { get; private set; } = "Aktif";
    public string StatusCss { get; private set; } = "status-active";
    public IReadOnlyList<OverviewField> Fields { get; private set; } = [];
    public IReadOnlyList<RelationTab> Relations { get; private set; } = [];
    public bool CanEditCompany { get; private set; }
    public bool CanEditCurrency { get; private set; }
    public bool CanEditBank { get; private set; }
    public bool CanEditPaymentTerm { get; private set; }
    public bool CanEditFinanceAccount { get; private set; }
    public bool CanEditFinanceAccountSubtype { get; private set; }
    public bool CanEditBusinessPartnerGroup { get; private set; }
    public bool CanEditHolidayCalendar { get; private set; }
    public bool CanEditPaymentMethod { get; private set; }
    public bool CanEditOperationalMaster { get; private set; }
    public bool CanReviewSupplierQualification { get; private set; }
    public IReadOnlyList<SupplierRefundSource>? RefundSources { get; private set; }
    public RuntimeFieldPanel? PartnerFields { get; private set; }
    public RuntimeFieldPanel? ProductCustomFields { get; private set; }
    public int PageSize { get; private set; }

    public async Task<IActionResult> OnGetAsync(Guid id)
    {
        Type = Type.Trim().ToLowerInvariant();
        Id = id;
        Resource = ResourceFor(Type);
        TypeLabel = TypeLabelFor(Type);
        if (string.IsNullOrWhiteSpace(Resource) ||
            !await CanViewAsync(Resource))
        {
            return Forbid();
        }

        var loaded = Type switch
        {
            "company" => await LoadCompanyAsync(id),
            "branch" => await LoadBranchAsync(id),
            "warehouse" => await LoadWarehouseAsync(id),
            "department" => await LoadDepartmentAsync(id),
            "business-partner" => await LoadPartnerAsync(id),
            "business-partner-group" =>
                await LoadBusinessPartnerGroupAsync(id),
            "holiday-calendar" => await LoadHolidayCalendarAsync(id),
            "product" => await LoadProductAsync(id),
            "currency" => await LoadCurrencyAsync(id),
            "bank" => await LoadBankAsync(id),
            "payment-term" => await LoadPaymentTermAsync(id),
            "payment-method" => await LoadPaymentMethodAsync(id),
            "finance-account" => await LoadFinanceAccountAsync(id),
            "finance-account-subtype" =>
                await LoadFinanceAccountSubtypeAsync(id),
            _ => false
        };
        if (!loaded) return NotFound();
        if (Type is "product" or "business-partner") await LoadProfileAsync(id);

        PageSize = await uiPreferences.GetListPageSizeAsync();
        CanEditCompany = Type == "company" &&
            await permissionChecker.HasPermissionAsync(
                User, PermissionResources.Company, PermissionActions.Edit);
        CanEditCurrency = Type == "currency" &&
            await permissionChecker.HasPermissionAsync(
                User, PermissionResources.Currency, PermissionActions.Edit);
        CanEditBank = Type == "bank" &&
            await permissionChecker.HasPermissionAsync(
                User, PermissionResources.Bank, PermissionActions.Edit);
        CanEditPaymentTerm = Type == "payment-term" &&
            await permissionChecker.HasPermissionAsync(
                User,
                PermissionResources.PaymentTerm,
                PermissionActions.Edit);
        CanEditFinanceAccount = Type == "finance-account" &&
            await permissionChecker.HasPermissionAsync(
                User,
                PermissionResources.FinanceAccount,
                PermissionActions.Edit);
        CanEditFinanceAccountSubtype =
            Type == "finance-account-subtype" &&
            await permissionChecker.HasPermissionAsync(
                User,
                PermissionResources.FinanceAccount,
                PermissionActions.Edit);
        CanEditBusinessPartnerGroup =
            Type == "business-partner-group" &&
            await permissionChecker.HasPermissionAsync(
                User,
                PermissionResources.BusinessPartnerGroup,
                PermissionActions.Edit);
        CanEditHolidayCalendar =
            Type == "holiday-calendar" &&
            await permissionChecker.HasPermissionAsync(
                User,
                PermissionResources.HolidayCalendar,
                PermissionActions.Edit);
        CanEditPaymentMethod =
            Type == "payment-method" &&
            await permissionChecker.HasPermissionAsync(
                User,
                PermissionResources.PaymentMethod,
                PermissionActions.Edit);
        CanEditOperationalMaster =
            (Type is "branch" or "warehouse" or "department" or
                "business-partner" or "product" or "payment-method") &&
            await permissionChecker.HasPermissionAsync(
                User, Resource, PermissionActions.Edit);
        return Page();
    }

    private async Task<bool> LoadCompanyAsync(Guid id)
    {
        var item = await db.Companies.AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == id && !x.IsDeleted);
        if (item is null) return false;

        Title = item.DisplayName;
        Code = item.Code;
        StatusLabel = item.IsActive ? "Aktif" : "Tidak Aktif";
        StatusCss = item.IsActive ? "status-active" : "status-disabled";

        var baseCurrency = await db.Currencies.AsNoTracking()
            .SingleOrDefaultAsync(x =>
                x.Id == item.BaseCurrencyId);
        var canOpenCurrency = baseCurrency is not null &&
            await CanViewAsync(PermissionResources.Currency);
        Fields =
        [
            Field("Nama legal", item.LegalName),
            Field("Kode referensi", item.ReferenceCode),
            Field("Bentuk usaha", item.BusinessEntityType),
            Field("NPWP", item.TaxId),
            canOpenCurrency
                ? RelatedField(
                    "Mata uang dasar",
                    $"{baseCurrency!.CurrencyCode} · {baseCurrency.Name}",
                    "/MasterData/Overview", "currency", baseCurrency!.Id)
                : Field("Mata uang dasar", baseCurrency?.CurrencyCode),
            Field("Zona waktu", item.Timezone),
            Field("Bahasa", item.DefaultLanguage),
            Field("Alamat", item.Address),
            Field("Telepon", item.Phone),
            Field("Email", item.Email),
            Field("Website", item.Website)
        ];

        var relations = new List<RelationTab>();
        if (await CanViewAsync(PermissionResources.Branch))
        {
            var canCreateBranch = await permissionChecker.HasPermissionAsync(
                User, PermissionResources.Branch, PermissionActions.Create);
            var branches = await db.Branches.AsNoTracking()
                .Where(x => x.CompanyId == id && x.IsActive)
                .OrderBy(x => x.Code)
                .ToListAsync();
            relations.Add(Relation(
                "branch", "Branch", "Daftar branch yang berada di bawah company ini.",
                branches.Select(x => MasterRow(
                    x.Id, x.Code, x.Name,
                    x.IsHeadOffice ? "Head Office" : "Branch",
                    x.Address, "branch")),
                canCreateBranch
                    ? new RelationAction(
                        "/MasterData/CreateBranch", "Tambah Branch", "company", id)
                    : null));
        }
        if (await CanViewAsync(PermissionResources.Department))
        {
            var canCreateDepartment = await permissionChecker.HasPermissionAsync(
                User, PermissionResources.Department, PermissionActions.Create);
            var departments = await db.Departments.AsNoTracking()
                .Where(x => x.CompanyId == id && x.IsActive)
                .OrderBy(x => x.Code)
                .ToListAsync();
            relations.Add(Relation(
                "department", "Department", "Daftar department yang dimiliki company.",
                departments.Select(x => MasterRow(
                    x.Id, x.Code, x.Name, "Department",
                    x.InternalNote, "department")),
                canCreateDepartment
                    ? new RelationAction(
                        "/MasterData/CreateDepartment", "Tambah Department", "company", id)
                    : null));
        }
        if (await CanViewAsync(PermissionResources.User))
        {
            var canOpenUser = await permissionChecker.HasPermissionAsync(
                User, PermissionResources.User, PermissionActions.Edit);
            var canCreateUser = await permissionChecker.HasPermissionAsync(
                User, PermissionResources.User, PermissionActions.Create);
            var users = await db.Users.AsNoTracking()
                .Where(x => !x.IsDeleted)
                .OrderBy(x => x.UserName)
                .ToListAsync();
            relations.Add(Relation(
                "user", "User", "Daftar user pada single-tenant company ini.",
                users.Select(x => new RelationRow(
                    x.Id, x.UserName ?? "-", x.FullName, x.Status,
                    x.Email ?? "-", canOpenUser ? "/Users/Edit" : null, null)),
                canCreateUser
                    ? new RelationAction(
                        "/Users/Create", "Tambah User", "company", id)
                    : null));
        }
        await AddHolidayCalendarRelationsAsync(
            relations,
            companyId: id,
            branchId: null,
            parentType: "company",
            parentId: id);

        Relations = relations;
        return true;
    }

    private async Task<bool> LoadBranchAsync(Guid id)
    {
        var item = await db.Branches.AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == id);
        if (item is null) return false;

        var company = await db.Companies.AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == item.CompanyId && !x.IsDeleted);
        var canOpenCompany = company is not null &&
            await CanViewAsync(PermissionResources.Company);
        Title = item.Name;
        Code = item.Code;
        StatusLabel = item.IsActive ? "Aktif" : "Tidak Aktif";
        StatusCss = item.IsActive ? "status-active" : "status-disabled";
        Fields =
        [
            canOpenCompany
                ? RelatedField("Company", $"{company!.Code} · {company.DisplayName}",
                    "/MasterData/Overview", "company", company.Id)
                : Field("Company", company is null
                    ? null
                    : $"{company.Code} · {company.DisplayName}"),
            Field("Tipe", item.IsHeadOffice ? "Head Office" : "Branch"),
            Field("Alamat", item.Address),
            Field("Telepon", item.Phone),
            Field("Email", item.Email),
            Field("Latitude", item.Latitude?.ToString()),
            Field("Longitude", item.Longitude?.ToString())
        ];

        var relations = new List<RelationTab>();
        if (canOpenCompany)
        {
            relations.Add(Relation(
                "company", "Company", "Company induk untuk branch ini.",
                [MasterRow(company!.Id, company.Code, company.DisplayName,
                    company.LegalName, company.Timezone, "company")]));
        }
        if (await CanViewAsync(PermissionResources.Warehouse))
        {
            var canCreateWarehouse = await permissionChecker.HasPermissionAsync(
                User, PermissionResources.Warehouse, PermissionActions.Create);
            var warehouses = await db.Warehouses.AsNoTracking()
                .Where(x => x.BranchId == id && x.IsActive)
                .OrderBy(x => x.Code)
                .ToListAsync();
            relations.Add(Relation(
                "warehouse", "Warehouse", "Daftar warehouse yang berada di branch ini.",
                warehouses.Select(x => MasterRow(
                    x.Id, x.Code, x.Name, x.WarehouseType,
                    x.Address, "warehouse")),
                canCreateWarehouse
                    ? new RelationAction(
                        "/MasterData/CreateWarehouse", "Tambah Warehouse", "branch", id)
                    : null));
        }
        if (await CanViewAsync(PermissionResources.Department))
        {
            var canCreateDepartment = await permissionChecker.HasPermissionAsync(
                User, PermissionResources.Department, PermissionActions.Create);
            var departments = await db.Departments.AsNoTracking()
                .Where(x => x.BranchId == id && x.IsActive)
                .OrderBy(x => x.Code)
                .ToListAsync();
            relations.Add(Relation(
                "department", "Department", "Daftar department yang ditetapkan ke branch ini.",
                departments.Select(x => MasterRow(
                    x.Id, x.Code, x.Name, "Department",
                    x.InternalNote, "department")),
                canCreateDepartment
                    ? new RelationAction(
                        "/MasterData/CreateDepartment", "Tambah Department", "branch", id)
                    : null));
        }
        if (await CanViewAsync(PermissionResources.User))
        {
            var canOpenUser = await permissionChecker.HasPermissionAsync(
                User, PermissionResources.User, PermissionActions.Edit);
            var canCreateUser = await permissionChecker.HasPermissionAsync(
                User, PermissionResources.User, PermissionActions.Create);
            var users = await db.Users.AsNoTracking()
                .Where(x => x.DefaultBranchId == id && !x.IsDeleted)
                .OrderBy(x => x.UserName)
                .ToListAsync();
            relations.Add(Relation(
                "user", "User", "User yang memakai branch ini sebagai default branch.",
                users.Select(x => new RelationRow(
                    x.Id, x.UserName ?? "-", x.FullName, x.Status,
                    x.Email ?? "-", canOpenUser ? "/Users/Edit" : null, null)),
                canCreateUser
                    ? new RelationAction(
                        "/Users/Create", "Tambah User", "branch", id)
                    : null));
        }
        await AddPriceListHeaderRelationsAsync(
            relations,
            branchId: id,
            createParentType: "branch");
        await AddHolidayCalendarRelationsAsync(
            relations,
            companyId: item.CompanyId,
            branchId: id,
            parentType: "branch",
            parentId: id);

        Relations = relations;
        return true;
    }

    private async Task<bool> LoadHolidayCalendarAsync(Guid id)
    {
        var item = await db.HolidayCalendarEvents.AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == id && !x.IsDeleted);
        if (item is null) return false;

        var company = await db.Companies.AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == item.CompanyId && !x.IsDeleted);
        var branch = item.BranchId.HasValue
            ? await db.Branches.AsNoTracking()
                .SingleOrDefaultAsync(x =>
                    x.Id == item.BranchId.Value &&
                    x.IsActive)
            : null;
        var canOpenCompany = company is not null &&
            await CanViewAsync(PermissionResources.Company);
        var canOpenBranch = branch is not null &&
            await CanViewAsync(PermissionResources.Branch);

        Title = item.Name;
        Code = item.Code;
        StatusLabel = item.IsActive ? "Aktif" : "Tidak Aktif";
        StatusCss = item.IsActive ? "status-active" : "status-disabled";
        Fields =
        [
            Field("Kode referensi", item.ReferenceCode),
            canOpenCompany
                ? RelatedField(
                    "Company",
                    $"{company!.Code} \u00B7 {company.DisplayName}",
                    "/MasterData/Overview",
                    "company",
                    company.Id)
                : Field(
                    "Company",
                    company is null
                        ? null
                        : $"{company.Code} \u00B7 {company.DisplayName}"),
            branch is null
                ? Field("Branch", "Company-level")
                : canOpenBranch
                    ? RelatedField(
                        "Branch",
                        $"{branch.Code} \u00B7 {branch.Name}",
                        "/MasterData/Overview",
                        "branch",
                        branch.Id)
                    : Field("Branch", $"{branch.Code} \u00B7 {branch.Name}"),
            Field("Tanggal", item.HolidayDate.ToString("yyyy-MM-dd")),
            Field("Tipe", item.HolidayType),
            Field("Berulang tahunan", item.IsRecurringAnnual ? "Ya" : "Tidak"),
            Field("Deskripsi", item.Description)
        ];

        var relations = new List<RelationTab>();
        if (canOpenCompany && company is not null)
        {
            relations.Add(Relation(
                "company",
                "Company",
                "Company pemilik calendar event ini.",
                [MasterRow(
                    company.Id,
                    company.Code,
                    company.DisplayName,
                    company.LegalName,
                    company.Timezone,
                    "company")]));
        }
        if (canOpenBranch && branch is not null)
        {
            relations.Add(Relation(
                "branch",
                "Branch",
                "Branch khusus untuk calendar event ini.",
                [MasterRow(
                    branch.Id,
                    branch.Code,
                    branch.Name,
                    branch.IsHeadOffice ? "Head Office" : "Branch",
                    branch.Address,
                    "branch")]));
        }
        Relations = relations;
        return true;
    }

    private async Task<bool> LoadWarehouseAsync(Guid id)
    {
        var item = await db.Warehouses.AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == id);
        if (item is null) return false;

        var branch = await db.Branches.AsNoTracking()
            .SingleAsync(x => x.Id == item.BranchId);
        Title = item.Name;
        Code = item.Code;
        StatusLabel = item.IsActive ? "Aktif" : "Tidak Aktif";
        StatusCss = item.IsActive ? "status-active" : "status-disabled";
        var canOpenBranch = await CanViewAsync(PermissionResources.Branch);
        Fields =
        [
            canOpenBranch
                ? RelatedField("Branch", $"{branch.Code} · {branch.Name}",
                    "/MasterData/Overview", "branch", branch.Id)
                : Field("Branch", $"{branch.Code} · {branch.Name}"),
            Field("Tipe", item.WarehouseType),
            Field("Alamat", item.Address),
            Field("Stok negatif", item.AllowNegativeStock ? "Diizinkan" : "Tidak"),
            Field("Default receipt", item.IsDefaultReceipt ? "Ya" : "Tidak"),
            Field("Default issue", item.IsDefaultIssue ? "Ya" : "Tidak")
        ];

        var relations = new List<RelationTab>();
        if (canOpenBranch)
        {
            relations.Add(Relation(
                "branch", "Branch", "Branch induk untuk warehouse ini.",
                [MasterRow(branch.Id, branch.Code, branch.Name,
                    branch.IsHeadOffice ? "Head Office" : "Branch",
                    branch.Address, "branch")]));
        }
        if (await CanViewAsync(PermissionResources.Product))
        {
            var locations = await (
                from location in db.WarehouseProductLocations.AsNoTracking()
                join product in db.Products.AsNoTracking()
                    on location.ProductId equals product.Id
                where location.WarehouseId == id && location.IsActive && product.IsActive
                orderby product.Code
                select new
                {
                    product.Id,
                    product.Code,
                    product.Name,
                    location.Shelf,
                    location.IsDefaultReceipt,
                    location.IsDefaultIssue
                }).ToListAsync();
            var canAssign = await permissionChecker.HasPermissionAsync(
                User, PermissionResources.Warehouse, PermissionActions.Edit);
            relations.Add(Relation(
                "product-location", "Product & Shelf",
                "Product inventory yang disimpan pada warehouse beserta lokasi shelf default.",
                locations.Select(x => new RelationRow(
                    x.Id, x.Code, x.Name, $"Shelf {x.Shelf}",
                    $"Receipt {(x.IsDefaultReceipt ? "Ya" : "Tidak")} · Issue {(x.IsDefaultIssue ? "Ya" : "Tidak")}",
                    "/MasterData/Overview", "product")),
                canAssign
                    ? new RelationAction(
                        "/MasterData/AssignWarehouseProduct", "Tambah Product & Shelf", "warehouse", id)
                    : null));
        }
        if (await CanViewAsync(PermissionResources.User))
        {
            var canOpenUser = await permissionChecker.HasPermissionAsync(
                User, PermissionResources.User, PermissionActions.Edit);
            var canCreateUser = await permissionChecker.HasPermissionAsync(
                User, PermissionResources.User, PermissionActions.Create);
            var users = await db.Users.AsNoTracking()
                .Where(x => x.DefaultWarehouseId == id && !x.IsDeleted)
                .OrderBy(x => x.UserName)
                .ToListAsync();
            relations.Add(Relation(
                "user", "User", "User yang memakai warehouse ini sebagai default warehouse.",
                users.Select(x => new RelationRow(
                    x.Id, x.UserName ?? "-", x.FullName, x.Status,
                    x.Email ?? "-", canOpenUser ? "/Users/Edit" : null, null)),
                canCreateUser
                    ? new RelationAction(
                        "/Users/Create", "Tambah User", "warehouse", id)
                    : null));
        }

        Relations = relations;
        return true;
    }

    private async Task<bool> LoadDepartmentAsync(Guid id)
    {
        var item = await db.Departments.AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == id);
        if (item is null) return false;

        var manager = item.ManagerUserId.HasValue
            ? await db.Users.AsNoTracking()
                .SingleOrDefaultAsync(x => x.Id == item.ManagerUserId && !x.IsDeleted)
            : null;
        var branch = item.BranchId.HasValue
            ? await db.Branches.AsNoTracking()
                .SingleOrDefaultAsync(x => x.Id == item.BranchId && x.IsActive)
            : null;
        var company = await db.Companies.AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == item.CompanyId && !x.IsDeleted);
        var canOpenCompany = company is not null &&
            await CanViewAsync(PermissionResources.Company);
        var canOpenBranch = branch is not null &&
            await CanViewAsync(PermissionResources.Branch);
        var canOpenManager = manager is not null &&
            await permissionChecker.HasPermissionAsync(
                User, PermissionResources.User, PermissionActions.Edit);

        Title = item.Name;
        Code = item.Code;
        StatusLabel = item.IsActive ? "Aktif" : "Tidak Aktif";
        StatusCss = item.IsActive ? "status-active" : "status-disabled";
        Fields =
        [
            canOpenCompany
                ? RelatedField("Company", $"{company!.Code} · {company.DisplayName}",
                    "/MasterData/Overview", "company", company.Id)
                : Field("Company", company is null
                    ? null
                    : $"{company.Code} · {company.DisplayName}"),
            canOpenBranch
                ? RelatedField("Branch", $"{branch!.Code} · {branch.Name}",
                    "/MasterData/Overview", "branch", branch.Id)
                : Field("Branch", branch is null ? null : $"{branch.Code} · {branch.Name}"),
            canOpenManager
                ? RelatedField("Manager", manager!.FullName,
                    "/Users/Edit", null, manager.Id)
                : Field("Manager", manager?.FullName),
            Field("Catatan", item.InternalNote)
        ];

        var relations = new List<RelationTab>();
        if (canOpenCompany)
        {
            relations.Add(Relation(
                "company", "Company", "Company yang memiliki department ini.",
                [MasterRow(company!.Id, company.Code, company.DisplayName,
                    company.LegalName, company.Timezone, "company")]));
        }
        if (canOpenBranch)
        {
            relations.Add(Relation(
                "branch", "Branch", "Branch yang menaungi department ini.",
                [MasterRow(branch!.Id, branch.Code, branch.Name,
                    branch.IsHeadOffice ? "Head Office" : "Branch",
                    branch.Address, "branch")]));
        }
        if (manager is not null && await CanViewAsync(PermissionResources.User))
        {
            relations.Add(Relation(
                "manager", "Manager", "User yang ditetapkan sebagai manager department.",
                [new RelationRow(
                    manager.Id, manager.UserName ?? "-", manager.FullName,
                    manager.Status, manager.Email ?? "-",
                    canOpenManager ? "/Users/Edit" : null, null)]));
        }

        Relations = relations;
        return true;
    }

    private async Task<bool> LoadPartnerAsync(Guid id)
    {
        var item = await db.BusinessPartners.AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == id);
        if (item is null) return false;

        var policy = await (fieldAccessService ?? new FieldAccessService(db))
            .GetPolicyAsync(User, PermissionResources.BusinessPartner);
        Title = policy.Protect("name",item.Name) ?? "Business Partner";
        Code = policy.Protect("code",item.Code) ?? "-";
        StatusLabel = item.IsActive ? "Aktif" : "Tidak Aktif";
        StatusCss = item.IsActive ? "status-active" : "status-disabled";
        PartnerFields = await (runtimeFields ?? RuntimeFormFields.CreateDefault(db, permissionChecker, fieldAccessService))
            .BuildBusinessPartnerAsync(User, "View", new Dictionary<string, string?>
            { ["code"] = item.Code, ["name"] = item.Name, ["partnerType"] = item.PartnerType, ["taxId"] = item.TaxId,
                ["phone"] = item.Phone, ["email"] = item.Email, ["address"] = item.Address,
                ["isActive"] = item.IsActive ? "true" : "false" }, item.CustomData, id);
        var customerGroup = item.CustomerGroupId.HasValue
            ? await db.BusinessPartnerGroups.AsNoTracking()
                .SingleOrDefaultAsync(x =>
                    x.Id == item.CustomerGroupId.Value &&
                    !x.IsDeleted)
            : null;
        var supplierGroup = item.SupplierGroupId.HasValue
            ? await db.BusinessPartnerGroups.AsNoTracking()
                .SingleOrDefaultAsync(x =>
                    x.Id == item.SupplierGroupId.Value &&
                    !x.IsDeleted)
            : null;
        var canOpenGroup =
            await CanViewAsync(PermissionResources.BusinessPartnerGroup);
        Fields =
        [
            Field("Tipe partner", item.PartnerType),
            Field("NPWP", item.TaxId),
            Field("Telepon", item.Phone),
            Field("Email", item.Email),
            Field("Alamat", item.Address),
            customerGroup is not null && canOpenGroup
                ? RelatedField(
                    "Customer Group",
                    $"{customerGroup.Code} · {customerGroup.Name}",
                    "/MasterData/Overview",
                    "business-partner-group",
                    customerGroup.Id)
                : Field("Customer Group", customerGroup?.Code),
            supplierGroup is not null && canOpenGroup
                ? RelatedField(
                    "Supplier Group",
                    $"{supplierGroup.Code} · {supplierGroup.Name}",
                    "/MasterData/Overview",
                    "business-partner-group",
                    supplierGroup.Id)
                : Field("Supplier Group", supplierGroup?.Code)
        ];

        var fieldKeys = new Dictionary<string,string>
        {
            ["Tipe partner"]="partnerType",["NPWP"]="taxId",["Telepon"]="phone",
            ["Email"]="email",["Alamat"]="address",["Customer Group"]="customerGroupId",["Supplier Group"]="supplierGroupId"
        };
        Fields = Fields.Where(x=>!fieldKeys.TryGetValue(x.Label,out var key)||policy.IsFormVisible(key))
            .Select(x=>fieldKeys.TryGetValue(x.Label,out var key)?x with {Value=policy.Protect(key,x.Value) ?? "-"}:x).ToList();

        var relations = new List<RelationTab>();
        await AddBusinessPartnerGroupAssignmentRelationAsync(
            relations,
            item);
        if (await CanViewAsync(PermissionResources.Opportunity))
        {
            var rows = await db.Opportunities.AsNoTracking()
                .Where(x => x.BusinessPartnerId == id)
                .OrderBy(x => x.Number)
                .ToListAsync();
            relations.Add(Relation(
                "opportunity", "Opportunity", "Opportunity yang memakai business partner ini.",
                rows.Select(x => new RelationRow(
                    x.Id, x.Number, x.Title, x.Stage,
                    $"{x.Status} · {x.ExpectedCloseDate:dd MMM yyyy}", null, null))));
        }
        if (await CanViewAsync(PermissionResources.Quotation))
        {
            var rows = await db.Quotations.AsNoTracking()
                .Where(x => x.CustomerId == id)
                .OrderBy(x => x.Number)
                .ToListAsync();
            relations.Add(Relation(
                "quotation", "Quotation", "Quotation yang dibuat untuk business partner ini.",
                rows.Select(x => new RelationRow(
                    x.Id, x.Number, $"Quotation {x.Number}", x.Status,
                    $"{x.QuotationDate:dd MMM yyyy} · {x.GrandTotal:N2}", null, null))));
        }
        if (await CanViewAsync(PermissionResources.SalesOrder))
        {
            var rows = await db.SalesOrders.AsNoTracking()
                .Where(x => x.CustomerId == id)
                .OrderBy(x => x.Number)
                .ToListAsync();
            relations.Add(Relation(
                "sales-order", "Sales Order", "Sales order yang dibuat untuk business partner ini.",
                rows.Select(x => new RelationRow(
                    x.Id, x.Number, $"Sales Order {x.Number}", x.Status,
                    $"{x.OrderDate:dd MMM yyyy} · {x.GrandTotal:N2}", null, null))));
        }

        await AddPartnerBankAccountRelationAsync(
            relations,
            businessPartnerId: id,
            createParentType: "business-partner");
        await AddSupplierPriceListRelationsAsync(
            relations,
            item.Id,
            item.PartnerType is "Supplier" or "Both");
        CanReviewSupplierQualification = item.PartnerType is "Supplier" or "Both" &&
            await CanViewAsync(PermissionResources.SupplierQualification);
        if (item.PartnerType is "Supplier" or "Both")
            await LoadRefundSourcesAsync(supplierId: item.Id);

        Relations = relations;
        return true;
    }

    private async Task<bool> LoadBusinessPartnerGroupAsync(Guid id)
    {
        var item = await db.BusinessPartnerGroups.AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == id && !x.IsDeleted);
        if (item is null) return false;

        Title = item.Name;
        Code = item.Code;
        StatusLabel = item.IsActive ? "Aktif" : "Tidak Aktif";
        StatusCss = item.IsActive ? "status-active" : "status-disabled";

        var salesPriceList = item.SalesPriceListId.HasValue
            ? await db.SalesPriceLists.AsNoTracking()
                .SingleOrDefaultAsync(x =>
                    x.Id == item.SalesPriceListId.Value &&
                    !x.IsDeleted)
            : null;
        var purchasePriceList = item.PurchasePriceListId.HasValue
            ? await db.PurchasePriceLists.AsNoTracking()
                .SingleOrDefaultAsync(x =>
                    x.Id == item.PurchasePriceListId.Value &&
                    !x.IsDeleted)
            : null;
        var paymentTerm = item.PaymentTermId.HasValue
            ? await db.PaymentTerms.AsNoTracking()
                .SingleOrDefaultAsync(x =>
                    x.Id == item.PaymentTermId.Value &&
                    !x.IsDeleted)
            : null;
        var canOpenSalesPriceList =
            await CanViewAsync(PermissionResources.SalesPriceList);
        var canOpenPurchasePriceList =
            await CanViewAsync(PermissionResources.PurchasePriceList);
        var canOpenPaymentTerm =
            await CanViewAsync(PermissionResources.PaymentTerm);

        Fields =
        [
            Field("Jenis Group", item.GroupKind),
            Field("Kode Referensi", item.ReferenceCode),
            salesPriceList is not null && canOpenSalesPriceList
                ? RelatedField(
                    "Sales Price List",
                    $"{salesPriceList.Code} · {salesPriceList.Name}",
                    "/PriceLists/Overview",
                    null,
                    salesPriceList.Id,
                    PriceListKinds.Sales)
                : Field("Sales Price List", salesPriceList?.Code),
            purchasePriceList is not null && canOpenPurchasePriceList
                ? RelatedField(
                    "Purchase Price List",
                    $"{purchasePriceList.Code} · {purchasePriceList.Name}",
                    "/PriceLists/Overview",
                    null,
                    purchasePriceList.Id,
                    PriceListKinds.Purchase)
                : Field("Purchase Price List", purchasePriceList?.Code),
            paymentTerm is not null && canOpenPaymentTerm
                ? RelatedField(
                    "Payment Term",
                    $"{paymentTerm.Code} · {paymentTerm.Name}",
                    "/MasterData/Overview",
                    "payment-term",
                    paymentTerm.Id)
                : Field("Payment Term", paymentTerm?.Code),
            Field("Catatan Internal", item.InternalNote)
        ];

        var relations = new List<RelationTab>();
        if (await CanViewAsync(PermissionResources.BusinessPartner))
        {
            var partners = await db.BusinessPartners.AsNoTracking()
                .Where(x =>
                    x.IsActive &&
                    (item.GroupKind == BusinessPartnerGroupKinds.Customer
                        ? x.CustomerGroupId == item.Id
                        : x.SupplierGroupId == item.Id))
                .OrderBy(x => x.Code)
                .ToListAsync();
            var canAssign =
                await permissionChecker.HasPermissionAsync(
                    User,
                    PermissionResources.BusinessPartnerGroup,
                    PermissionActions.Edit) &&
                await permissionChecker.HasPermissionAsync(
                    User,
                    PermissionResources.BusinessPartner,
                    PermissionActions.Edit);
            relations.Add(Relation(
                "business-partner",
                "Business Partner",
                "Partner aktif yang memakai default komersial dari group ini.",
                partners.Select(x => MasterRow(
                    x.Id,
                    x.Code,
                    x.Name,
                    x.PartnerType,
                    x.Email ?? x.Phone ?? "-",
                    "business-partner")),
                canAssign
                    ? new RelationAction(
                        "/BusinessPartnerGroups/AssignPartner",
                        "Tambah Partner",
                        "business-partner-group",
                        item.Id,
                        item.GroupKind)
                    : null));
        }

        Relations = relations;
        return true;
    }

    private async Task<bool> LoadProductAsync(Guid id)
    {
        var item = await db.Products.AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == id);
        if (item is null) return false;
        var access = fieldAccessService ?? new FieldAccessService(db);
        var productPolicy = await access.GetPolicyAsync(User, PermissionResources.Product,
            auditUnmasked: true, contextEntityId: id.ToString());
        StatusLabel = item.IsActive ? "Aktif" : "Tidak Aktif";
        StatusCss = item.IsActive ? "status-active" : "status-disabled";
        var category = item.CategoryId.HasValue
            ? await db.ProductCategories.AsNoTracking()
                .Where(x => x.Id == item.CategoryId)
                .Select(x => new { x.Id, x.Code, x.Name }).FirstOrDefaultAsync()
            : null;
        var brand = item.BrandId.HasValue
            ? await db.ProductBrands.AsNoTracking()
                .Where(x => x.Id == item.BrandId)
                .Select(x => new { x.Id, x.Code, x.Name }).FirstOrDefaultAsync()
            : null;
        var productType = item.ProductTypeMasterId.HasValue
            ? await db.ProductTypes.AsNoTracking()
                .Where(x => x.Id == item.ProductTypeMasterId)
                .Select(x => new { x.Id, x.Code, x.Name }).FirstOrDefaultAsync()
            : null;
        var baseUom = await db.UnitsOfMeasure.AsNoTracking()
            .Where(x => x.Code == item.DefaultUom && x.IsActive)
            .Select(x => new { x.Id, x.Code, x.Name })
            .FirstOrDefaultAsync();

        Title = item.Name;
        Code = item.Code;
        Fields =
        [
            Field("Item Kind", item.ProductType),
            category is null
                ? Field("Product Category", null)
                : RelatedField("Product Category", category.Code + " · " + category.Name,
                    "/ProductCatalog/Overview", "category", category.Id),
            brand is null
                ? Field("Brand", null)
                : RelatedField("Brand", brand.Code + " · " + brand.Name,
                    "/ProductCatalog/Overview", "brand", brand.Id),
            productType is null
                ? Field("Product Type", null)
                : RelatedField("Product Type", productType.Code + " · " + productType.Name,
                    "/ProductCatalog/Overview", "product-type", productType.Id),
            baseUom is null
                ? Field("Base UOM", item.DefaultUom)
                : RelatedField("Base UOM", baseUom.Code + " · " + baseUom.Name,
                    "/ProductCatalog/Overview", "uom", baseUom.Id),
            Field("Tracking", item.TrackingType),
            Field("Metode Valuasi", item.ValuationMethod),
            Field("Strategi Picking", item.PickingStrategy),
            Field("Harga", item.UnitPrice.ToString("N2")),
            Field("Sellable", item.IsSellable ? "Ya" : "Tidak"),
            Field("Purchasable", item.IsPurchasable ? "Ya" : "Tidak"),
            Field("Inventory Item", item.IsInventoryItem ? "Ya" : "Tidak"),
            Field("Deskripsi", item.Description)
        ];

        var fieldKeys = new Dictionary<string, string>
        {
            ["Item Kind"] = "productType", ["Product Category"] = "categoryId", ["Brand"] = "brandId",
            ["Product Type"] = "productTypeMasterId", ["Base UOM"] = "defaultUom", ["Tracking"] = "trackingType",
            ["Metode Valuasi"] = "valuationMethod", ["Strategi Picking"] = "pickingStrategy", ["Harga"] = "unitPrice",
            ["Sellable"] = "isSellable", ["Purchasable"] = "isPurchasable", ["Inventory Item"] = "isInventoryItem"
        };
        Fields = Fields.Where(x => !fieldKeys.TryGetValue(x.Label, out var key) || productPolicy.IsFormVisible(key))
            .Select(x => fieldKeys.TryGetValue(x.Label, out var key)
                ? x with { Value = productPolicy.Protect(key, x.Value) ?? "-",
                    TargetPage = productPolicy.Rules[key] is { IsSensitive: true, CanViewUnmasked: false } ? null : x.TargetPage,
                    TargetId = productPolicy.Rules[key] is { IsSensitive: true, CanViewUnmasked: false } ? null : x.TargetId }
                : x).ToList();
        var visibleProfile = DistributionFields.Product.Where(x => productPolicy.IsFormVisible(x.Key)).ToList();
        var references = await db.DistributionReferences.AsNoTracking()
            .Where(x => x.Id == item.ColorId || x.Id == item.ConditionId || x.Id == item.ModelId || x.Id == item.DistributionGroupId)
            .ToDictionaryAsync(x => x.Id);
        var productFields = Fields.ToList();
        foreach (var spec in visibleProfile)
        {
            var raw = typeof(Product).GetProperty(spec.Name)!.GetValue(item);
            var value = raw is decimal amount ? amount.ToString("N2") : raw?.ToString();
            if (spec.ReferenceKind is not null)
                value = raw is Guid referenceId && references.TryGetValue(referenceId, out var reference) && reference.Kind == spec.ReferenceKind
                    ? reference.Code + " · " + reference.Name : null;
            productFields.Add(Field(spec.Label, productPolicy.Protect(spec.Key, value)));
        }
        Fields = productFields;
        ProductCustomFields = await (runtimeFields ?? RuntimeFormFields.CreateDefault(db, permissionChecker, access))
            .BuildCustomViewAsync(User, PermissionResources.Product, item.CustomData, id,
                System.Text.Json.JsonSerializer.SerializeToNode(item, new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web))!.AsObject());

        var relations = new List<RelationTab>();
        var canCreateProduct = await permissionChecker.HasPermissionAsync(
            User, PermissionResources.Product, PermissionActions.Create);
        if (item.IsInventoryItem && await CanViewAsync(PermissionResources.Warehouse))
        {
            var locations = await (
                from location in db.WarehouseProductLocations.AsNoTracking()
                join warehouse in db.Warehouses.AsNoTracking()
                    on location.WarehouseId equals warehouse.Id
                where location.ProductId == id && location.IsActive && warehouse.IsActive
                orderby warehouse.Code
                select new
                {
                    warehouse.Id,
                    warehouse.Code,
                    warehouse.Name,
                    location.Shelf,
                    location.IsDefaultReceipt,
                    location.IsDefaultIssue
                }).ToListAsync();
            var canAssign = await permissionChecker.HasPermissionAsync(
                User, PermissionResources.Warehouse, PermissionActions.Edit);
            relations.Add(Relation(
                "product-location", "Warehouse & Shelf",
                "Warehouse dan shelf default untuk penerimaan serta pengeluaran product ini.",
                locations.Select(x => new RelationRow(
                    x.Id, x.Code, x.Name, $"Shelf {x.Shelf}",
                    $"Receipt {(x.IsDefaultReceipt ? "Ya" : "Tidak")} · Issue {(x.IsDefaultIssue ? "Ya" : "Tidak")}",
                    "/MasterData/Overview", "warehouse")),
                canAssign
                    ? new RelationAction(
                        "/MasterData/AssignWarehouseProduct", "Tambah Warehouse & Shelf", "product", id)
                    : null));
        }
        var uomRows = await (
            from productUom in db.ProductUoms.AsNoTracking()
            join unit in db.UnitsOfMeasure.AsNoTracking()
                on productUom.UnitOfMeasureId equals unit.Id
            where productUom.ProductId == id && productUom.IsCurrent
            orderby productUom.IsBaseUom descending, unit.Code
            select new
            {
                UnitId = unit.Id,
                unit.Code,
                unit.Name,
                productUom.IsBaseUom,
                productUom.IsSalesUom,
                productUom.IsPurchaseUom,
                productUom.IsInventoryUom,
                productUom.ConversionFactorToBase
            }).ToListAsync();
        relations.Add(Relation(
            "uom", "UOM & Konversi", "UOM valid dan factor konversi ke base UOM.",
            uomRows.Select(x => new RelationRow(
                x.UnitId, x.Code, x.Name, x.IsBaseUom ? "Base UOM" : "Conversion",
                $"{x.ConversionFactorToBase:0.############} · " +
                $"{(x.IsSalesUom ? "Sales " : "")}{(x.IsPurchaseUom ? "Purchase " : "")}{(x.IsInventoryUom ? "Inventory" : "")}",
                "/ProductCatalog/Overview", "uom")),
            canCreateProduct
                ? new RelationAction(
                    "/ProductCatalog/CreateRelation", "Tambah UOM", "uom", id)
                : null));

        var identifierRows = await (
            from identifier in db.ProductIdentifiers.AsNoTracking()
            join productUom in db.ProductUoms.AsNoTracking()
                on identifier.ProductUomId equals productUom.Id
            join unit in db.UnitsOfMeasure.AsNoTracking()
                on productUom.UnitOfMeasureId equals unit.Id
            where identifier.ProductId == id && identifier.IsActive
            orderby identifier.IsPrimary descending, identifier.Value
            select new
            {
                identifier.Id,
                identifier.Value,
                identifier.IdentifierType,
                UnitCode = unit.Code,
                identifier.IsPrimary
            }).ToListAsync();
        relations.Add(Relation(
            "identifier", "Identifier", "Barcode, QR, dan identifier scan per Product UOM.",
            identifierRows.Select(x => new RelationRow(
                x.Id, x.Value, x.UnitCode, x.IdentifierType,
                x.IsPrimary ? "Primary" : "Alternatif", null, null)),
            canCreateProduct
                ? new RelationAction(
                    "/ProductCatalog/CreateRelation", "Tambah Identifier", "identifier", id)
                : null));

        var canOpenPartner = await CanViewAsync(PermissionResources.BusinessPartner);
        var supplierRows = await (
            from supplier in db.ProductSuppliers.AsNoTracking()
            join partner in db.BusinessPartners.AsNoTracking()
                on supplier.BusinessPartnerId equals partner.Id
            join productUom in db.ProductUoms.AsNoTracking()
                on supplier.ProductUomId equals productUom.Id
            join unit in db.UnitsOfMeasure.AsNoTracking()
                on productUom.UnitOfMeasureId equals unit.Id
            where supplier.ProductId == id && supplier.IsActive
            orderby supplier.Priority, partner.Code
            select new
            {
                PartnerId = partner.Id,
                partner.Code,
                partner.Name,
                supplier.SupplierProductCode,
                UnitCode = unit.Code,
                supplier.LeadTimeDays,
                supplier.MinimumOrderQuantity,
                supplier.IsPreferred
            }).ToListAsync();
        relations.Add(Relation(
            "supplier", "Supplier", "Supplier, purchase UOM, lead time, MOQ, dan prioritas.",
            supplierRows.Select(x => new RelationRow(
                x.PartnerId, x.Code, x.Name,
                x.IsPreferred ? "Preferred" : "Alternatif",
                $"{x.UnitCode} · MOQ {x.MinimumOrderQuantity:0.##} · {x.LeadTimeDays} hari",
                canOpenPartner ? "/MasterData/Overview" : null,
                canOpenPartner ? "business-partner" : null)),
            canCreateProduct
                ? new RelationAction(
                    "/ProductCatalog/CreateRelation", "Tambah Supplier", "supplier", id)
                : null));

        if (item.IsInventoryItem &&
            await CanViewAsync(PermissionResources.Inventory))
        {
            var balances = await (
                from balance in db.StockBalances.AsNoTracking()
                join warehouse in db.Warehouses.AsNoTracking()
                    on balance.WarehouseId equals warehouse.Id
                where balance.ProductId == id
                orderby warehouse.Code
                select new
                {
                    balance.Id,
                    warehouse.Code,
                    warehouse.Name,
                    balance.Shelf,
                    balance.OnHandQuantity,
                    balance.ReservedQuantity,
                    AvailableQuantity = balance.OnHandQuantity -
                        balance.ReservedQuantity -
                        balance.QuarantineQuantity -
                        balance.BlockedQuantity
                }).ToListAsync();
            relations.Add(Relation(
                "stock", "Stok", "Saldo per warehouse: on-hand, reserved, dan available.",
                balances.Select(x => new RelationRow(
                    x.Id, x.Code, x.Name, $"On hand {x.OnHandQuantity:0.##}",
                    $"Shelf {x.Shelf ?? "-"} · Reserved {x.ReservedQuantity:0.##} · Available {x.AvailableQuantity:0.##}",
                    "/Inventory/Overview", "stock"))));

            var lots = await (
                from lot in db.StockLotSerials.AsNoTracking()
                join warehouse in db.Warehouses.AsNoTracking()
                    on lot.WarehouseId equals warehouse.Id
                where lot.ProductId == id
                orderby lot.Number
                select new
                {
                    lot.Id, lot.Number, Warehouse = warehouse.Code,
                    lot.TrackingType, lot.Status, lot.Quantity, lot.ExpiryDate
                }).ToListAsync();
            relations.Add(Relation(
                "lot-serial", "Lot/Serial", "Lot, serial number, IMEI, status, dan lokasi unit.",
                lots.Select(x => new RelationRow(
                    x.Id, x.Number, x.Warehouse, x.TrackingType,
                    $"{x.Status} · {x.Quantity:0.##}" +
                    (x.ExpiryDate.HasValue ? $" · Exp {x.ExpiryDate:dd/MM/yyyy}" : ""),
                    "/Inventory/Overview", "lot-serial"))));

            var ledger = await (
                from entry in db.StockLedgerEntries.AsNoTracking()
                join warehouse in db.Warehouses.AsNoTracking()
                    on entry.WarehouseId equals warehouse.Id
                where entry.ProductId == id
                orderby entry.PostedAt descending
                select new
                {
                    entry.Id, entry.SourceNumber, entry.MovementType,
                    Warehouse = warehouse.Code, entry.Quantity, entry.PostedAt
                }).ToListAsync();
            relations.Add(Relation(
                "ledger", "Stock Ledger", "Pergerakan append-only sebagai source of truth stok.",
                ledger.Select(x => new RelationRow(
                    x.Id, x.SourceNumber, x.Warehouse, x.MovementType,
                    $"{x.Quantity:+0.##;-0.##;0} · {x.PostedAt:dd/MM/yyyy HH:mm}",
                    "/Inventory/Overview", "ledger"))));

            var reorder = await (
                from policy in db.ReorderPolicies.AsNoTracking()
                join warehouse in db.Warehouses.AsNoTracking()
                    on policy.WarehouseId equals warehouse.Id
                where policy.ProductId == id && policy.IsActive
                orderby warehouse.Code
                select new
                {
                    policy.Id, warehouse.Code, warehouse.Name, policy.Method,
                    policy.MinimumQuantity, policy.MaximumQuantity, policy.ReorderPoint
                }).ToListAsync();
            var canCreateInventory = await permissionChecker.HasPermissionAsync(
                User, PermissionResources.Inventory, PermissionActions.Create);
            relations.Add(Relation(
                "reorder", "Reorder Policy", "Kebijakan replenishment Product–Warehouse.",
                reorder.Select(x => new RelationRow(
                    x.Id, x.Code, x.Name, x.Method,
                    $"Min {x.MinimumQuantity:0.##} · Max {x.MaximumQuantity:0.##} · ROP {x.ReorderPoint:0.##}",
                    "/Inventory/Overview", "reorder")),
                canCreateInventory
                    ? new RelationAction(
                        "/Inventory/Create", "Tambah Reorder Policy", "reorder", id, Type: "reorder")
                    : null));
        }

        if (await CanViewAsync(PermissionResources.Quotation))
        {
            var rows = await (
                from line in db.QuotationLines.AsNoTracking()
                join quotation in db.Quotations.AsNoTracking()
                    on line.QuotationId equals quotation.Id
                where line.ProductId == id
                orderby quotation.Number, line.LineNumber
                select new
                {
                    QuotationId = quotation.Id,
                    quotation.Number,
                    quotation.Status,
                    line.LineNumber,
                    line.Description,
                    line.Quantity,
                    line.LineTotal
                }).ToListAsync();
            relations.Add(Relation(
                "quotation", "Quotation", "Line quotation yang memakai product ini.",
                rows.Select(x => new RelationRow(
                    x.QuotationId, $"{x.Number}/{x.LineNumber}", x.Description,
                    x.Status, $"{x.Quantity:N2} · {x.LineTotal:N2}", "/Quotations/Overview", null))));
        }
        if (await CanViewAsync(PermissionResources.SalesOrder))
        {
            var rows = await (
                from line in db.SalesOrderLines.AsNoTracking()
                join order in db.SalesOrders.AsNoTracking()
                    on line.SalesOrderId equals order.Id
                where line.ProductId == id
                orderby order.Number, line.LineNumber
                select new
                {
                    SalesOrderId = order.Id,
                    order.Number,
                    line.LineNumber,
                    line.Description,
                    line.FulfillmentStatus,
                    line.Quantity,
                    line.LineTotal
                }).ToListAsync();
            relations.Add(Relation(
                "sales-order", "Sales Order", "Line sales order yang memakai product ini.",
                rows.Select(x => new RelationRow(
                    x.SalesOrderId, $"{x.Number}/{x.LineNumber}", x.Description,
                    x.FulfillmentStatus, $"{x.Quantity:N2} · {x.LineTotal:N2}", "/SalesOrders/Overview", null))));
        }

        await AddProductPriceListRelationsAsync(
            relations,
            item.Id,
            item.IsSellable,
            item.IsPurchasable);
        if (item.IsInventoryItem)
            await LoadRefundSourcesAsync(productId: item.Id);

        Relations = relations;
        return true;
    }

    private async Task LoadRefundSourcesAsync(Guid? supplierId = null, Guid? productId = null)
    {
        if (supplierRefunds is not null &&
            await CanViewAsync(PermissionResources.Purchasing) &&
            await permissionChecker.HasPermissionAsync(User, PermissionResources.Purchasing, PermissionActions.Create))
            RefundSources = await supplierRefunds.GetSourcesAsync(User, supplierId, productId,
                token: HttpContext.RequestAborted);
    }

    private async Task<bool> LoadCurrencyAsync(Guid id)
    {
        var item = await db.Currencies.AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == id && !x.IsDeleted);
        if (item is null) return false;

        Title = item.Name;
        Code = item.Code;
        StatusLabel = item.IsActive ? "Aktif" : "Tidak Aktif";
        StatusCss = item.IsActive ? "status-active" : "status-disabled";
        Fields =
        [
            Field("Currency code", item.CurrencyCode),
            Field("Kode referensi", item.ReferenceCode),
            Field("ISO alpha code", item.IsoCode),
            Field("ISO numeric code", item.IsoNumericCode),
            Field("Tipe", item.IsIsoCurrency ? "ISO Currency" : "Custom Currency"),
            Field("Simbol", item.Symbol),
            Field("Posisi simbol", item.SymbolPosition == "Before"
                ? "Sebelum nilai"
                : "Sesudah nilai"),
            Field("Digit desimal", item.MinorUnitDigits),
            Field("Rounding increment", item.RoundingIncrement),
            Field("Sales", item.IsSalesEnabled ? "Enabled" : "Disabled"),
            Field("Purchase", item.IsPurchaseEnabled ? "Enabled" : "Disabled"),
            Field("Catatan internal", item.InternalNote),
            Field("Version", item.Version)
        ];

        var relations = new List<RelationTab>();
        if (await CanViewAsync(PermissionResources.ExchangeRate))
        {
            var isCompanyBaseCurrency = await db.Companies.AsNoTracking()
                .AnyAsync(x =>
                    !x.IsDeleted &&
                    x.BaseCurrencyId == item.Id);
            var canCreateRate = item.IsActive &&
                !isCompanyBaseCurrency &&
                await permissionChecker.HasPermissionAsync(
                    User,
                    PermissionResources.ExchangeRate,
                    PermissionActions.Create);
            var rates = await (
                from rate in db.ExchangeRates.AsNoTracking()
                join currency in db.Currencies.AsNoTracking()
                    on rate.CurrencyId equals currency.Id
                join baseCurrency in db.Currencies.AsNoTracking()
                    on rate.BaseCurrencyId equals baseCurrency.Id
                where rate.CurrencyId == id ||
                      rate.BaseCurrencyId == id
                orderby rate.RateDate descending, rate.VersionNo descending
                select new
                {
                    rate.Id,
                    rate.RateDate,
                    rate.Rate,
                    rate.VersionNo,
                    rate.IsCurrent,
                    CurrencyCode = currency.CurrencyCode,
                    BaseCurrencyCode = baseCurrency.CurrencyCode
                }).ToListAsync();
            relations.Add(Relation(
                "exchange-rate",
                "Exchange Rate",
                "Riwayat rate immutable yang terkait dengan Currency ini.",
                rates.Select(x => new RelationRow(
                    x.Id,
                    $"{x.RateDate:yyyyMMdd}-V{x.VersionNo}",
                    $"{x.CurrencyCode}/{x.BaseCurrencyCode}",
                    x.IsCurrent ? "Current" : "Superseded",
                    $"{x.Rate:N12}".TrimEnd('0').TrimEnd('.'),
                    "/FinanceReferences/Overview",
                    null)),
                canCreateRate
                    ? new RelationAction(
                        "/FinanceReferences/CreateExchangeRate",
                        "Tambah Exchange Rate",
                        "currency",
                        id)
                    : null));
        }
        await AddPriceListHeaderRelationsAsync(
            relations,
            currencyId: id,
            createParentType: "currency",
            allowSalesCreate: item.IsActive && item.IsSalesEnabled,
            allowPurchaseCreate: item.IsActive && item.IsPurchaseEnabled);
        await AddPartnerBankAccountRelationAsync(
            relations,
            currencyId: id,
            createParentType: "currency");
        if (await CanViewAsync(PermissionResources.Opportunity))
        {
            var rows = await db.Opportunities.AsNoTracking()
                .Where(x => x.CurrencyId == id)
                .OrderBy(x => x.Number)
                .ToListAsync();
            relations.Add(Relation(
                "opportunity", "Opportunity", "Opportunity dalam currency ini.",
                rows.Select(x => new RelationRow(
                    x.Id, x.Number, x.Title, x.Stage,
                    $"{x.Status} · {x.EstimatedValue:N2}", null, null))));
        }
        if (await CanViewAsync(PermissionResources.Quotation))
        {
            var rows = await db.Quotations.AsNoTracking()
                .Where(x => x.CurrencyId == id)
                .OrderBy(x => x.Number)
                .ToListAsync();
            relations.Add(Relation(
                "quotation", "Quotation", "Quotation dalam currency ini.",
                rows.Select(x => new RelationRow(
                    x.Id, x.Number, $"Quotation {x.Number}", x.Status,
                    x.GrandTotal.ToString("N2"), null, null))));
        }
        if (await CanViewAsync(PermissionResources.SalesOrder))
        {
            var rows = await db.SalesOrders.AsNoTracking()
                .Where(x => x.CurrencyId == id)
                .OrderBy(x => x.Number)
                .ToListAsync();
            relations.Add(Relation(
                "sales-order", "Sales Order", "Sales order dalam currency ini.",
                rows.Select(x => new RelationRow(
                    x.Id, x.Number, $"Sales Order {x.Number}", x.Status,
                    x.GrandTotal.ToString("N2"), null, null))));
        }

        Relations = relations;
        return true;
    }

    private async Task<bool> LoadBankAsync(Guid id)
    {
        var item = await db.Banks.AsNoTracking()
            .SingleOrDefaultAsync(x =>
                x.Id == id &&
                !x.IsDeleted);
        if (item is null)
        {
            return false;
        }

        Title = item.Name;
        Code = item.Code;
        StatusLabel = item.IsActive ? "Aktif" : "Tidak Aktif";
        StatusCss = item.IsActive
            ? "status-active"
            : "status-disabled";
        Fields =
        [
            Field("Kode Bank", item.BankCode),
            Field("Kode referensi", item.ReferenceCode),
            Field("Nama singkat", item.ShortName),
            Field("Tipe", item.BankType),
            Field("Country", item.CountryCode),
            Field("SWIFT/BIC", item.SwiftBic),
            Field("Website", item.Website),
            Field("Catatan internal", item.InternalNote),
            Field("Version", item.Version)
        ];

        var relations = new List<RelationTab>();
        await AddPartnerBankAccountRelationAsync(
            relations,
            bankId: id,
            createParentType: "bank");
        Relations = relations;
        return true;
    }

    private async Task<bool> LoadPaymentTermAsync(Guid id)
    {
        var item = await db.PaymentTerms.AsNoTracking()
            .SingleOrDefaultAsync(x =>
                x.Id == id &&
                !x.IsDeleted);
        if (item is null)
        {
            return false;
        }

        Title = item.Name;
        Code = item.Code;
        StatusLabel = item.IsActive ? "Aktif" : "Tidak Aktif";
        StatusCss = item.IsActive
            ? "status-active"
            : "status-disabled";
        Fields =
        [
            Field("Kode referensi", item.ReferenceCode),
            Field("Berlaku untuk", item.AppliesTo),
            Field(
                "Penyesuaian hari kerja",
                item.BusinessDayAdjustment),
            Field("Deskripsi", item.Description),
            Field("Catatan internal", item.InternalNote),
            Field("Version", item.Version)
        ];

        var lines = await db.PaymentTermLines.AsNoTracking()
            .Where(x => x.PaymentTermId == item.Id)
            .OrderBy(x => x.SequenceNo)
            .ToListAsync();
        var canCreate = !item.IsActive &&
            await permissionChecker.HasPermissionAsync(
                User,
                PermissionResources.PaymentTerm,
                PermissionActions.Edit);
        var relations = new List<RelationTab>
        {
            Relation(
                "installment",
                "Installment",
                "Jadwal persentase dan aturan due date. Total wajib tepat 100% sebelum Payment Term diaktifkan.",
                lines.Select(x => new RelationRow(
                    x.Id,
                    $"I{x.SequenceNo:00}",
                    x.Description ?? $"Installment {x.SequenceNo}",
                    x.DueBasis,
                    $"{x.Percentage:0.####}% / +{x.DueDays} hari" +
                    (x.DayOfMonth.HasValue
                        ? $" / tanggal {x.DayOfMonth}"
                        : string.Empty),
                    "/PaymentTerms/EditLine",
                    null)),
                canCreate
                    ? new RelationAction(
                        "/PaymentTerms/CreateLine",
                        "Tambah Installment",
                        "payment-term",
                        item.Id)
                    : null)
        };
        if (await CanViewAsync(PermissionResources.BusinessPartnerGroup))
        {
            var groups = await db.BusinessPartnerGroups.AsNoTracking()
                .Where(x =>
                    x.PaymentTermId == item.Id &&
                    !x.IsDeleted)
                .OrderBy(x => x.Code)
                .ToListAsync();
            var canCreateGroup =
                await permissionChecker.HasPermissionAsync(
                    User,
                    PermissionResources.BusinessPartnerGroup,
                    PermissionActions.Create);
            relations.Add(Relation(
                "business-partner-group",
                "Business Partner Group",
                "Group customer/supplier yang memakai Payment Term ini sebagai default.",
                groups.Select(x => MasterRow(
                    x.Id,
                    x.Code,
                    x.Name,
                    x.GroupKind,
                    x.IsActive ? "Aktif" : "Tidak Aktif",
                    "business-partner-group")),
                canCreateGroup
                    ? new RelationAction(
                        "/BusinessPartnerGroups/Create",
                        "Tambah Group",
                        null,
                        null)
                    : null));
        }

        Relations = relations;
        return true;
    }

    private async Task<bool> LoadPaymentMethodAsync(Guid id)
    {
        var item = await db.PaymentMethods.AsNoTracking()
            .SingleOrDefaultAsync(x =>
                x.Id == id &&
                !x.IsDeleted);
        if (item is null)
        {
            return false;
        }

        Title = item.Name;
        Code = item.Code;
        StatusLabel = item.IsActive ? "Aktif" : "Tidak Aktif";
        StatusCss = item.IsActive
            ? "status-active"
            : "status-disabled";
        Fields =
        [
            Field("Kode referensi", item.ReferenceCode),
            Field("Tipe method", item.MethodType),
            Field("Dukung inbound", item.SupportsInbound ? "Ya" : "Tidak"),
            Field("Dukung outbound", item.SupportsOutbound ? "Ya" : "Tidak"),
            Field("Wajib Cash/Bank Account", item.RequiresBankAccount ? "Ya" : "Tidak"),
            Field("Wajib instrument", item.RequiresInstrument ? "Ya" : "Tidak"),
            Field("Payment gateway", item.SupportsGateway ? "Ya" : "Tidak"),
            Field("Clearing days", item.ClearingDays),
            Field("Catatan internal", item.InternalNote),
            Field("Version", item.Version)
        ];

        var relations = new List<RelationTab>();
        if (await CanViewAsync(PermissionResources.Payment))
        {
            var payments = await db.Payments.AsNoTracking()
                .Where(x => x.PaymentMethodId == item.Id)
                .OrderByDescending(x => x.TransactionDate)
                .ThenBy(x => x.Number)
                .ToListAsync();
            relations.Add(Relation(
                "payment",
                "Payment",
                "Payment yang memakai method ini.",
                payments.Select(x => new RelationRow(
                    x.Id,
                    x.Number,
                    x.Direction,
                    x.Status,
                    $"{x.TransactionDate:dd/MM/yyyy} \u00B7 {x.Amount:N2} \u00B7 Applied {x.AppliedAmount:N2}",
                    "/Payments/Overview",
                    "payment"))));
        }
        Relations = relations;
        return true;
    }

    private async Task<bool> LoadFinanceAccountAsync(Guid id)
    {
        var item = await db.FinanceAccounts.AsNoTracking()
            .SingleOrDefaultAsync(x =>
                x.Id == id &&
                !x.IsDeleted);
        if (item is null)
        {
            return false;
        }
        var type = await db.FinanceAccountTypes.AsNoTracking()
            .SingleAsync(x => x.Id == item.AccountTypeId);
        var subtype = await db.FinanceAccountSubtypes.AsNoTracking()
            .SingleAsync(x => x.Id == item.AccountSubtypeId);
        var parent = item.ParentAccountId.HasValue
            ? await db.FinanceAccounts.AsNoTracking()
                .SingleOrDefaultAsync(x =>
                    x.Id == item.ParentAccountId &&
                    !x.IsDeleted)
            : null;
        var currency = item.CurrencyId.HasValue
            ? await db.Currencies.AsNoTracking()
                .SingleOrDefaultAsync(x =>
                    x.Id == item.CurrencyId &&
                    !x.IsDeleted)
            : null;

        Title = item.Name;
        Code = item.AccountNumber;
        StatusLabel = item.Status;
        StatusCss = item.Status == FinanceAccountStatuses.Active
            ? "status-active"
            : item.Status == FinanceAccountStatuses.Draft
                ? "status-warning"
                : "status-disabled";
        var fields = new List<OverviewField>
        {
            Field("Kode internal", item.Code),
            Field("Kode referensi", item.ReferenceCode),
            Field("Account Type", type.Name),
            Field(
                "Account Subtype",
                subtype.Name + " / " + subtype.SystemBehaviorKey),
            Field("Normal Balance", item.NormalBalance),
            Field("Postable", item.IsPostable ? "Ya" : "Tidak"),
            Field(
                "Control Account",
                item.IsControlAccount ? "Ya" : "Tidak"),
            Field(
                "Manual Journal",
                item.AllowManualJournal ? "Diizinkan" : "Ditolak"),
            Field(
                "Reconciliation",
                item.RequiresReconciliation ? "Wajib" : "Tidak"),
            Field("System Account Key", item.SystemAccountKey),
            Field(
                "Pernah diposting",
                item.HasPostedActivity ? "Ya" : "Belum"),
            Field("Catatan internal", item.InternalNote),
            Field("Version", item.Version)
        };
        if (parent is not null)
        {
            fields.Insert(
                2,
                RelatedField(
                    "Parent Account",
                    parent.AccountNumber + " / " + parent.Name,
                    "/MasterData/Overview",
                    "finance-account",
                    parent.Id));
        }
        else
        {
            fields.Insert(2, Field("Parent Account", null));
        }
        if (currency is not null)
        {
            fields.Insert(
                9,
                RelatedField(
                    "Fixed Currency",
                    currency.CurrencyCode + " / " + currency.Name,
                    "/MasterData/Overview",
                    "currency",
                    currency.Id));
        }
        else
        {
            fields.Insert(9, Field("Fixed Currency", "Base / Multi-currency"));
        }
        Fields = fields;

        var children = await db.FinanceAccounts.AsNoTracking()
            .Where(x =>
                x.ParentAccountId == item.Id &&
                !x.IsDeleted)
            .OrderBy(x => x.AccountNumber)
            .ToListAsync();
        var approvals = await db.FinanceAccountChangeRequests.AsNoTracking()
            .Where(x => x.FinanceAccountId == item.Id)
            .OrderByDescending(x => x.RevisionNo)
            .ToListAsync();
        var canCreate = !item.IsPostable &&
            await permissionChecker.HasPermissionAsync(
                User,
                PermissionResources.FinanceAccount,
                PermissionActions.Create);
        Relations =
        [
            Relation(
                "children",
                "Child Account",
                "Account turunan langsung dalam hierarchy COA.",
                children.Select(x => MasterRow(
                    x.Id,
                    x.AccountNumber,
                    x.Name,
                    x.Status,
                    x.IsPostable ? "Posting" : "Header",
                    "finance-account")),
                canCreate
                    ? new RelationAction(
                        "/FinanceAccounts/Create",
                        "Tambah Child Account",
                        "finance-account",
                        item.Id)
                    : null),
            Relation(
                "approval",
                "Approval History",
                "Histori immutable create, revision, dan delete satu tingkat.",
                approvals.Select(x => new RelationRow(
                    x.Id,
                    $"R{x.RevisionNo:000}",
                    x.ChangeType,
                    x.Status,
                    x.DecisionNote ??
                    (x.SubmittedAt.HasValue
                        ? $"Diajukan {x.SubmittedAt:dd/MM/yyyy HH:mm}"
                        : "Draft belum diajukan"),
                    null,
                    null)))
        ];
        return true;
    }

    private async Task<bool> LoadFinanceAccountSubtypeAsync(Guid id)
    {
        var item = await db.FinanceAccountSubtypes.AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == id);
        if (item is null)
        {
            return false;
        }
        var type = await db.FinanceAccountTypes.AsNoTracking()
            .SingleAsync(x => x.Id == item.AccountTypeId);
        Title = item.Name;
        Code = item.Code;
        StatusLabel = item.IsActive ? "Aktif" : "Tidak Aktif";
        StatusCss = item.IsActive
            ? "status-active"
            : "status-disabled";
        Fields =
        [
            Field("Account Type", type.SystemType + " / " + type.Name),
            Field("Normal Balance", type.NormalBalance),
            Field("System Behavior Key", item.SystemBehaviorKey),
            Field("System Subtype", item.IsSystem ? "Ya" : "Tidak"),
            Field("Version", item.Version)
        ];
        var accounts = await db.FinanceAccounts.AsNoTracking()
            .Where(x =>
                x.AccountSubtypeId == item.Id &&
                !x.IsDeleted)
            .OrderBy(x => x.AccountNumber)
            .ToListAsync();
        var canCreate = item.IsActive &&
            await permissionChecker.HasPermissionAsync(
                User,
                PermissionResources.FinanceAccount,
                PermissionActions.Create);
        Relations =
        [
            Relation(
                "account",
                "Account",
                "Daftar Chart of Account yang memakai subtype ini.",
                accounts.Select(x => MasterRow(
                    x.Id,
                    x.AccountNumber,
                    x.Name,
                    x.Status,
                    x.IsPostable ? "Posting" : "Header",
                    "finance-account")),
                canCreate
                    ? new RelationAction(
                        "/FinanceAccounts/Create",
                        "Tambah Account",
                        "finance-account-subtype",
                        item.Id)
                    : null)
        ];
        return true;
    }

    private async Task AddPartnerBankAccountRelationAsync(
        List<RelationTab> relations,
        Guid? businessPartnerId = null,
        Guid? bankId = null,
        Guid? currencyId = null,
        string? createParentType = null)
    {
        if (!await CanViewAsync(
                PermissionResources.PartnerBankAccount))
        {
            return;
        }
        var rows = await (
            from account in db.PartnerBankAccounts.AsNoTracking()
            join partner in db.BusinessPartners.AsNoTracking()
                on account.BusinessPartnerId equals partner.Id
            join bank in db.Banks.AsNoTracking()
                on account.BankId equals bank.Id
            join currency in db.Currencies.AsNoTracking()
                on account.CurrencyId equals currency.Id
            where !account.IsDeleted &&
                  (!businessPartnerId.HasValue ||
                   account.BusinessPartnerId ==
                       businessPartnerId.Value) &&
                  (!bankId.HasValue ||
                   account.BankId == bankId.Value) &&
                  (!currencyId.HasValue ||
                   account.CurrencyId == currencyId.Value)
            orderby account.Code
            select new
            {
                account.Id,
                account.Code,
                Partner = partner.Code + " / " + partner.Name,
                Bank = bank.BankCode + " / " + bank.Name,
                Currency = currency.CurrencyCode,
                account.AccountNumberLast4,
                account.Purpose,
                account.VerificationStatus,
                account.IsActive
            }).ToListAsync();
        var canCreate = await permissionChecker.HasPermissionAsync(
            User,
            PermissionResources.PartnerBankAccount,
            PermissionActions.Create);
        var parentId = businessPartnerId ?? bankId ?? currencyId;
        relations.Add(Relation(
            "bank-account",
            "Rekening Bank",
            "Rekening Business Partner dengan nomor masked, purpose, currency, dan status verifikasi.",
            rows.Select(x => new RelationRow(
                x.Id,
                x.Code,
                businessPartnerId.HasValue ? x.Bank : x.Partner,
                x.Purpose + " / " + x.VerificationStatus,
                "•••• " + x.AccountNumberLast4 +
                " / " + x.Currency +
                " / " + (x.IsActive ? "Aktif" : "Tidak Aktif"),
                "/PartnerBankAccounts/Overview",
                null)),
            canCreate &&
            parentId.HasValue &&
            createParentType is not null
                ? new RelationAction(
                    "/PartnerBankAccounts/Create",
                    "Tambah Rekening Bank",
                    createParentType,
                    parentId.Value)
                : null));
    }

    private async Task AddBusinessPartnerGroupAssignmentRelationAsync(
        List<RelationTab> relations,
        BusinessPartner partner)
    {
        if (!await CanViewAsync(PermissionResources.BusinessPartnerGroup))
        {
            return;
        }

        var groupIds = new[]
            {
                partner.CustomerGroupId,
                partner.SupplierGroupId
            }
            .Where(x => x.HasValue)
            .Select(x => x!.Value)
            .ToArray();
        IReadOnlyList<BusinessPartnerGroup> groups = groupIds.Length == 0
            ? Array.Empty<BusinessPartnerGroup>()
            : await db.BusinessPartnerGroups.AsNoTracking()
                .Where(x => groupIds.Contains(x.Id) && !x.IsDeleted)
                .OrderBy(x => x.GroupKind)
                .ThenBy(x => x.Code)
                .ToListAsync();
        var canAssign =
            await permissionChecker.HasPermissionAsync(
                User,
                PermissionResources.BusinessPartnerGroup,
                PermissionActions.Edit) &&
            await permissionChecker.HasPermissionAsync(
                User,
                PermissionResources.BusinessPartner,
                PermissionActions.Edit);
        relations.Add(Relation(
            "group-assignment",
            "Group Assignment",
            "Default komersial partner untuk price list dan payment term.",
            groups.Select(x => MasterRow(
                x.Id,
                x.Code,
                x.Name,
                x.GroupKind,
                x.IsActive ? "Aktif" : "Tidak Aktif",
                "business-partner-group")),
            canAssign
                ? new RelationAction(
                    "/BusinessPartnerGroups/AssignPartner",
                    "Atur Group",
                    "business-partner",
                    partner.Id)
                : null));
    }

    private async Task AddPriceListHeaderRelationsAsync(
        List<RelationTab> relations,
        Guid? currencyId = null,
        Guid? branchId = null,
        string? createParentType = null,
        bool allowSalesCreate = true,
        bool allowPurchaseCreate = true)
    {
        var createParentId = currencyId ?? branchId;
        if (await CanViewAsync(PermissionResources.SalesPriceList))
        {
            var rows = await (
                from priceList in db.SalesPriceLists.AsNoTracking()
                join currency in db.Currencies.AsNoTracking()
                    on priceList.CurrencyId equals currency.Id
                join branchOptional in db.Branches.AsNoTracking()
                    on priceList.BranchId equals branchOptional.Id into branchJoin
                from branch in branchJoin.DefaultIfEmpty()
                where !priceList.IsDeleted &&
                    (!currencyId.HasValue ||
                     priceList.CurrencyId == currencyId.Value) &&
                    (!branchId.HasValue ||
                     priceList.BranchId == branchId.Value)
                orderby priceList.Code
                select new
                {
                    priceList.Id,
                    priceList.Code,
                    priceList.Name,
                    Currency = currency.CurrencyCode,
                    Branch = branch == null ? null : branch.Code,
                    priceList.IsActive,
                    VersionCount = db.SalesPriceListVersions.Count(x =>
                        x.SalesPriceListId == priceList.Id),
                    PublishedCount = db.SalesPriceListVersions.Count(x =>
                        x.SalesPriceListId == priceList.Id &&
                        x.Status == PriceListVersionStatuses.Published)
                }).ToListAsync();
            var canCreate = allowSalesCreate &&
                createParentId.HasValue &&
                createParentType is not null &&
                await permissionChecker.HasPermissionAsync(
                    User,
                    PermissionResources.SalesPriceList,
                    PermissionActions.Create);
            relations.Add(Relation(
                "sales-price-list",
                "Sales Price List",
                "Sales Price List yang terkait langsung dengan master ini.",
                rows.Select(x => new RelationRow(
                    x.Id,
                    x.Code,
                    x.Name,
                    x.IsActive ? "Aktif" : "Tidak Aktif",
                    $"{x.Currency} | {(x.Branch ?? "Global")} | " +
                    $"{x.PublishedCount}/{x.VersionCount} published",
                    "/PriceLists/Overview",
                    null,
                    PriceListKinds.Sales)),
                canCreate
                    ? new RelationAction(
                        "/PriceLists/Create",
                        "Tambah Sales Price List",
                        createParentType!,
                        createParentId!.Value,
                        PriceListKinds.Sales)
                    : null));
        }

        if (await CanViewAsync(PermissionResources.PurchasePriceList))
        {
            var rows = await (
                from priceList in db.PurchasePriceLists.AsNoTracking()
                join currency in db.Currencies.AsNoTracking()
                    on priceList.CurrencyId equals currency.Id
                join branchOptional in db.Branches.AsNoTracking()
                    on priceList.BranchId equals branchOptional.Id into branchJoin
                from branch in branchJoin.DefaultIfEmpty()
                where !priceList.IsDeleted &&
                    (!currencyId.HasValue ||
                     priceList.CurrencyId == currencyId.Value) &&
                    (!branchId.HasValue ||
                     priceList.BranchId == branchId.Value)
                orderby priceList.Code
                select new
                {
                    priceList.Id,
                    priceList.Code,
                    priceList.Name,
                    Currency = currency.CurrencyCode,
                    Branch = branch == null ? null : branch.Code,
                    priceList.IsActive,
                    VersionCount = db.PurchasePriceListVersions.Count(x =>
                        x.PurchasePriceListId == priceList.Id),
                    PublishedCount = db.PurchasePriceListVersions.Count(x =>
                        x.PurchasePriceListId == priceList.Id &&
                        x.Status == PriceListVersionStatuses.Published)
                }).ToListAsync();
            var canCreate = allowPurchaseCreate &&
                createParentId.HasValue &&
                createParentType is not null &&
                await permissionChecker.HasPermissionAsync(
                    User,
                    PermissionResources.PurchasePriceList,
                    PermissionActions.Create);
            relations.Add(Relation(
                "purchase-price-list",
                "Purchase Price List",
                "Purchase Price List yang terkait langsung dengan master ini.",
                rows.Select(x => new RelationRow(
                    x.Id,
                    x.Code,
                    x.Name,
                    x.IsActive ? "Aktif" : "Tidak Aktif",
                    $"{x.Currency} | {(x.Branch ?? "Global")} | " +
                    $"{x.PublishedCount}/{x.VersionCount} published",
                    "/PriceLists/Overview",
                    null,
                    PriceListKinds.Purchase)),
                canCreate
                    ? new RelationAction(
                        "/PriceLists/Create",
                        "Tambah Purchase Price List",
                        createParentType!,
                        createParentId!.Value,
                        PriceListKinds.Purchase)
                    : null));
        }
    }

    private async Task AddProductPriceListRelationsAsync(
        List<RelationTab> relations,
        Guid productId,
        bool isSellable,
        bool isPurchasable)
    {
        if (await CanViewAsync(PermissionResources.SalesPriceList))
        {
            var rows = await (
                from priceItem in db.SalesPriceListItems.AsNoTracking()
                join version in db.SalesPriceListVersions.AsNoTracking()
                    on priceItem.SalesPriceListVersionId equals version.Id
                join priceList in db.SalesPriceLists.AsNoTracking()
                    on version.SalesPriceListId equals priceList.Id
                join unit in db.UnitsOfMeasure.AsNoTracking()
                    on priceItem.UnitOfMeasureId equals unit.Id
                where priceItem.ProductId == productId &&
                    !priceList.IsDeleted
                orderby priceList.Code, version.VersionNo descending,
                    priceItem.MinimumQuantity
                select new
                {
                    VersionId = version.Id,
                    priceList.Code,
                    priceList.Name,
                    version.VersionNo,
                    version.Status,
                    Uom = unit.Code,
                    priceItem.MinimumQuantity,
                    priceItem.UnitPrice
                }).ToListAsync();
            var canEdit = isSellable &&
                await permissionChecker.HasPermissionAsync(
                    User,
                    PermissionResources.SalesPriceList,
                    PermissionActions.Edit);
            relations.Add(Relation(
                "sales-price",
                "Sales Price",
                "Tier Sales Price List untuk Product ini.",
                rows.Select(x => new RelationRow(
                    x.VersionId,
                    $"{x.Code}/V{x.VersionNo}",
                    x.Name,
                    x.Status,
                    $"{x.Uom} | min {x.MinimumQuantity:0.######} | " +
                    $"{x.UnitPrice:0.######}",
                    "/PriceLists/Version",
                    null,
                    PriceListKinds.Sales)),
                canEdit
                    ? new RelationAction(
                        "/PriceLists/Index",
                        "Tambah Sales Price",
                        "product",
                        productId,
                        PriceListKinds.Sales)
                    : null));
        }

        if (await CanViewAsync(PermissionResources.PurchasePriceList))
        {
            var rows = await (
                from priceItem in db.PurchasePriceListItems.AsNoTracking()
                join supplierProduct in db.ProductSuppliers.AsNoTracking()
                    on priceItem.ProductSupplierId equals supplierProduct.Id
                join version in db.PurchasePriceListVersions.AsNoTracking()
                    on priceItem.PurchasePriceListVersionId equals version.Id
                join priceList in db.PurchasePriceLists.AsNoTracking()
                    on version.PurchasePriceListId equals priceList.Id
                join supplier in db.BusinessPartners.AsNoTracking()
                    on supplierProduct.BusinessPartnerId equals supplier.Id
                join unit in db.UnitsOfMeasure.AsNoTracking()
                    on priceItem.UnitOfMeasureId equals unit.Id
                where supplierProduct.ProductId == productId &&
                    !priceList.IsDeleted
                orderby priceList.Code, version.VersionNo descending,
                    supplier.Code, priceItem.MinimumQuantity
                select new
                {
                    VersionId = version.Id,
                    priceList.Code,
                    priceList.Name,
                    version.VersionNo,
                    version.Status,
                    Supplier = supplier.Code,
                    Uom = unit.Code,
                    priceItem.MinimumQuantity,
                    priceItem.UnitPrice
                }).ToListAsync();
            var canEdit = isPurchasable &&
                await permissionChecker.HasPermissionAsync(
                    User,
                    PermissionResources.PurchasePriceList,
                    PermissionActions.Edit);
            relations.Add(Relation(
                "purchase-price",
                "Purchase Price",
                "Tier Purchase Price List untuk Product dan Supplier terkait.",
                rows.Select(x => new RelationRow(
                    x.VersionId,
                    $"{x.Code}/V{x.VersionNo}",
                    x.Name,
                    $"{x.Status} | {x.Supplier}",
                    $"{x.Uom} | min {x.MinimumQuantity:0.######} | " +
                    $"{x.UnitPrice:0.######}",
                    "/PriceLists/Version",
                    null,
                    PriceListKinds.Purchase)),
                canEdit
                    ? new RelationAction(
                        "/PriceLists/Index",
                        "Tambah Purchase Price",
                        "product",
                        productId,
                        PriceListKinds.Purchase)
                    : null));
        }
    }

    private async Task AddSupplierPriceListRelationsAsync(
        List<RelationTab> relations,
        Guid supplierId,
        bool isSupplier)
    {
        if (!await CanViewAsync(PermissionResources.PurchasePriceList)) return;

        var rows = await (
            from priceItem in db.PurchasePriceListItems.AsNoTracking()
            join supplierProduct in db.ProductSuppliers.AsNoTracking()
                on priceItem.ProductSupplierId equals supplierProduct.Id
            join product in db.Products.AsNoTracking()
                on supplierProduct.ProductId equals product.Id
            join version in db.PurchasePriceListVersions.AsNoTracking()
                on priceItem.PurchasePriceListVersionId equals version.Id
            join priceList in db.PurchasePriceLists.AsNoTracking()
                on version.PurchasePriceListId equals priceList.Id
            join unit in db.UnitsOfMeasure.AsNoTracking()
                on priceItem.UnitOfMeasureId equals unit.Id
            where supplierProduct.BusinessPartnerId == supplierId &&
                !priceList.IsDeleted
            orderby priceList.Code, version.VersionNo descending,
                product.Code, priceItem.MinimumQuantity
            select new
            {
                VersionId = version.Id,
                priceList.Code,
                priceList.Name,
                version.VersionNo,
                version.Status,
                Product = product.Code,
                Uom = unit.Code,
                priceItem.MinimumQuantity,
                priceItem.UnitPrice
            }).ToListAsync();
        var canEdit = isSupplier &&
            await permissionChecker.HasPermissionAsync(
                User,
                PermissionResources.PurchasePriceList,
                PermissionActions.Edit);
        relations.Add(Relation(
            "purchase-price",
            "Purchase Price",
            "Tier Purchase Price List untuk Supplier ini.",
            rows.Select(x => new RelationRow(
                x.VersionId,
                $"{x.Code}/V{x.VersionNo}",
                x.Name,
                $"{x.Status} | {x.Product}",
                $"{x.Uom} | min {x.MinimumQuantity:0.######} | " +
                $"{x.UnitPrice:0.######}",
                "/PriceLists/Version",
                null,
                PriceListKinds.Purchase)),
            canEdit
                ? new RelationAction(
                    "/PriceLists/Index",
                    "Tambah Purchase Price",
                    "business-partner",
                    supplierId,
                    PriceListKinds.Purchase)
                    : null));
    }

    private async Task AddHolidayCalendarRelationsAsync(
        List<RelationTab> relations,
        Guid companyId,
        Guid? branchId,
        string parentType,
        Guid parentId)
    {
        if (!await CanViewAsync(PermissionResources.HolidayCalendar)) return;

        var rows = await (
            from holiday in db.HolidayCalendarEvents.AsNoTracking()
            join company in db.Companies.AsNoTracking()
                on holiday.CompanyId equals company.Id
            join branch in db.Branches.AsNoTracking()
                on holiday.BranchId equals branch.Id into branches
            from branch in branches.DefaultIfEmpty()
            where !holiday.IsDeleted &&
                  holiday.CompanyId == companyId &&
                  (!branchId.HasValue ||
                   holiday.BranchId == null ||
                   holiday.BranchId == branchId.Value)
            orderby holiday.HolidayDate, holiday.Code
            select new
            {
                holiday.Id,
                holiday.Code,
                holiday.Name,
                holiday.HolidayDate,
                holiday.HolidayType,
                holiday.IsRecurringAnnual,
                holiday.IsActive,
                CompanyCode = company.Code,
                BranchCode = branch == null ? null : branch.Code
            }).ToListAsync();
        var canCreate = await permissionChecker.HasPermissionAsync(
            User,
            PermissionResources.HolidayCalendar,
            PermissionActions.Create);
        relations.Add(Relation(
            "holiday-calendar",
            "Holiday Calendar",
            branchId.HasValue
                ? "Tanggal non-business efektif untuk branch ini."
                : "Tanggal non-business Company dan seluruh Branch.",
            rows.Select(x => MasterRow(
                x.Id,
                x.Code,
                x.Name,
                x.BranchCode is null ? "Company" : "Branch",
                $"{x.HolidayDate:yyyy-MM-dd} | {x.HolidayType} | " +
                (x.BranchCode is null
                    ? x.CompanyCode
                    : $"{x.CompanyCode}/{x.BranchCode}") +
                (x.IsRecurringAnnual ? " | yearly" : string.Empty),
                "holiday-calendar")),
            canCreate
                ? new RelationAction(
                    "/HolidayCalendars/Create",
                    "Tambah Holiday",
                    parentType,
                    parentId)
                : null));
    }

    private Task<bool> CanViewAsync(string resource)
        => permissionChecker.HasPermissionAsync(
            User, resource, PermissionActions.View);

    private static string ResourceFor(string type) => type switch
    {
        "company" => PermissionResources.Company,
        "branch" => PermissionResources.Branch,
        "warehouse" => PermissionResources.Warehouse,
        "department" => PermissionResources.Department,
        "business-partner" => PermissionResources.BusinessPartner,
        "business-partner-group" => PermissionResources.BusinessPartnerGroup,
        "holiday-calendar" => PermissionResources.HolidayCalendar,
        "product" => PermissionResources.Product,
        "currency" => PermissionResources.Currency,
        "bank" => PermissionResources.Bank,
        "payment-term" => PermissionResources.PaymentTerm,
        "payment-method" => PermissionResources.PaymentMethod,
        "finance-account" => PermissionResources.FinanceAccount,
        "finance-account-subtype" => PermissionResources.FinanceAccount,
        _ => string.Empty
    };

    private static string TypeLabelFor(string type) => type switch
    {
        "company" => "Company",
        "branch" => "Branch",
        "warehouse" => "Warehouse",
        "department" => "Department",
        "business-partner" => "Business Partner",
        "business-partner-group" => "Business Partner Group",
        "holiday-calendar" => "Holiday Calendar",
        "product" => "Product",
        "currency" => "Currency",
        "bank" => "Bank",
        "payment-term" => "Payment Term",
        "payment-method" => "Payment Method",
        "finance-account" => "Chart of Accounts",
        "finance-account-subtype" => "Account Subtype",
        _ => "Master"
    };

    private static OverviewField Field(string label, object? value)
        => new(label, value?.ToString() ?? "-");

    private static OverviewField RelatedField(
        string label,
        object? value,
        string targetPage,
        string? targetType,
        Guid targetId,
        string? targetKind = null)
        => new(
            label,
            value?.ToString() ?? "-",
            targetPage,
            targetType,
            targetId,
            targetKind);

    private static RelationTab Relation(
        string key,
        string label,
        string description,
        IEnumerable<RelationRow> items,
        RelationAction? createAction = null)
        => new(key, label, description, items.ToList(), createAction);

    private static RelationRow MasterRow(
        Guid id,
        string code,
        string name,
        string category,
        string? summary,
        string targetType)
        => new(
            id, code, name, category, summary ?? "-",
            "/MasterData/Overview", targetType);

    public sealed record OverviewField(
        string Label,
        string Value,
        string? TargetPage = null,
        string? TargetType = null,
        Guid? TargetId = null,
        string? TargetKind = null);

    public sealed record RelationTab(
        string Key,
        string Label,
        string Description,
        IReadOnlyList<RelationRow> Items,
        RelationAction? CreateAction);

    public sealed record RelationAction(
        string Page,
        string Label,
        string? ParentType,
        Guid? ParentId,
        string? Kind = null,
        string? Type = null);

    public sealed record RelationRow(
        Guid Id,
        string Code,
        string Name,
        string Category,
        string Summary,
        string? TargetPage,
        string? TargetType,
        string? TargetKind = null);
}
