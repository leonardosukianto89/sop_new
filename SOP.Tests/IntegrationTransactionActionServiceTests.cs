using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Integration;
using SOPDB.Finance;
using SOPDB.Integration;
using SOPDB.Persistence;
using SOPDB.Purchasing;
using SOPDB.Sales;
using SOPDB.Security;
using SOPDB.Services;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Core;
using SOPMODEL.Entities.Finance;

namespace SOP.Tests;

public sealed class IntegrationTransactionActionServiceTests
{
    [Fact]
    public async Task Payment_reverse_API_uses_domain_version_conflict_instead_of_unsupported_action()
    {
        await using var db = CreateDatabase();
        var actor = SeedActor(db);
        var payment = SeedPayment(db, actor.Id);
        payment.Status = PaymentStatuses.Posted;
        await db.SaveChangesAsync();
        var result = await Service(db).ExecuteAsync(new IntegrationTransactionActionCommand(
            "payments", payment.Id, "reverse", payment.Version - 1, "API correction", new DateOnly(2026, 8, 1), null, null), Principal(actor));
        Assert.False(result.Succeeded);
        Assert.Equal(409, result.StatusCode);
        Assert.Equal("stale_update", result.ErrorCode);
        Assert.Equal(payment.Version, result.Version);
        Assert.Equal(PaymentStatuses.Posted, payment.Status);
        Assert.Empty(await db.OpenItemSettlementEvents.ToListAsync());
    }

    [Fact]
    public async Task Execute_runs_payment_cancel_through_domain_service_and_returns_filtered_data()
    {
        await using var db = CreateDatabase();
        var actor = SeedActor(db);
        var payment = SeedPayment(db, actor.Id);
        await db.SaveChangesAsync();
        var service = Service(db);

        var result = await service.ExecuteAsync(
            new IntegrationTransactionActionCommand(
                "payments",
                payment.Id,
                "cancel",
                payment.Version,
                null,
                null,
                null,
                "number,status"),
            Principal(actor));

        Assert.True(result.Succeeded, result.ErrorMessage);
        Assert.Equal(200, result.StatusCode);
        Assert.Equal(PermissionResources.Payment, result.Resource);
        Assert.Equal(payment.Id, result.Id);
        Assert.Equal("cancel", result.Action);
        Assert.Equal(6, result.Version);
        Assert.NotNull(result.Payload);
        Assert.Equal("W/\"6\"", result.Payload!["etag"]);

        var data = Assert.IsAssignableFrom<IReadOnlyDictionary<string, object?>>(
            result.Payload["data"]);
        Assert.Equal("PAY-ACTION-001", data["number"]);
        Assert.Equal(PaymentStatuses.Cancelled, data["status"]);
        Assert.False(data.ContainsKey("amount"));

        var stored = await db.Payments.SingleAsync();
        Assert.Equal(PaymentStatuses.Cancelled, stored.Status);
        Assert.Equal(6, stored.Version);
        Assert.Equal(1, await db.AuditLogs.CountAsync(x =>
            x.Resource == PermissionResources.Payment &&
            x.Action == "CANCEL"));
    }

    [Fact]
    public async Task Execute_returns_409_and_current_version_for_stale_action()
    {
        await using var db = CreateDatabase();
        var actor = SeedActor(db);
        var payment = SeedPayment(db, actor.Id);
        await db.SaveChangesAsync();
        var service = Service(db);

        var result = await service.ExecuteAsync(
            new IntegrationTransactionActionCommand(
                "payments",
                payment.Id,
                "cancel",
                4,
                null,
                null,
                null,
                null),
            Principal(actor));

        Assert.False(result.Succeeded);
        Assert.Equal(409, result.StatusCode);
        Assert.Equal("stale_update", result.ErrorCode);
        Assert.Equal(5, result.Version);
        Assert.Contains("Version saat ini 5", result.ErrorMessage);
    }

    [Fact]
    public async Task Execute_rejects_unsupported_document_action()
    {
        await using var db = CreateDatabase();
        var service = Service(db);

        var result = await service.ExecuteAsync(
            new IntegrationTransactionActionCommand(
                "purchase-receipts",
                Guid.NewGuid(),
                "cancel",
                1,
                null,
                null,
                null,
                null),
            Principal(SeedActor(db)));

        Assert.False(result.Succeeded);
        Assert.Equal(404, result.StatusCode);
        Assert.Equal("unsupported_action", result.ErrorCode);
    }

    private static IntegrationTransactionActionService Service(
        ApplicationDbContext db)
    {
        var permission = new AllowAllPermissionChecker();
        var numberService = new TransactionNumberService(db);
        var audit = new AuditService(db);
        return new IntegrationTransactionActionService(
            db,
            new GeneralJournalService(db, permission, numberService, audit),
            new QuotationService(db, permission, numberService, audit),
            new SalesOrderService(db, permission, numberService, audit),
            new SalesInvoiceService(db, permission, numberService, audit),
            new PaymentService(
                db,
                permission,
                new MasterCodeService(db),
                numberService,
                audit),
            new PurchasingService(db, permission, numberService, audit),
            new IntegrationTransactionReadService(
                db,
                permission,
                new FieldAccessService(db)));
    }

    private static ApplicationDbContext CreateDatabase()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;
        return new ApplicationDbContext(options);
    }

    private static ApplicationUser SeedActor(ApplicationDbContext db)
    {
        var actor = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            UserName = "integration-action",
            NormalizedUserName = "INTEGRATION-ACTION",
            Email = "integration-action@example.test",
            NormalizedEmail = "INTEGRATION-ACTION@EXAMPLE.TEST",
            EmailConfirmed = true
        };
        db.Users.Add(actor);
        return actor;
    }

    private static Payment SeedPayment(ApplicationDbContext db, Guid actorId)
    {
        var company = new Company { Code = "CO-TEST", LegalName = "Test Company", DisplayName = "Test Company" };
        var branch = new Branch { Code = "BR-TEST", Name = "Test Branch", CompanyId = company.Id };
        db.AddRange(company, branch);
        var payment = new Payment
        {
            Id = Guid.NewGuid(),
            Number = "PAY-ACTION-001",
            Direction = PaymentDirections.Inbound,
            BranchId = branch.Id,
            BusinessPartnerId = Guid.NewGuid(),
            CurrencyId = Guid.NewGuid(),
            PaymentMethodId = Guid.NewGuid(),
            TransactionDate = new DateOnly(2026, 7, 29),
            ValueDate = new DateOnly(2026, 7, 29),
            Amount = 100m,
            AppliedAmount = 0m,
            ExchangeRateSnapshot = 1m,
            Status = PaymentStatuses.Draft,
            CreatedBy = actorId,
            UpdatedBy = actorId,
            Version = 5
        };
        db.Payments.Add(payment);
        return payment;
    }

    private static ClaimsPrincipal Principal(ApplicationUser user) =>
        new(new ClaimsIdentity(
            [
                new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
                new Claim(ClaimTypes.Name, user.UserName ?? "integration-action")
            ],
            "Test"));

    private sealed class AllowAllPermissionChecker : IPermissionChecker
    {
        public Task<bool> HasPermissionAsync(
            ClaimsPrincipal principal,
            string resource,
            string action) =>
            Task.FromResult(true);
    }
}
