using System.Linq.Expressions;
using System.Security.Claims;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Security;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPMODEL.Entities.MasterData;

namespace SOPDB.Configuration;

public sealed record PartnerBrowseColumn(string Key, string Label, bool Sortable);
public sealed record PartnerBrowseRow(Guid Id, string Code, string Name, string Category, string Status, string Summary,
    IReadOnlyDictionary<string, string> CustomValues);
public sealed record PartnerBrowsePage(IReadOnlyList<PartnerBrowseRow> Rows, IReadOnlyList<PartnerBrowseColumn> Columns,
    int Total, int Page, int Pages, string Sort, string Direction, string? Notice);

public sealed class BusinessPartnerBrowseService(ApplicationDbContext db, IPermissionChecker permissions, IFieldAccessService access,
    CustomFieldRuntimeService custom)
{
    public async Task<PartnerBrowsePage?> ReadAsync(ClaimsPrincipal user, string? search, string sort, string direction,
        int page, int pageSize, CancellationToken token = default)
    {
        const string resource = PermissionResources.BusinessPartner;
        if (!await permissions.HasPermissionAsync(user, resource, PermissionActions.View)) return null;
        var policy = await access.GetPolicyAsync(user, resource, cancellationToken: token);
        var metadata = await custom.LoadMetadataAsync(resource, true, token);
        var fields = metadata.Where(x => policy.IsTableVisible("custom." + x.FieldKey)).ToList();
        bool Public(string key) => policy.Rules.TryGetValue(key, out var rule) && rule.TableVisible && (!rule.IsSensitive || rule.CanViewUnmasked);
        var columns = fields.OrderBy(x => policy.Rules["custom." + x.FieldKey].TableOrder)
            .Select(x => new PartnerBrowseColumn("custom." + x.FieldKey, x.Label, x.IsSortable && Public("custom." + x.FieldKey))).ToList();
        var query = db.BusinessPartners.AsNoTracking();
        string? notice = null;
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToUpperInvariant();
            var code = Public("code"); var name = Public("name"); var type = Public("partnerType");
            var email = Public("email"); var phone = Public("phone"); var status = Public("isActive");
            var searchable = fields.Where(x => x.IsSearchable && Public("custom." + x.FieldKey)).Select(x => x.VersionId).ToArray();
            var activeMatch = new[] { "ACTIVE", "AKTIF" }.Any(x => x.Contains(term, StringComparison.Ordinal));
            var inactiveMatch = new[] { "INACTIVE", "TIDAK AKTIF" }.Any(x => x.Contains(term, StringComparison.Ordinal));
            query = query.Where(x => code && x.Code.ToUpper().Contains(term) || name && x.Name.ToUpper().Contains(term) ||
                type && x.PartnerType.ToUpper().Contains(term) || email && x.Email != null && x.Email.ToUpper().Contains(term) ||
                phone && x.Phone != null && x.Phone.ToUpper().Contains(term) || status && (x.IsActive && activeMatch || !x.IsActive && inactiveMatch) ||
                db.CustomFieldIndexes.Any(i => i.Resource == resource && i.EntityId == x.Id && searchable.Contains(i.CustomFieldVersionId) &&
                    i.SearchValue != null && i.SearchValue.ToUpper().Contains(term)));
            var pending = await db.CustomFieldVersions.AsNoTracking().AnyAsync(x => searchable.Contains(x.Id) && x.IndexState != "Completed", token);
            if (pending) notice = "Custom field search is being prepared. Results may be incomplete.";
        }
        var descending = direction.Equals("desc", StringComparison.OrdinalIgnoreCase);
        var selected = fields.FirstOrDefault(x => ("custom." + x.FieldKey).Equals(sort, StringComparison.OrdinalIgnoreCase));
        if (selected is not null && selected.IsSortable && Public("custom." + selected.FieldKey))
        {
            sort = "custom." + selected.FieldKey;
            var indexes = db.CustomFieldIndexes.Where(x => x.CustomFieldDefinitionId == selected.DefinitionId && x.CustomFieldVersionId == selected.VersionId);
            query = selected.DataType switch
            {
                "Number" => Order(query, x => indexes.Where(i => i.EntityId == x.Id).Select(i => i.NumberValue).FirstOrDefault(), descending),
                "Date" => Order(query, x => indexes.Where(i => i.EntityId == x.Id).Select(i => i.DateValue).FirstOrDefault(), descending),
                "DateTime" => Order(query, x => indexes.Where(i => i.EntityId == x.Id).Select(i => i.DateTimeValue).FirstOrDefault(), descending),
                "Boolean" => Order(query, x => indexes.Where(i => i.EntityId == x.Id).Select(i => i.BooleanValue).FirstOrDefault(), descending),
                "Reference" => Order(query, x => indexes.Where(i => i.EntityId == x.Id).Select(i => i.ReferenceValueId).FirstOrDefault(), descending),
                _ => Order(query, x => indexes.Where(i => i.EntityId == x.Id).Select(i => i.TextValueNormalized).FirstOrDefault(), descending)
            };
        }
        else
        {
            sort = sort.ToLowerInvariant();
            if (sort.StartsWith("custom.", StringComparison.Ordinal)) { notice = "The selected sort field is unavailable."; sort = "code"; }
            query = sort switch
            {
                "name" when Public("name") => Order(query, x => x.Name, descending),
                "category" when Public("partnerType") => Order(query, x => x.PartnerType, descending),
                "status" when Public("isActive") => Order(query, x => x.IsActive, descending),
                "summary" when Public("email") => Order(query, x => x.Email, descending),
                "summary" when Public("phone") => Order(query, x => x.Phone, descending),
                _ when Public("code") => Order(query, x => x.Code, descending),
                _ => Order(query, x => x.Id, descending)
            };
        }
        var total = await query.CountAsync(token); pageSize = Math.Clamp(pageSize, 1, 200);
        var pages = Math.Max(1, (int)Math.Ceiling(total / (double)pageSize)); page = Math.Clamp(page, 1, pages);
        var records = await query.Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(token);
        var rows = new List<PartnerBrowseRow>();
        foreach (var record in records)
        {
            JsonObject values; try { values = JsonNode.Parse(record.CustomData) as JsonObject ?? []; } catch (JsonException) { values = []; }
            var safe = new Dictionary<string, string>();
            foreach (var field in fields)
            {
                var key = "custom." + field.FieldKey;
                var value = values.FirstOrDefault(x => x.Key.Equals(field.FieldKey, StringComparison.OrdinalIgnoreCase)).Value;
                var text = value is JsonArray list ? string.Join(", ", list.Select(x => x?.ToString())) : value?.ToString();
                safe[key] = policy.ProtectTable(key, text) ?? "—";
            }
            rows.Add(new(record.Id, policy.ProtectTable("code", record.Code) ?? "—", policy.ProtectTable("name", record.Name) ?? "—",
                policy.ProtectTable("partnerType", record.PartnerType) ?? "—", policy.ProtectTable("isActive", record.IsActive ? "Aktif" : "Tidak Aktif") ?? "—",
                policy.ProtectTable("email", record.Email) ?? policy.ProtectTable("phone", record.Phone) ?? "—", safe));
        }
        return new(rows, columns, total, page, pages, sort, descending ? "desc" : "asc", notice);
    }

    private static IQueryable<BusinessPartner> Order<T>(IQueryable<BusinessPartner> query, Expression<Func<BusinessPartner, T>> selector, bool descending) =>
        descending ? query.OrderByDescending(selector).ThenBy(x => x.Id) : query.OrderBy(selector).ThenBy(x => x.Id);
}
