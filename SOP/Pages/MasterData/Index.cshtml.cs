using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;
using SOPAPPLICATION.Security;
using SOPDB.Configuration;

namespace SOP.Pages.MasterData;

public sealed class IndexModel(
    ApplicationDbContext db,
    IPermissionChecker permissionChecker,
    UiPreferenceService uiPreferences,
    IFieldAccessService? fieldAccessService = null,
    BusinessPartnerBrowseService? partnerBrowse = null) : PageModel
{
    [BindProperty(SupportsGet = true)] public string Type { get; set; } = "company";
    [BindProperty(SupportsGet = true)] public string? Search { get; set; }
    [BindProperty(SupportsGet = true)] public string Sort { get; set; } = "code";
    [BindProperty(SupportsGet = true)] public string Direction { get; set; } = "asc";
    [BindProperty(SupportsGet = true)] public int CurrentPage { get; set; } = 1;
    public IReadOnlyList<MasterTypeItem> Types { get; private set; } = [];
    public IReadOnlyList<MasterListItem> Items { get; private set; } = [];
    public string Title { get; private set; } = "Master Data";
    public string Resource { get; private set; } = PermissionResources.Company;
    public int PageSize { get; private set; }
    public int TotalCount { get; private set; }
    public int TotalPages { get; private set; }
    public MasterCreateAction? CreateAction { get; private set; }
    public IReadOnlyList<PartnerBrowseColumn> CustomColumns { get; private set; } = [];
    public IReadOnlyDictionary<Guid, IReadOnlyDictionary<string, string>> CustomValues { get; private set; } = new Dictionary<Guid, IReadOnlyDictionary<string, string>>();
    public string? SearchNotice { get; private set; }
    public string OverviewPage =>
        Type == "tax-code" ? "/TaxCodes/Overview" : "/MasterData/Overview";
    public int FirstItemNumber => TotalCount == 0 ? 0 : ((CurrentPage - 1) * PageSize) + 1;
    public int LastItemNumber => Math.Min(CurrentPage * PageSize, TotalCount);

    public async Task<IActionResult> OnGetAsync()
    {
        Types = await AllowedTypesAsync();
        var selected = Types.SingleOrDefault(x =>
            x.Key.Equals(Type, StringComparison.OrdinalIgnoreCase));
        if (selected is null)
        {
            if (Types.Count == 0) return Forbid();
            selected = Types[0];
        }
        Type = selected.Key;
        Title = selected.Label;
        Resource = selected.Resource;
        PageSize = await uiPreferences.GetListPageSizeAsync();
        if (await permissionChecker.HasPermissionAsync(
                User, Resource, PermissionActions.Create))
        {
            CreateAction = Type switch
            {
                "company" => new MasterCreateAction(
                    "/MasterData/CreateCompany", "Tambah Company", null, null),
                "branch" => new MasterCreateAction(
                    "/MasterData/CreateBranch",
                    "Tambah Branch",
                    "company",
                    await db.Companies.AsNoTracking()
                        .Where(x => x.IsActive && !x.IsDeleted)
                        .Select(x => (Guid?)x.Id)
                        .FirstOrDefaultAsync()),
                "warehouse" => new MasterCreateAction(
                    "/MasterData/CreateWarehouse", "Tambah Warehouse", null, null),
                "department" => new MasterCreateAction(
                    "/MasterData/CreateDepartment", "Tambah Department", null, null),
                "business-partner" => new MasterCreateAction(
                    "/MasterData/CreateBusinessPartner", "Tambah Business Partner", null, null),
                "business-partner-group" => new MasterCreateAction(
                    "/BusinessPartnerGroups/Create", "Tambah Business Partner Group", null, null),
                "holiday-calendar" => new MasterCreateAction(
                    "/HolidayCalendars/Create", "Tambah Holiday Calendar", null, null),
                "product" => new MasterCreateAction(
                    "/MasterData/CreateProduct", "Tambah Product", null, null),
                "currency" => new MasterCreateAction(
                    "/MasterData/CreateCurrency", "Tambah Currency", null, null),
                "bank" => new MasterCreateAction(
                    "/Banks/Create", "Tambah Bank", null, null),
                "payment-term" => new MasterCreateAction(
                    "/PaymentTerms/Create",
                    "Tambah Payment Term",
                    null,
                    null),
                "payment-method" => new MasterCreateAction(
                    "/Payments/CreateMethod",
                    "Tambah Payment Method",
                    null,
                    null),
                "finance-account" => new MasterCreateAction(
                    "/FinanceAccounts/Create",
                    "Tambah Account",
                    null,
                    null),
                "finance-account-subtype" => new MasterCreateAction(
                    "/FinanceAccounts/CreateSubtype",
                    "Tambah Account Subtype",
                    null,
                    null),
                "tax-code" => new MasterCreateAction(
                    "/TaxCodes/Create",
                    "Tambah Tax Code",
                    null,
                    null),
                _ => null
            };
        }

        var partnerPolicy = Type == "business-partner"
            ? await (fieldAccessService ?? new FieldAccessService(db)).GetPolicyAsync(User, PermissionResources.BusinessPartner)
            : null;
        if (Type == "business-partner")
        {
            var access = fieldAccessService ?? new FieldAccessService(db);
            var browse = partnerBrowse ?? new BusinessPartnerBrowseService(db, permissionChecker, access, new SOPDB.Configuration.CustomFieldRuntimeService(db, access, permissionChecker));
            var result = await browse.ReadAsync(User, Search, Sort, Direction, CurrentPage, PageSize);
            if (result is null) return Forbid();
            Items = result.Rows.Select(x => new MasterListItem(x.Id, x.Code, x.Name, x.Category, x.Status, x.Summary)).ToList();
            CustomColumns = result.Columns; CustomValues = result.Rows.ToDictionary(x => x.Id, x => x.CustomValues);
            TotalCount = result.Total; CurrentPage = result.Page; TotalPages = result.Pages; Sort = result.Sort; Direction = result.Direction; SearchNotice = result.Notice;
            return Page();
        }
        if (Type == "product")
        {
            await LoadProductPageAsync();
            return Page();
        }

        IEnumerable<MasterListItem> items = Type switch
        {
            "company" => await (
                from company in db.Companies.AsNoTracking()
                join currency in db.Currencies.AsNoTracking()
                    on company.BaseCurrencyId equals currency.Id
                where !company.IsDeleted
                select new MasterListItem(
                    company.Id,
                    company.Code,
                    company.DisplayName,
                    company.LegalName,
                    company.IsActive ? "Aktif" : "Tidak Aktif",
                    company.Timezone + " · " + currency.CurrencyCode))
                .ToListAsync(),
            "branch" => await db.Branches.AsNoTracking()
                .Select(x => new MasterListItem(
                    x.Id, x.Code, x.Name,
                    x.IsHeadOffice ? "Head Office" : "Branch",
                    x.IsActive ? "Aktif" : "Tidak Aktif",
                    x.Address))
                .ToListAsync(),
            "warehouse" => await db.Warehouses.AsNoTracking()
                .Select(x => new MasterListItem(
                    x.Id, x.Code, x.Name, x.WarehouseType,
                    x.IsActive ? "Aktif" : "Tidak Aktif",
                    x.Address))
                .ToListAsync(),
            "department" => await db.Departments.AsNoTracking()
                .Select(x => new MasterListItem(
                    x.Id, x.Code, x.Name, "Department",
                    x.IsActive ? "Aktif" : "Tidak Aktif",
                    x.InternalNote ?? "-"))
                .ToListAsync(),
            "business-partner" => (await db.BusinessPartners.AsNoTracking()
                .Select(x => new {x.Id,x.Code,x.Name,x.PartnerType,x.IsActive,x.Email,x.Phone})
                .ToListAsync()).Select(x => new MasterListItem(x.Id,
                    partnerPolicy!.ProtectTable("code",x.Code) ?? "-",
                    partnerPolicy.ProtectTable("name",x.Name) ?? "-",
                    partnerPolicy.ProtectTable("partnerType",x.PartnerType) ?? "-",
                    x.IsActive ? "Aktif" : "Tidak Aktif",
                    partnerPolicy.ProtectTable("email",x.Email) ?? partnerPolicy.ProtectTable("phone",x.Phone) ?? "-")).ToList(),
            "business-partner-group" => await db.BusinessPartnerGroups.AsNoTracking()
                .Where(x => !x.IsDeleted)
                .Select(x => new MasterListItem(
                    x.Id,
                    x.Code,
                    x.Name,
                    x.GroupKind,
                    x.IsActive ? "Aktif" : "Tidak Aktif",
                    x.GroupKind == "Customer"
                        ? "Sales Price List"
                        : "Purchase Price List"))
                .ToListAsync(),
            "holiday-calendar" => (await (
                from holiday in db.HolidayCalendarEvents.AsNoTracking()
                join company in db.Companies.AsNoTracking()
                    on holiday.CompanyId equals company.Id
                join branch in db.Branches.AsNoTracking()
                    on holiday.BranchId equals branch.Id into branches
                from branch in branches.DefaultIfEmpty()
                where !holiday.IsDeleted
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
                    Company = company.Code,
                    Branch = branch == null ? null : branch.Code
                })
                .ToListAsync())
                .Select(x => new MasterListItem(
                    x.Id,
                    x.Code,
                    x.Name,
                    x.Branch is null ? "Company" : "Branch",
                    x.IsActive ? "Aktif" : "Tidak Aktif",
                    $"{x.HolidayDate:yyyy-MM-dd} \u00B7 {x.HolidayType} \u00B7 " +
                    (x.Branch is null
                        ? x.Company
                        : $"{x.Company}/{x.Branch}") +
                    (x.IsRecurringAnnual ? " \u00B7 yearly" : string.Empty)))
                .ToList(),
            "currency" => await db.Currencies.AsNoTracking()
                .Where(x => !x.IsDeleted)
                .Select(x => new MasterListItem(
                    x.Id,
                    x.Code,
                    x.Name,
                    x.IsIsoCurrency ? "ISO · " + x.CurrencyCode : "Custom · " + x.CurrencyCode,
                    x.IsActive ? "Aktif" : "Tidak Aktif",
                    x.Symbol + " · " + x.MinorUnitDigits + " digit"))
                .ToListAsync(),
            "bank" => await db.Banks.AsNoTracking()
                .Where(x => !x.IsDeleted)
                .Select(x => new MasterListItem(
                    x.Id,
                    x.Code,
                    x.Name,
                    x.BankType + " / " + x.CountryCode,
                    x.IsActive ? "Aktif" : "Tidak Aktif",
                    x.BankCode + " / " + (x.SwiftBic ?? "-")))
                .ToListAsync(),
            "payment-term" => await db.PaymentTerms.AsNoTracking()
                .Where(x => !x.IsDeleted)
                .Select(x => new MasterListItem(
                    x.Id,
                    x.Code,
                    x.Name,
                    x.AppliesTo,
                    x.IsActive ? "Aktif" : "Tidak Aktif",
                    x.BusinessDayAdjustment))
                .ToListAsync(),
            "payment-method" => await db.PaymentMethods.AsNoTracking()
                .Where(x => !x.IsDeleted)
                .Select(x => new MasterListItem(
                    x.Id,
                    x.Code,
                    x.Name,
                    x.MethodType,
                    x.IsActive ? "Aktif" : "Tidak Aktif",
                    (x.SupportsInbound ? "Inbound" : "-") + " / " +
                    (x.SupportsOutbound ? "Outbound" : "-") +
                    (x.RequiresInstrument ? " \u00B7 Instrument" : "") +
                    (x.SupportsGateway ? " \u00B7 Gateway" : "")))
                .ToListAsync(),
            "finance-account" => await (
                from account in db.FinanceAccounts.AsNoTracking()
                join type in db.FinanceAccountTypes.AsNoTracking()
                    on account.AccountTypeId equals type.Id
                where !account.IsDeleted
                select new MasterListItem(
                    account.Id,
                    account.AccountNumber,
                    account.Name,
                    type.SystemType,
                    account.Status,
                    account.NormalBalance + " · " +
                    (account.IsPostable ? "Posting" : "Header")))
                .ToListAsync(),
            "finance-account-subtype" => await (
                from subtype in db.FinanceAccountSubtypes.AsNoTracking()
                join type in db.FinanceAccountTypes.AsNoTracking()
                    on subtype.AccountTypeId equals type.Id
                select new MasterListItem(
                    subtype.Id,
                    subtype.Code,
                    subtype.Name,
                    type.SystemType,
                    subtype.IsActive ? "Aktif" : "Tidak Aktif",
                    subtype.SystemBehaviorKey))
                .ToListAsync(),
            "tax-code" => await db.TaxCodes.AsNoTracking()
                .Where(x => !x.IsDeleted)
                .Select(x => new MasterListItem(
                    x.Id,
                    x.Code,
                    x.Name,
                    x.TaxType + " / " + x.AppliesTo,
                    x.IsActive ? "Aktif" : "Tidak Aktif",
                    x.CalculationMethod + " · " + x.RoundingLevel))
                .ToListAsync(),
            _ => []
        };

        if (!string.IsNullOrWhiteSpace(Search))
        {
            var term = Search.Trim();
            items = items.Where(x =>
                x.Code.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                x.Name.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                x.Category.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                x.Status.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                x.Summary.Contains(term, StringComparison.OrdinalIgnoreCase));
        }

        Sort = NormalizeSort(Sort);
        Direction = Direction.Equals("desc", StringComparison.OrdinalIgnoreCase)
            ? "desc"
            : "asc";
        items = ApplySort(items, Sort, Direction == "desc");
        TotalCount = items.Count();
        TotalPages = Math.Max(1, (int)Math.Ceiling(TotalCount / (double)PageSize));
        CurrentPage = Math.Clamp(CurrentPage, 1, TotalPages);
        Items = items.Skip((CurrentPage - 1) * PageSize).Take(PageSize).ToList();
        return Page();
    }

    private async Task LoadProductPageAsync()
    {
        var query = db.Products.AsNoTracking().Select(product => new
        {
            product.Id, product.Code, product.Name,
            Category = product.ProductType,
            Status = product.IsActive ? "Aktif" : "Tidak Aktif",
            Summary = product.DefaultUom + " · " + product.TrackingType
        });
        if (!string.IsNullOrWhiteSpace(Search))
        {
            var term = Search.Trim().ToUpperInvariant();
            query = query.Where(product => product.Code.ToUpper().Contains(term) ||
                product.Name.ToUpper().Contains(term) || product.Category.ToUpper().Contains(term) ||
                product.Status.ToUpper().Contains(term) || product.Summary.ToUpper().Contains(term));
        }

        Sort = NormalizeSort(Sort);
        Direction = string.Equals(Direction, "desc", StringComparison.OrdinalIgnoreCase) ? "desc" : "asc";
        var keyed = query.Select(product => new
        {
            Product = product,
            SortValue = Sort == "name" ? product.Name :
                Sort == "category" ? product.Category :
                Sort == "status" ? product.Status :
                Sort == "summary" ? product.Summary : product.Code
        });
        var ordered = Direction == "desc"
            ? keyed.OrderByDescending(row => row.SortValue.ToUpper())
            : keyed.OrderBy(row => row.SortValue.ToUpper());
        var cancellationToken = HttpContext.RequestAborted;
        TotalCount = await query.CountAsync(cancellationToken);
        TotalPages = Math.Max(1, (int)Math.Ceiling(TotalCount / (double)PageSize));
        CurrentPage = Math.Clamp(CurrentPage, 1, TotalPages);
        Items = await ordered.ThenBy(row => row.Product.Code).ThenBy(row => row.Product.Id)
            .Skip((CurrentPage - 1) * PageSize).Take(PageSize)
            .Select(row => new MasterListItem(row.Product.Id, row.Product.Code, row.Product.Name,
                row.Product.Category, row.Product.Status, row.Product.Summary))
            .ToListAsync(cancellationToken);
    }

    public string NextDirection(string column)
        => Sort == column && Direction == "asc" ? "desc" : "asc";

    public string SortIndicator(string column)
        => Sort != column ? string.Empty : Direction == "asc" ? "↑" : "↓";

    private static IEnumerable<MasterListItem> ApplySort(
        IEnumerable<MasterListItem> items,
        string sort,
        bool descending)
    {
        Func<MasterListItem, string> selector = sort switch
        {
            "name" => x => x.Name,
            "category" => x => x.Category,
            "summary" => x => x.Summary,
            "status" => x => x.Status,
            _ => x => x.Code
        };
        return descending
            ? items.OrderByDescending(selector, StringComparer.OrdinalIgnoreCase)
            : items.OrderBy(selector, StringComparer.OrdinalIgnoreCase);
    }

    private static string NormalizeSort(string? sort)
        => sort?.Trim().ToLowerInvariant() switch
        {
            "name" => "name",
            "category" => "category",
            "summary" => "summary",
            "status" => "status",
            _ => "code"
        };

    private async Task<IReadOnlyList<MasterTypeItem>> AllowedTypesAsync()
    {
        var definitions = new[]
        {
            new MasterTypeItem("company", "Company", PermissionResources.Company),
            new MasterTypeItem("branch", "Branch", PermissionResources.Branch),
            new MasterTypeItem("warehouse", "Warehouse", PermissionResources.Warehouse),
            new MasterTypeItem("department", "Department", PermissionResources.Department),
            new MasterTypeItem("business-partner", "Business Partner", PermissionResources.BusinessPartner),
            new MasterTypeItem("business-partner-group", "Business Partner Group", PermissionResources.BusinessPartnerGroup),
            new MasterTypeItem("holiday-calendar", "Holiday Calendar", PermissionResources.HolidayCalendar),
            new MasterTypeItem("product", "Product", PermissionResources.Product),
            new MasterTypeItem("currency", "Currency", PermissionResources.Currency),
            new MasterTypeItem("bank", "Bank", PermissionResources.Bank),
            new MasterTypeItem(
                "payment-term",
                "Payment Term",
                PermissionResources.PaymentTerm),
            new MasterTypeItem(
                "payment-method",
                "Payment Method",
                PermissionResources.PaymentMethod),
            new MasterTypeItem(
                "finance-account",
                "Chart of Accounts",
                PermissionResources.FinanceAccount),
            new MasterTypeItem(
                "finance-account-subtype",
                "Account Subtype",
                PermissionResources.FinanceAccount),
            new MasterTypeItem(
                "tax-code",
                "Tax Code",
                PermissionResources.TaxCode)
        };
        var result = new List<MasterTypeItem>();
        foreach (var definition in definitions)
        {
            if (await permissionChecker.HasPermissionAsync(
                    User, definition.Resource, PermissionActions.View))
            {
                result.Add(definition);
            }
        }
        return result;
    }

    public sealed record MasterTypeItem(string Key, string Label, string Resource);
    public sealed record MasterCreateAction(
        string Page,
        string Label,
        string? ParentType,
        Guid? ParentId);
    public sealed record MasterListItem(
        Guid Id,
        string Code,
        string Name,
        string Category,
        string Status,
        string Summary);
}
