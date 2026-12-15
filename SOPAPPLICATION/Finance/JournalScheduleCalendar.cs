namespace SOPAPPLICATION.Finance;

/// <summary>Compute every date from the original anchor, so month-end clamps never drift.</summary>
public static class JournalScheduleCalendar
{
    public static DateOnly Occurrence(DateOnly anchor, string frequency, int index)
    {
        if (index < 0 || index > 36600) throw new ArgumentOutOfRangeException(nameof(index));
        return frequency switch
        {
            "Daily" => anchor.AddDays(index), "Weekly" => anchor.AddDays(checked(index * 7)),
            "Monthly" => anchor.AddMonths(index), "Quarterly" => anchor.AddMonths(checked(index * 3)),
            "Annual" => anchor.AddYears(index), _ => throw new ArgumentException("Unknown recurrence frequency.", nameof(frequency))
        };
    }

    public static bool IsDue(DateOnly anchor, DateOnly end, string frequency, DateOnly date)
    {
        if (date < anchor || date > end) return false;
        var days = date.DayNumber - anchor.DayNumber;
        var months = (date.Year - anchor.Year) * 12 + date.Month - anchor.Month;
        var index = frequency switch
        {
            "Daily" => days, "Weekly" => days / 7, "Monthly" => months,
            "Quarterly" => months / 3, "Annual" => date.Year - anchor.Year,
            _ => throw new ArgumentException("Unknown recurrence frequency.", nameof(frequency))
        };
        return Occurrence(anchor, frequency, index) == date;
    }

    public static IReadOnlyList<DateOnly> Between(DateOnly anchor, DateOnly end, string frequency, DateOnly from, DateOnly to, int limit = 36)
    {
        if (limit is < 1 or > 366 || end < anchor || from > to) throw new ArgumentOutOfRangeException(nameof(limit));
        var result = new List<DateOnly>();
        for (var index = 0; index <= 36600 && result.Count < limit; index++)
        {
            DateOnly date;
            try { date = Occurrence(anchor, frequency, index); }
            catch (ArgumentOutOfRangeException) { break; }
            if (date > end || date > to) break;
            if (date >= from) result.Add(date);
        }
        return result;
    }
}
