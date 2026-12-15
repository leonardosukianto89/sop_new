using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using SOPDB.Persistence;
using SOPAPPLICATION.Integration;
using SOPDB.Services;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Integration;

namespace SOPDB.Integration;

public sealed record DemoIntegrationPreparationResult(bool Succeeded, bool Changed, IReadOnlyList<string> Messages);

// An explicit administrator action, never a startup/reset job. It preserves the
// old fixture bytes and attempts, linking them to facts from committed audits.
public sealed class DemoIntegrationPreparationService(ApplicationDbContext db, AuditService audit,
    IWebhookSecretProtector protector, IOptions<LocalDemoWebhookOptions> options, IIntegrationApiService api)
{
    public async Task<DemoIntegrationPreparationResult> PrepareAsync(ClaimsPrincipal principal, CancellationToken token = default)
    {
        if (!options.Value.Enabled || !Guid.TryParse(principal.FindFirstValue(ClaimTypes.NameIdentifier), out var actor) ||
            !await db.Users.AsNoTracking().AnyAsync(x => x.Id == actor && x.IsBuiltinAdmin && !x.IsDeleted && x.Status == UserStatuses.Active, token))
            return new(false, false, ["An active administrator and local demo mode are required."]);
        using var lease = await WebhookOperationGate.EnterAsync(db, token);
        await using var transaction = db.Database.IsRelational()
            ? await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, token) : null;
        try
        {
            var prepared = new List<(OutboxMessage? Legacy, OutboxMessage Message, DomainIntegrationEventFact Fact)>();
            var changes = new List<string>(); var missing = new List<string>();
            for (var index = 0; index < 5; index++)
            {
                var definition = DomainIntegrationEvents.Definitions[index]; var legacyId = $"demo-event-{index + 1:0000}";
                var legacy = await db.OutboxMessages.SingleOrDefaultAsync(x => x.EventId == legacyId, token);
                if (legacy is not null) await db.Entry(legacy).ReloadAsync(token);
                OutboxMessage? message = legacy?.SupersededById is { } successor
                    ? await db.OutboxMessages.SingleOrDefaultAsync(x => x.Id == successor, token) : null;
                DomainIntegrationEventFact? fact = null;
                var action = DomainIntegrationEventFacts.Action(definition);
                var actions = DomainIntegrationEventFacts.Actions(definition);
                var candidates = await db.AuditLogs.AsNoTracking().Where(x => x.Resource == definition.Resource && actions.Contains(x.Action) && x.AfterJson != null)
                    .OrderByDescending(x => x.Id).Take(500).ToListAsync(token);
                foreach (var candidate in candidates)
                {
                    var candidateFact = await DomainIntegrationEventFacts.ReadAsync(db, definition, candidate, token);
                    if (candidateFact is null || message is not null && message.EventId != DomainIntegrationEvents.EventId(definition.EventType, candidateFact.SourceId, candidateFact.Version)) continue;
                    fact = candidateFact; break;
                }
                if (fact is null) { missing.Add($"{definition.EventType}: complete the normal {action} action to provide an audited source."); continue; }
                if (message is null)
                {
                    var eventId = DomainIntegrationEvents.EventId(definition.EventType, fact.SourceId, fact.Version);
                    message = await db.OutboxMessages.SingleOrDefaultAsync(x => x.EventId == eventId, token);
                    if (message is null)
                    {
                        message = DomainIntegrationEvents.Create(definition, fact.SourceId, fact.Version, fact.PreviousStatus, fact.Status, fact.Audit);
                        message.HeadersJson = JsonSerializer.Serialize(new { source = "audit-backfill", sourceAuditId = fact.Audit.Id,
                            sourceAuditCorrelationId = fact.Audit.CorrelationId, demoScenario = index == 1 ? "transient" : index == 2 ? "dead-letter" : "normal" });
                        message.AvailableAt = DateTime.UtcNow;
                        db.OutboxMessages.Add(message); changes.Add("Queued " + message.EventId + " from audit " + fact.Audit.Id);
                    }
                }
                if (!await DomainIntegrationEventFacts.IsVerifiedAsync(db, message, token))
                    return new(false, false, ["A replacement event failed source validation. No preparation changes were committed."]);
                prepared.Add((legacy, message, fact));
            }
            if (missing.Count > 0) return new(false, false, missing);
            var client = await (from c in db.ApiClients.AsNoTracking()
                join r in db.Roles.AsNoTracking() on c.RoleId equals r.Id
                where c.Status == ApiClientStatuses.Active && c.ValidFrom <= DateTime.UtcNow &&
                    (c.ValidUntil == null || c.ValidUntil > DateTime.UtcNow) && r.Code == "RL0001"
                orderby c.ClientId select c).FirstOrDefaultAsync(token);
            if (client is null)
            {
                var role = await db.Roles.AsNoTracking().SingleOrDefaultAsync(x => x.Code == "RL0001" && x.IsSystem && !x.IsDeleted, token);
                if (role is null) return new(false, false, ["The existing Administrator role is required. No roles were changed."]);
                var created = await api.CreateApiClientAsync(new CreateApiClientCommand("Local demo receiver", role.Id,
                    ["api:v1", "resource:integration-api"], DateTime.UtcNow.AddMinutes(-1), null, 60, 524288,
                    "Owns the in-process demo receiver. Credentials are generated and never displayed by preparation.", ["127.0.0.1/32", "::1/128"]), principal, token);
                if (!created.Succeeded) return new(false, false, created.Errors ?? ["Could not configure the local receiver owner."]);
                client = await db.ApiClients.SingleAsync(x => x.Id == created.Id, token);
                changes.Add("Configured local receiver API client with loopback-only access and INTEGRATION_API scope.");
            }
            // Persist replacements before their self-referencing legacy links.
            await db.SaveChangesAsync(token);
            foreach (var item in prepared.Where(x => x.Legacy is { SupersededById: null }))
            {
                var legacy = item.Legacy!;
                legacy.Status = OutboxMessageStatuses.Superseded; legacy.SupersededById = item.Message.Id;
                legacy.SupersededAt = DateTime.UtcNow; legacy.SupersededByUserId = actor;
                legacy.SupersessionReason = "Synthetic legacy fixture; source type/version were inconsistent. Original payload and synthetic delivery history retained. Replacement uses committed source audit " + item.Fact.Audit.Id + ".";
                changes.Add("Superseded " + legacy.EventId);
            }
            var oldSubscriptions = await db.WebhookSubscriptions.Where(x => x.Code.StartsWith("WHDEMO") && x.Status == WebhookSubscriptionStatuses.Active).ToListAsync(token);
            foreach (var item in oldSubscriptions.Where(x => Uri.TryCreate(x.EndpointUrl, UriKind.Absolute, out var uri) && uri.Host == "integrations.example.test"))
            { item.Status = WebhookSubscriptionStatuses.Paused; item.UpdatedAt = DateTime.UtcNow; item.UpdatedBy = actor; item.Version++; changes.Add("Paused synthetic fixture subscription " + item.Code); }
            foreach (var target in new[] { (Code: "LOCAL-SUCCESS", Path: "local-success", Events: new[] { "*" }),
                (Code: "LOCAL-TRANSIENT", Path: "local-transient", Events: new[] { "sales.quotation.accepted" }),
                (Code: "LOCAL-DEAD-LETTER", Path: "local-dead-letter", Events: new[] { "sales.sales_order.confirmed" }) })
            {
                if (await db.WebhookSubscriptions.AnyAsync(x => x.Code == target.Code, token)) continue;
                var key = protector.Protect(Convert.ToBase64String(RandomNumberGenerator.GetBytes(48)));
                db.WebhookSubscriptions.Add(new WebhookSubscription { Code = target.Code, Name = "Local demo " + target.Path,
                    ApiClientId = client.Id, EndpointUrl = "https://integrations.example.test/webhooks/" + target.Path,
                    EventTypesJson = JsonSerializer.Serialize(target.Events), IncludePayload = true,
                    SecretHash = key.Hash, SigningSecretEncrypted = key.Ciphertext, SigningSecretKeyReference = key.EncryptionKeyReference,
                    SecretHint = key.Hint, CreatedBy = actor, UpdatedBy = actor, ValidFrom = DateTime.UtcNow.AddMinutes(-1) });
                changes.Add("Configured " + target.Code);
            }
            if (changes.Count > 0)
                await audit.WriteAsync(principal, "PREPARE_LOCAL_INTEGRATIONS", "INTEGRATION_API", null,
                    "Prepared local integration examples from committed domain audits; retained legacy history.", after: new { Changes = changes }, cancellationToken: token);
            if (transaction is not null) await transaction.CommitAsync(token);
            return new(true, changes.Count > 0, changes.Count > 0 ? changes : ["Local integration examples are already prepared."]);
        }
        catch
        {
            if (transaction is not null) await transaction.RollbackAsync(CancellationToken.None);
            db.ChangeTracker.Clear(); throw;
        }
        finally
        {
            // Failed preparation can leave staged additions in an InMemory test
            // or in this request's tracker even though no transaction committed.
            db.ChangeTracker.Clear();
        }
    }
}
