using System.Security.Claims;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Finance;
using SOPAPPLICATION.Printing;
using SOPDB.Finance;
using SOPDB.Integration;
using SOPDB.Persistence;
using SOPDB.Reporting;
using SOPDB.Security;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Finance;
using SOPMODEL.Entities.Identity;
using SOPMODEL.Entities.MasterData;
using SOPMODEL.Entities.Purchasing;
using SOPMODEL.Entities.Sales;
using SOPMODEL.Entities.Service;

namespace SOP.Tests;

public sealed partial class DocumentPrintServiceTests
{
    [Fact]
    public async Task Partner_access_filters_documents_lookups_print_API_export_and_writes()
    {
        await using var db = Database();
        await VerifyPartnerAccessAsync(db);
    }

    [ScratchDatabaseFact]
    [Trait("Category", "Relational")]
    public async Task Native_partner_access_filters_documents_and_inherited_partners()
    {
        await using var db = SspRelationalTestDatabase.TryCreate()!;
        try { await VerifyPartnerAccessAsync(db); }
        finally { await db.Database.EnsureDeletedAsync(); }
    }

    private static async Task VerifyPartnerAccessAsync(ApplicationDbContext db)
    {
        var seed = await SeedAsync(db);
        seed.User.IsBuiltinAdmin = true;
        var denied = new BusinessPartner { Code = "BP-OTHER", Name = "Other partner", PartnerType = "Both" };
        var allowedInvoice = Invoice("SI-ALLOWED", seed.Partner.Id);
        var deniedInvoice = Invoice("SI-DENIED", denied.Id);
        var date = allowedInvoice.InvoiceDate;
        var rfq = new PurchaseRfq
        {
            Number = "RFQ-PARTNER", Title = "Shared RFQ", BranchId = seed.Branch.Id, DepartmentId = seed.Department.Id,
            BaseCurrencyId = seed.Currency.Id, CreatedBy = seed.User.Id, UpdatedBy = seed.User.Id,
            RequestDate = date, ResponseDeadline = date.AddDays(7), IdempotencyKey = "RFQ-PARTNER", RequestHash = new string('a', 64)
        };
        var allowedCase = Case("CASE-ALLOWED", seed.Partner.Id);
        var deniedCase = Case("CASE-DENIED", denied.Id);
        db.AddRange(denied, allowedInvoice, deniedInvoice, allowedCase, deniedCase, rfq,
            new FieldDefinition { Resource = PermissionResources.SalesInvoice, FieldKey = "number", Name = "Number" });
        var invoices = new[] { allowedInvoice, deniedInvoice };
        foreach (var invoice in invoices)
        {
            db.Add(new SalesInvoiceLine { SalesInvoiceId = invoice.Id, ProductId = seed.Product.Id,
                WarehouseId = seed.Warehouse.Id, LineNumber = 1, Description = seed.Product.Name,
                Quantity = 1m, UnitPrice = 100m, LineTotal = 100m });
            db.Add(new PurchaseOrder { Number = "PO-" + invoice.Number, SupplierId = invoice.CustomerId,
                BranchId = seed.Branch.Id, DepartmentId = seed.Department.Id, WarehouseId = seed.Warehouse.Id,
                CurrencyId = seed.Currency.Id, OrderDate = date, RequiredDate = date.AddDays(7),
                CreatedBy = seed.User.Id, UpdatedBy = seed.User.Id });
            db.Add(new RfqSupplierInvitation { PurchaseRfqId = rfq.Id, SupplierId = invoice.CustomerId, InvitedBy = seed.User.Id });
            db.Add(new SupplierBid { PurchaseRfqId = rfq.Id, SupplierId = invoice.CustomerId, Number = "BID-" + invoice.Number,
                IdempotencyKey = "BID-" + invoice.Number, RevisionNumber = 1, CurrencyId = seed.Currency.Id,
                CurrencyCodeSnapshot = "IDR", CreatedBy = seed.User.Id, SubmittedBy = seed.User.Id, SubmittedAt = DateTime.UtcNow,
                Status = "Submitted", QuotationDate = date, ValidUntil = date.AddDays(7), RateDate = date,
                SupplierReference = invoice.Number, RequestHash = new string('a', 64),
                TaxSnapshotJson = JsonSerializer.Serialize(new TaxCalculationSnapshot(date, "IDR", 0, 1m, false, [], [])) });
        }
        foreach (var serviceCase in new[] { allowedCase, deniedCase })
            db.Add(new WorkOrder { Number = "WO-" + serviceCase.Number, ServiceCaseId = serviceCase.Id,
                BranchId = seed.Branch.Id, OwnerUserId = seed.User.Id, Subject = serviceCase.Subject,
                Description = serviceCase.Description, ServiceAddress = "Jl. Test 1" });
        await db.SaveChangesAsync();
        foreach (var invoice in invoices)
        {
            var receivable = new OpenItem { Number = "AR-" + invoice.Number, BranchId = invoice.BranchId,
                BusinessPartnerId = invoice.CustomerId, CurrencyId = invoice.CurrencyId, SourceType = "SalesInvoice",
                SourceId = invoice.Id, SourceNumber = invoice.Number, DocumentDate = date, DueDate = invoice.DueDate,
                OriginalAmount = invoice.TotalAmount };
            db.Add(receivable);
            invoice.OpenItemId = receivable.Id;
            invoice.ApprovedAt = DateTime.UtcNow;
            invoice.ApprovedBy = seed.User.Id;
            invoice.Status = SalesInvoiceStatuses.Approved;
        }
        await db.SaveChangesAsync();

        var principal = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, seed.User.Id.ToString())], "Test"));
        var permissions = new TestPermissions(true);
        var api = new IntegrationTransactionReadService(db, permissions, new FieldAccessService(db));
        await db.ConfigureRecordScopeAsync(principal);
        Assert.Equal(2, (await api.ListAsync("sales-invoices", null, null, null, principal)).TotalCount);

        var restriction = new UserBusinessPartnerAccess { UserId = seed.User.Id, BusinessPartnerId = seed.Partner.Id };
        db.Add(restriction);
        await db.SaveChangesAsync();
        await db.ConfigureRecordScopeAsync(principal);
        Assert.Equal(seed.Partner.Id, (await db.BusinessPartners.SingleAsync()).Id);
        Assert.Equal(seed.Partner.Id, (await db.PurchaseOrders.SingleAsync()).SupplierId);
        Assert.Equal(allowedCase.Id, (await db.WorkOrders.SingleAsync()).ServiceCaseId);
        Assert.Equal(allowedInvoice.Id, (await db.SalesInvoiceLines.SingleAsync()).SalesInvoiceId);
        Assert.Equal(rfq.Id, (await db.PurchaseRfqs.SingleAsync()).Id);
        Assert.Equal(seed.Partner.Id, (await db.RfqSupplierInvitations.SingleAsync()).SupplierId);
        Assert.Equal(seed.Partner.Id, (await db.SupplierBids.SingleAsync()).SupplierId);
        Assert.Equal(1, (await api.ListAsync("sales-invoices", null, null, null, principal)).TotalCount);
        Assert.Equal(404, (await api.GetAsync("sales-invoices", deniedInvoice.Id, null, principal)).StatusCode);
        Assert.Equal(200, (await api.GetAsync("sales-invoices", allowedInvoice.Id, null, principal)).StatusCode);
        Assert.Equal(DocumentPrintStatus.NotFound, (await Service(db).GetAsync(principal, "sales-invoice", deniedInvoice.Id)).Status);
        Assert.Equal(DocumentPrintStatus.Found, (await Service(db).GetAsync(principal, "sales-invoice", allowedInvoice.Id)).Status);

        var report = await new OperationalReports(db, permissions).RunAsync(new("sales", date, date, date), principal, export: true);
        Assert.Single(report.Rows);
        Assert.Contains(allowedInvoice.Number, report.Rows[0].Values);
        using (db.BeginTransactionEntry())
        {
            var unauthorized = Invoice("SI-FORGED", denied.Id);
            db.Add(unauthorized);
            await Assert.ThrowsAsync<OperationalPostingException>(() => db.SaveChangesAsync());
            db.Entry(unauthorized).State = EntityState.Detached;
        }

        db.Remove(restriction);
        await db.SaveChangesAsync();
        await db.ConfigureRecordScopeAsync(principal);
        Assert.Equal(2, await db.SalesInvoices.CountAsync());

        SalesInvoice Invoice(string number, Guid partnerId) => new()
        {
            Number = number, CustomerId = partnerId, BranchId = seed.Branch.Id, CurrencyId = seed.Currency.Id,
            InvoiceDate = new(2026, 11, 11), DueDate = new(2026, 11, 18), SubtotalAmount = 100m, TotalAmount = 100m
        };

        ServiceCase Case(string number, Guid partnerId) => new()
        {
            Number = number, Subject = number, Description = "Partner access fixture", BusinessPartnerId = partnerId,
            BranchId = seed.Branch.Id, OwnerUserId = seed.User.Id
        };
    }
}
