using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using SOPDB.Persistence;
using SOPDB.Security;

namespace SOPDB.Reporting;

public static class CustomReportDatasets
{
    public const string Module = "ReportingDatasets";
    public sealed record Relation(string Code, string Label, string Resource);
    public static IReadOnlyList<Relation> Relations { get; } =
    [
        new("sales", "Sales Order + Customer", PermissionResources.SalesOrder),
        new("purchase", "Purchase Order + Supplier", PermissionResources.Purchasing)
    ];

    public static bool IsCustom(string? code) => code is { Length: 35 } &&
        code.StartsWith("DS-", StringComparison.Ordinal) && Guid.TryParseExact(code[3..], "N", out _);

    public static async Task<bool> CanReadAsync(ApplicationDbContext db, ClaimsPrincipal user, Relation relation, CancellationToken token = default)
    {
        var checker = new PermissionChecker(db);
        foreach (var resource in new[] { relation.Resource, PermissionResources.BusinessPartner })
            if (!await checker.HasPermissionAsync(user, resource, PermissionActions.View)) return false;
        foreach (var (resource, fields) in new[] {
            (relation.Resource, new[] { "number", "orderDate", "status", relation.Code == "sales" ? "grandTotal" : "totalAmount", "currencyId" }),
            (PermissionResources.BusinessPartner, new[] { "code", "name" }) })
        {
            if (!await db.FieldDefinitions.AnyAsync(x => x.Resource == resource, token)) continue;
            var policy = await new FieldAccessService(db).GetPolicyAsync(user, resource, cancellationToken: token);
            if (fields.Any(field => !policy.IsTableVisible(field) ||
                policy.Rules.TryGetValue(field, out var rule) && rule.IsSensitive && !rule.CanViewUnmasked))
                return false;
        }
        return true;
    }

    public static Task<SOPMODEL.Entities.SystemSetting?> FindAsync(ApplicationDbContext db, string code, CancellationToken token = default) =>
        db.SystemSettings.AsNoTracking().SingleOrDefaultAsync(x => x.Module == Module && x.SettingKey == code && x.IsSystem, token);

    public static IReadOnlyList<ReportDataEngine.BuilderField> Fields { get; } =
    [
        new("number", "text", true), new("orderDate", "date", true), new("status", "text", true),
        new("totalAmount", "number", true), new("currencyId", "guid", true), new("partnerCode", "text", true), new("partnerName", "text", true)
    ];

    public sealed class JoinedOrder
    {
        public string Number { get; init; } = "";
        public DateOnly OrderDate { get; init; }
        public string Status { get; init; } = "";
        public decimal TotalAmount { get; init; }
        public Guid CurrencyId { get; init; }
        public string PartnerCode { get; init; } = "";
        public string PartnerName { get; init; } = "";
    }
}
