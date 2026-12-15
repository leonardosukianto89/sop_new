using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SOPAPPLICATION.Finance;
using SOPAPPLICATION.Sales;
using SOPDB.Finance;
using SOPDB.Persistence;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Finance;
using SOPMODEL.Entities.Sales;

namespace SOPDB.Seeding;

// Called only during initial demo bootstrap, before sample workflow definitions
// are installed. It exercises the ordinary default approval/domain commands.
// Existing deployments never rerun this fixture or reset their business data.
internal static class DemoIntegrationScenarioSeedData
{
    internal const string Key = "demo-integration-source-v1";

    internal static async Task EnsureAsync(IServiceProvider services, ApplicationUser administrator)
    {
        var db = services.GetRequiredService<ApplicationDbContext>();
        var journalService = services.GetRequiredService<IGeneralJournalService>();
        var quotations = services.GetRequiredService<IQuotationService>();
        var orders = services.GetRequiredService<ISalesOrderService>();
        var invoices = services.GetRequiredService<ISalesInvoiceService>();
        var payments = services.GetRequiredService<IPaymentService>();
        var principal = new ClaimsPrincipal(new ClaimsIdentity([
            new Claim(ClaimTypes.NameIdentifier, administrator.Id.ToString()),
            new Claim(ClaimTypes.Name, administrator.UserName ?? "Demo administrator")], "DemoBootstrap"));
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var period = await (from p in db.FiscalPeriods
            join year in db.FiscalYears on p.FiscalYearId equals year.Id
            where !p.IsDeleted && !year.IsDeleted && p.Status == FiscalPeriodStatuses.Open && year.Status == FiscalYearStatuses.Open &&
                !db.FiscalPeriodModuleLocks.Any(m => m.FiscalPeriodId == p.Id && !m.IsDeleted && m.Status != FiscalPeriodStatuses.Open)
            orderby p.StartDate <= today && p.EndDate >= today descending, p.StartDate
            select p).FirstAsync();
        var date = today >= period.StartDate && today <= period.EndDate ? today : period.StartDate;
        var opportunity = await db.Opportunities.Where(x => !x.IsDeleted && x.Status == "Open" && x.Stage != "New" &&
            db.BusinessPartners.Any(p => p.Id == x.BusinessPartnerId && p.IsActive && (p.PartnerType == "Customer" || p.PartnerType == "Both")))
            .OrderBy(x => x.Number).FirstAsync();
        var warehouse = await db.Warehouses.Where(x => x.IsActive && db.Branches.Any(b => b.Id == x.BranchId && b.IsActive)).OrderBy(x => x.Code).FirstAsync();
        var product = await db.Products.Where(x => x.IsActive && x.IsSellable && !x.IsInventoryItem && x.ProductType == "Service" && x.UnitPrice > 0)
            .OrderBy(x => x.Code).FirstAsync();
        var cash = await CashBankAccountPolicy.Eligible(db, opportunity.CurrencyId).OrderBy(x => x.Code).FirstAsync();
        var method = await db.PaymentMethods.Where(x => !x.IsDeleted && x.IsActive && x.SupportsInbound && x.MethodType == "Cash" &&
            !x.RequiresBankAccount && !x.RequiresInstrument).OrderBy(x => x.Code).FirstAsync();
        var physical = await db.StockBalances.SumAsync(x => x.OnHandQuantity);
        var reserved = await db.StockBalances.SumAsync(x => x.ReservedQuantity);
        var stockEntries = await db.StockLedgerEntries.CountAsync();
        await using var transaction = db.Database.IsRelational()
            ? await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable) : null;
        var previousScenarios = db.DemoIntegrationEventScenarios;
        db.DemoIntegrationEventScenarios = new Dictionary<string, string>
        { ["sales.quotation.accepted"] = "transient", ["sales.sales_order.confirmed"] = "dead-letter" };
        try
        {
            Require(await journalService.CreateAsync(new(warehouse.BranchId, date, date, opportunity.CurrencyId,
                "INTEGRATION-DEMO", "Draft journal for the local integration example", Key + ".journal"), principal));
            var created = await quotations.CreateAsync(new(opportunity.Id, null, null, date.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc),
                date.AddDays(30).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc), 1, "Local integration service sale", null, Key + ".quotation"), principal);
            Require(created);
            var quote = await db.Quotations.SingleAsync(x => x.Id == created.Id);
            var quoteLine = await db.QuotationLines.SingleOrDefaultAsync(x => x.QuotationId == quote.Id);
            if (quoteLine is null)
            {
                // A zero-tax transport example makes no claim about tax rates.
                Require(await quotations.AddLineAsync(new(quote.Id, product.Id, null, 1, 0, 0, false, null, quote.Version), principal));
                quoteLine = await db.QuotationLines.SingleAsync(x => x.QuotationId == quote.Id);
            }
            if (quote.Status == QuotationStatuses.Draft) Require(await quotations.SubmitAsync(new(quote.Id, quote.Version), principal));
            if (quote.Status == QuotationStatuses.PendingApproval) Require(await quotations.ApproveAsync(new(quote.Id, quote.Version), principal));
            if (quote.Status == QuotationStatuses.Approved)
                Require(await quotations.AcceptAsync(new(quote.Id, new Dictionary<Guid, decimal> { [quoteLine.Id] = 1 }, quote.Version), principal));
            if (quote.Status != QuotationStatuses.Accepted) throw new InvalidOperationException("The integration demo quotation was not accepted.");
            var ordered = await orders.CreateFromQuotationAsync(new(quote.Id, date.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc), warehouse.Id,
                new Dictionary<Guid, decimal> { [quoteLine.Id] = 1 }, "Local integration service order", Key + ".order"), principal);
            Require(ordered);
            var order = await db.SalesOrders.SingleAsync(x => x.Id == ordered.Id);
            if (order.Status == SalesOrderStatuses.Draft) Require(await orders.SubmitAsync(new(order.Id, order.Version), principal));
            if (order.Status == SalesOrderStatuses.PendingApproval) Require(await orders.ApproveAsync(new(order.Id, order.Version), principal));
            var orderLine = await db.SalesOrderLines.SingleAsync(x => x.SalesOrderId == order.Id);
            var invoiced = await invoices.CreateAsync(new(warehouse.BranchId, date, date.AddDays(30), 0,
                "Local integration service invoice", Key + ".invoice", [new(orderLine.Id, 1, null)]), principal);
            Require(invoiced);
            var invoice = await db.SalesInvoices.SingleAsync(x => x.Id == invoiced.Id);
            if (invoice.Status == SalesInvoiceStatuses.Draft) Require(await invoices.ApproveAsync(new(invoice.Id, invoice.Version), principal));
            if (!invoice.OpenItemId.HasValue) throw new InvalidOperationException("The integration demo invoice did not create its receivable.");
            var received = await payments.CreateAsync(new(PaymentDirections.Inbound, warehouse.BranchId, invoice.CustomerId, invoice.CurrencyId,
                method.Id, cash.Id, null, date, date, invoice.TotalAmount, 1, "INTEGRATION-DEMO", "Local integration service payment", Key + ".payment"), principal);
            Require(received);
            var payment = await db.Payments.SingleAsync(x => x.Id == received.Id);
            if (!await db.PaymentAllocations.AnyAsync(x => x.PaymentId == payment.Id))
                Require(await payments.AddAllocationAsync(new(payment.Id, invoice.OpenItemId.Value, invoice.TotalAmount, 0, 0, 0, 1,
                    "Settle the local integration example"), principal));
            if (payment.Status == PaymentStatuses.Draft) Require(await payments.SubmitAsync(payment.Id, payment.Version, principal));
            if (payment.Status == PaymentStatuses.PendingApproval) Require(await payments.ApproveAsync(payment.Id, payment.Version, principal));
            if (payment.Status == PaymentStatuses.Approved) Require(await payments.PostAsync(payment.Id, payment.Version, principal));
            if (payment.Status != PaymentStatuses.Posted) throw new InvalidOperationException("The integration demo payment was not posted.");
            if (physical != await db.StockBalances.SumAsync(x => x.OnHandQuantity) || reserved != await db.StockBalances.SumAsync(x => x.ReservedQuantity) ||
                stockEntries != await db.StockLedgerEntries.CountAsync())
                throw new InvalidOperationException("The service integration example must not change inventory quantities or stock ledger.");
            if (transaction is not null) await transaction.CommitAsync();
        }
        catch
        {
            if (transaction is not null) await transaction.RollbackAsync();
            db.ChangeTracker.Clear(); throw;
        }
        finally { db.DemoIntegrationEventScenarios = previousScenarios; }
    }

    private static void Require(object result)
    {
        var type = result.GetType();
        if (type.GetProperty("Succeeded")?.GetValue(result) is true) return;
        var errors = type.GetProperty("Errors")?.GetValue(result) as IEnumerable<string>;
        throw new InvalidOperationException("Cannot create the domain-backed integration fixture: " + string.Join("; ", errors ?? []));
    }
}
