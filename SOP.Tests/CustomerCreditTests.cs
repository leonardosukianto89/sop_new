using Microsoft.EntityFrameworkCore;
using SOPDB.Persistence;
using SOPDB.Sales;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Core;
using SOPMODEL.Entities.Finance;
using SOPMODEL.Entities.MasterData;

namespace SOP.Tests;

public sealed class CustomerCreditTests
{
    [Fact]
    public async Task Credit_check_uses_existing_receivables_and_rejects_currency_mismatch_and_blacklist()
    {
        await using var db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        var currency = new Currency { Code = "IDR", CurrencyCode = "IDR", Name = "Rupiah", Symbol = "Rp" };
        var company = new Company { Code = "CREDIT-CO", LegalName = "Credit Company", DisplayName = "Credit Company", BaseCurrencyId = currency.Id };
        var branch = new Branch { Code = "CREDIT-BR", Name = "Credit Branch", CompanyId = company.Id };
        var customer = new BusinessPartner { Code = "BP", Name = "Customer", EnforceCreditLimit = true, CreditLimit = 100, CreditLimitCurrencyId = currency.Id };
        db.AddRange(customer, currency, company, branch);
        db.OpenItems.Add(new OpenItem { Number = "AR1", BusinessPartnerId = customer.Id, BranchId = branch.Id, CurrencyId = currency.Id, OriginalAmount = 80, ItemType = OpenItemTypes.Receivable, SourceNumber = "INV1", SourceType = "SalesInvoice", DueDate = new(2099, 1, 1) });
        await db.SaveChangesAsync();
        var service = new CustomerCreditService(db);
        var allowed = await service.CheckAsync(customer.Id, currency.Id, 20);
        Assert.True(allowed.Allowed);
        Assert.Equal(100, allowed.ExposureAfter);
        Assert.False((await service.CheckAsync(customer.Id, currency.Id, 21)).Allowed);
        Assert.False((await service.CheckAsync(customer.Id, Guid.NewGuid(), 1)).Allowed);
        customer.IsBlacklisted = true; customer.BlacklistReason = "On hold"; await db.SaveChangesAsync();
        Assert.False((await service.CheckAsync(customer.Id, currency.Id, 0)).Allowed);
    }
}
