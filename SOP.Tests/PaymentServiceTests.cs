using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Finance;
using SOPDB.Finance;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Core;
using SOPMODEL.Entities.Finance;
using SOPMODEL.Entities.MasterData;

namespace SOP.Tests;

public sealed partial class PaymentServiceTests
{
    [Fact]
    public async Task Create_allocate_submit_approve_and_post_payment()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db);
        var service = DomainIntegrationEventAssertions.Atomic<IPaymentService>(db, Service(db));
        var principal = Principal(seed.User);

        var command = new CreatePaymentCommand(
                PaymentDirections.Inbound,
                seed.Branch.Id,
                seed.Partner.Id,
                seed.Currency.Id,
                seed.Method.Id,
                seed.CashAccount.Id,
                null,
                new DateOnly(2026, 7, 28),
                new DateOnly(2026, 7, 28),
                100m,
                1m,
                "RCPT-001",
                "Unit test payment",
                "payment-test-001");
        var invalid = await service.CreateAsync(command with { Amount = 0m }, principal);
        Assert.False(invalid.Succeeded);
        Assert.Empty(await db.Payments.ToListAsync());
        var created = await service.CreateAsync(command, principal);

        Assert.True(created.Succeeded, string.Join("; ", created.Errors ?? []));
        Assert.Equal("PAY00001", created.Number);
        var allocated = await service.AddAllocationAsync(
            new AddPaymentAllocationCommand(
                created.Id!.Value,
                seed.OpenItem.Id,
                100m,
                0m,
                0m,
                0m,
                1m,
                "Full settlement"),
            principal);

        Assert.True(allocated.Succeeded, string.Join("; ", allocated.Errors ?? []));
        var payment = await db.Payments.SingleAsync();
        Assert.Equal(100m, payment.AppliedAmount);
        Assert.Equal(0m, payment.UnappliedAmount);

        var submitted = await service.SubmitAsync(
            payment.Id,
            payment.Version,
            principal);
        Assert.True(submitted.Succeeded, string.Join("; ", submitted.Errors ?? []));
        await db.Entry(payment).ReloadAsync();
        Assert.Equal(PaymentStatuses.PendingApproval, payment.Status);

        var approved = await service.ApproveAsync(
            payment.Id,
            payment.Version,
            principal);
        Assert.True(approved.Succeeded, string.Join("; ", approved.Errors ?? []));
        Assert.Equal(PaymentStatuses.Approved, payment.Status);
        await DomainIntegrationEventAssertions.VerifyAsync(db, "payment.payment.approved", payment.Id, payment.Version);
        await db.Entry(seed.OpenItem).ReloadAsync();
        Assert.Equal(0m, seed.OpenItem.SettledAmount);
        Assert.True((await service.PostAsync(payment.Id, payment.Version, principal)).Succeeded);
        Assert.Equal(PaymentStatuses.Posted, payment.Status);
        await db.Entry(seed.OpenItem).ReloadAsync();
        Assert.Equal(100m, seed.OpenItem.SettledAmount);
        Assert.Equal(OpenItemStatuses.Settled, seed.OpenItem.Status);
        Assert.Equal(0m, seed.OpenItem.OutstandingAmount);
        Assert.Equal(
            5,
            await db.AuditLogs.CountAsync(x =>
                x.Resource == PermissionResources.Payment));
        await DomainIntegrationEventAssertions.VerifyAsync(db, "payment.payment.posted", payment.Id, payment.Version);
    }

    [Fact]
    public async Task Posting_payment_partially_settles_open_item()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db);
        var service = Service(db);
        var principal = Principal(seed.User);

        var created = await service.CreateAsync(
            new CreatePaymentCommand(
                PaymentDirections.Inbound,
                seed.Branch.Id,
                seed.Partner.Id,
                seed.Currency.Id,
                seed.Method.Id,
                seed.CashAccount.Id,
                null,
                new DateOnly(2026, 7, 28),
                new DateOnly(2026, 7, 28),
                40m,
                1m,
                null,
                null,
                null),
            principal);
        Assert.True(created.Succeeded, string.Join("; ", created.Errors ?? []));
        var allocated = await service.AddAllocationAsync(
            new AddPaymentAllocationCommand(
                created.Id!.Value,
                seed.OpenItem.Id,
                40m,
                0m,
                0m,
                0m,
                1m,
                null),
            principal);
        Assert.True(allocated.Succeeded, string.Join("; ", allocated.Errors ?? []));
        var payment = await db.Payments.SingleAsync();
        var submitted = await service.SubmitAsync(
            payment.Id,
            payment.Version,
            principal);
        Assert.True(submitted.Succeeded, string.Join("; ", submitted.Errors ?? []));
        var approved = await service.ApproveAsync(
            payment.Id,
            payment.Version,
            principal);

        Assert.True(approved.Succeeded, string.Join("; ", approved.Errors ?? []));
        Assert.Equal(0m, seed.OpenItem.SettledAmount);
        Assert.True((await service.PostAsync(payment.Id, payment.Version, principal)).Succeeded);
        await db.Entry(seed.OpenItem).ReloadAsync();
        Assert.Equal(40m, seed.OpenItem.SettledAmount);
        Assert.Equal(OpenItemStatuses.PartiallySettled, seed.OpenItem.Status);
        Assert.Equal(60m, seed.OpenItem.OutstandingAmount);
    }

    [Fact]
    public async Task Allocation_after_posted_settlement_uses_remaining_open_item()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db);
        var service = Service(db);
        var principal = Principal(seed.User);

        var first = await service.CreateAsync(
            new CreatePaymentCommand(
                PaymentDirections.Inbound,
                seed.Branch.Id,
                seed.Partner.Id,
                seed.Currency.Id,
                seed.Method.Id,
                seed.CashAccount.Id,
                null,
                new DateOnly(2026, 7, 28),
                new DateOnly(2026, 7, 28),
                40m,
                1m,
                null,
                null,
                "payment-first"),
            principal);
        Assert.True(first.Succeeded, string.Join("; ", first.Errors ?? []));
        var firstAllocation = await service.AddAllocationAsync(
            new AddPaymentAllocationCommand(
                first.Id!.Value,
                seed.OpenItem.Id,
                40m,
                0m,
                0m,
                0m,
                1m,
                null),
            principal);
        Assert.True(firstAllocation.Succeeded, string.Join("; ", firstAllocation.Errors ?? []));
        var firstPayment = await db.Payments.SingleAsync(x => x.Id == first.Id);
        Assert.True((await service.SubmitAsync(
            firstPayment.Id,
            firstPayment.Version,
            principal)).Succeeded);
        Assert.True((await service.ApproveAsync(
            firstPayment.Id,
            firstPayment.Version,
            principal)).Succeeded);
        Assert.True((await service.PostAsync(firstPayment.Id, firstPayment.Version, principal)).Succeeded);
        await db.Entry(seed.OpenItem).ReloadAsync();
        Assert.Equal(40m, seed.OpenItem.SettledAmount);

        var second = await service.CreateAsync(
            new CreatePaymentCommand(
                PaymentDirections.Inbound,
                seed.Branch.Id,
                seed.Partner.Id,
                seed.Currency.Id,
                seed.Method.Id,
                seed.CashAccount.Id,
                null,
                new DateOnly(2026, 7, 29),
                new DateOnly(2026, 7, 29),
                60m,
                1m,
                null,
                null,
                "payment-second"),
            principal);
        Assert.True(second.Succeeded, string.Join("; ", second.Errors ?? []));

        var secondAllocation = await service.AddAllocationAsync(
            new AddPaymentAllocationCommand(
                second.Id!.Value,
                seed.OpenItem.Id,
                60m,
                0m,
                0m,
                0m,
                1m,
                "Remaining settlement"),
            principal);

        Assert.True(
            secondAllocation.Succeeded,
            string.Join("; ", secondAllocation.Errors ?? []));
        var secondPayment = await db.Payments.SingleAsync(x => x.Id == second.Id);
        Assert.True((await service.SubmitAsync(
            secondPayment.Id,
            secondPayment.Version,
            principal)).Succeeded);
        Assert.True((await service.ApproveAsync(
            secondPayment.Id,
            secondPayment.Version,
            principal)).Succeeded);
        Assert.True((await service.PostAsync(secondPayment.Id, secondPayment.Version, principal)).Succeeded);
        await db.Entry(seed.OpenItem).ReloadAsync();
        Assert.Equal(100m, seed.OpenItem.SettledAmount);
        Assert.Equal(OpenItemStatuses.Settled, seed.OpenItem.Status);
    }

    [Fact]
    public async Task Cancel_approved_payment_releases_reservation_without_settling_open_item()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db);
        var service = Service(db);
        var principal = Principal(seed.User);
        var created = await service.CreateAsync(
            new CreatePaymentCommand(
                PaymentDirections.Inbound,
                seed.Branch.Id,
                seed.Partner.Id,
                seed.Currency.Id,
                seed.Method.Id,
                seed.CashAccount.Id,
                null,
                new DateOnly(2026, 7, 28),
                new DateOnly(2026, 7, 28),
                100m,
                1m,
                null,
                null,
                null),
            principal);
        Assert.True(created.Succeeded, string.Join("; ", created.Errors ?? []));
        Assert.True((await service.AddAllocationAsync(
            new AddPaymentAllocationCommand(
                created.Id!.Value,
                seed.OpenItem.Id,
                100m,
                0m,
                0m,
                0m,
                1m,
                null),
            principal)).Succeeded);
        var payment = await db.Payments.SingleAsync();
        Assert.True((await service.SubmitAsync(
            payment.Id,
            payment.Version,
            principal)).Succeeded);
        Assert.True((await service.ApproveAsync(
            payment.Id,
            payment.Version,
            principal)).Succeeded);
        await db.Entry(seed.OpenItem).ReloadAsync();
        Assert.Equal(OpenItemStatuses.Open, seed.OpenItem.Status);

        var cancelled = await service.CancelAsync(
            payment.Id,
            payment.Version,
            principal);

        Assert.True(cancelled.Succeeded, string.Join("; ", cancelled.Errors ?? []));
        Assert.Equal(PaymentStatuses.Cancelled, payment.Status);
        await db.Entry(seed.OpenItem).ReloadAsync();
        Assert.Equal(0m, seed.OpenItem.SettledAmount);
        Assert.Equal(OpenItemStatuses.Open, seed.OpenItem.Status);
        Assert.Equal(100m, seed.OpenItem.OutstandingAmount);
    }

    [Fact]
    public async Task Allocation_rejects_amount_above_open_item_remaining()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db);
        var service = Service(db);
        var principal = Principal(seed.User);
        var created = await service.CreateAsync(
            new CreatePaymentCommand(
                PaymentDirections.Inbound,
                seed.Branch.Id,
                seed.Partner.Id,
                seed.Currency.Id,
                seed.Method.Id,
                seed.CashAccount.Id,
                null,
                new DateOnly(2026, 7, 28),
                new DateOnly(2026, 7, 28),
                150m,
                1m,
                null,
                null,
                null),
            principal);
        Assert.True(created.Succeeded, string.Join("; ", created.Errors ?? []));

        var result = await service.AddAllocationAsync(
            new AddPaymentAllocationCommand(
                created.Id!.Value,
                seed.OpenItem.Id,
                150m,
                0m,
                0m,
                0m,
                1m,
                null),
            principal);

        Assert.False(result.Succeeded);
        Assert.Contains("outstanding", string.Join("; ", result.Errors ?? []));
        Assert.Equal(0, await db.PaymentAllocations.CountAsync());
    }

    [Fact]
    public async Task Allocation_rejects_wrong_direction_for_open_item()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db);
        var service = Service(db);
        var principal = Principal(seed.User);
        var created = await service.CreateAsync(
            new CreatePaymentCommand(
                PaymentDirections.Outbound,
                seed.Branch.Id,
                seed.Partner.Id,
                seed.Currency.Id,
                seed.Method.Id,
                seed.CashAccount.Id,
                null,
                new DateOnly(2026, 7, 28),
                new DateOnly(2026, 7, 28),
                100m,
                1m,
                null,
                null,
                null),
            principal);
        Assert.True(created.Succeeded, string.Join("; ", created.Errors ?? []));

        var result = await service.AddAllocationAsync(
            new AddPaymentAllocationCommand(
                created.Id!.Value,
                seed.OpenItem.Id,
                100m,
                0m,
                0m,
                0m,
                1m,
                null),
            principal);

        Assert.False(result.Succeeded);
        Assert.Contains("Direction", string.Join("; ", result.Errors ?? []));
    }

    [Fact]
    public async Task Db_context_rejects_physical_payment_delete()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db);
        var payment = new Payment
        {
            Number = "PAYX",
            Direction = PaymentDirections.Inbound,
            BranchId = seed.Branch.Id,
            BusinessPartnerId = seed.Partner.Id,
            CurrencyId = seed.Currency.Id,
            PaymentMethodId = seed.Method.Id,
            Amount = 100m,
            ExchangeRateSnapshot = 1m,
            CreatedBy = seed.User.Id,
            UpdatedBy = seed.User.Id
        };
        db.Payments.Add(payment);
        await db.SaveChangesAsync();

        db.Payments.Remove(payment);
        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => db.SaveChangesAsync());

        Assert.Contains("tidak boleh dihapus fisik", exception.Message);
    }

    private static PaymentService Service(ApplicationDbContext db) =>
        new(
            db,
            new AllowAllPermissionChecker(),
            new MasterCodeService(db),
            new TransactionNumberService(db),
            new AuditService(db));

    private static ApplicationDbContext CreateDatabase()
    {
        if (SspRelationalTestDatabase.TryCreate() is { } relational) return relational;
        var options =
            new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
                .Options;
        return new ApplicationDbContext(options);
    }

    private static async Task<SeedState> SeedAsync(ApplicationDbContext db)
    {
        var user = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            UserName = "payment-tester",
            NormalizedUserName = "PAYMENT-TESTER",
            Email = "payment@example.test",
            NormalizedEmail = "PAYMENT@EXAMPLE.TEST",
            EmailCanonical = "payment@example.test",
            FullName = "Payment Tester",
            Status = UserStatuses.Active
        };
        var currency = new Currency
        {
            Code = "CUR0001",
            CurrencyCode = "IDR",
            IsoCode = "IDR",
            IsoNumericCode = "360",
            Name = "Rupiah",
            Symbol = "Rp",
            MinorUnitDigits = 2,
            RoundingIncrement = 0.01m,
            SymbolPosition = CurrencySymbolPositions.Before,
            IsIsoCurrency = true,
            IsSalesEnabled = true,
            IsPurchaseEnabled = true,
            IsActive = true,
            CreatedBy = user.Id,
            UpdatedBy = user.Id
        };
        var company = new Company
        {
            Code = "CMP0001",
            LegalName = "Demo Company",
            DisplayName = "Demo Company",
            TaxId = "010000000000000",
            BaseCurrencyId = currency.Id
        };
        var branch = new Branch
        {
            CompanyId = company.Id,
            Code = "BR0001",
            Name = "Head Office",
            IsHeadOffice = true,
            IsActive = true
        };
        var partner = new BusinessPartner
        {
            Code = "BP0001",
            Name = "Customer Test",
            PartnerType = "Customer",
            IsActive = true
        };
        var accountType = new FinanceAccountType
        {
            Code = "AST",
            Name = "Assets",
            SystemType = FinanceAccountSystemTypes.Asset,
            NormalBalance = FinanceAccountNormalBalances.Debit,
            CreatedBy = user.Id,
            UpdatedBy = user.Id
        };
        var accountSubtype = new FinanceAccountSubtype
        {
            Code = "CASH",
            Name = "Cash and Bank",
            AccountTypeId = accountType.Id,
            SystemBehaviorKey = "CASH",
            IsActive = true,
            CreatedBy = user.Id,
            UpdatedBy = user.Id
        };
        var cashAccount = new FinanceAccount
        {
            Code = "ACC00001",
            AccountNumber = "1100",
            Name = "Cash and Bank",
            AccountTypeId = accountType.Id,
            AccountSubtypeId = accountSubtype.Id,
            NormalBalance = FinanceAccountNormalBalances.Debit,
            IsPostable = true,
            Status = FinanceAccountStatuses.Active,
            CurrencyId = currency.Id,
            CreatedBy = user.Id,
            UpdatedBy = user.Id
        };
        var method = new PaymentMethod
        {
            Code = "PM0001",
            Name = "Transfer Bank",
            MethodType = PaymentMethodTypes.BankTransfer,
            SupportsInbound = true,
            SupportsOutbound = true,
            RequiresBankAccount = true,
            IsActive = true,
            CreatedBy = user.Id,
            UpdatedBy = user.Id
        };
        var openItem = new OpenItem
        {
            Number = "OI00001",
            ItemType = OpenItemTypes.Receivable,
            BranchId = branch.Id,
            BusinessPartnerId = partner.Id,
            CurrencyId = currency.Id,
            SourceType = "SalesInvoice",
            SourceNumber = "INV-TEST-001",
            DocumentDate = new DateOnly(2026, 7, 1),
            DueDate = new DateOnly(2026, 7, 31),
            OriginalAmount = 100m,
            Status = OpenItemStatuses.Open,
            CreatedBy = user.Id,
            UpdatedBy = user.Id
        };
        db.Users.Add(user);
        db.Currencies.Add(currency);
        db.Companies.Add(company);
        db.Branches.Add(branch);
        db.BusinessPartners.Add(partner);
        db.FinanceAccountTypes.Add(accountType);
        db.FinanceAccountSubtypes.Add(accountSubtype);
        db.FinanceAccounts.Add(cashAccount);
        db.PaymentMethods.Add(method);
        db.OpenItems.Add(openItem);
        await db.SaveChangesAsync();
        return new SeedState(
            user,
            branch,
            partner,
            currency,
            method,
            cashAccount,
            openItem);
    }

    private static ClaimsPrincipal Principal(ApplicationUser user) =>
        new(new ClaimsIdentity(
        [
            new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new Claim(ClaimTypes.Name, user.UserName!)
        ], "Test"));

    private sealed class AllowAllPermissionChecker : IPermissionChecker
    {
        public Task<bool> HasPermissionAsync(
            ClaimsPrincipal principal,
            string resource,
            string action) => Task.FromResult(true);
    }

    private sealed record SeedState(
        ApplicationUser User,
        Branch Branch,
        BusinessPartner Partner,
        Currency Currency,
        PaymentMethod Method,
        FinanceAccount CashAccount,
        OpenItem OpenItem);
}
