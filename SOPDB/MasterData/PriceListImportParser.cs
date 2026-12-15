using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Xml.Linq;

namespace SOPDB.MasterData;

internal sealed record PriceListTabularRow(
    int RowNumber,
    IReadOnlyDictionary<string, string> Values);

internal sealed record PriceListTabularData(
    IReadOnlyList<string> Headers,
    IReadOnlyList<PriceListTabularRow> Rows);

internal static class PriceListImportParser
{
    private const int MaximumRows = 10_000;
    private const int MaximumColumns = 32;
    private const int MaximumBytes = 10 * 1024 * 1024;
    private const long MaximumExpandedBytes = 50L * 1024 * 1024;

    public static async Task<(PriceListTabularData? Data, byte[] Bytes, string? Error)>
        ReadAsync(
            string fileName,
            Stream content,
            CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(fileName))
        {
            return (null, [], "Nama file import wajib tersedia.");
        }

        await using var buffer = new MemoryStream();
        await content.CopyToAsync(buffer, cancellationToken);
        if (buffer.Length == 0)
        {
            return (null, [], "File import kosong.");
        }
        if (buffer.Length > MaximumBytes)
        {
            return (null, [], "Ukuran file import maksimal 10 MB.");
        }

        var bytes = buffer.ToArray();
        try
        {
            var extension = Path.GetExtension(fileName).ToLowerInvariant();
            var rows = extension switch
            {
                ".csv" => ReadCsv(bytes),
                ".xlsx" => ReadXlsx(bytes),
                _ => throw new InvalidDataException(
                    "Format file wajib CSV atau XLSX.")
            };
            return (BuildData(rows), bytes, null);
        }
        catch (InvalidDataException exception)
        {
            return (null, bytes, exception.Message);
        }
        catch (Exception exception) when (
            exception is IOException or
                InvalidOperationException or
                FormatException or
                DecoderFallbackException)
        {
            return (
                null,
                bytes,
                $"File import tidak dapat dibaca: {exception.Message}");
        }
    }

    private static IReadOnlyList<IReadOnlyList<string>> ReadCsv(byte[] bytes)
    {
        var text = new UTF8Encoding(
                encoderShouldEmitUTF8Identifier: false,
                throwOnInvalidBytes: true)
            .GetString(bytes)
            .TrimStart('\uFEFF');
        if (string.IsNullOrWhiteSpace(text))
        {
            throw new InvalidDataException("File CSV tidak memiliki data.");
        }

        var delimiter = DetectDelimiter(text);
        var rows = new List<IReadOnlyList<string>>();
        var row = new List<string>();
        var field = new StringBuilder();
        var quoted = false;

        for (var index = 0; index < text.Length; index++)
        {
            var character = text[index];
            if (quoted)
            {
                if (character == '"' &&
                    index + 1 < text.Length &&
                    text[index + 1] == '"')
                {
                    field.Append('"');
                    index++;
                }
                else if (character == '"')
                {
                    quoted = false;
                }
                else
                {
                    field.Append(character);
                }
                continue;
            }

            if (character == '"')
            {
                quoted = true;
            }
            else if (character == delimiter)
            {
                row.Add(field.ToString().Trim());
                field.Clear();
            }
            else if (character is '\r' or '\n')
            {
                if (character == '\r' &&
                    index + 1 < text.Length &&
                    text[index + 1] == '\n')
                {
                    index++;
                }
                row.Add(field.ToString().Trim());
                field.Clear();
                if (row.Any(x => !string.IsNullOrWhiteSpace(x)))
                {
                    rows.Add(row.ToArray());
                }
                row = [];
            }
            else
            {
                field.Append(character);
            }
        }

        if (quoted)
        {
            throw new InvalidDataException(
                "CSV tidak valid: tanda kutip belum ditutup.");
        }
        row.Add(field.ToString().Trim());
        if (row.Any(x => !string.IsNullOrWhiteSpace(x)))
        {
            rows.Add(row.ToArray());
        }
        return rows;
    }

    private static char DetectDelimiter(string text)
    {
        var firstLine = text.Split(['\r', '\n'], 2)[0];
        var candidates = new[] { ',', ';', '\t' };
        return candidates
            .OrderByDescending(candidate =>
                CountOutsideQuotes(firstLine, candidate))
            .First();
    }

    private static int CountOutsideQuotes(string value, char candidate)
    {
        var quoted = false;
        var count = 0;
        foreach (var character in value)
        {
            if (character == '"') quoted = !quoted;
            else if (!quoted && character == candidate) count++;
        }
        return count;
    }

    private static IReadOnlyList<IReadOnlyList<string>> ReadXlsx(byte[] bytes)
    {
        using var archive = new ZipArchive(
            new MemoryStream(bytes),
            ZipArchiveMode.Read,
            leaveOpen: false);
        var expandedBytes = 0L;
        foreach (var entry in archive.Entries)
        {
            if (entry.Length > MaximumExpandedBytes ||
                expandedBytes > MaximumExpandedBytes - entry.Length)
            {
                throw new InvalidDataException(
                    "Isi XLSX setelah diekstrak melebihi batas 50 MB.");
            }
            expandedBytes += entry.Length;
        }
        var worksheet = archive.Entries
            .Where(x => x.FullName.StartsWith(
                    "xl/worksheets/sheet",
                    StringComparison.OrdinalIgnoreCase) &&
                x.FullName.EndsWith(".xml", StringComparison.OrdinalIgnoreCase))
            .OrderBy(x => x.FullName, StringComparer.OrdinalIgnoreCase)
            .FirstOrDefault() ??
            throw new InvalidDataException(
                "Workbook XLSX tidak memiliki worksheet.");

        var sharedStrings = ReadSharedStrings(archive);
        using var worksheetStream = worksheet.Open();
        var document = XDocument.Load(worksheetStream);
        var spreadsheet = (XNamespace)
            "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
        var rows = new List<IReadOnlyList<string>>();
        foreach (var rowElement in document
                     .Descendants(spreadsheet + "row"))
        {
            var values = new SortedDictionary<int, string>();
            foreach (var cell in rowElement.Elements(spreadsheet + "c"))
            {
                var reference = (string?)cell.Attribute("r") ?? string.Empty;
                var columnIndex = CellColumnIndex(reference);
                if (columnIndex < 0 || columnIndex >= MaximumColumns)
                {
                    continue;
                }
                var type = (string?)cell.Attribute("t");
                var raw = cell.Element(spreadsheet + "v")?.Value ??
                    string.Concat(
                        cell.Descendants(spreadsheet + "t")
                            .Select(x => x.Value));
                var value = type == "s" &&
                    int.TryParse(
                        raw,
                        NumberStyles.Integer,
                        CultureInfo.InvariantCulture,
                        out var sharedIndex) &&
                    sharedIndex >= 0 &&
                    sharedIndex < sharedStrings.Count
                        ? sharedStrings[sharedIndex]
                        : raw;
                values[columnIndex] = value.Trim();
            }

            if (values.Count == 0) continue;
            var lastIndex = values.Keys.Max();
            var row = Enumerable.Range(0, lastIndex + 1)
                .Select(index => values.GetValueOrDefault(index) ?? string.Empty)
                .ToArray();
            if (row.Any(x => !string.IsNullOrWhiteSpace(x)))
            {
                rows.Add(row);
                if (rows.Count > MaximumRows + 1)
                {
                    throw new InvalidDataException(
                        $"Jumlah data import maksimal {MaximumRows:N0} baris.");
                }
            }
        }
        return rows;
    }

    private static IReadOnlyList<string> ReadSharedStrings(
        ZipArchive archive)
    {
        var entry = archive.GetEntry("xl/sharedStrings.xml");
        if (entry is null) return [];
        using var stream = entry.Open();
        var document = XDocument.Load(stream);
        var spreadsheet = (XNamespace)
            "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
        return document.Descendants(spreadsheet + "si")
            .Select(item => string.Concat(
                item.Descendants(spreadsheet + "t")
                    .Select(text => text.Value)))
            .ToArray();
    }

    private static int CellColumnIndex(string reference)
    {
        var index = 0;
        var found = false;
        foreach (var character in reference)
        {
            if (!char.IsLetter(character)) break;
            found = true;
            index = checked(index * 26 +
                (char.ToUpperInvariant(character) - 'A' + 1));
        }
        return found ? index - 1 : -1;
    }

    private static PriceListTabularData BuildData(
        IReadOnlyList<IReadOnlyList<string>> rows)
    {
        if (rows.Count < 2)
        {
            throw new InvalidDataException(
                "File import wajib memiliki header dan minimal satu baris data.");
        }
        if (rows.Count - 1 > MaximumRows)
        {
            throw new InvalidDataException(
                $"Jumlah data import maksimal {MaximumRows:N0} baris.");
        }
        if (rows[0].Count > MaximumColumns)
        {
            throw new InvalidDataException(
                $"Jumlah kolom import maksimal {MaximumColumns}.");
        }

        var headers = rows[0]
            .Select(NormalizeHeader)
            .ToArray();
        if (headers.Any(string.IsNullOrWhiteSpace))
        {
            throw new InvalidDataException(
                "Semua kolom pada header import wajib memiliki nama.");
        }
        if (headers.Distinct(StringComparer.Ordinal).Count() != headers.Length)
        {
            throw new InvalidDataException(
                "Header import memiliki nama kolom duplikat.");
        }

        var dataRows = rows.Skip(1)
            .Select((row, index) => new PriceListTabularRow(
                index + 2,
                headers
                    .Select((header, column) => new
                    {
                        Header = header,
                        Value = column < row.Count
                            ? row[column].Trim()
                            : string.Empty
                    })
                    .ToDictionary(
                        x => x.Header,
                        x => x.Value,
                        StringComparer.Ordinal)))
            .ToArray();
        return new PriceListTabularData(headers, dataRows);
    }

    private static string NormalizeHeader(string value)
    {
        var characters = value.Trim().Where(char.IsLetterOrDigit)
            .Select(char.ToLowerInvariant);
        return string.Concat(characters);
    }
}
