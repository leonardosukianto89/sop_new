using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Demo;
using SOPDB.Persistence;
using SOPDB.Security;

namespace SOPDB.Demo;

public sealed class DemoScenarioService(ApplicationDbContext db, IPermissionChecker permissions) : IDemoScenarioService
{
    public async Task<IReadOnlyList<DemoScenario>> GetAsync(ClaimsPrincipal user, CancellationToken cancellationToken = default)
    {
        var definitions = new[]
        {
            new DemoScenario("sales", "Sales", "From a prospect to payment.",
            [Step("Lead", "LEAD", "/Leads/Index", "Sales", "Qualified customer"),
             Step("Opportunity", "OPPORTUNITY", "/Opportunities/Index", "Sales", "Sales pipeline"),
             Step("Quotation", "QUOTATION", "/Quotations/Index", "Sales / Approver", "Accepted price and quantity"),
             Step("Sales Order", "SALES_ORDER", "/SalesOrders/Index", "Sales / Approver", "Stock reservation"),
             Step("Delivery", "SALES_ORDER", "/SalesOrders/Index", "Warehouse", "Stock issue and cost"),
             Step("Invoice", "SALES_INVOICE", "/SalesInvoices/Index", "Finance", "Receivable and journal"),
             Step("Payment", "PAYMENT", "/Payments/Index", "Finance", "Cash and settlement")],
            ["Discount approval", "Partial delivery / invoice", "Backorder", "Return / credit note"], []),
            new DemoScenario("purchase", "Purchasing", "From a requirement to supplier payment.",
            [Step("Supplier", "BUSINESS_PARTNER", "/MasterData/Index?type=business-partner", "Purchasing", "Supplier identity"),
             Step("Supplier qualification", "SUPPLIER_QUALIFICATION", "/SupplierQualifications/Index", "Purchasing / Approver", "Approved qualification and validity"),
             Step("Request", "PURCHASING", "/Purchasing/Index?type=request", "Purchasing", "Purchase requirement"),
             Step("RFQ and comparison", "PURCHASE_RFQ", "/Purchasing/Rfqs/Index", "Purchasing / Approver", "Supplier responses and approved selection"),
             Step("Order", "PURCHASING", "/Purchasing/Index?type=order", "Purchasing / Approver", "Supplier commitment"),
             Step("Receipt", "PURCHASING", "/Purchasing/Index?type=receipt", "Warehouse", "Stock receipt and value"),
             Step("Invoice", "PURCHASING", "/Purchasing/Index?type=invoice", "Finance", "Three-way match and payable"),
             Step("Payment", "PAYMENT", "/Payments/Index", "Finance", "Cash and settlement")],
            ["Supplier quotation comparison", "Partial receipt", "Price / quantity variance", "Return / debit note"], []),
            new DemoScenario("inventory", "Inventory", "Trace quantities and costs.",
            [Step("Stock", "INVENTORY", "/Inventory/Index?type=stock", "Warehouse", "On hand, reserved and available"),
             Step("Transfer", "INVENTORY", "/Inventory/TransferDemo", "Warehouse", "Ship, in transit and receive"),
             Step("Stock Count", "INVENTORY", "/Inventory/CountGuide", "Warehouse / Approver", "Count variance"),
             Step("Ledger", "INVENTORY", "/Inventory/Index?type=ledger", "Finance / Warehouse", "Stock movements and valuation")],
            ["Lot / serial", "Adjustment", "FIFO / average costing", "Landed cost"], []),
            new DemoScenario("service", "Service", "Resolve a customer case.",
            [Step("Case", "CASE", "/Cases/Index", "Service", "Customer issue"),
             Step("Work Order", "WORK_ORDER", "/WorkOrders/Index", "Coordinator", "Schedule and work scope"),
             Step("Assignment", "SERVICE_ASSIGNMENT", "/ServiceAssignments/Index", "Technician", "Accept and execute work"),
             Step("Completion", "WORK_ORDER", "/WorkOrders/Index", "Coordinator", "Actual work and materials"),
             Step("Close", "CASE", "/Cases/Index", "Service", "Resolution and history")],
            ["Declined assignment", "On hold", "Schedule conflict", "Reopen case"], []),
            new DemoScenario("finance", "Finance", "Trace a transaction to its accounts.",
            [Step("Journal", "GENERAL_JOURNAL", "/GeneralJournals/Index", "Finance / Approver", "Balanced posting"),
             Step("Open Items", "PAYMENT", "/Payments/Index?type=open-item", "Finance", "Receivables and payables"),
             Step("Reports", "REPORTING", "/Reports/Financial", "Finance", "Ledger and financial statements"),
             Step("Closing", "FISCAL_PERIOD", "/FiscalCalendar/Index", "Finance / Approver", "Period checks and locks")],
            ["Advance / partial payment", "Withholding", "Currency gain / loss", "Reversal / accrual / budget"], [])
        };
        var results = new List<DemoScenario>();
        foreach (var scenario in definitions)
        {
            var visible = new List<DemoStep>();
            foreach (var step in scenario.Steps)
                if (await permissions.HasPermissionAsync(user, step.Resource, PermissionActions.View)) visible.Add(step);
            if (visible.Count == 0) continue;
            IReadOnlyList<DemoExample> examples = scenario.Code switch
            {
                "sales" => await db.SalesOrders.AsNoTracking().Where(x => !x.IsDeleted).OrderByDescending(x => x.CreatedAt).Take(3)
                    .Select(x => new DemoExample(x.Number, x.Status, "/SalesOrders/Overview?id=" + x.Id)).ToListAsync(cancellationToken),
                "purchase" => await db.PurchaseOrders.AsNoTracking().OrderByDescending(x => x.CreatedAt).Take(3)
                    .Select(x => new DemoExample(x.Number, x.Status, "/Purchasing/Overview/" + x.Id + "?type=order")).ToListAsync(cancellationToken),
                "service" => await db.ServiceCases.AsNoTracking().Where(x => !x.IsDeleted).OrderByDescending(x => x.CreatedAt).Take(3)
                    .Select(x => new DemoExample(x.Number, x.Status, "/Cases/Overview?id=" + x.Id)).ToListAsync(cancellationToken),
                "finance" => await db.JournalEntries.AsNoTracking().OrderByDescending(x => x.CreatedAt).Take(3)
                    .Select(x => new DemoExample(x.Number, x.Status, "/GeneralJournals/Overview?id=" + x.Id)).ToListAsync(cancellationToken),
                _ => []
            };
            results.Add(scenario with { Steps = visible, Examples = examples });
        }
        return results;
    }
    private static DemoStep Step(string name, string resource, string url, string role, string effect) => new(name, resource, url,
        role.Replace("Finance", "Finance (demo.user05)")
            .Replace("Sales", "Sales (demo.user01 / demo.user02)")
            .Replace("Purchasing", "Purchasing (demo.user03)")
            .Replace("Warehouse", "Warehouse (demo.user04)")
            .Replace("Approver", "Approver (see assigned account in Approval Inbox)"), effect);
}
