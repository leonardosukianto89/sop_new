using System.Security.Cryptography;
using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using SOPMODEL.Entities.Finance;

namespace SOPDB.Finance;

public static class JournalScheduleSnapshot
{
    private static readonly JsonSerializerOptions CanonicalOptions = new() { Converters = { new DecimalConverter() } };
    internal static object Definition(JournalSchedule s, IEnumerable<JournalScheduleLine> lines) => new
    {
        s.FamilyId, s.Code, s.Name, s.RevisionNo, s.BranchId, s.CurrencyId, s.Kind, s.Frequency,
        s.StartDate, s.EndDate, s.ReversalOffsetDays, s.Description,
        Lines = lines.Where(x => !x.IsDeleted).OrderBy(x => x.LineNumber).Select(x => new
        { x.LineNumber, x.FinanceAccountId, x.DepartmentId, x.DebitAmount, x.CreditAmount, x.ExchangeRateSnapshot, x.Description }).ToArray()
    };
    public static string Serialize(JournalSchedule s, IEnumerable<JournalScheduleLine> lines) => Serialize(Definition(s, lines));
    public static string Serialize(object value) => JsonSerializer.Serialize(value, CanonicalOptions);
    public static string Hash(JournalSchedule s, IEnumerable<JournalScheduleLine> lines) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(Serialize(s, lines))));

    private sealed class DecimalConverter : JsonConverter<decimal>
    {
        public override decimal Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) => reader.GetDecimal();
        // PostgreSQL/MySQL restore fixed numeric scales. Hash the numeric value,
        // preserving JSON numbers and all significant digits across those scales.
        public override void Write(Utf8JsonWriter writer, decimal value, JsonSerializerOptions options) =>
            writer.WriteRawValue(value.ToString("G29", CultureInfo.InvariantCulture));
    }
}
