namespace SOPAPPLICATION.Reporting;

/// <summary>Display captions for an immutable report snapshot, independent of worker culture.</summary>
public interface IReportTextLocalizer
{
    string Caption(string key, string language);
    string Column(string key, string language);
}
