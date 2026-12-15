namespace SOPDB.Reporting;

public sealed class ReportScheduleExecutionContext
{
    public Guid? ScheduleId { get; internal set; }
    public int ExpiryHours { get; internal set; } = 72;
}
