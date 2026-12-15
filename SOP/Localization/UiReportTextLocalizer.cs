using System.Globalization;
using SOPAPPLICATION.Reporting;

namespace SOP.Localization;

public sealed class UiReportTextLocalizer : IReportTextLocalizer
{
    public string Caption(string key, string language) => Translate(key, language, false);
    public string Column(string key, string language) => Translate(key, language, true);
    private static string Translate(string key, string language, bool field)
    {
        var previous = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(language == "id" ? "id" : "en");
            return field ? UiText.Field(key) : UiText.Get(key);
        }
        finally { CultureInfo.CurrentUICulture = previous; }
    }
}
