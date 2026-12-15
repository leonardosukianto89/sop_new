using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Finance;
using SOPAPPLICATION.Sales;
using SOPDB.Finance;
using SOPMODEL.Entities.MasterData;

namespace SOP.Tests;

public sealed partial class SalesInvoiceServiceTests
{
    [Fact]
    public async Task Invoice_tax_uses_effective_rate_and_preserves_approved_snapshot()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db);
        var type = new FinanceAccountType { Code = "TAX-LIAB", Name = "Tax Liability", SystemType = "Liability", NormalBalance = "Credit", CreatedBy = seed.User.Id, UpdatedBy = seed.User.Id };
        var subtype = new FinanceAccountSubtype { Code = "TAX-OUTPUT", Name = "Output Tax", AccountTypeId = type.Id, SystemBehaviorKey = "TAX", CreatedBy = seed.User.Id, UpdatedBy = seed.User.Id };
        var account = new FinanceAccount { Code = "ACC-OUTPUT", AccountNumber = "2300", Name = "Output Tax", AccountTypeId = type.Id, AccountSubtypeId = subtype.Id, NormalBalance = "Credit", IsPostable = true, Status = "Active", CreatedBy = seed.User.Id, UpdatedBy = seed.User.Id };
        db.AddRange(type, subtype, account);
        var code = new TaxCode { Code = "TEST-VAT", Name = "Versioned VAT", TaxType = "PPN", AppliesTo = "Sales", CalculationMethod = "Percentage", IsActive = true, OutputTaxAccountId = account.Id, CreatedBy = seed.User.Id, UpdatedBy = seed.User.Id };
        var old = new TaxRateVersion { TaxCodeId = code.Id, VersionNo = 1, RatePercentage = 12, TaxableBaseNumerator = 11, TaxableBaseDenominator = 12,
            ValidFrom = new(2025, 1, 1), ValidTo = new(2026, 7, 31), Status = TaxRateStatuses.Superseded, CreatedBy = seed.User.Id, UpdatedBy = seed.User.Id };
        var current = new TaxRateVersion { TaxCodeId = code.Id, VersionNo = 2, RatePercentage = 12,
            ValidFrom = new(2026, 8, 1), ValidTo = new(9999, 12, 31), Status = TaxRateStatuses.Published, CreatedBy = seed.User.Id, UpdatedBy = seed.User.Id };
        db.AddRange(code, old, current);
        await db.SaveChangesAsync();
        var service = Service(db);
        var user = Principal(seed.User);
        var created = await service.CreateAsync(new(seed.Branch.Id, new(2026, 7, 30), new(2026, 8, 30), 0, null, "tax-invoice-001",
            [new(seed.OrderOneLineOne.Id, 2m, null)], [code.Id]), user);
        Assert.True(created.Succeeded, string.Join("; ", created.Errors ?? []));
        var invoice = await db.SalesInvoices.SingleAsync();
        var snapshot = InvoiceTaxSnapshotService.Read(invoice.TaxCalculationSnapshotJson)!;
        Assert.Equal(old.Id, snapshot.Components.Single().Rule.RateVersionId);
        Assert.Equal((invoice.SubtotalAmount - invoice.DiscountAmount) * .11m, invoice.TaxAmount);
        var updated = await service.UpdateDetailsAsync(new(invoice.Id, new(2026, 8, 1), new(2026, 8, 30), 0, null, invoice.Version), user);
        Assert.True(updated.Succeeded);
        Assert.Equal(current.Id, InvoiceTaxSnapshotService.Read(invoice.TaxCalculationSnapshotJson)!.Components.Single().Rule.RateVersionId);
        Assert.Equal((invoice.SubtotalAmount - invoice.DiscountAmount) * .12m, invoice.TaxAmount);
        var stored = invoice.TaxCalculationSnapshotJson;
        var approved = await service.ApproveAsync(new(invoice.Id, invoice.Version), user);
        Assert.True(approved.Succeeded);
        Assert.Equal(stored, invoice.TaxCalculationSnapshotJson);
        Assert.Equal(invoice.TotalAmount, (await db.OpenItems.SingleAsync()).OriginalAmount);
        var changePosted = await service.UpdateDetailsAsync(new(invoice.Id, new(2026, 7, 30), new(2026, 8, 30), 0, null, invoice.Version), user);
        Assert.False(changePosted.Succeeded);
        Assert.Equal(stored, invoice.TaxCalculationSnapshotJson);
    }
}
