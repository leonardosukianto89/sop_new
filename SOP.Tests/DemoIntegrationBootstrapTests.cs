using System.Security.Claims;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SOPDB;
using SOPDB.Integration;
using SOPDB.Persistence;
using SOPDB.Seeding;
using SOPMODEL.Entities.Finance;
using SOPMODEL.Entities.Integration;

namespace SOP.Tests;

public sealed partial class DemoDataBootstrapTests
{
    [Fact]
    public async Task Fresh_demo_integrations_use_real_domain_history_and_restart_does_not_reseed()
    {
        var configuration = IntegrationBootstrapConfiguration(DatabaseProviders.InMemory, null);
        await VerifyIntegrationBootstrapAsync(configuration);
    }

    [ScratchDatabaseFact]
    [Trait("Category", "Relational")]
    public async Task Native_fresh_demo_integrations_preserve_domain_relations_and_prepare_once()
    {
        await using var scratch = SspRelationalTestDatabase.TryCreate()!;
        try
        {
            var configuration = IntegrationBootstrapConfiguration(scratch.Database.IsNpgsql() ? DatabaseProviders.PostgreSql : DatabaseProviders.MySql,
                scratch.Database.GetDbConnection().ConnectionString);
            await VerifyIntegrationBootstrapAsync(configuration);
        }
        finally { await scratch.Database.EnsureDeletedAsync(); }
    }

    private static IConfiguration IntegrationBootstrapConfiguration(string provider, string? connection) => new ConfigurationBuilder()
        .AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Database:Provider"] = provider, ["Database:InMemoryName"] = "integration-bootstrap-" + Guid.NewGuid().ToString("N"),
            ["Database:AutoMigrateOnStartup"] = "false", ["ConnectionStrings:DefaultConnection"] = connection,
            ["Database:MariaDbServerVersion"] = "10.4.32", ["DemoData:Enabled"] = "true", ["BootstrapAdmin:Password"] = "Admin1234!",
            ["SettingSecrets:MasterKeyBase64"] = Convert.ToBase64String(Enumerable.Range(1,32).Select(x => (byte)x).ToArray()),
            ["SettingSecrets:KeyReference"] = "integration-bootstrap-tests-v1", ["IntegrationApi:LocalDemo:Enabled"] = "true"
        }).Build();

    private static async Task VerifyIntegrationBootstrapAsync(IConfiguration configuration)
    {
        var services = new ServiceCollection(); services.AddLogging(); services.AddSopDatabase(configuration);
        await using var provider = services.BuildServiceProvider();
        await SeedData.InitializeAsync(provider, configuration, new TestEnvironment());
        await using var scope = provider.CreateAsyncScope(); var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var messages = await db.OutboxMessages.OrderBy(x => x.EventType).ToListAsync();
        Assert.Equal(6, messages.Count);
        Assert.Equal(DomainIntegrationEvents.Definitions.Select(x => x.EventType).Order(), messages.Select(x => x.EventType));
        foreach (var message in messages)
        {
            Assert.True(await DomainIntegrationEventFacts.IsVerifiedAsync(db, message));
            Assert.Equal(OutboxMessageStatuses.Pending, message.Status); Assert.Equal(0, message.AttemptCount);
            using var headers = JsonDocument.Parse(message.HeadersJson);
            if (message.EventType is "sales.quotation.accepted" or "sales.sales_order.confirmed")
                Assert.Equal(message.EventType == "sales.quotation.accepted" ? "transient" : "dead-letter", headers.RootElement.GetProperty("demoScenario").GetString());
            else Assert.False(headers.RootElement.TryGetProperty("demoScenario", out _));
        }
        Assert.Empty(await db.WebhookDeliveries.ToListAsync()); Assert.Empty(await db.DemoWebhookReceipts.ToListAsync());
        var quote = await db.Quotations.SingleAsync(x => x.IdempotencyKey == "demo-integration-source-v1.quotation");
        var order = await db.SalesOrders.SingleAsync(x => x.IdempotencyKey == "demo-integration-source-v1.order");
        var invoice = await db.SalesInvoices.SingleAsync(x => x.IdempotencyKey == "demo-integration-source-v1.invoice");
        var payment = await db.Payments.SingleAsync(x => x.IdempotencyKey == "demo-integration-source-v1.payment");
        Assert.Equal(quote.Id, order.QuotationId); Assert.Equal("Accepted", quote.Status); Assert.Equal("Approved", invoice.Status);
        Assert.Equal(PaymentStatuses.Posted, payment.Status);
        var line = Assert.Single(await db.SalesInvoiceLines.Where(x => x.SalesInvoiceId == invoice.Id).ToListAsync());
        Assert.Equal(order.Id, line.SalesOrderId); Assert.Equal(0, line.TaxAmount);
        var allocation = Assert.Single(await db.PaymentAllocations.Where(x => x.PaymentId == payment.Id).ToListAsync());
        Assert.Equal(invoice.OpenItemId, allocation.OpenItemId);
        var openItem = await db.OpenItems.SingleAsync(x => x.Id == invoice.OpenItemId);
        Assert.Equal(OpenItemStatuses.Settled, openItem.Status); Assert.Equal(0, openItem.OutstandingAmount); Assert.Equal(invoice.TotalAmount, openItem.SettledAmount);
        var allJournalLines = await db.JournalEntryLines.ToListAsync(); Assert.Equal(allJournalLines.Sum(x => x.DebitAmount), allJournalLines.Sum(x => x.CreditAmount));
        var before = new { Messages = messages.Select(x => x.EventId).ToArray(), Stock = await db.StockBalances.SumAsync(x => x.OnHandQuantity),
            Ledger = await db.StockLedgerEntries.CountAsync(), Journals = await db.JournalEntries.CountAsync(), Payments = await db.Payments.CountAsync() };
        var admin = await db.Users.SingleAsync(x => x.IsBuiltinAdmin); var principal = new ClaimsPrincipal(new ClaimsIdentity([
            new Claim(ClaimTypes.NameIdentifier, admin.Id.ToString()), new Claim(ClaimTypes.Name, admin.UserName!)], "Test"));
        var prepare = scope.ServiceProvider.GetRequiredService<DemoIntegrationPreparationService>();
        var first = await prepare.PrepareAsync(principal); Assert.True(first.Succeeded, string.Join("; ", first.Messages)); Assert.True(first.Changed);
        var second = await prepare.PrepareAsync(principal); Assert.True(second.Succeeded); Assert.False(second.Changed);
        Assert.Equal(1, await db.AuditLogs.CountAsync(x => x.Action == "PREPARE_LOCAL_INTEGRATIONS"));
        await SeedData.InitializeAsync(provider, configuration, new TestEnvironment());
        db.ChangeTracker.Clear();
        Assert.Equal(before.Messages.Order(), await db.OutboxMessages.OrderBy(x => x.EventId).Select(x => x.EventId).ToArrayAsync());
        Assert.Equal(before.Stock, await db.StockBalances.SumAsync(x => x.OnHandQuantity)); Assert.Equal(before.Ledger, await db.StockLedgerEntries.CountAsync());
        Assert.Equal(before.Journals, await db.JournalEntries.CountAsync()); Assert.Equal(before.Payments, await db.Payments.CountAsync());
    }
}
