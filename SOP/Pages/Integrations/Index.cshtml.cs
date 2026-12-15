using System.Text.Json;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Integration;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;
using SOPMODEL.Entities.Integration;

namespace SOP.Pages.Integrations;

[Authorize]
public sealed class IndexModel(
    ApplicationDbContext db,
    IIntegrationApiService integrationApiService,
    IIntegrationMetricsService metricsService,
    IPermissionChecker permissionChecker,
    UiPreferenceService preferences) : PageModel
{
    [BindProperty(SupportsGet = true)] public string Type { get; set; } = "outbox";
    [BindProperty(SupportsGet = true)] public string? Search { get; set; }
    [BindProperty(SupportsGet = true)] public string Sort { get; set; } = "code";
    [BindProperty(SupportsGet = true)] public string Direction { get; set; } = "asc";
    [BindProperty(SupportsGet = true)] public int CurrentPage { get; set; } = 1;

    public IReadOnlyList<IntegrationTypeItem> Types { get; private set; } = [];
    public IReadOnlyList<IntegrationRow> Items { get; private set; } = [];
    public string Title { get; private set; } = "Outbox Message";
    public string Description { get; private set; } =
        "Event integration, webhook subscription, dan delivery retry.";
    public int PageSize { get; private set; }
    public int TotalCount { get; private set; }
    public int TotalPages { get; private set; }
    public bool CanRetry { get; private set; }
    public bool CanManageLocalDemo { get; private set; }
    public IntegrationMetricsSnapshot? Metrics { get; private set; }
    public string MetricsHealthLabel => Metrics?.HealthStatus switch
    {
        "Healthy" => "Sehat",
        "Attention" => "Perlu cek",
        "Warning" => "Warning",
        _ => "-"
    };
    public string MetricsHealthClass => Metrics?.HealthStatus switch
    {
        "Healthy" => "status-active",
        "Attention" => "status-locked",
        "Warning" => "status-neutral",
        _ => "status-neutral"
    };
    public string NextWebhookRetryLabel =>
        Metrics?.NextWebhookRetryAt is { } nextRetryAt
            ? $"{FormatDateTime(nextRetryAt)} UTC"
            : "Tidak ada retry terjadwal";
    public int FirstItemNumber => TotalCount == 0 ? 0 : ((CurrentPage - 1) * PageSize) + 1;
    public int LastItemNumber => Math.Min(CurrentPage * PageSize, TotalCount);

    public async Task<IActionResult> OnGetAsync()
    {
        if (!await permissionChecker.HasPermissionAsync(
                User,
                PermissionResources.IntegrationApi,
                PermissionActions.View))
        {
            return Forbid();
        }

        Type = NormalizeType(Type);
        CanManageLocalDemo = Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var actor) &&
            await db.Users.AsNoTracking().AnyAsync(x => x.Id == actor && x.IsBuiltinAdmin);
        Types = IntegrationTypes;
        (Title, Description) = TypeDefinition(Type);
        PageSize = await preferences.GetListPageSizeAsync();
        CanRetry = await permissionChecker.HasPermissionAsync(
            User,
            PermissionResources.IntegrationApi,
            PermissionActions.Edit);
        Metrics = await metricsService.GetSnapshotAsync(DateTime.UtcNow);

        IEnumerable<IntegrationRow> items = Type switch
        {
            "api-client" => await LoadApiClientsAsync(),
            "webhook" => await LoadWebhooksAsync(),
            "delivery" => await LoadDeliveriesAsync(),
            _ => await LoadOutboxAsync()
        };

        if (!string.IsNullOrWhiteSpace(Search))
        {
            var term = Search.Trim();
            items = items.Where(x =>
                x.Code.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                x.Name.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                x.Category.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                x.Status.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                x.Summary.Contains(term, StringComparison.OrdinalIgnoreCase));
        }

        Sort = NormalizeSort(Sort);
        Direction = Direction.Equals("desc", StringComparison.OrdinalIgnoreCase)
            ? "desc"
            : "asc";
        items = ApplySort(items, Sort, Direction == "desc");
        TotalCount = items.Count();
        TotalPages = Math.Max(1, (int)Math.Ceiling(TotalCount / (double)PageSize));
        CurrentPage = Math.Clamp(CurrentPage, 1, TotalPages);
        Items = items
            .Skip((CurrentPage - 1) * PageSize)
            .Take(PageSize)
            .ToList();
        return Page();
    }

    public async Task<IActionResult> OnPostRetryAsync(Guid id)
    {
        var result = await integrationApiService.RetryWebhookOutboxAsync(
            new RetryWebhookOutboxCommand(id, "Manual retry dari halaman Integration"),
            User);
        TempData[result.Succeeded ? "Success" : "Error"] = result.Succeeded
            ? "Outbox webhook masuk ulang ke antrean retry."
            : SOP.Localization.UiText.Messages(result.Errors ?? []);
        return RedirectToPage(
            "/Integrations/Index",
            new
            {
                type = "outbox",
                search = Search,
                sort = Sort,
                direction = Direction,
                currentPage = CurrentPage
            });
    }

    public string NextDirection(string column)
        => Sort == column && Direction == "asc" ? "desc" : "asc";

    public string SortIndicator(string column)
        => Sort != column ? string.Empty : Direction == "asc" ? "↑" : "↓";

    private async Task<IReadOnlyList<IntegrationRow>> LoadApiClientsAsync()
    {
        var rows = await (
            from client in db.ApiClients.AsNoTracking()
            join role in db.Roles.AsNoTracking()
                on client.RoleId equals role.Id
            where client.Status != "Revoked"
            orderby client.ClientId
            select new
            {
                client.Id,
                client.ClientId,
                client.Name,
                RoleName = role.Name,
                client.Status,
                client.RateLimitPerMinute,
                client.MaxRequestBodyBytes,
                client.LastUsedAt
            })
            .ToListAsync();
        return rows
            .Select(x => new IntegrationRow(
                x.Id,
                "api-client",
                x.ClientId,
                x.Name,
                x.RoleName ?? "-",
                x.Status,
                $"Rate {x.RateLimitPerMinute}/menit · Body {x.MaxRequestBodyBytes:N0} byte · Last used {FormatDateTime(x.LastUsedAt)}",
                false))
            .ToList();
    }

    private async Task<IReadOnlyList<IntegrationRow>> LoadWebhooksAsync()
    {
        var rows = await db.WebhookSubscriptions.AsNoTracking()
            .Where(x => x.Status != "Revoked")
            .OrderBy(x => x.Code)
            .ToListAsync();
        return rows
            .Select(x => new IntegrationRow(
                x.Id,
                "webhook",
                x.Code,
                x.Name,
                EventTypeSummary(x.EventTypesJson),
                x.Status,
                $"{x.EndpointUrl} · Failure {x.FailureCount} · Last {FormatDateTime(x.LastDeliveryAt)}",
                false))
            .ToList();
    }

    private async Task<IReadOnlyList<IntegrationRow>> LoadOutboxAsync()
    {
        var rows = await db.OutboxMessages.AsNoTracking()
            .OrderByDescending(x => x.OccurredAt)
            .ToListAsync();
        return rows
            .Select(x => new IntegrationRow(
                x.Id,
                "outbox",
                x.EventId,
                x.EventType,
                x.AggregateResource,
                x.Status,
                $"{x.AggregateId} · Attempt {x.AttemptCount} · Manual retry {x.ManualRetryCount} · Available {FormatDateTime(x.AvailableAt)} · {x.LastError}",
                x.Status == OutboxMessageStatuses.DeadLetter))
            .ToList();
    }

    private async Task<IReadOnlyList<IntegrationRow>> LoadDeliveriesAsync()
    {
        var rows = await (
            from delivery in db.WebhookDeliveries.AsNoTracking()
            join subscription in db.WebhookSubscriptions.AsNoTracking()
                on delivery.WebhookSubscriptionId equals subscription.Id
            join outbox in db.OutboxMessages.AsNoTracking()
                on delivery.OutboxMessageId equals outbox.Id
            orderby delivery.CreatedAt descending
            select new
            {
                delivery.Id,
                subscription.Code,
                delivery.AttemptNumber,
                outbox.EventType,
                outbox.EventId,
                delivery.Status,
                delivery.ResponseStatusCode,
                delivery.SentAt,
                delivery.NextRetryAt,
                delivery.ErrorMessage
            })
            .ToListAsync();
        return rows
            .Select(x => new IntegrationRow(
                x.Id,
                "delivery",
                x.Code + "#" + x.AttemptNumber,
                x.EventType,
                x.EventId,
                x.Status,
                $"HTTP {(x.ResponseStatusCode.HasValue ? x.ResponseStatusCode.Value.ToString() : "-")} · Sent {FormatDateTime(x.SentAt)} · Next {FormatDateTime(x.NextRetryAt)} · {x.ErrorMessage}",
                false))
            .ToList();
    }

    private static IEnumerable<IntegrationRow> ApplySort(
        IEnumerable<IntegrationRow> items,
        string sort,
        bool descending)
    {
        Func<IntegrationRow, string> selector = sort switch
        {
            "name" => x => x.Name,
            "category" => x => x.Category,
            "status" => x => x.Status,
            "summary" => x => x.Summary,
            _ => x => x.Code
        };
        return descending
            ? items.OrderByDescending(selector, StringComparer.OrdinalIgnoreCase)
            : items.OrderBy(selector, StringComparer.OrdinalIgnoreCase);
    }

    private static string NormalizeSort(string? sort) =>
        sort?.Trim().ToLowerInvariant() switch
        {
            "name" => "name",
            "category" => "category",
            "status" => "status",
            "summary" => "summary",
            _ => "code"
        };

    private static string NormalizeType(string? type) =>
        type?.Trim().ToLowerInvariant() switch
        {
            "api-client" => "api-client",
            "webhook" => "webhook",
            "delivery" => "delivery",
            _ => "outbox"
        };

    private static (string Title, string Description) TypeDefinition(string type) =>
        type switch
        {
            "api-client" => ("API Client", "Machine client, Role permission, scope, quota, dan masa berlaku."),
            "webhook" => ("Webhook Subscription", "Endpoint HTTPS, event allowlist, secret hint, status, dan health delivery."),
            "delivery" => ("Webhook Delivery", "Attempt HTTP webhook beserta response, retry, dan masked log."),
            _ => ("Outbox Message", "Event stabil yang dikirim asynchronous ke webhook subscription.")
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

    private static readonly IntegrationTypeItem[] IntegrationTypes =
    [
        new("outbox", "Outbox"),
        new("delivery", "Delivery"),
        new("webhook", "Webhook"),
        new("api-client", "API Client")
    ];

    public sealed record IntegrationTypeItem(string Key, string Label);

    public sealed record IntegrationRow(
        Guid Id,
        string Type,
        string Code,
        string Name,
        string Category,
        string Status,
        string Summary,
        bool IsRetryable);
}
