using System.Globalization;
using SOPDB.Services;

namespace SOP.Services;

public static class CompanyTimeDisplay
{
    public static string Format(DateTime? instant, string timezone,
        string format = "yyyy-MM-dd HH:mm", string empty = "-") => instant.HasValue
            ? BusinessDateClock.ToCompanyLocal(instant.Value, timezone).ToString(format, CultureInfo.InvariantCulture)
            : empty;
}
