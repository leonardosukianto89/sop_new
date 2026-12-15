using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using SOPAPPLICATION.Purchasing;
using Microsoft.EntityFrameworkCore;
using SOPDB.Persistence;
using SOPDB.Services;

namespace SOPDB.Purchasing;

public static class SupplierQualificationRules
{
    // Called only after the supplier/review passes record authorization. Reading its
    // timezone must not require a separate permission to browse branch masters.
    public static async Task<DateOnly> TodayAsync(ApplicationDbContext db, Guid? authorizedBranchId, CancellationToken token)
    {
        if (!authorizedBranchId.HasValue) return await BusinessDateClock.CompanyTodayAsync(db, token);
        var zone = await (from branch in db.Branches.IgnoreQueryFilters() join company in db.Companies.IgnoreQueryFilters() on branch.CompanyId equals company.Id
            where branch.Id == authorizedBranchId && company.IsActive && !company.IsDeleted select company.Timezone).SingleOrDefaultAsync(token);
        if (string.IsNullOrWhiteSpace(zone)) throw new InvalidOperationException("The supplier company timezone is unavailable. Ask the administrator to review its branch configuration.");
        return DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, TimeZoneInfo.FindSystemTimeZoneById(zone)));
    }
    public static SupplierQualificationCriterion[] InitialCriteria() =>
    [
        new("IDENTITY", "Supplier identity", true, "NotReviewed", null),
        new("CAPABILITY", "Delivery capability", true, "NotReviewed", null),
        new("COMMERCIAL", "Commercial terms", true, "NotReviewed", null)
    ];
    public static string Hash(object value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(value))));
    public static string? Text(string? value, int max, string field)
    {
        var clean = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        if (clean?.Length > max) throw new InvalidOperationException($"{field} exceeds {max} characters.");
        return clean;
    }
    public static string Key(string? value) => Text(value, 120, "Idempotency key") ?? throw new InvalidOperationException("An idempotency key is required.");
    public static void Dates(DateOnly from, DateOnly to)
    {
        if (from == default || to < from) throw new InvalidOperationException("Qualification validity dates are invalid.");
    }
    public static SupplierQualificationCriterion[] Criteria(IReadOnlyList<SupplierQualificationCriterion> values)
    {
        if (values.Count is < 3 or > 20) throw new InvalidOperationException("A review needs its three standard criteria and at most twenty criteria.");
        var normalized = values.Select(x => new SupplierQualificationCriterion(
            Text(x.Code, 40, "Criterion code") ?? "", Text(x.Name, 120, "Criterion name") ?? "", x.Required,
            x.Result, Text(x.Evidence, 2000, "Evidence"))).OrderBy(x => x.Code, StringComparer.Ordinal).ToArray();
        if (normalized.Any(x => x.Code.Length == 0 || x.Name.Length == 0 || x.Result is not ("NotReviewed" or "Pass" or "Fail")) ||
            normalized.Select(x => x.Code).Distinct(StringComparer.OrdinalIgnoreCase).Count() != normalized.Length ||
            normalized.Select(x => x.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count() != normalized.Length)
            throw new InvalidOperationException("Criterion codes/names must be unique and results must be NotReviewed, Pass or Fail.");
        foreach (var mandatory in InitialCriteria())
            if (!normalized.Any(x => x.Code == mandatory.Code && x.Required && x.Name == mandatory.Name))
                throw new InvalidOperationException("The three standard criteria cannot be removed, renamed or made optional.");
        return normalized;
    }
    public static string? SubmissionError(string json)
    {
        var criteria = Criteria(JsonSerializer.Deserialize<SupplierQualificationCriterion[]>(json) ?? []);
        var incomplete = criteria.FirstOrDefault(x => x.Required && (x.Result != "Pass" || string.IsNullOrWhiteSpace(x.Evidence)));
        return incomplete is null ? null : $"Complete {incomplete.Name}: required criteria need a Pass result and supporting evidence.";
    }
}
