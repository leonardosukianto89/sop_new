using System.Net;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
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

public sealed class IntegrationApiServiceTests
{
    [Fact]
    public async Task Failed_idempotent_request_replays_its_terminal_error_instead_of_remaining_in_progress()
    {
        await using var db = CreateDatabase();
        var service = Service(db);
        var command = new IdempotencyReservationCommand(IntegrationOwnerTypes.ApiClient,
            Guid.NewGuid().ToString(), "failed-idem", "POST", "/api/v1/transactions/general-journals", "same-payload");
        var reserved = await service.ReserveIdempotencyKeyAsync(command);
        Assert.True(reserved.Succeeded);
        var pending = await service.ReserveIdempotencyKeyAsync(command);
        Assert.False(pending.Succeeded);
        Assert.Equal("idempotency_in_progress", pending.ErrorCode);
        await service.CompleteIdempotencyKeyAsync(new(reserved.Id!.Value, 422, "{\"error\":\"invalid_amount\"}", false));
        var replay = await service.ReserveIdempotencyKeyAsync(command);
        Assert.True(replay.Succeeded);
        Assert.True(replay.IsReplay);
        Assert.Equal(422, replay.ResponseStatusCode);
        Assert.Contains("invalid_amount", replay.ResponseBodyJson);
        Assert.Equal(reserved.Id, replay.Id);
        var conflict = await service.ReserveIdempotencyKeyAsync(command with { RequestHash = "different-payload" });
        Assert.False(conflict.Succeeded);
        Assert.Equal("idempotency_conflict", conflict.ErrorCode);
        Assert.Single(await db.IdempotencyKeys.ToListAsync());
    }

    [Fact]
    public async Task Api_client_authentication_uses_role_permissions()
    {
        await using var db = CreateDatabase();
        var seed = await SeedSecurityAsync(db);
        var service = Service(db);

        var created = await service.CreateApiClientAsync(
            new CreateApiClientCommand(
                "Journal Integration",
                seed.Role.Id,
                ["api:v1", "finance:journal"],
                DateTime.UtcNow.AddDays(-1),
                DateTime.UtcNow.AddDays(30),
                120,
                1_048_576),
            Principal(seed.User));

        Assert.True(created.Succeeded, string.Join("; ", created.Errors ?? []));
        Assert.StartsWith("sop_cli_", created.ClientId);
        Assert.StartsWith("sop_sk_", created.PlainTextSecret);

        var authenticated = await service.AuthenticateAsync(
            created.ClientId!,
            created.PlainTextSecret!);

        Assert.True(authenticated.Succeeded, authenticated.ErrorMessage);
        Assert.NotNull(authenticated.Principal);
        Assert.Equal(
            seed.User.Id.ToString(),
            authenticated.Principal!.FindFirstValue(ClaimTypes.NameIdentifier));

        var checker = new PermissionChecker(db);
        Assert.True(await checker.HasPermissionAsync(
            authenticated.Principal!,
            PermissionResources.GeneralJournal,
            PermissionActions.Create));
        Assert.True(await checker.HasPermissionAsync(
            authenticated.Principal!,
            PermissionResources.Quotation,
            PermissionActions.View));
        Assert.False(await checker.HasPermissionAsync(
            authenticated.Principal!,
            PermissionResources.Payment,
            PermissionActions.Delete));
    }

    [Fact]
    public async Task Idempotency_key_replays_completed_response_and_rejects_payload_mismatch()
    {
        await using var db = CreateDatabase();
        var service = Service(db);
        var ownerId = Guid.NewGuid().ToString();

        var reserved = await service.ReserveIdempotencyKeyAsync(
            new IdempotencyReservationCommand(
                IntegrationOwnerTypes.ApiClient,
                ownerId,
                "idem-001",
                "POST",
                "/api/v1/transactions/general-journals",
                "hash-a"));
        Assert.True(reserved.Succeeded, reserved.ErrorMessage);

        await service.CompleteIdempotencyKeyAsync(
            new CompleteIdempotencyCommand(
                reserved.Id!.Value,
                201,
                """{"id":"journal-1"}""",
                true,
                PermissionResources.GeneralJournal,
                "journal-1"));

        var replay = await service.ReserveIdempotencyKeyAsync(
            new IdempotencyReservationCommand(
                IntegrationOwnerTypes.ApiClient,
                ownerId,
                "idem-001",
                "POST",
                "/api/v1/transactions/general-journals",
                "hash-a"));

        Assert.True(replay.Succeeded, replay.ErrorMessage);
        Assert.True(replay.IsReplay);
        Assert.Equal(201, replay.ResponseStatusCode);
        Assert.Contains("journal-1", replay.ResponseBodyJson);

        var conflict = await service.ReserveIdempotencyKeyAsync(
            new IdempotencyReservationCommand(
                IntegrationOwnerTypes.ApiClient,
                ownerId,
                "idem-001",
                "POST",
                "/api/v1/transactions/general-journals",
                "hash-b"));

        Assert.False(conflict.Succeeded);
        Assert.Equal("idempotency_conflict", conflict.ErrorCode);
    }

    [Fact]
    public async Task Generic_enqueue_cannot_fabricate_an_audited_domain_event()
    {
        await using var db = CreateDatabase();
        var result = await Service(db).EnqueueOutboxMessageAsync(new EnqueueIntegrationEventCommand(
            "finance.general_journal.created", PermissionResources.GeneralJournal, Guid.NewGuid().ToString(), 1, "{}"));
        Assert.False(result.Succeeded); Assert.Empty(await db.OutboxMessages.ToListAsync());
        Assert.Contains("audited document", string.Join("; ", result.Errors ?? []));
    }

    [Fact]
    public async Task Outbox_and_webhook_delivery_track_retry_until_success()
    {
        await using var db = CreateDatabase();
        var seed = await SeedSecurityAsync(db);
        var service = Service(db);
        var client = await CreateClientAsync(db, seed.Role);

        var webhook = await service.CreateWebhookSubscriptionAsync(
            new CreateWebhookSubscriptionCommand(
                client.Id,
                "Journal Webhook",
                new Uri("https://integrations.example.test/webhooks/journal"),
                ["integration.test.journal"]),
            Principal(seed.User));
        Assert.True(webhook.Succeeded, string.Join("; ", webhook.Errors ?? []));

        var enqueued = await service.EnqueueOutboxMessageAsync(
            new EnqueueIntegrationEventCommand(
                "integration.test.journal",
                PermissionResources.GeneralJournal,
                Guid.NewGuid().ToString(),
                1,
                """{"number":"GL00001"}"""));
        Assert.True(enqueued.Succeeded, string.Join("; ", enqueued.Errors ?? []));

        var failed = await service.RecordWebhookDeliveryAsync(
            new RecordWebhookDeliveryCommand(
                webhook.Id!.Value,
                enqueued.Id!.Value,
                500,
                """{"error":"temporary"}""",
                "Temporary gateway error",
                DateTime.UtcNow.AddMinutes(5)));
        Assert.True(failed.Succeeded, string.Join("; ", failed.Errors ?? []));
        var outbox = await db.OutboxMessages.SingleAsync(x => x.Id == enqueued.Id);
        Assert.Equal(OutboxMessageStatuses.Pending, outbox.Status);
        Assert.Equal(1, outbox.AttemptCount);

        var succeeded = await service.RecordWebhookDeliveryAsync(
            new RecordWebhookDeliveryCommand(
                webhook.Id.Value,
                enqueued.Id.Value,
                200,
                """{"accepted":true}""",
                null));
        Assert.True(succeeded.Succeeded, string.Join("; ", succeeded.Errors ?? []));
        await db.Entry(outbox).ReloadAsync();
        var subscription = await db.WebhookSubscriptions.SingleAsync(x => x.Id == webhook.Id);
        Assert.Equal(OutboxMessageStatuses.Published, outbox.Status);
        Assert.Equal(2, outbox.AttemptCount);
        Assert.Equal(0, subscription.FailureCount);
    }

    [Fact]
    public void Webhook_secret_protector_round_trips_and_enforces_key_reference()
    {
        var protector = WebhookProtector("tests:v1");
        var protectedSecret = protector.Protect("sop_whsec_demo_secret_123");

        Assert.NotEmpty(protectedSecret.Ciphertext);
        Assert.Equal("tests:v1", protectedSecret.EncryptionKeyReference);
        Assert.Equal(
            "sop_whsec_demo_secret_123",
            protector.Unprotect(
                protectedSecret.Ciphertext,
                protectedSecret.EncryptionKeyReference));

        var wrongReference = Assert.Throws<InvalidOperationException>(() =>
            protector.Unprotect(protectedSecret.Ciphertext, "tests:v2"));
        Assert.Contains("key reference", wrongReference.Message);
    }

    [Fact]
    public async Task Webhook_processor_signs_delivery_and_marks_outbox_published()
    {
        await using var db = CreateDatabase();
        var seed = await SeedSecurityAsync(db);
        var protector = WebhookProtector();
        var service = Service(db, protector);
        var client = await CreateClientAsync(db, seed.Role);

        var webhook = await service.CreateWebhookSubscriptionAsync(
            new CreateWebhookSubscriptionCommand(
                client.Id,
                "Journal Webhook",
                new Uri("https://integrations.example.test/webhooks/journal"),
                ["integration.test.journal"]),
            Principal(seed.User));
        Assert.True(webhook.Succeeded, string.Join("; ", webhook.Errors ?? []));

        var enqueued = await service.EnqueueOutboxMessageAsync(
            new EnqueueIntegrationEventCommand(
                "integration.test.journal",
                PermissionResources.GeneralJournal,
                "GL00001",
                1,
                """{"number":"GL00001"}""",
                CorrelationId: "corr-001"));
        Assert.True(enqueued.Succeeded, string.Join("; ", enqueued.Errors ?? []));

        var handler = new RecordingHttpMessageHandler(
            (_, _) => new HttpResponseMessage(HttpStatusCode.Accepted)
            {
                Content = new StringContent("""{"accepted":true}""")
            });
        var processor = Processor(db, protector, handler);

        var attempted = await processor.ProcessOnceAsync();

        Assert.Equal(1, attempted);
        var outbox = await db.OutboxMessages.SingleAsync(x => x.Id == enqueued.Id);
        var delivery = await db.WebhookDeliveries.SingleAsync();
        Assert.Equal(OutboxMessageStatuses.Published, outbox.Status);
        Assert.Equal(WebhookDeliveryStatuses.Succeeded, delivery.Status);
        Assert.Single(handler.Captured);

        var captured = handler.Captured.Single();
        Assert.Equal(
            "GL00001",
            captured.Headers["X-SOP-Aggregate-Id"]);
        Assert.Equal(
            "corr-001",
            captured.Headers["X-Correlation-ID"]);
        var expectedSignature = "v1=" + HmacSha256Hex(
            webhook.PlainTextSecret!,
            $"{captured.Headers["X-SOP-Timestamp"]}.{enqueued.EventId}.{captured.Body}");
        Assert.Equal(expectedSignature, captured.Headers["X-SOP-Signature"]);
        Assert.Contains("v1=[masked]", delivery.RequestHeadersJson);
    }

    [Fact]
    public async Task Webhook_processor_retries_then_dead_letters_after_max_attempts()
    {
        await using var db = CreateDatabase();
        var seed = await SeedSecurityAsync(db);
        var protector = WebhookProtector();
        var service = Service(db, protector);
        var client = await CreateClientAsync(db, seed.Role);

        var webhook = await service.CreateWebhookSubscriptionAsync(
            new CreateWebhookSubscriptionCommand(
                client.Id,
                "Journal Webhook",
                new Uri("https://integrations.example.test/webhooks/journal"),
                ["integration.test.journal"]),
            Principal(seed.User));
        Assert.True(webhook.Succeeded, string.Join("; ", webhook.Errors ?? []));

        var enqueued = await service.EnqueueOutboxMessageAsync(
            new EnqueueIntegrationEventCommand(
                "integration.test.journal",
                PermissionResources.GeneralJournal,
                "GL00002",
                1,
                """{"number":"GL00002"}"""));
        Assert.True(enqueued.Succeeded, string.Join("; ", enqueued.Errors ?? []));

        var handler = new RecordingHttpMessageHandler(
            (_, _) => new HttpResponseMessage(HttpStatusCode.InternalServerError)
            {
                Content = new StringContent("""{"error":"temporary"}""")
            });
        var processor = Processor(
            db,
            protector,
            handler,
            new WebhookDeliveryOptions
            {
                MaxAttempts = 2,
                InitialRetrySeconds = 1
            });

        Assert.Equal(1, await processor.ProcessOnceAsync());
        var outbox = await db.OutboxMessages.SingleAsync(x => x.Id == enqueued.Id);
        Assert.Equal(OutboxMessageStatuses.Pending, outbox.Status);
        Assert.Equal(1, outbox.AttemptCount);

        outbox.AvailableAt = DateTime.UtcNow.AddSeconds(-1);
        await db.SaveChangesAsync();
        Assert.Equal(1, await processor.ProcessOnceAsync());

        await db.Entry(outbox).ReloadAsync();
        var subscription = await db.WebhookSubscriptions.SingleAsync(x => x.Id == webhook.Id);
        Assert.Equal(OutboxMessageStatuses.DeadLetter, outbox.Status);
        Assert.Equal(2, outbox.AttemptCount);
        Assert.Equal(2, await db.WebhookDeliveries.CountAsync());
        Assert.Equal(2, subscription.FailureCount);

        var retry = await service.RetryWebhookOutboxAsync(
            new RetryWebhookOutboxCommand(enqueued.Id!.Value, "Retry manual dari UI"),
            Principal(seed.User));
        Assert.True(retry.Succeeded, string.Join("; ", retry.Errors ?? []));

        await db.Entry(outbox).ReloadAsync();
        Assert.Equal(OutboxMessageStatuses.Pending, outbox.Status);
        Assert.Equal(0, outbox.AttemptCount);
        Assert.Equal(1, outbox.ManualRetryCount);
        Assert.NotNull(outbox.LastManualRetryAt);

        var successHandler = new RecordingHttpMessageHandler(
            (_, _) => new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("""{"accepted":true}""")
            });
        var retryProcessor = Processor(
            db,
            protector,
            successHandler,
            new WebhookDeliveryOptions
            {
                MaxAttempts = 2,
                InitialRetrySeconds = 1
            });
        Assert.Equal(1, await retryProcessor.ProcessOnceAsync());

        await db.Entry(outbox).ReloadAsync();
        Assert.Equal(OutboxMessageStatuses.Published, outbox.Status);
        Assert.Equal(1, outbox.AttemptCount);
        Assert.Equal(3, await db.WebhookDeliveries.CountAsync());
    }

    [Fact]
    public async Task Manual_retry_dead_letter_requires_integration_edit_permission()
    {
        await using var db = CreateDatabase();
        var seed = await SeedSecurityAsync(db);
        var service = Service(db);
        var message = new OutboxMessage
        {
            EventType = "integration.test.journal",
            AggregateResource = PermissionResources.GeneralJournal,
            AggregateId = "GL00003",
            PayloadJson = "{}",
            Status = OutboxMessageStatuses.DeadLetter,
            AttemptCount = 5,
            LastError = "Max attempt"
        };
        db.OutboxMessages.Add(message);
        var editPermission = await db.RolePermissions.SingleAsync(x =>
            x.RoleId == seed.Role.Id &&
            x.Resource == PermissionResources.IntegrationApi &&
            x.Action == PermissionActions.Edit);
        db.RolePermissions.Remove(editPermission);
        await db.SaveChangesAsync();

        var denied = await service.RetryWebhookOutboxAsync(
            new RetryWebhookOutboxCommand(message.Id),
            Principal(seed.User));

        Assert.False(denied.Succeeded);
        Assert.Contains("manual retry", string.Join("; ", denied.Errors ?? []));
        await db.Entry(message).ReloadAsync();
        Assert.Equal(OutboxMessageStatuses.DeadLetter, message.Status);
    }

    [Fact]
    public void Rate_limiter_rejects_after_client_minute_quota_and_resets_next_window()
    {
        var limiter = new IntegrationApiRateLimiter();
        var clientId = Guid.NewGuid();
        var window = new DateTimeOffset(2026, 7, 29, 8, 10, 5, TimeSpan.Zero);

        var first = limiter.Check(clientId, 2, window);
        var second = limiter.Check(clientId, 2, window.AddSeconds(10));
        var third = limiter.Check(clientId, 2, window.AddSeconds(20));
        var nextWindow = limiter.Check(clientId, 2, window.AddMinutes(1));

        Assert.True(first.Allowed);
        Assert.Equal(1, first.Remaining);
        Assert.True(second.Allowed);
        Assert.Equal(0, second.Remaining);
        Assert.False(third.Allowed);
        Assert.Equal(35, third.RetryAfterSeconds);
        Assert.True(nextWindow.Allowed);
        Assert.Equal(1, nextWindow.Remaining);
    }

    private static IntegrationApiService Service(
        ApplicationDbContext db,
        IWebhookSecretProtector? webhookSecretProtector = null) =>
        new(
            db,
            new PermissionChecker(db),
            new AuditService(db),
            webhookSecretProtector ?? WebhookProtector());

    private static WebhookDeliveryProcessor Processor(
        ApplicationDbContext db,
        IWebhookSecretProtector webhookSecretProtector,
        RecordingHttpMessageHandler handler,
        WebhookDeliveryOptions? options = null) =>
        new(
            db,
            webhookSecretProtector,
            new TestHttpClientFactory(handler),
            Options.Create(options ?? new WebhookDeliveryOptions()),
            NullLogger<WebhookDeliveryProcessor>.Instance);

    private static WebhookSecretProtector WebhookProtector(
        string keyReference = "tests:v1") =>
        new(Options.Create(new SecretSettingOptions
        {
            MasterKeyBase64 = Convert.ToBase64String(
                Enumerable.Range(1, 32)
                    .Select(x => (byte)x)
                    .ToArray()),
            KeyReference = keyReference
        }));

    private static ApplicationDbContext CreateDatabase()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;
        return new ApplicationDbContext(options);
    }

    private static async Task<SecuritySeed> SeedSecurityAsync(ApplicationDbContext db)
    {
        var user = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            UserName = "integration-admin",
            NormalizedUserName = "INTEGRATION-ADMIN",
            Email = "integration-admin@example.test",
            NormalizedEmail = "INTEGRATION-ADMIN@EXAMPLE.TEST",
            EmailCanonical = "integration-admin@example.test",
            FullName = "Integration Admin",
            Status = UserStatuses.Active
        };
        var role = new ApplicationRole
        {
            Id = Guid.NewGuid(),
            Code = "RLINT",
            Name = "Integration Manager",
            NormalizedName = "INTEGRATION MANAGER",
            Priority = 90
        };
        db.Users.Add(user);
        db.Roles.Add(role);
        db.UserRoles.Add(new IdentityUserRole<Guid>
        {
            UserId = user.Id,
            RoleId = role.Id
        });
        foreach (var permission in new[]
                 {
                     (PermissionResources.IntegrationApi, PermissionActions.Create),
                     (PermissionResources.IntegrationApi, PermissionActions.Edit),
                     (PermissionResources.GeneralJournal, PermissionActions.Create),
                     (PermissionResources.Quotation, PermissionActions.View)
                 })
        {
            db.RolePermissions.Add(new RolePermission
            {
                RoleId = role.Id,
                Resource = permission.Item1,
                Action = permission.Item2,
                IsAllowed = true
            });
        }
        await db.SaveChangesAsync();
        return new SecuritySeed(user, role);
    }

    private static async Task<ApiClient> CreateClientAsync(
        ApplicationDbContext db,
        ApplicationRole role)
    {
        var client = new ApiClient
        {
            ClientId = "test-client",
            Name = "Test Client",
            RoleId = role.Id,
            SecretHash = IntegrationApiService.HashSecret("secret"),
            SecretHint = "...cret",
            CreatedBy = Guid.NewGuid(),
            UpdatedBy = Guid.NewGuid(),
            ValidFrom = DateTime.UtcNow.AddDays(-1),
            Status = ApiClientStatuses.Active
        };
        db.ApiClients.Add(client);
        await db.SaveChangesAsync();
        return client;
    }

    private static ClaimsPrincipal Principal(ApplicationUser user) =>
        new(new ClaimsIdentity(
        [
            new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new Claim(ClaimTypes.Name, user.UserName!)
        ], "Test"));

    private sealed record SecuritySeed(
        ApplicationUser User,
        ApplicationRole Role);

    private static string HmacSha256Hex(string secret, string value)
    {
        var secretBytes = Encoding.UTF8.GetBytes(secret);
        try
        {
            return Convert.ToHexString(
                    HMACSHA256.HashData(
                        secretBytes,
                        Encoding.UTF8.GetBytes(value)))
                .ToLowerInvariant();
        }
        finally
        {
            CryptographicOperations.ZeroMemory(secretBytes);
        }
    }

    private sealed class TestHttpClientFactory(
        HttpMessageHandler handler) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) =>
            new(handler, disposeHandler: false);
    }

    private sealed class RecordingHttpMessageHandler(
        Func<HttpRequestMessage, string, HttpResponseMessage> responder)
        : HttpMessageHandler
    {
        public List<CapturedWebhookRequest> Captured { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            var body = request.Content is null
                ? string.Empty
                : await request.Content.ReadAsStringAsync(cancellationToken);
            var contentHeaders = request.Content?.Headers ??
                Enumerable.Empty<KeyValuePair<string, IEnumerable<string>>>();
            var headers = request.Headers
                .Concat(contentHeaders)
                .ToDictionary(
                    x => x.Key,
                    x => string.Join(",", x.Value),
                    StringComparer.OrdinalIgnoreCase);
            Captured.Add(new CapturedWebhookRequest(
                request.RequestUri!,
                body,
                headers));
            return responder(request, body);
        }
    }

    private sealed record CapturedWebhookRequest(
        Uri Uri,
        string Body,
        IReadOnlyDictionary<string, string> Headers);
}
