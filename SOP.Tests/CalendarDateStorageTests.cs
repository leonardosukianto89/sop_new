using SOPDB.Services;
namespace SOP.Tests;
public sealed class CalendarDateStorageTests
{
    [Theory]
    [InlineData("Asia/Jakarta", 2)]
    [InlineData("Asia/Makassar", 1)]
    [InlineData("America/New_York", 14)]
    public void Local_schedule_roundtrips_through_company_timezone(string zone, int utcHour)
    {
        var input = new DateTime(2026, 11, 10, 9, 30, 12, DateTimeKind.Unspecified);
        var utc = BusinessDateClock.ToUtc(input, zone);
        Assert.Equal(DateTimeKind.Utc, utc.Kind);
        Assert.Equal(utcHour, utc.Hour);
        Assert.Equal(input, BusinessDateClock.ToCompanyLocal(utc, zone));
        Assert.Equal(utc, BusinessDateClock.ToUtc(utc, zone));
    }

    [Theory]
    [InlineData(2026, 3, 8, 2, 30)]
    [InlineData(2026, 11, 1, 1, 30)]
    public void Invalid_or_ambiguous_DST_wall_time_requires_explicit_offset(int y, int m, int d, int h, int minute)
    {
        Assert.Throws<InvalidOperationException>(() => BusinessDateClock.ToUtc(new(y,m,d,h,minute,0), "America/New_York"));
    }

    [Theory]
    [InlineData(DateTimeKind.Unspecified)]
    [InlineData(DateTimeKind.Utc)]
    [InlineData(DateTimeKind.Local)]
    public void Calendar_date_keeps_day_independent_of_host_timezone(DateTimeKind kind)
    {
        var input = new DateTime(2026, 10, 31, 19, 30, 0, kind);
        var result = BusinessDateClock.CalendarDateUtc(input);
        Assert.Equal(DateTimeKind.Utc, result.Kind);
        Assert.Equal(new DateTime(2026, 10, 31), result.Date);
        Assert.Equal(TimeSpan.Zero, result.TimeOfDay);
    }
}
