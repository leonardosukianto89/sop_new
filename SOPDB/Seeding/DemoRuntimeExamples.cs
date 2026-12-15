using System.Security.Claims;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SOPAPPLICATION.Attachments;
using SOPAPPLICATION.Purchasing;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPMODEL.Entities;

namespace SOPDB.Seeding;

public static class DemoRuntimeExamples
{
    public static async Task EnsureAsync(IServiceProvider services, CancellationToken token = default)
    {
        var db = services.GetRequiredService<ApplicationDbContext>();
        if (!await db.SystemSettings.AnyAsync(x => x.SettingKey == "setup.mode" && x.Value == "Demo", token)) return;
        var admin = await db.Users.SingleOrDefaultAsync(x => x.IsBuiltinAdmin && !x.IsDeleted, token);
        if (admin is null) return;
        var user = new ClaimsPrincipal(new ClaimsIdentity([
            new Claim(ClaimTypes.NameIdentifier, admin.Id.ToString()), new Claim(ClaimTypes.Name, admin.FullName)], "Demo"));
        using var entryScope = db.BeginTransactionEntry();
        await DemoExpandedExamples.EnsureAsync(services, user, token);
        const string attachmentMarker = "demo.attachments.20261116";
        if (await db.SystemSettings.AnyAsync(x => x.SettingKey == attachmentMarker, token)) return;
        var objectStorage = services.GetRequiredService<IAttachmentObjectStorage>();
        var scanner = services.GetRequiredService<IMalwareScanner>();
        if (!objectStorage.IsConfigured || !scanner.IsConfigured) return;
        var files = services.GetRequiredService<IAttachmentService>();
        var examples = new List<(string Resource, Guid Id)>();
        async Task AddAsync<TEntity>(string resource, IQueryable<TEntity> records) where TEntity : class
        {
            var id = await records.AsNoTracking().OrderBy(x => EF.Property<Guid>(x, "Id"))
                .Select(x => (Guid?)EF.Property<Guid>(x, "Id")).FirstOrDefaultAsync(token);
            if (id.HasValue) examples.Add((resource, id.Value));
        }
        await AddAsync(PermissionResources.Lead, db.Leads.Where(x => !x.IsDeleted));
        await AddAsync(PermissionResources.Opportunity, db.Opportunities.Where(x => !x.IsDeleted));
        await AddAsync(PermissionResources.Quotation, db.Quotations.Where(x => !x.IsDeleted));
        await AddAsync(PermissionResources.SalesOrder, db.SalesOrders.Where(x => !x.IsDeleted));
        await AddAsync(PermissionResources.SalesInvoice, db.SalesInvoices);
        await AddAsync(PermissionResources.Case, db.ServiceCases.Where(x => !x.IsDeleted));
        await AddAsync(PermissionResources.WorkOrder, db.WorkOrders.Where(x => !x.IsDeleted));
        await AddAsync(PermissionResources.Purchasing, db.PurchaseRequests);
        await AddAsync(PermissionResources.Purchasing, db.PurchaseOrders);
        await AddAsync(PermissionResources.Purchasing, db.PurchaseReceipts);
        await AddAsync(PermissionResources.Purchasing, db.SupplierInvoices);
        await AddAsync(PermissionResources.Payment, db.Payments);
        await AddAsync(PermissionResources.GeneralJournal, db.JournalEntries);
        await AddAsync("PURCHASE_RFQ", db.PurchaseRfqs);
        await AddAsync("SALES_INVOICE", db.TradeReturns.Where(x => x.Direction == "Sales"));
        await AddAsync("PURCHASING", db.TradeReturns.Where(x => x.Direction == "Purchase"));
        await AddAsync("PURCHASING", db.SupplierRefunds);
        await AddAsync("SALES_ORDER", db.OrderDeliveries);
        await AddAsync("SALES_ORDER", db.SalesGoodsIssues);
        var complete = true;
        foreach (var example in examples)
        {
            var existing = await (from link in db.AttachmentLinks
                                  join file in db.Attachments on link.AttachmentId equals file.Id
                                  join blob in db.AttachmentObjects on file.AttachmentObjectId equals blob.Id
                                  where link.Resource == example.Resource && link.EntityId == example.Id &&
                                      link.Category == "DemoExample"
                                  select new { file.Id, file.Version, file.IsDeleted, blob.MalwareScanStatus }).FirstOrDefaultAsync(token);
            if (existing is not null)
            {
                if (!existing.IsDeleted && existing.MalwareScanStatus != "Clean")
                    complete &= (await files.RescanAsync(user, existing.Id, existing.Version, token)).Succeeded;
                continue;
            }
            await using var content = new MemoryStream(Encoding.UTF8.GetBytes(
                $"Lampiran contoh data demo {example.Resource}.\nFile ini digunakan untuk latihan unggah dan unduh lampiran transaksi."));
            var result = await files.UploadAsync(user, new(content, "contoh-lampiran-demo.txt", "text/plain",
                example.Resource, example.Id, Category: "DemoExample"), token);
            complete &= result.Succeeded;
        }
        if (complete)
        {
            db.SystemSettings.Add(new SystemSetting { Module = "Demo", SettingKey = attachmentMarker,
                Label = "Lampiran contoh demo telah disiapkan", Value = "true", IsSystem = true });
            await db.SaveChangesAsync(token);
        }
    }
}
