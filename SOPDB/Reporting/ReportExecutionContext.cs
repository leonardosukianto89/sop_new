using System.Security.Claims;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Reporting;

namespace SOPDB.Reporting;

public sealed record ReportExecutionContext(string ReportTitle, string Company, string BaseCurrency,
    DateOnly? From, DateOnly? AsOf, string Branch, string Department, string AccessScope,
    DateTime SnapshotAtUtc, string ExecutionNumber, string? Language = null);

public static class ReportExecutionContextBuilder
{
    public static async Task<ReportExecutionContext> CreateAsync(ApplicationDbContext db, IPermissionChecker permissions,
        ClaimsPrincipal user, ReportDefinition definition, ReportExecution execution, string filters, CancellationToken token)
    {
        var company = await (from c in db.Companies.AsNoTracking()
            join currency in db.Currencies.AsNoTracking() on c.BaseCurrencyId equals currency.Id into currencies
            from currency in currencies.DefaultIfEmpty()
            where !c.IsDeleted select new { c.DisplayName, Currency = currency == null ? "" : currency.CurrencyCode }).FirstOrDefaultAsync(token);
        var companyName = "Company";
        var currencyCode = "Restricted";
        if (company is not null && await permissions.HasPermissionAsync(user, PermissionResources.Company, PermissionActions.View))
        {
            if (await db.FieldDefinitions.AnyAsync(x => x.Resource == PermissionResources.Company, token))
            {
                var policy = await new FieldAccessService(db).GetPolicyAsync(user, PermissionResources.Company, cancellationToken: token);
                companyName = policy.ProtectTable("displayName", company.DisplayName) ?? "Company details restricted";
                if (policy.IsTableVisible("baseCurrencyId")) currencyCode = company.Currency;
            }
            else { companyName = company.DisplayName; currencyCode = company.Currency; }
        }
        var parameters = new Dictionary<string, JsonElement>();
        using (var document = JsonDocument.Parse(filters)) Read(document.RootElement, parameters);
        Guid? Id(string key) => parameters.TryGetValue(key, out var value) && value.ValueKind == JsonValueKind.String &&
            value.TryGetGuid(out var id) ? id : null;
        DateOnly? from = parameters.TryGetValue("from", out var start) && start.ValueKind == JsonValueKind.String &&
            DateOnly.TryParseExact(start.GetString(), "yyyy-MM-dd", out var date) ? date : null;
        var branch = "All allowed branches";
        var department = "All allowed departments";
        if (Id("branchId") is { } branchId)
            branch = await db.Branches.AsNoTracking().Where(x => x.Id == branchId)
                .Select(x => x.Code + " - " + x.Name).SingleOrDefaultAsync(token) ?? "Selected branch: " + branchId;
        if (Id("departmentId") is { } departmentId)
            department = await db.Departments.AsNoTracking().Where(x => x.Id == departmentId)
                .Select(x => x.Code + " - " + x.Name).SingleOrDefaultAsync(token) ?? "Selected department: " + departmentId;
        var actorId = Guid.Parse(user.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var actor = await db.Users.AsNoTracking().SingleAsync(x => x.Id == actorId, token);
        string access;
        if (actor.IsBuiltinAdmin) access = "Administrator access; selected report filters still apply";
        else
        {
            var roles = await (from assignment in db.UserRoles join role in db.Roles on assignment.RoleId equals role.Id
                where assignment.UserId == actorId && !role.IsDeleted && db.RolePermissions.Any(p => p.RoleId == role.Id &&
                    p.Resource == definition.RequiredResource && p.Action == PermissionActions.View && p.IsAllowed)
                select new { role.Id, role.Name }).ToListAsync(token);
            var roleIds = roles.Select(x => x.Id).ToArray();
            var policies = await db.UserRoleScopePolicies.AsNoTracking().Where(x => x.UserId == actorId && roleIds.Contains(x.RoleId)).ToListAsync(token);
            var descriptions = roles.Select(role => role.Name + ": " + string.Join(", ", ScopeDimensions.All.Select(d =>
                d + "=" + (policies.SingleOrDefault(p => p.RoleId == role.Id && p.DimensionType == d)?.ScopeMode ?? ScopeModes.None))));
            access = roles.Count == 0 ? "Account access scope applied" : string.Join("; ", descriptions);
        }
        var preferredLanguage = actor.PreferredLanguage;
        var language = preferredLanguage?.StartsWith("id", StringComparison.OrdinalIgnoreCase) == true ? "id"
            : preferredLanguage?.StartsWith("en", StringComparison.OrdinalIgnoreCase) == true ? "en"
            : "id"; // The application default is Indonesian, including background schedule workers.
        return new(definition.Name, companyName, currencyCode, from, execution.AsOfDate, branch, department,
            access, execution.RequestedAt, execution.Number, language);
    }

    private static void Read(JsonElement node, IDictionary<string, JsonElement> parameters)
    {
        if (node.ValueKind != JsonValueKind.Object) return;
        foreach (var property in node.EnumerateObject())
        {
            if (property.Name == "all" && property.Value.ValueKind == JsonValueKind.Array)
                foreach (var child in property.Value.EnumerateArray()) Read(child, parameters);
            else if (property.Name is "from" or "branchId" or "departmentId") parameters[property.Name] = property.Value.Clone();
        }
    }
}
