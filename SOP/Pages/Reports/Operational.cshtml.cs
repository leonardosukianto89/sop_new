using System.Globalization;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using SOPDB.Persistence;
using SOPDB.Reporting;
using SOPDB.Security;
using SOPDB.Services;

namespace SOP.Pages.Reports;

public sealed class OperationalModel(OperationalReports reports, IPermissionChecker permissions, AuditService audit) : PageModel
{
    [BindProperty(SupportsGet = true)] public string? Dataset { get; set; } = "sales";
    [BindProperty(SupportsGet = true)] public DateOnly From { get; set; } = new(DateTime.UtcNow.Year, DateTime.UtcNow.Month, 1);
    [BindProperty(SupportsGet = true)] public DateOnly To { get; set; } = DateOnly.FromDateTime(DateTime.UtcNow);
    [BindProperty(SupportsGet = true)] public DateOnly AsOf { get; set; } = DateOnly.FromDateTime(DateTime.UtcNow);
    [BindProperty(SupportsGet = true)] public string? Group { get; set; }
    [BindProperty(SupportsGet = true)] public string? Metric { get; set; } = "Amount";
    [BindProperty(SupportsGet = true)] public bool Descending { get; set; }
    [BindProperty(SupportsGet = true)] public List<Criterion> Filters { get; set; } = [];
    public ReportTable? Table { get; private set; }
    public IReadOnlyList<string> Columns => reports.RuleColumns;
    public IReadOnlyList<string> Metrics => Columns.Where(x => NumericFields.Contains(x) && x != "InvoiceAmount").ToArray();
    private static readonly HashSet<string> NumericFields = ["Amount", "Quantity", "Outstanding", "Settled", "Fee", "Discount", "WriteOff", "Tax", "Price", "InvoiceAmount", "Opening", "Balance", "AgeDays", "Available", "OpenPurchase", "OpenSale", "Projected", "Minimum", "Maximum", "Over"];
    public IReadOnlyList<OperationalDataset> Datasets { get; private set; } = [];
    public bool CanExport { get; private set; }
    public string Description => Datasets.SingleOrDefault(x => x.Code == Dataset)?.Description ?? "";
    public async Task<IActionResult> OnGetAsync()
    {
        if (!await permissions.HasPermissionAsync(User, PermissionResources.Reporting, PermissionActions.View)) return Forbid();
        var datasets = new List<OperationalDataset>();
        foreach (var d in OperationalReports.Datasets) if (await permissions.HasPermissionAsync(User, d.Resource, PermissionActions.View)) datasets.Add(d);
        Datasets = datasets;
        CanExport = await permissions.HasPermissionAsync(User, PermissionResources.Reporting, PermissionActions.Export);
        if (!Request.Query.ContainsKey(nameof(Dataset)) && !datasets.Any(x => x.Code == Dataset))
            Dataset = datasets.FirstOrDefault()?.Code;
        if (Dataset is null || !ModelState.IsValid) return Page();
        try { Table = await reports.RunAsync(RequestDefinition(), User, HttpContext.RequestAborted); }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (Exception ex) when (ex is InvalidOperationException or FormatException or JsonException or ArgumentException) { ModelState.AddModelError("", ex.Message); }
        return Page();
    }
    public async Task<IActionResult> OnPostExportAsync()
    {
        if (!await permissions.HasPermissionAsync(User, PermissionResources.Reporting, PermissionActions.Export)) return Forbid();
        if (!ModelState.IsValid) return BadRequest(ModelState);
        try
        {
            var table = await reports.RunAsync(RequestDefinition(), User, HttpContext.RequestAborted, export: true);
            var csv = new StringBuilder(); csv.AppendLine(string.Join(",", table.Columns.Select(column => Escape(SOP.Localization.UiText.Field(column)))));
            foreach (var row in table.Rows) csv.AppendLine(string.Join(",", table.Columns.Select(c => Escape(row.GetValueOrDefault(c)))));
            await audit.WriteAsync(User, "EXPORT_OPERATIONAL", PermissionResources.Reporting, Dataset, "CSV " + Dataset, after: new { From, To, AsOf, Group, table.Rows.Count }, cancellationToken: HttpContext.RequestAborted);
            return File(new UTF8Encoding(true).GetPreamble().Concat(Encoding.UTF8.GetBytes(csv.ToString())).ToArray(), "text/csv; charset=utf-8", Dataset + ".csv");
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (Exception ex) when (ex is InvalidOperationException or FormatException or JsonException or ArgumentException) { return BadRequest(ex.Message); }
    }
    private OperationalReportRequest RequestDefinition()
    {
        if (Filters.Count > 64) throw new InvalidOperationException("At most 64 filters are allowed.");
        var filters = new Dictionary<string, List<Dictionary<string, object>>>();
        foreach (var input in Filters.Where(x => !string.IsNullOrWhiteSpace(x.Field)))
        {
            if (input.Operation is not ("eq" or "ne" or "gte" or "lte" or "contains") ||
                string.IsNullOrWhiteSpace(input.Value) || input.Value.Length > 200)
                throw new InvalidOperationException("Lengkapi field, kondisi, dan nilai pada setiap filter.");
            var numeric = NumericFields.Contains(input.Field!);
            if (numeric && input.Operation == "contains")
                throw new InvalidOperationException("Gunakan perbandingan angka untuk filter numerik.");
            object value = numeric ? decimal.Parse(input.Value, NumberStyles.Number, CultureInfo.InvariantCulture) : input.Value;
            if (!filters.TryGetValue(input.Field!, out var conditions))
                filters[input.Field!] = conditions = [];
            conditions.Add(new() { [input.Operation] = value });
        }
        return new(Dataset ?? "sales", From, To, AsOf, JsonSerializer.Serialize(filters), Group ?? "", Metric ?? "Amount", Descending);
    }
    private static string Escape(object? value)
    {
        var text = value is DateOnly date ? date.ToString("yyyy-MM-dd") : Convert.ToString(value, CultureInfo.InvariantCulture) ?? "";
        if (value is string && text.TrimStart().FirstOrDefault() is '=' or '+' or '-' or '@' or '\t' or '\r') text = "'" + text;
        return "\"" + text.Replace("\"", "\"\"") + "\"";
    }
    public sealed class Criterion { public string? Field { get; set; } public string? Operation { get; set; } = "eq"; public string? Value { get; set; } }
}
