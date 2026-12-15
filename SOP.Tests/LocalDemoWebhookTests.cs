using System.Globalization;
using System.Net;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using SOPAPPLICATION.Integration;
using SOPDB.Integration;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;
using SOPDB.Settings;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Integration;

namespace SOP.Tests;

public sealed class LocalDemoWebhookTests
{
    private const string Secret = "LocalWebhookTestSigningValue2026!";
    private static readonly IWebhookSecretProtector Protector = new WebhookSecretProtector(Options.Create(new SecretSettingOptions
    { MasterKeyBase64 = Convert.ToBase64String(Enumerable.Range(1, 32).Select(x => (byte)x).ToArray()), KeyReference = "local-webhook-tests" }));

    [Fact]
    public async Task Local_receiver_checks_signatures_and_accepts_a_duplicate_once_without_network_delivery()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString("N")).Options;
        await using var db = new ApplicationDbContext(options); await CheckReceiverAsync(db, () => new(options));
    }

    [ScratchDatabaseFact]
    [Trait("Category", "Relational")]
    public async Task Local_receiver_persists_one_receipt_and_audit_in_a_native_database()
    {
        await using var db = SspRelationalTestDatabase.TryCreate()!;
        try { await CheckReceiverAsync(db, () => SspRelationalTestDatabase.OpenExisting(db)); }
        finally { await db.Database.EnsureDeletedAsync(); }
    }

    private static async Task CheckReceiverAsync(ApplicationDbContext db, Func<ApplicationDbContext> createContext)
    {
        var seed = await SeedAsync(db, "local-success");
        await using var services = Provider(createContext); var network = new NoNetworkHandler();
        using var handler = new LocalDemoWebhookHandler(services.GetRequiredService<IServiceScopeFactory>(), Options.Create(new LocalDemoWebhookOptions { Enabled = true })) { InnerHandler = network };
        using var client = new HttpClient(handler);
        using (var bad = Request(seed, corruptSignature: true)) { using var response = await client.SendAsync(bad); Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode); }
        Assert.Empty(await db.DemoWebhookReceipts.ToListAsync());
        for (var attempt = 0; attempt < 2; attempt++)
        {
            using var request = Request(seed); using var response = await client.SendAsync(request); Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync()); Assert.Equal(attempt == 1, body.RootElement.GetProperty("duplicate").GetBoolean());
        }
        Assert.Equal(0, network.Calls); Assert.Single(await db.DemoWebhookReceipts.ToListAsync());
        Assert.Equal(1, await db.AuditLogs.CountAsync(x => x.Action == "RECEIVE_DEMO_WEBHOOK"));
        using var tampered = Request(seed, differentBody: true); using var conflict = await client.SendAsync(tampered); Assert.Equal(HttpStatusCode.BadRequest, conflict.StatusCode);
        Assert.Single(await db.DemoWebhookReceipts.ToListAsync());
    }

    [Fact]
    public async Task Local_demo_blocks_external_targets_before_the_network_handler()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString("N")).Options;
        await using var services = Provider(() => new(options)); var network = new NoNetworkHandler();
        using var handler = new LocalDemoWebhookHandler(services.GetRequiredService<IServiceScopeFactory>(), Options.Create(new LocalDemoWebhookOptions { Enabled = true })) { InnerHandler = network };
        using var client = new HttpClient(handler); using var response = await client.PostAsync("https://external.example.test/webhook", new StringContent("{}"));
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode); Assert.Equal(0, network.Calls);
    }

    [Fact]
    public async Task Real_worker_reaches_dead_letter_then_manual_retry_delivers_locally_and_retains_attempts()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString("N")).Options;
        await using var db = new ApplicationDbContext(options); var seed = await SeedAsync(db, "local-dead-letter", "dead-letter");
        await using var services = Provider(() => new(options)); var network = new NoNetworkHandler();
        using var handler = new LocalDemoWebhookHandler(services.GetRequiredService<IServiceScopeFactory>(), Options.Create(new LocalDemoWebhookOptions { Enabled = true })) { InnerHandler = network };
        using var client = new HttpClient(handler);
        var worker = new WebhookDeliveryProcessor(db, Protector, new ClientFactory(client), Options.Create(new WebhookDeliveryOptions { MaxAttempts = 2, InitialRetrySeconds = 1 }), NullLogger<WebhookDeliveryProcessor>.Instance);
        Assert.Equal(1, await worker.ProcessOnceAsync()); seed.Message.AvailableAt = DateTime.UtcNow.AddSeconds(-1); await db.SaveChangesAsync();
        Assert.Equal(1, await worker.ProcessOnceAsync()); Assert.Equal(OutboxMessageStatuses.DeadLetter, seed.Message.Status); Assert.Equal(2, await db.WebhookDeliveries.CountAsync());
        Assert.Empty(await db.DemoWebhookReceipts.ToListAsync());
        var api = new IntegrationApiService(db, new AllowAll(), new AuditService(db), Protector);
        var retried = await api.RetryWebhookOutboxAsync(new RetryWebhookOutboxCommand(seed.Message.Id, "Retry local demo after receiver recovery"),
            new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, seed.User.Id.ToString())], "Test")));
        Assert.True(retried.Succeeded); Assert.Equal(1, await worker.ProcessOnceAsync()); Assert.Equal(OutboxMessageStatuses.Published, seed.Message.Status);
        Assert.Equal(3, await db.WebhookDeliveries.CountAsync()); Assert.Single(await db.DemoWebhookReceipts.ToListAsync()); Assert.Equal(0, network.Calls);
    }

    [Fact]
    public async Task Expired_processing_claim_is_recovered_by_one_of_two_workers()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString("N")).Options;
        await using var db = new ApplicationDbContext(options); var seed = await SeedAsync(db, "local-success");
        seed.Message.Status = OutboxMessageStatuses.Processing; seed.Message.LockedUntil = DateTime.UtcNow.AddMinutes(-1); await db.SaveChangesAsync();
        await using var services = Provider(() => new(options)); var network = new NoNetworkHandler();
        using var handler = new LocalDemoWebhookHandler(services.GetRequiredService<IServiceScopeFactory>(), Options.Create(new LocalDemoWebhookOptions { Enabled = true })) { InnerHandler = network };
        using var client = new HttpClient(handler);
        await using var first = new ApplicationDbContext(options); await using var second = new ApplicationDbContext(options);
        var attempts = await Task.WhenAll(Worker(first, client).ProcessOnceAsync(), Worker(second, client).ProcessOnceAsync());
        Assert.Equal(1, attempts.Sum()); Assert.Single(await db.DemoWebhookReceipts.ToListAsync()); Assert.Single(await db.WebhookDeliveries.ToListAsync());
        await db.Entry(seed.Message).ReloadAsync(); Assert.Equal(OutboxMessageStatuses.Published, seed.Message.Status); Assert.Equal(0, network.Calls);
    }

    [Fact]
    public async Task An_unproved_domain_event_is_dead_lettered_before_delivery()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString("N")).Options;
        await using var db = new ApplicationDbContext(options); var seed = await SeedAsync(db, "local-success");
        seed.Message.Status = OutboxMessageStatuses.Published;
        var source = Guid.NewGuid();
        var unproved = new OutboxMessage { EventId = DomainIntegrationEvents.EventId("sales.quotation.accepted", source, 5), EventType = "sales.quotation.accepted",
            AggregateResource = "QUOTATION", AggregateId = source.ToString(), AggregateVersion = 5,
            PayloadJson = JsonSerializer.Serialize(new { schemaVersion = 1, eventType = "sales.quotation.accepted", aggregate = new { resource = "QUOTATION", id = source, version = 5 }, transition = new { from = "Sent", to = "Accepted" } }),
            AvailableAt = DateTime.UtcNow.AddSeconds(-1) };
        db.OutboxMessages.Add(unproved); await db.SaveChangesAsync();
        var network = new NoNetworkHandler(); using var client = new HttpClient(network);
        Assert.Equal(0, await Worker(db, client).ProcessOnceAsync()); Assert.Equal(0, network.Calls);
        Assert.Equal(OutboxMessageStatuses.DeadLetter, unproved.Status); Assert.Contains("committed source", unproved.LastError);
    }

    [ScratchDatabaseFact]
    [Trait("Category", "Relational")]
    public async Task Native_lost_acknowledgement_and_restart_keep_one_immutable_receipt()
    {
        await using var db = SspRelationalTestDatabase.TryCreate()!;
        try
        {
            var seed = await SeedAsync(db, "local-success");
            await using var services = Provider(() => SspRelationalTestDatabase.OpenExisting(db)); var network = new NoNetworkHandler();
            using var receiver = new LocalDemoWebhookHandler(services.GetRequiredService<IServiceScopeFactory>(), Options.Create(new LocalDemoWebhookOptions { Enabled = true })) { InnerHandler = network };
            using var lostAck = new LoseFirstAcknowledgement { InnerHandler = receiver }; using var client = new HttpClient(lostAck);
            Assert.Equal(1, await Worker(db, client).ProcessOnceAsync());
            Assert.Equal(OutboxMessageStatuses.Pending, seed.Message.Status); Assert.Single(await db.DemoWebhookReceipts.ToListAsync());
            seed.Message.AvailableAt = DateTime.UtcNow.AddSeconds(-1); await db.SaveChangesAsync();
            // A new context reloads the provider's timestamp precision/DateTime
            // kind, just as a process restart would. Its body must hash equally.
            await using (var restarted = SspRelationalTestDatabase.OpenExisting(db))
                Assert.Equal(1, await Worker(restarted, client).ProcessOnceAsync());
            await db.Entry(seed.Message).ReloadAsync(); Assert.Equal(OutboxMessageStatuses.Published, seed.Message.Status);
            Assert.Equal(2, await db.WebhookDeliveries.CountAsync());
            var receipt = Assert.Single(await db.DemoWebhookReceipts.ToListAsync()); Assert.Equal(1, await db.AuditLogs.CountAsync(x => x.Action == "RECEIVE_DEMO_WEBHOOK"));
            var success = await db.WebhookDeliveries.SingleAsync(x => x.Status == WebhookDeliveryStatuses.Succeeded);
            Assert.Contains("\"duplicate\":true", success.ResponseBodyMasked); Assert.Equal(0, network.Calls);
            receipt.BodyMaskedJson = "{}";
            await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync());
            db.ChangeTracker.Clear();
            var message = await db.OutboxMessages.SingleAsync(); message.AggregateVersion++;
            await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync());
        }
        finally { await db.Database.EnsureDeletedAsync(); }
    }

    private static WebhookDeliveryProcessor Worker(ApplicationDbContext db, HttpClient client) => new(db, Protector, new ClientFactory(client),
        Options.Create(new WebhookDeliveryOptions { MaxAttempts = 3, InitialRetrySeconds = 1 }), NullLogger<WebhookDeliveryProcessor>.Instance);

    [ScratchDatabaseFact]
    [Trait("Category", "Relational")]
    public async Task Native_manual_retry_rolls_back_on_audit_failure_and_a_double_click_queues_once()
    {
        await using var db = SspRelationalTestDatabase.TryCreate()!;
        try
        {
            var seed = await SeedAsync(db, "local-success"); seed.Message.Status = OutboxMessageStatuses.DeadLetter; await db.SaveChangesAsync();
            var principal = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, seed.User.Id.ToString())], "Test"));
            var command = new RetryWebhookOutboxCommand(seed.Message.Id, "Receiver restored");
            await using (var failed = SspRelationalTestDatabase.OpenExisting(db, new RejectRetryAudit()))
            {
                var api = new IntegrationApiService(failed, new AllowAll(), new AuditService(failed), Protector);
                await Assert.ThrowsAsync<InvalidOperationException>(() => api.RetryWebhookOutboxAsync(command, principal));
            }
            await db.Entry(seed.Message).ReloadAsync(); Assert.Equal(OutboxMessageStatuses.DeadLetter, seed.Message.Status);
            Assert.Equal(0, seed.Message.ManualRetryCount); Assert.Equal(0, await db.AuditLogs.CountAsync(x => x.Action == "RETRY_WEBHOOK_OUTBOX"));
            await using var first = SspRelationalTestDatabase.OpenExisting(db); await using var second = SspRelationalTestDatabase.OpenExisting(db);
            var results = await Task.WhenAll(new IntegrationApiService(first, new AllowAll(), new AuditService(first), Protector).RetryWebhookOutboxAsync(command, principal),
                new IntegrationApiService(second, new AllowAll(), new AuditService(second), Protector).RetryWebhookOutboxAsync(command, principal));
            Assert.All(results, result => Assert.True(result.Succeeded)); await db.Entry(seed.Message).ReloadAsync();
            Assert.Equal(OutboxMessageStatuses.Pending, seed.Message.Status); Assert.Equal(1, seed.Message.ManualRetryCount);
            Assert.Equal(1, await db.AuditLogs.CountAsync(x => x.Action == "RETRY_WEBHOOK_OUTBOX"));
        }
        finally { await db.Database.EnsureDeletedAsync(); }
    }

    [Fact]
    public async Task Preparation_requires_committed_source_facts_and_never_fabricates_missing_history()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString("N")).Options;
        await using var db = new ApplicationDbContext(options); var seed = await SeedAsync(db, "local-success");
        var api = new IntegrationApiService(db, new AllowAll(), new AuditService(db), Protector);
        var service = new DemoIntegrationPreparationService(db, new AuditService(db), Protector, Options.Create(new LocalDemoWebhookOptions { Enabled = true }), api);
        var result = await service.PrepareAsync(new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, seed.User.Id.ToString())], "Test")));
        Assert.False(result.Succeeded); Assert.False(result.Changed); Assert.Equal(5, result.Messages.Count);
        Assert.Single(await db.OutboxMessages.ToListAsync()); Assert.Single(await db.ApiClients.ToListAsync()); Assert.Single(await db.WebhookSubscriptions.ToListAsync());
        Assert.Empty(await db.DemoWebhookReceipts.ToListAsync()); Assert.Empty(await db.AuditLogs.ToListAsync());
    }

    private sealed class RejectRetryAudit : SaveChangesInterceptor
    {
        public override ValueTask<int> SavedChangesAsync(SaveChangesCompletedEventData data, int result, CancellationToken token = default)
        {
            if (data.Context!.ChangeTracker.Entries<AuditLog>().Any(x => x.Entity.Action == "RETRY_WEBHOOK_OUTBOX"))
                throw new InvalidOperationException("Injected failure after retry save, before audited commit.");
            return ValueTask.FromResult(result);
        }
    }
    private sealed class LoseFirstAcknowledgement : DelegatingHandler
    {
        private bool lost;
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            var response = await base.SendAsync(request, token);
            if (!lost && response.IsSuccessStatusCode) { lost = true; response.Dispose(); throw new HttpRequestException("Injected lost acknowledgement after receiver commit."); }
            return response;
        }
    }

    private sealed record Seed(ApplicationUser User, WebhookSubscription Subscription, OutboxMessage Message);
    private static async Task<Seed> SeedAsync(ApplicationDbContext db, string path, string? scenario = null)
    {
        var role = new ApplicationRole { Id = Guid.NewGuid(), Code = "LOCAL-TEST", Name = "Local receiver test", NormalizedName = "LOCAL RECEIVER TEST" };
        var user = new ApplicationUser { Id = Guid.NewGuid(), UserName = "local-receiver-test", NormalizedUserName = "LOCAL-RECEIVER-TEST", Email = "receiver@example.test",
            NormalizedEmail = "RECEIVER@EXAMPLE.TEST", EmailCanonical = "receiver@example.test", Status = UserStatuses.Active, IsBuiltinAdmin = true };
        var client = new ApiClient { ClientId = "local-test-client", Name = "Local test client", RoleId = role.Id, CreatedBy = user.Id, UpdatedBy = user.Id, ValidFrom = DateTime.UtcNow.AddDays(-1) };
        var secret = Protector.Protect(Secret);
        var subscription = new WebhookSubscription { Code = "LOCAL-TEST", ApiClientId = client.Id, Name = "Local test subscription", EndpointUrl = "https://integrations.example.test/webhooks/" + path,
            EventTypesJson = "[\"integration.local_test\"]", IncludePayload = true, SecretHash = secret.Hash, SigningSecretEncrypted = secret.Ciphertext,
            SigningSecretKeyReference = secret.EncryptionKeyReference, SecretHint = secret.Hint, ValidFrom = DateTime.UtcNow.AddDays(-1), CreatedBy = user.Id, UpdatedBy = user.Id };
        var message = new OutboxMessage { EventType = "integration.local_test", AggregateResource = "INTEGRATION_API", AggregateId = client.Id.ToString(), PayloadJson = "{\"value\":1}",
            HeadersJson = scenario is null ? "{}" : JsonSerializer.Serialize(new { demoScenario = scenario }), AvailableAt = DateTime.UtcNow.AddMinutes(-1) };
        db.Roles.Add(role); db.Users.Add(user); db.ApiClients.Add(client); db.WebhookSubscriptions.Add(subscription); db.OutboxMessages.Add(message); await db.SaveChangesAsync();
        return new(user, subscription, message);
    }
    private static ServiceProvider Provider(Func<ApplicationDbContext> factory) => new ServiceCollection().AddScoped(_ => factory()).AddSingleton(Protector).BuildServiceProvider();
    private static HttpRequestMessage Request(Seed seed, bool corruptSignature = false, bool differentBody = false)
    {
        var message = seed.Message;
        var body = JsonSerializer.Serialize(new { eventId = message.EventId, eventType = message.EventType, aggregate = new { resource = message.AggregateResource, id = message.AggregateId, version = message.AggregateVersion },
            payload = new { value = differentBody ? 2 : 1 }, correlationId = message.CorrelationId, occurredAt = DomainIntegrationEvents.CanonicalUtc(message.OccurredAt),
            headers = JsonSerializer.Deserialize<JsonElement>(message.HeadersJson) });
        var timestamp = DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture);
        var hash = Convert.ToHexString(HMACSHA256.HashData(Encoding.UTF8.GetBytes(Secret), Encoding.UTF8.GetBytes(timestamp + "." + message.EventId + "." + body))).ToLowerInvariant();
        var request = new HttpRequestMessage(HttpMethod.Post, seed.Subscription.EndpointUrl) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
        foreach (var pair in new Dictionary<string, string> { ["X-SOP-Timestamp"] = timestamp, ["X-SOP-Event-Id"] = message.EventId, ["X-SOP-Event-Type"] = message.EventType,
            ["X-SOP-Aggregate-Resource"] = message.AggregateResource, ["X-SOP-Aggregate-Id"] = message.AggregateId, ["X-SOP-Subscription-Id"] = seed.Subscription.Id.ToString(),
            ["X-SOP-Signature"] = "v1=" + (corruptSignature ? new string('0', 64) : hash) }) request.Headers.Add(pair.Key, pair.Value);
        return request;
    }
    private sealed class ClientFactory(HttpClient client) : IHttpClientFactory { public HttpClient CreateClient(string name) => client; }
    private sealed class NoNetworkHandler : HttpMessageHandler
    {
        public int Calls;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token) { Calls++; throw new InvalidOperationException("Network delivery was not expected."); }
    }
    private sealed class AllowAll : IPermissionChecker { public Task<bool> HasPermissionAsync(ClaimsPrincipal user, string resource, string action) => Task.FromResult(true); }
}
