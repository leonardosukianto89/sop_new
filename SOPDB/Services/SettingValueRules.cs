using System.Globalization;
namespace SOPDB.Services;

public static class SettingValueRules
{
    public static bool Validate(string dataType, string? value, out string? error)
    {
        error = null;
        if (string.IsNullOrWhiteSpace(value)) { error = "Nilai setting wajib diisi."; return false; }
        if (value.Length > 4000) { error = "Nilai setting maksimum 4000 karakter."; return false; }
        var valid = dataType switch
        {
            "Text" or "Select" => true,
            "Integer" => int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out _),
            "Decimal" => decimal.TryParse(value, NumberStyles.Number, CultureInfo.InvariantCulture, out _),
            "Boolean" => bool.TryParse(value, out _),
            "Date" => DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _),
            _ => false
        };
        if (!valid) error = $"Nilai tidak sesuai tipe {dataType}.";
        return valid;
    }
}