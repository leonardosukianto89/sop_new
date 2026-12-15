using Cronos;
using SOPMODEL.Entities.Reporting;

namespace SOPDB.Reporting;

public static class ReportScheduleCalendar
{
    public static DateTime? Next(ReportSchedule schedule, DateTime afterUtc)
    {
        if (afterUtc.Kind != DateTimeKind.Utc) throw new InvalidOperationException("Schedule time must be UTC.");
        try
        {
            var zone = TimeZoneInfo.FindSystemTimeZoneById(schedule.Timezone);
            var time = schedule.DeliveryTime ?? new TimeOnly(8, 0);
            if (time.Second != 0 || time.Millisecond != 0) throw new InvalidOperationException("Report delivery time must use whole minutes.");
            if (schedule.Frequency == ReportScheduleFrequencies.Monthly)
            {
                var local = TimeZoneInfo.ConvertTimeFromUtc(afterUtc, zone);
                var month = new DateOnly(Math.Max(local.Year, schedule.ValidFrom.Year), local.Year < schedule.ValidFrom.Year ? schedule.ValidFrom.Month : local.Month, 1);
                for (var i = 0; i < 1200; i++, month = month.AddMonths(1))
                {
                    var day = new DateOnly(month.Year, month.Month, Math.Min(schedule.ValidFrom.Day, DateTime.DaysInMonth(month.Year, month.Month)));
                    if (schedule.ValidTo.HasValue && day > schedule.ValidTo.Value) return null;
                    if (day < schedule.ValidFrom) continue;
                    var monthly = CronExpression.Parse($"{time.Minute} {time.Hour} {day.Day} {day.Month} *");
                    var nextMonthly = monthly.GetNextOccurrence(afterUtc, zone);
                    if (nextMonthly.HasValue && DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(nextMonthly.Value, zone)) == day) return nextMonthly;
                }
                throw new InvalidOperationException("No monthly occurrence found within supported calendar range.");
            }
            var expression = schedule.Frequency switch
            {
                ReportScheduleFrequencies.Daily => $"{time.Minute} {time.Hour} * * *",
                ReportScheduleFrequencies.Weekly => $"{time.Minute} {time.Hour} * * {(int)schedule.ValidFrom.DayOfWeek}",
                ReportScheduleFrequencies.Custom => schedule.CronExpression ?? "",
                _ => throw new InvalidOperationException("Invalid schedule frequency.")
            };
            var cron = CronExpression.Parse(expression, CronFormat.Standard);
            var fromLocal = schedule.ValidFrom.ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified);
            if (zone.IsInvalidTime(fromLocal)) fromLocal = fromLocal.AddHours(1);
            var firstUtc = TimeZoneInfo.ConvertTimeToUtc(fromLocal, zone);
            var next = cron.GetNextOccurrence(afterUtc < firstUtc ? firstUtc : afterUtc, zone, inclusive: afterUtc < firstUtc);
            if (next.HasValue && schedule.ValidTo.HasValue &&
                DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(next.Value, zone)) > schedule.ValidTo.Value) return null;
            return next;
        }
        catch (Exception e) when (e is TimeZoneNotFoundException or InvalidTimeZoneException or CronFormatException or ArgumentException)
        { throw new InvalidOperationException("Invalid report timezone or five-field cron expression.", e); }
    }
}
