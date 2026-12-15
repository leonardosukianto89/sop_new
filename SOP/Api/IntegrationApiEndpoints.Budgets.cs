using SOPAPPLICATION.Finance;
using SOPAPPLICATION.Integration;
using SOPDB.Integration;
using SOPDB.Security;
using SOPDB.Services;
using SOPDB.Persistence;

namespace SOP.Api;

public static partial class IntegrationApiEndpoints
{
    private static void MapBudgets(RouteGroupBuilder group)
    {
        group.MapGet("/finance/budgets", (HttpContext context, IBudgetService budgets, IIntegrationApiService integration,
            IntegrationApiTokenService tokens, IntegrationApiRateLimiter limiter, CancellationToken token) =>
            ScheduleApiAsync(context, integration, tokens, limiter, PermissionActions.View, null,
                async user => (200, (object)await budgets.ListAsync(user, token)), token, "budget"));
        group.MapGet("/finance/budgets/{id:guid}", (Guid id, DateOnly? asOf, HttpContext context, IBudgetService budgets, ApplicationDbContext db,
            IIntegrationApiService integration, IntegrationApiTokenService tokens, IntegrationApiRateLimiter limiter, CancellationToken token) =>
            ScheduleApiAsync(context, integration, tokens, limiter, PermissionActions.View, null, async user =>
            {
                var record = await budgets.GetAsync(id, asOf ?? await BusinessDateClock.CompanyTodayAsync(db, token), user, token);
                return record is null ? (404, null) : (200, (object)record);
            }, token, "budget"));
        group.MapPost("/finance/budgets", (CreateBudgetCommand request, HttpContext context, IBudgetService budgets,
            IIntegrationApiService integration, IntegrationApiTokenService tokens, IntegrationApiRateLimiter limiter, CancellationToken token) =>
            ScheduleApiAsync(context, integration, tokens, limiter, PermissionActions.Create, request,
                async user => BudgetResponse(await budgets.CreateAsync(request, user, token)), token, "budget"));
        group.MapPost("/finance/budgets/{id:guid}/actions", (Guid id, BudgetApiAction request, HttpContext context, IBudgetService budgets, ApplicationDbContext db,
            IIntegrationApiService integration, IntegrationApiTokenService tokens, IntegrationApiRateLimiter limiter, CancellationToken token) =>
            ScheduleApiAsync(context, integration, tokens, limiter, request.Action is "reserve" or "generate" ? PermissionActions.Create : PermissionActions.Edit, request,
                async user =>
                {
                    var record = await budgets.GetAsync(id, await BusinessDateClock.CompanyTodayAsync(db, token), user, token);
                    if (record is null) return (404, null);
                    if (request.Action == "reserve" && !record.Lines.Any(l => l.Id == request.BudgetLineId) ||
                        request.Action is "release" or "generate" && !record.Commitments.Any(c => c.Id == request.CommitmentId)) return (404, null);
                    var result = request.Action switch
                    {
                        "publish" => await budgets.PublishAsync(new(id, request.BaseVersion, request.RequestId), user, token),
                        "reserve" => await budgets.ReserveAsync(new(request.BudgetLineId, request.Date, request.Amount, request.Reason ?? "", request.RequestId), user, token),
                        "release" => await budgets.ReleaseAsync(new(request.CommitmentId, request.BaseVersion, request.Date, request.Amount, request.Reason ?? "", request.RequestId), user, token),
                        "generate" => await budgets.GenerateJournalAsync(new(request.CommitmentId, request.BaseVersion, request.Date, request.Amount,
                            request.CounterAccountId, request.Reason ?? "", request.RequestId), user, token),
                        _ => BudgetResult.Failure("Supported budget actions: publish, reserve, release, generate.")
                    };
                    return BudgetResponse(result);
                }, token, "budget"));
    }
    private static (int Status, object? Body) BudgetResponse(BudgetResult result) => (result.Succeeded ? 200 : 409, result);
    public sealed record BudgetApiAction(string Action, Guid RequestId, long BaseVersion, DateOnly Date, decimal Amount = 0,
        Guid BudgetLineId = default, Guid CommitmentId = default, Guid CounterAccountId = default, string? Reason = null);

    private static object BudgetApiOperation(string summary, bool hasId, string? shape)
    {
        object uuid = new { type = "string", format = "uuid" }, date = new { type = "string", format = "date" };
        var operation = new Dictionary<string, object>
        {
            ["summary"] = summary,
            ["security"] = new object[] { new Dictionary<string, string[]> { ["ApiKeyAuth"] = [] }, new Dictionary<string, string[]> { ["OAuth2ClientCredentials"] = ["api:v1"] } },
            ["responses"] = new Dictionary<string, object> { ["200"] = new { description = "Scoped budget read model or domain command result" },
                ["400"] = new { description = "Invalid request" }, ["401"] = new { description = "API authentication required" },
                ["403"] = new { description = "Role, scope or field access denied" }, ["404"] = new { description = "Budget or source unavailable in scope" },
                ["409"] = new { description = "Insufficient budget, stale version, conflicting request or invalid transition" } }
        };
        if (hasId) operation["parameters"] = shape is null
            ? new object[] { new { name = "id", @in = "path", required = true, schema = uuid }, new { name = "asOf", @in = "query", required = false, schema = date } }
            : new object[] { new { name = "id", @in = "path", required = true, schema = uuid } };
        if (shape is null) return operation;
        var properties = new Dictionary<string, object> { ["requestId"] = uuid }; string[] required;
        if (shape == "create")
        {
            properties["branchId"] = uuid; properties["fiscalYearId"] = uuid; properties["previousRevisionId"] = uuid;
            properties["name"] = new { type = "string", maxLength = 150 }; properties["controlMode"] = new { type = "string", @enum = new[] { "Hard", "Warn" } };
            properties["lines"] = new { type = "array", minItems = 1, maxItems = 500, items = new { type = "object",
                required = new[] { "fiscalPeriodId", "financeAccountId", "plannedAmount" },
                properties = new Dictionary<string, object> { ["fiscalPeriodId"] = uuid, ["financeAccountId"] = uuid, ["departmentId"] = uuid, ["plannedAmount"] = new { type = "number", minimum = 0 } } } };
            required = ["branchId", "fiscalYearId", "name", "controlMode", "lines", "requestId"];
        }
        else
        {
            properties["action"] = new { type = "string", @enum = new[] { "publish", "reserve", "release", "generate" } };
            properties["baseVersion"] = new { type = "integer", format = "int64" }; properties["date"] = date;
            properties["amount"] = new { type = "number", minimum = 0 }; properties["budgetLineId"] = uuid;
            properties["commitmentId"] = uuid; properties["counterAccountId"] = uuid; properties["reason"] = new { type = "string", maxLength = 500 };
            required = ["action", "requestId", "baseVersion", "date"];
        }
        operation["requestBody"] = new { required = true, content = new Dictionary<string, object> { ["application/json"] = new { schema = new { type = "object", required, properties } } } };
        return operation;
    }
}
