using Microsoft.AspNetCore.Authorization;

namespace SOPDB.Security;

public static class PermissionResources
{
    public const string Dashboard = "DASHBOARD";
    public const string Company = "COMPANY";
    public const string Role = "ROLE";
    public const string User = "USER";
    public const string Presence = "PRESENCE";
    public const string Setting = "SETTING";
    public const string BusinessPartner = "BUSINESS_PARTNER";
    public const string BusinessPartnerGroup = "BUSINESS_PARTNER_GROUP";
    public const string HolidayCalendar = "HOLIDAY_CALENDAR";
    public const string Product = "PRODUCT";
    public const string Branch = "BRANCH";
    public const string Warehouse = "WAREHOUSE";
    public const string Department = "DEPARTMENT";
    public const string Currency = "CURRENCY";
    public const string ExchangeRate = "EXCHANGE_RATE";
    public const string SalesPriceList = "SALES_PRICE_LIST";
    public const string PurchasePriceList = "PURCHASE_PRICE_LIST";
    public const string Bank = "BANK";
    public const string PartnerBankAccount = "PARTNER_BANK_ACCOUNT";
    public const string PaymentTerm = "PAYMENT_TERM";
    public const string PaymentMethod = "PAYMENT_METHOD";
    public const string Payment = "PAYMENT";
    public const string GeneralJournal = "GENERAL_JOURNAL";
    public const string Purchasing = "PURCHASING";
    public const string SupplierQualification = "SUPPLIER_QUALIFICATION";
    public const string PurchaseRfq = "PURCHASE_RFQ";
    public const string Reporting = "REPORTING";
    public const string FinanceAccount = "FINANCE_ACCOUNT";
    public const string TaxCode = "TAX_CODE";
    public const string FiscalPeriod = "FISCAL_PERIOD";
    public const string Inventory = "INVENTORY";
    public const string Case = "CASE";
    public const string WorkOrder = "WORK_ORDER";
    public const string ServiceAssignment = "SERVICE_ASSIGNMENT";
    public const string WorkOrderLineItem = "WORK_ORDER_LINE_ITEM";
    public const string Lead = "LEAD";
    public const string Opportunity = "OPPORTUNITY";
    public const string Quotation = "QUOTATION";
    public const string SalesOrder = "SALES_ORDER";
    public const string SalesInvoice = "SALES_INVOICE";
    public const string Task = "TASK";
    public const string Workflow = "WORKFLOW";
    public const string Position = "POSITION";
    public const string CustomField = "CUSTOM_FIELD";
    public const string FormConfiguration = "FORM_CONFIGURATION";
    public const string IntegrationApi = "INTEGRATION_API";

    public static readonly string[] All =
    [
        Dashboard, Company, Role, User, Setting, Presence,
        BusinessPartner, BusinessPartnerGroup, HolidayCalendar, Product, Branch, Warehouse, Department, Currency,
        ExchangeRate, SalesPriceList, PurchasePriceList, Bank,
        PartnerBankAccount, PaymentTerm, PaymentMethod, Payment, GeneralJournal,
        Purchasing, SupplierQualification, PurchaseRfq, Reporting,
        FinanceAccount, TaxCode, FiscalPeriod, Inventory, Case, WorkOrder,
        ServiceAssignment, WorkOrderLineItem,
        Lead, Opportunity, Quotation, SalesOrder, SalesInvoice, Task, Workflow, Position,
        CustomField, FormConfiguration, IntegrationApi
    ];

    public static string Label(string resource) => resource switch
    {
        Dashboard => "Dashboard",
        Company => "Company",
        Role => "Role",
        User => "User",
        Setting => "Setting",
        Presence => "Presence (rekap karyawan)",
        BusinessPartner => "Business Partner",
        BusinessPartnerGroup => "Business Partner Group",
        HolidayCalendar => "Holiday Calendar",
        Product => "Product",
        Branch => "Branch",
        Warehouse => "Warehouse",
        Department => "Department",
        Currency => "Currency",
        ExchangeRate => "Exchange Rate",
        SalesPriceList => "Sales Price List",
        PurchasePriceList => "Purchase Price List",
        Bank => "Bank",
        PartnerBankAccount => "Rekening Bank Business Partner",
        PaymentTerm => "Payment Term",
        PaymentMethod => "Payment Method",
        Payment => "Payment",
        GeneralJournal => "General Journal",
        Purchasing => "Purchasing",
        SupplierQualification => "Supplier Qualification",
        PurchaseRfq => "RFQ and supplier comparison",
        Reporting => "Reporting",
        FinanceAccount => "Chart of Accounts",
        TaxCode => "Tax Code",
        FiscalPeriod => "Fiscal Year & Period",
        Inventory => "Inventory",
        Case => "Case",
        WorkOrder => "Work Order",
        ServiceAssignment => "Service Assignment",
        WorkOrderLineItem => "Work Order Line Item",
        Lead => "Lead",
        Opportunity => "Opportunity",
        Quotation => "Quotation",
        SalesOrder => "Sales Order",
        SalesInvoice => "Sales Invoice",
        Task => "Task",
        Workflow => "Workflow",
        Position => "Position",
        CustomField => "Custom Field",
        FormConfiguration => "Form Configuration",
        IntegrationApi => "Integration API",
        _ => resource
    };
}

public static class PermissionActions
{
    public const string View = "VIEW";
    public const string Create = "CREATE";
    public const string Edit = "EDIT";
    public const string Delete = "DELETE";
    public const string Submit = "SUBMIT";
    public const string Test = "TEST";
    public const string Publish = "PUBLISH";
    public const string Approve = "APPROVE";
    public const string Reject = "REJECT";
    public const string RequestRevision = "REQUEST_REVISION";
    public const string Return = "RETURN";
    public const string Cancel = "CANCEL";
    public const string Post = "POST";
    public const string Reverse = "REVERSE";
    public const string Export = "EXPORT";

    public static readonly string[] All =
    [
        View, Create, Edit, Delete, Submit, Test, Publish,
        Approve, Reject, RequestRevision, Return, Cancel,
        Post, Reverse, Export
    ];
}

public static class PermissionPolicies
{
    public const string DashboardView = "Permission:DASHBOARD:VIEW";
    public const string CompanyView = "Permission:COMPANY:VIEW";
    public const string RoleView = "Permission:ROLE:VIEW";
    public const string UserView = "Permission:USER:VIEW";
    public const string SettingView = "Permission:SETTING:VIEW";

    public static string Name(string resource, string action) => $"Permission:{resource}:{action}";

    public static void Register(AuthorizationOptions options)
    {
        foreach (var resource in PermissionResources.All)
        {
            foreach (var action in PermissionActions.All)
            {
                options.AddPolicy(Name(resource, action), policy =>
                    policy.Requirements.Add(new PermissionRequirement(resource, action)));
            }
        }
    }
}
