using Microsoft.EntityFrameworkCore;
using System.Globalization;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Rendering;
using SOPAPPLICATION.Reporting;
using SOPDB.Persistence;
using SOPDB.Reporting;
using SOPDB.Security;
using SOPMODEL.Entities.Reporting;

namespace SOP.Pages.Reports;

public sealed class CreateModel(IReportingService reportingService, IPermissionChecker permissions,
    ApplicationDbContext db) : PageModel
{
    [BindProperty] public InputModel Input { get; set; } = new();
    public List<SelectListItem> DatasetOptions { get; } = [];
    public Dictionary<string, IReadOnlyList<ReportDataEngine.BuilderField>> Fields { get; } = new();

    public async Task<IActionResult> OnGetAsync(string? dataset)
    {
        if (!await LoadAsync()) return Forbid();
        Input.DatasetCode = dataset is not null && Fields.ContainsKey(dataset) ? dataset : DatasetOptions.FirstOrDefault()?.Value ?? "";
        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        if (!await LoadAsync()) return Forbid();
        if (!Fields.TryGetValue(Input.DatasetCode, out var fields)) return Forbid();
        if (!ModelState.IsValid) return Page();

        try
        {
            var draft = JsonSerializer.Deserialize<Builder>(Input.Configuration, new JsonSerializerOptions(JsonSerializerDefaults.Web))
                ?? throw new InvalidOperationException("Konfigurasi laporan kosong.");
            if (draft.Columns is null || draft.Filters is null || draft.Sorts is null ||
                draft.Groups is null || draft.Totals is null ||
                draft.Columns.Any(string.IsNullOrWhiteSpace) || draft.Groups.Any(string.IsNullOrWhiteSpace) ||
                draft.Filters.Any(x => x is null || string.IsNullOrWhiteSpace(x.Field)) ||
                draft.Sorts.Any(x => x is null || string.IsNullOrWhiteSpace(x.Field)) ||
                draft.Totals.Any(x => x is null || string.IsNullOrWhiteSpace(x.Field) || string.IsNullOrWhiteSpace(x.Alias)))
                throw new InvalidOperationException("Lengkapi pilihan pada setiap baris.");
            var available = fields.ToDictionary(x => x.Key);
            ReportDataEngine.BuilderField Field(string key, bool rule = false)
            {
                if (!available.TryGetValue(key, out var field) || rule && !field.CanUseInRules)
                    throw new InvalidOperationException("Pilih field yang tersedia untuk aturan ini.");
                return field;
            }

            var financial = FinancialReports.DatasetCodes.Values.Contains(Input.DatasetCode);
            if (new[] { draft.Columns.Length, draft.Filters.Length, draft.Sorts.Length, draft.Groups.Length, draft.Totals.Length }.Any(x => x > 30))
                throw new InvalidOperationException("Maksimal 30 baris per bagian.");
            if (financial && (draft.Columns.Length + draft.Filters.Length + draft.Sorts.Length + draft.Groups.Length + draft.Totals.Length != 0 || draft.Chart != "Table"))
                throw new InvalidOperationException("Dataset keuangan memakai susunan bawaan.");
            if (!financial && draft.Columns.Length + draft.Groups.Length + draft.Totals.Length == 0)
                throw new InvalidOperationException("Pilih minimal satu kolom atau perhitungan.");
            foreach (var key in draft.Columns) Field(key);
            foreach (var key in draft.Groups) Field(key, true);
            if (draft.Columns.Distinct().Count() != draft.Columns.Length || draft.Groups.Distinct().Count() != draft.Groups.Length)
                throw new InvalidOperationException("Pilih setiap kolom dan kelompok satu kali.");
            foreach (var sort in draft.Sorts)
            {
                Field(sort.Field, true);
                if (sort.Direction is not ("asc" or "desc")) throw new InvalidOperationException("Urutan tidak valid.");
            }

            var filters = new List<Dictionary<string, object>>();
            foreach (var filter in draft.Filters)
            {
                var kind = Field(filter.Field, true).Kind;
                if (!Operators(kind).Contains(filter.Operator)) throw new InvalidOperationException("Operator filter tidak sesuai dengan field.");
                filters.Add(new() { [filter.Field] = new Dictionary<string, object> { [filter.Operator] = ParseValue(kind, filter.Value) } });
            }
            foreach (var total in draft.Totals)
            {
                if (total.Operation is not ("count" or "sum" or "average" or "min" or "max") ||
                    total.Field == "*" && total.Operation != "count" ||
                    total.Field != "*" && Field(total.Field, true).Kind != "number" && total.Operation != "count")
                    throw new InvalidOperationException("Pilih field numerik untuk jumlah, rata-rata, minimum atau maksimum.");
            }

            var totalsJson = JsonSerializer.Serialize(draft.Totals, new JsonSerializerOptions(JsonSerializerDefaults.Web));
            var totals = ReportAggregation.Parse(totalsJson);
            if (totals.Any(x => draft.Groups.Contains(x.Alias, StringComparer.OrdinalIgnoreCase)))
                throw new InvalidOperationException("Nama hasil perhitungan harus berbeda dari field kelompok.");
            if (draft.Chart is not ("Table" or "Bar")) throw new InvalidOperationException("Pilih visualisasi yang tersedia.");
            if (draft.Chart == "Bar")
            {
                var summarized = draft.Groups.Length + totals.Count > 0;
                var valid = summarized
                    ? draft.Groups.Contains(draft.Category) && totals.Any(x => x.Alias == draft.Measure)
                    : draft.Columns.Contains(draft.Category) && draft.Columns.Contains(draft.Measure) && Field(draft.Measure, true).Kind == "number";
                if (!valid) throw new InvalidOperationException("Pilih kategori dan nilai numerik yang tampil di hasil laporan.");
            }

            var result = await reportingService.CreateDefinitionAsync(new(
                Input.Name, Input.DatasetCode, Input.ReportType,
                JsonSerializer.Serialize(draft.Columns),
                filters.Count == 0 ? "{}" : JsonSerializer.Serialize(new { all = filters }),
                JsonSerializer.Serialize(draft.Sorts, new JsonSerializerOptions(JsonSerializerDefaults.Web)),
                JsonSerializer.Serialize(draft.Groups), totalsJson, "[]",
                JsonSerializer.Serialize(new { type = draft.Chart, category = draft.Category, measure = draft.Measure }),
                Input.PreviewRowLimit, Input.Description), User);
            if (result.Succeeded) return RedirectToPage("/Reports/Overview", new { type = "definition", id = result.Id });
            foreach (var error in result.Errors ?? []) ModelState.AddModelError("", error);
        }
        catch (Exception error) when (error is InvalidOperationException or JsonException or FormatException)
        {
            ModelState.AddModelError("", error is JsonException ? "Konfigurasi laporan tidak valid. Periksa pilihan Anda." : error.Message);
        }
        return Page();
    }

    private async Task<bool> LoadAsync()
    {
        if (!await permissions.HasPermissionAsync(User, PermissionResources.Reporting, PermissionActions.Create)) return false;
        var engine = new ReportDataEngine(db);
        foreach (var code in ReportDatasetCodes.All)
        {
            var resource = ReportingService.DatasetResource(code);
            if (resource.Length == 0 || !await permissions.HasPermissionAsync(User, resource, PermissionActions.View)) continue;
            DatasetOptions.Add(new(SOP.Localization.UiText.Field(code), code));
            var fields = await engine.BuilderFieldsAsync(code, User);
            if (fields.Count == 0 && !FinancialReports.DatasetCodes.Values.Contains(code))
            {
                DatasetOptions.RemoveAt(DatasetOptions.Count - 1);
                continue;
            }
            Fields[code] = fields;
        }
        var custom = await db.SystemSettings.AsNoTracking().Where(x => x.Module == CustomReportDatasets.Module && x.IsSystem)
            .OrderBy(x => x.Label).ToListAsync();
        foreach (var relation in CustomReportDatasets.Relations)
        {
            var matching = custom.Where(x => x.Value == relation.Code && CustomReportDatasets.IsCustom(x.SettingKey)).ToList();
            if (matching.Count == 0 || !await CustomReportDatasets.CanReadAsync(db, User, relation)) continue;
            foreach (var item in matching)
            {
                DatasetOptions.Add(new(item.Label + " · " + relation.Label, item.SettingKey));
                Fields[item.SettingKey] = CustomReportDatasets.Fields;
            }
        }
        return true;
    }

    private static string[] Operators(string kind) => kind switch
    {
        "text" => ["eq", "ne", "contains"],
        "number" or "date" or "datetime-local" => ["eq", "ne", "gt", "gte", "lt", "lte"],
        _ => ["eq", "ne"]
    };

    private static object ParseValue(string kind, string value) => kind switch
    {
        "number" when decimal.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var number) => number,
        "date" when DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day) => day,
        "datetime-local" when DateTime.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var date) => date,
        "boolean" when bool.TryParse(value, out var boolean) => boolean,
        "guid" when Guid.TryParse(value, out var id) => id,
        "text" when !string.IsNullOrWhiteSpace(value) => value,
        _ => throw new FormatException("Nilai filter tidak sesuai dengan tipe field.")
    };

    public sealed record Builder(string[] Columns, Filter[] Filters, Sort[] Sorts, string[] Groups, Total[] Totals,
        string Chart, string Category, string Measure);
    public sealed record Filter(string Field, string Operator, string Value);
    public sealed record Sort(string Field, string Direction);
    public sealed record Total(string Field, string Operation, string Alias);

    public sealed class InputModel
    {
        public string Name { get; set; } = "";
        public string? Description { get; set; }
        public string DatasetCode { get; set; } = "";
        public string ReportType { get; set; } = ReportDefinitionTypes.Custom;
        public int PreviewRowLimit { get; set; } = 100;
        public string Configuration { get; set; } = "";
    }
}
