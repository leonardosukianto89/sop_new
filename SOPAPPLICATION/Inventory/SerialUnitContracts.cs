namespace SOPAPPLICATION.Inventory;

public sealed record ReceivedSerialUnit(string? SerialNumber, string? Imei1, string? Imei2, string? EngineNumber, string? Condition, string? Note);

public enum SerialEntryFormat
{
    SerialNumber,
    Imei,
    UnitDetails
}

public static class SerialUnitText
{
    public static IReadOnlyList<ReceivedSerialUnit> Parse(string? text, SerialEntryFormat format)
    {
        if (string.IsNullOrWhiteSpace(text)) return [];
        return text.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(line => format switch
            {
                SerialEntryFormat.SerialNumber => new ReceivedSerialUnit(line, null, null, null, null, null),
                SerialEntryFormat.Imei => new ReceivedSerialUnit(null, line, null, null, null, null),
                SerialEntryFormat.UnitDetails => ParseDetails(line),
                _ => throw new FormatException("Format input serial/IMEI tidak valid.")
            }).ToArray();
    }

    // serial;IMEI1;IMEI2;engine number;condition code;note. Tab-separated input also works.
    private static ReceivedSerialUnit ParseDetails(string line)
    {
        var cells = line.Split(line.Contains('\t') ? '\t' : ';');
        if (cells.Length > 6) throw new FormatException("Maksimal enam kolom per unit.");
        string? Cell(int index)
        {
            return index < cells.Length && !string.IsNullOrWhiteSpace(cells[index]) ? cells[index].Trim() : null;
        }
        return new ReceivedSerialUnit(Cell(0), Cell(1), Cell(2), Cell(3), Cell(4), Cell(5));
    }
}
