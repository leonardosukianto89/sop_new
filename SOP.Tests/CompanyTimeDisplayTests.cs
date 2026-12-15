using SOP.Services;

namespace SOP.Tests;

public sealed class CompanyTimeDisplayTests
{
    [Theory]
    [InlineData("Asia/Jakarta", "2026-11-01 01:30")]
    [InlineData("UTC", "2026-10-31 18:30")]
    [InlineData("America/New_York", "2026-10-31 14:30")]
    public void Stored_instant_displays_in_company_timezone_including_day_rollover(string timezone, string expected)
    {
        var utc = new DateTime(2026, 10, 31, 18, 30, 0, DateTimeKind.Utc);
        Assert.Equal(expected, CompanyTimeDisplay.Format(utc, timezone));
        Assert.Equal(DateTimeKind.Utc, utc.Kind);
    }

    [Fact]
    public void Missing_schedule_and_custom_task_date_format_are_preserved()
    {
        Assert.Equal("Belum", CompanyTimeDisplay.Format(null, "Asia/Jakarta", empty: "Belum"));
        Assert.Equal("01/11/2026 01:30", CompanyTimeDisplay.Format(
            new DateTime(2026, 10, 31, 18, 30, 0, DateTimeKind.Utc), "Asia/Jakarta", "dd/MM/yyyy HH:mm"));
    }
}
