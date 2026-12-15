using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Integration;
using SOPDB.Persistence;
using SOPDB.Integration;
using SOPDB.Security;
using SOPMODEL.Entities.Integration;

namespace SOP.Pages.Integrations;

[Authorize]
public sealed class OverviewModel(
    ApplicationDbContext db,
    IIntegrationApiService integrationApiService,
    IPermissionChecker permissionChecker) : PageModel
{
    [BindProperty(SupportsGet = true)] public string Type { get; set; } = "outbox";
    [BindProperty(SupportsGet = true)] public Guid Id { get; set; }

    public string Breadcrumb { get; private set; } = "Integration API";
    public string Title { get; private set; } = "Integration";
    public string Code { get; private set; } = string.Empty;
    public string Status { get; private set; } = string.Empty;
    public string Summary { get; private set; } = string.Empty;
    public IReadOnlyList<OverviewField> Fields { get; private set; } = [];
    public IReadOnlyList<RelatedSection> Sections { get; private set; } = [];
    public bool CanRetry { get; private set; }
    public bool IsRetryableDeadLetter { get; private set; }
    public Guid? ReplacementEventId { get; private set; }

    public async Task<IActionResult> OnGetAsync() => await LoadAsync();

    public async Task<IActionResult> OnPostRetryAsync(Guid id)
    {
        var result = await integrationApiService.RetryWebhookOutboxAsync(
            new RetryWebhookOutboxCommand(id, "Manual retry dari overview Integration"),
            User);
        TempData[result.Succeeded ? "Success" : "Error"] = result.Succeeded
            ? "Outbox webhook masuk ulang ke antrean retry."
            : SOP.Localization.UiText.Messages(result.Errors ?? []);
        return RedirectToPage(
            "/Integrations/Overview",
            new { type = "outbox", id });
    }

    private async Task<IActionResult> LoadAsync()
    {
        if (!await permissionChecker.HasPermissionAsync(
                User,
                PermissionResources.IntegrationApi,
                PermissionActions.View))
        {
            return Forbid();
        }

        Type = NormalizeType(Type);
        CanRetry = await permissionChecker.HasPermissionAsync(
            User,
            PermissionResources.IntegrationApi,
            PermissionActions.Edit);

        return Type switch
        {
            "api-client" => await LoadApiClientAsync(),
            "webhook" => await LoadWebhookAsync(),
            "delivery" => await LoadDeliveryAsync(),
            _ => await LoadOutboxAsync()
        };
    }

    private async Task<IActionResult> LoadApiClientAsync()
    {
        var item = await (
            from clientEntity in db.ApiClients.AsNoTracking()
            join role in db.Roles.AsNoTracking()
                on clientEntity.RoleId equals role.Id
            where clientEntity.Id == Id
            select new
            {
                Client = clientEntity,
                RoleName = role.Name
            })
            .SingleOrDefaultAsync();
        if (item is null)
        {
            return NotFound();
        }

        var client = item.Client;
        Breadcrumb = $"Integration API > {client.ClientId}";
        Title = client.Name;
        Code = client.ClientId;
        Status = client.Status;
        Summary = $"Role {item.RoleName} · Rate {client.RateLimitPerMinute}/menit";
        Fields =
        [
            new("Role", item.RoleName ?? "-"),
            new("Scope", client.ScopeJson),
            new("Allowed IP", client.AllowedIpRangesJson),
            new("Max Body", $"{client.MaxRequestBodyBytes:N0} byte"),
            new("Valid From", FormatDateTime(client.ValidFrom)),
            new("Valid Until", FormatDateTime(client.ValidUntil)),
            new("Last Used", FormatDateTime(client.LastUsedAt)),
            new("Secret Hint", client.SecretHint),
            new("Version", client.Version.ToString())
        ];
        var webhookRows = await db.WebhookSubscriptions.AsNoTracking()
            .Where(x => x.ApiClientId == client.Id)
            .OrderBy(x => x.Code)
            .ToListAsync();
        Sections =
        [
            new("Webhook", webhookRows
                .Select(x => new RelatedRow(
                    x.Id,
                    "webhook",
                    x.Code,
                    x.Name,
                    EventTypeSummary(x.EventTypesJson),
                    x.Status,
                    x.EndpointUrl))
                .ToList())
        ];
        return Page();
    }

    private async Task<IActionResult> LoadWebhookAsync()
    {
        var item = await (
            from webhookEntity in db.WebhookSubscriptions.AsNoTracking()
            join clientEntity in db.ApiClients.AsNoTracking()
                on webhookEntity.ApiClientId equals clientEntity.Id
            where webhookEntity.Id == Id
            select new
            {
                Webhook = webhookEntity,
                ClientId = clientEntity.ClientId,
                ClientName = clientEntity.Name
            })
            .SingleOrDefaultAsync();
        if (item is null)
        {
            return NotFound();
        }

        var webhook = item.Webhook;
        Breadcrumb = $"Integration API > {webhook.Code}";
        Title = webhook.Name;
        Code = webhook.Code;
        Status = webhook.Status;
        Summary = $"{item.ClientId} · {EventTypeSummary(webhook.EventTypesJson)}";
        Fields =
        [
            new("API Client", $"{item.ClientId} · {item.ClientName}"),
            new("Endpoint", webhook.EndpointUrl),
            new("Event Types", webhook.EventTypesJson),
            new("Filter", webhook.FilterJson),
            new("Include Payload", webhook.IncludePayload ? "Ya" : "Tidak"),
            new("Secret Hint", webhook.SecretHint),
            new("Signing Key Ref", webhook.SigningSecretKeyReference),
            new("Failure Count", webhook.FailureCount.ToString()),
            new("Last Delivery", FormatDateTime(webhook.LastDeliveryAt)),
            new("Last Error", webhook.LastError ?? "-")
        ];
        Sections =
        [
            new("Delivery", await DeliveryRowsAsync(webhook.Id, null))
        ];
        return Page();
    }

    private async Task<IActionResult> LoadOutboxAsync()
    {
        var outbox = await db.OutboxMessages.AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == Id);
        if (outbox is null)
        {
            return NotFound();
        }

        Breadcrumb = $"Integration API > {outbox.EventId}";
        Title = outbox.EventType;
        Code = outbox.EventId;
        Status = outbox.Status;
        ReplacementEventId = outbox.SupersededById;
        Summary = $"{outbox.AggregateResource} · {outbox.AggregateId}";
        IsRetryableDeadLetter = outbox.Status == OutboxMessageStatuses.DeadLetter;
        Fields =
        [
            new("Aggregate Resource", outbox.AggregateResource),
            new("Aggregate Id", outbox.AggregateId),
            new("Aggregate Version", outbox.AggregateVersion.ToString()),
            new("Occurred At", FormatDateTime(outbox.OccurredAt)),
            new("Available At", FormatDateTime(outbox.AvailableAt)),
            new("Attempt Count", outbox.AttemptCount.ToString()),
            new("Manual Retry Count", outbox.ManualRetryCount.ToString()),
            new("Last Manual Retry", FormatDateTime(outbox.LastManualRetryAt)),
            new("Last Attempt", FormatDateTime(outbox.LastAttemptAt)),
            new("Last Error", outbox.LastError ?? "-"),
            new("Supersession", outbox.SupersessionReason ?? "-"),
            new("Payload", IntegrationPayloadProtection.Mask(outbox.PayloadJson))
        ];
        Sections =
        [
            new("Delivery", await DeliveryRowsAsync(null, outbox.Id))
        ];
        return Page();
    }

    private async Task<IActionResult> LoadDeliveryAsync()
    {
        var item = await (
            from deliveryEntity in db.WebhookDeliveries.AsNoTracking()
            join webhook in db.WebhookSubscriptions.AsNoTracking()
                on deliveryEntity.WebhookSubscriptionId equals webhook.Id
            join outbox in db.OutboxMessages.AsNoTracking()
                on deliveryEntity.OutboxMessageId equals outbox.Id
            where deliveryEntity.Id == Id
            select new
            {
                Delivery = deliveryEntity,
                WebhookCode = webhook.Code,
                WebhookName = webhook.Name,
                OutboxEventId = outbox.EventId,
                outbox.SupersededById,
                outbox.EventType
            })
            .SingleOrDefaultAsync();
        if (item is null)
        {
            return NotFound();
        }

        var delivery = item.Delivery;
        ReplacementEventId = item.SupersededById;
        Breadcrumb = $"Integration API > {item.WebhookCode}#{delivery.AttemptNumber}";
        Title = item.EventType;
        Code = $"{item.WebhookCode}#{delivery.AttemptNumber}";
        Status = delivery.Status;
        Summary = $"{item.OutboxEventId} · HTTP {(delivery.ResponseStatusCode.HasValue ? delivery.ResponseStatusCode.Value.ToString() : "-")}" +
            (item.OutboxEventId.StartsWith("demo-event-", StringComparison.Ordinal) ? " · Synthetic seed example; retained history, not a receiver receipt." : "");
        Fields =
        [
            new("Webhook", $"{item.WebhookCode} · {item.WebhookName}"),
            new("Outbox Event", item.OutboxEventId),
            new("Attempt", delivery.AttemptNumber.ToString()),
            new("Response Status", delivery.ResponseStatusCode?.ToString() ?? "-"),
            new("Next Retry", FormatDateTime(delivery.NextRetryAt)),
            new("Sent At", FormatDateTime(delivery.SentAt)),
            new("Completed At", FormatDateTime(delivery.CompletedAt)),
            new("Request Headers", delivery.RequestHeadersJson),
            new("Response Body", delivery.ResponseBodyMasked ?? "-"),
            new("Error", delivery.ErrorMessage ?? "-")
        ];
        return Page();
    }

    private async Task<IReadOnlyList<RelatedRow>> DeliveryRowsAsync(
        Guid? webhookId,
        Guid? outboxId)
    {
        var query =
            from delivery in db.WebhookDeliveries.AsNoTracking()
            join webhook in db.WebhookSubscriptions.AsNoTracking()
                on delivery.WebhookSubscriptionId equals webhook.Id
            join outbox in db.OutboxMessages.AsNoTracking()
                on delivery.OutboxMessageId equals outbox.Id
            select new
            {
                delivery,
                webhook,
                outbox
            };
        if (webhookId.HasValue)
        {
            query = query.Where(x => x.webhook.Id == webhookId.Value);
        }
        if (outboxId.HasValue)
        {
            query = query.Where(x => x.outbox.Id == outboxId.Value);
        }

        var rows = await query
            .OrderByDescending(x => x.delivery.CreatedAt)
            .Take(25)
            .ToListAsync();
        return rows
            .Select(x => new RelatedRow(
                x.delivery.Id,
                "delivery",
                $"{x.webhook.Code}#{x.delivery.AttemptNumber}",
                x.outbox.EventType,
                x.outbox.EventId,
                x.delivery.Status,
                $"HTTP {(x.delivery.ResponseStatusCode.HasValue ? x.delivery.ResponseStatusCode.Value.ToString() : "-")} · {x.delivery.ErrorMessage}"))
            .ToList();
    }

    private static string NormalizeType(string? type) =>
        type?.Trim().ToLowerInvariant() switch
        {
            "api-client" => "api-client",
            "webhook" => "webhook",
            "delivery" => "delivery",
            _ => "outbox"
        };

    private static string EventTypeSummary(string eventTypesJson)
    {
        try
        {
            var values = JsonSerializer.Deserialize<string[]>(eventTypesJson) ?? [];
            return values.Length == 0
                ? "-"
                : string.Join(", ", values.Take(3)) +
                  (values.Length > 3 ? $" +{values.Length - 3}" : string.Empty);
        }
        catch (JsonException)
        {
            return "Event JSON tidak valid";
        }
    }

    private static string FormatDateTime(DateTime? value) =>
        value.HasValue ? value.Value.ToString("yyyy-MM-dd HH:mm") : "-";

    public sealed record OverviewField(string Label, string Value);

    public sealed record RelatedSection(
        string Title,
        IReadOnlyList<RelatedRow> Rows);

    public sealed record RelatedRow(
        Guid Id,
        string Type,
        string Code,
        string Name,
        string Category,
        string Status,
        string Summary);
}
