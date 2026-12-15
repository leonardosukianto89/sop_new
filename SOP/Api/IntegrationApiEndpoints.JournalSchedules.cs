using System.Diagnostics;
using System.Security.Claims;
using System.Text.Json;
using SOPAPPLICATION.Finance;
using SOPAPPLICATION.Integration;
using SOPDB.Integration;
using SOPDB.Security;
using SOPMODEL.Entities.Integration;

namespace SOP.Api;

public static partial class IntegrationApiEndpoints
{
    private static void MapJournalSchedules(RouteGroupBuilder group)
    {
        group.MapGet("/finance/journal-schedules", (HttpContext context, IJournalScheduleService schedules,
            IIntegrationApiService integration, IntegrationApiTokenService tokens, IntegrationApiRateLimiter limiter, CancellationToken token) =>
            ScheduleApiAsync(context, integration, tokens, limiter, PermissionActions.View, null,
                async user => (200, (object)await schedules.ListAsync(user, token)), token));
        group.MapGet("/finance/journal-schedules/{id:guid}", (Guid id, HttpContext context, IJournalScheduleService schedules,
            IIntegrationApiService integration, IntegrationApiTokenService tokens, IntegrationApiRateLimiter limiter, CancellationToken token) =>
            ScheduleApiAsync(context, integration, tokens, limiter, PermissionActions.View, null, async user =>
            {
                var record = await schedules.GetAsync(id, user, token);
                return record is null ? (404, null) : (200, (object)record);
            }, token));
        group.MapPost("/finance/journal-schedules", (CreateJournalScheduleCommand request, HttpContext context, IJournalScheduleService schedules,
            IIntegrationApiService integration, IntegrationApiTokenService tokens, IntegrationApiRateLimiter limiter, CancellationToken token) =>
            ScheduleApiAsync(context, integration, tokens, limiter, PermissionActions.Create, request,
                async user => ScheduleResponse(await schedules.CreateAsync(request, user, token)), token));
        group.MapPut("/finance/journal-schedules/{id:guid}", (Guid id, UpdateJournalScheduleCommand request, HttpContext context, IJournalScheduleService schedules,
            IIntegrationApiService integration, IntegrationApiTokenService tokens, IntegrationApiRateLimiter limiter, CancellationToken token) =>
            ScheduleApiAsync(context, integration, tokens, limiter, PermissionActions.Edit, request, async user =>
            {
                if (request.JournalScheduleId != id) return (400, (object)JournalScheduleResult.Failure("The route and template identifiers must match."));
                return ScheduleResponse(await schedules.UpdateAsync(request, user, token));
            }, token));
        group.MapPost("/finance/journal-schedules/{id:guid}/actions", (Guid id, JournalScheduleApiAction request,
            HttpContext context, IJournalScheduleService schedules, IIntegrationApiService integration,
            IntegrationApiTokenService tokens, IntegrationApiRateLimiter limiter, CancellationToken token) =>
            ScheduleApiAsync(context, integration, tokens, limiter,
                request.Action == "generate" ? PermissionActions.Create : request.Action == "reverse-accrual" ? PermissionActions.Reverse : PermissionActions.Edit,
                request, async user =>
                {
                    // Parent lookup uses the same field and record access as the browser.
                    var record = await schedules.GetAsync(id, user, token);
                    if (record is null) return (404, null);
                    if (request.Action == "reverse-accrual" && !record.Occurrences.Any(x => x.Id == request.OccurrenceId)) return (404, null);
                    var result = request.Action switch
                    {
                        "publish" => await schedules.PublishAsync(new(id, request.BaseVersion, request.RequestId), user, token),
                        "generate" => await schedules.GenerateAsync(new(id, request.BaseVersion, request.Date, request.RequestId), user, token),
                        "retire" => await schedules.RetireAsync(new(id, request.BaseVersion, request.Reason ?? ""), user, token),
                        "reverse-accrual" => await schedules.ReverseAccrualAsync(new(request.OccurrenceId, request.BaseVersion,
                            request.Reason ?? "", request.RequestId, request.ReversalDate), user, token),
                        _ => JournalScheduleResult.Failure("Supported actions: publish, generate, retire, reverse-accrual.")
                    };
                    return ScheduleResponse(result);
                }, token));
    }

    private static (int Status, object? Body) ScheduleResponse(JournalScheduleResult result) => (result.Succeeded ? 200 : 409, result);

    private static async Task<IResult> ScheduleApiAsync(HttpContext context, IIntegrationApiService integration,
        IntegrationApiTokenService tokens, IntegrationApiRateLimiter limiter, string action, object? request,
        Func<ClaimsPrincipal, Task<(int Status, object? Body)>> operation, CancellationToken token, string area = "schedule")
    {
        var watch = Stopwatch.StartNew();
        var auth = await AuthenticateRequestAsync(context, integration, tokens, limiter, token);
        if (!auth.Succeeded) return Reject(context, auth);
        var hash = request is null ? null : Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(request, JsonOptions)));
        var status = 200; object? body = null; string? code = null; string? message = null;
        try
        {
            (status, body) = await operation(auth.Principal!);
            if (status == 404) { code = "not_found"; message = "The finance document or source is unavailable in your access scope."; }
            else if (status >= 400) { code = area + "_conflict"; message = body is FxValuationResult fx ? fx.Error : body is BudgetResult budget ? budget.Error : (body as JournalScheduleResult)?.Error; }
        }
        catch (UnauthorizedAccessException) { status = 403; code = "permission_denied"; message = "Finance document access denied."; }
        catch (Exception exception) when (exception is InvalidOperationException or ArgumentException)
        { status = 400; code = "invalid_" + area; message = "The finance request is invalid. Review its dates, definition and current version."; }
        await integration.WriteIntegrationLogAsync(LogCommand(context, IntegrationLogDirections.Inbound, auth.ApiClientId,
            status, PermissionResources.GeneralJournal, action, hash, code, message, watch.ElapsedMilliseconds), token);
        return status < 400 ? Results.Json(body, JsonOptions) : Problem(status, code!, message ?? "The journal schedule request could not be completed.");
    }

    public sealed record JournalScheduleApiAction(string Action, long BaseVersion, Guid RequestId, DateOnly Date,
        Guid OccurrenceId = default, string? Reason = null, DateOnly? ReversalDate = null);

    private static object JournalScheduleApiOperation(string summary, bool hasId, string? shape)
    {
        object uuid = new { type = "string", format = "uuid" }, date = new { type = "string", format = "date" };
        var operation = new Dictionary<string, object>
        {
            ["summary"] = summary,
            ["security"] = new object[] { new Dictionary<string, string[]> { ["ApiKeyAuth"] = [] }, new Dictionary<string, string[]> { ["OAuth2ClientCredentials"] = ["api:v1"] } },
            ["responses"] = new Dictionary<string, object>
            {
                ["200"] = new { description = "Scoped journal schedule read model or command result" },
                ["400"] = new { description = "Invalid request" }, ["401"] = new { description = "API authentication required" },
                ["403"] = new { description = "Role, record scope or field access denied" },
                ["404"] = new { description = "Template or occurrence unavailable in scope" },
                ["409"] = new { description = "Stale version, conflicting request or invalid domain transition" }
            }
        };
        if (hasId) operation["parameters"] = new object[] { new { name = "id", @in = "path", required = true, schema = uuid } };
        if (shape is null) return operation;
        var properties = new Dictionary<string, object>
        {
            ["baseVersion"] = new { type = "integer", format = "int64" }, ["requestId"] = uuid
        };
        string[] required;
        if (shape == "action")
        {
            properties["action"] = new { type = "string", @enum = new[] { "publish", "generate", "retire", "reverse-accrual" } };
            properties["date"] = date; properties["occurrenceId"] = uuid;
            properties["reason"] = new { type = "string", maxLength = 500 }; properties["reversalDate"] = date;
            required = ["action", "baseVersion", "requestId", "date"];
        }
        else
        {
            properties["branchId"] = uuid; properties["currencyId"] = uuid;
            properties["name"] = new { type = "string", maxLength = 150 }; properties["description"] = new { type = "string", maxLength = 500 };
            properties["kind"] = new { type = "string", @enum = new[] { "Recurring", "Accrual" } };
            properties["frequency"] = new { type = "string", @enum = new[] { "Daily", "Weekly", "Monthly", "Quarterly", "Annual" } };
            properties["startDate"] = date; properties["endDate"] = date;
            properties["reversalOffsetDays"] = new { type = "integer", minimum = 0, maximum = 366 };
            properties["lines"] = new { type = "array", minItems = 2, maxItems = 100, items = new { type = "object",
                required = new[] { "financeAccountId", "debitAmount", "creditAmount", "exchangeRateSnapshot" },
                properties = new Dictionary<string, object> { ["financeAccountId"] = uuid, ["departmentId"] = uuid,
                    ["debitAmount"] = new { type = "number", minimum = 0 }, ["creditAmount"] = new { type = "number", minimum = 0 },
                    ["exchangeRateSnapshot"] = new { type = "number", exclusiveMinimum = true, minimum = 0 }, ["description"] = new { type = "string", maxLength = 500 } } } };
            if (shape == "create")
            {
                properties["previousRevisionId"] = uuid;
                required = ["branchId", "currencyId", "name", "kind", "frequency", "startDate", "endDate", "reversalOffsetDays", "description", "lines", "requestId"];
            }
            else
            {
                properties["journalScheduleId"] = uuid;
                required = ["journalScheduleId", "baseVersion", "currencyId", "name", "kind", "frequency", "startDate", "endDate", "reversalOffsetDays", "description", "lines"];
            }
        }
        operation["requestBody"] = new { required = true, content = new Dictionary<string, object> { ["application/json"] = new { schema = new { type = "object", required, properties } } } };
        return operation;
    }
}
