using System.Globalization;
using System.Resources;
using System.Text.RegularExpressions;

namespace SOP.Localization;

/// <summary>Plain-text lookup for shared UI components and command messages.</summary>
public static class UiText
{
    private static readonly ResourceManager Resources = new(
        "SOP.Resources.Localization.SharedResource", typeof(SharedResource).Assembly);

    public static string Get(string key, params object?[] arguments)
    {
        var value = TryGet(key, out var translated) ? translated : key;
        return arguments.Length == 0 ? value : string.Format(CultureInfo.CurrentCulture, value, arguments);
    }

    internal static bool TryGet(string key, out string value)
    {
        // The catalog has id/en satellite resources and intentionally no neutral
        // manifest. Unknown keys must remain readable rather than throw.
        for (var culture = CultureInfo.CurrentUICulture; culture.Name.Length > 0; culture = culture.Parent)
        {
            var found = Resources.GetResourceSet(culture, true, false)?.GetString(key, ignoreCase: true);
            if (found is null) continue;
            value = found;
            return true;
        }
        value = key;
        return false;
    }

    internal static IEnumerable<KeyValuePair<string, string>> AllStrings(bool includeParents)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (var culture = CultureInfo.CurrentUICulture; culture.Name.Length > 0; culture = culture.Parent)
        {
            var set = Resources.GetResourceSet(culture, true, false);
            if (set is not null)
                foreach (System.Collections.DictionaryEntry entry in set)
                    if (seen.Add((string)entry.Key)) yield return new((string)entry.Key, (string)entry.Value!);
            if (!includeParents) yield break;
        }
    }

    public static string Message(string message) => LocalizeMessage(message, 0);

    public static string Field(string name)
    {
        if (name.StartsWith("Input.", StringComparison.Ordinal)) name = name[(name.LastIndexOf('.') + 1)..];
        if (!Regex.IsMatch(name, "^[A-Za-z][A-Za-z0-9]*$", RegexOptions.CultureInvariant)) return Get(name);
        if (name.StartsWith("Edit", StringComparison.Ordinal) && name.Length > 4 && char.IsUpper(name[4])) name = name[4..];
        if (name.EndsWith("Id", StringComparison.Ordinal) && name.Length > 2) name = name[..^2];
        name = Regex.Replace(name, "([A-Z]+)([A-Z][a-z])", "$1 $2", RegexOptions.CultureInvariant);
        name = Regex.Replace(name, "([a-z0-9])([A-Z])", "$1 $2", RegexOptions.CultureInvariant);
        return Get(name);
    }

    private static string LocalizeMessage(string message, int depth)
    {
        if (TryGet(message, out var exact)) return exact;
        if (depth < 8 && UiMessageTemplates.TryTranslate(message, nested => LocalizeMessage(nested, depth + 1), out var translated)) return translated;
        // Services can return several independent validation errors in one response.
        if (message.Contains("; ", StringComparison.Ordinal))
            return string.Join("; ", message.Split("; ", StringSplitOptions.None).Select(Message));
        var required = Regex.Match(message, "^The (.+) field is required\\.$", RegexOptions.CultureInvariant);
        if (required.Success) return Get("The {0} field is required.", Field(required.Groups[1].Value));
        var range = Regex.Match(message, "^The field (.+) must be between (.+) and (.+)\\.$", RegexOptions.CultureInvariant);
        if (range.Success) return Get("The field {0} must be between {1} and {2}.", Field(range.Groups[1].Value), range.Groups[2].Value, range.Groups[3].Value);
        var boundedLength = Regex.Match(message, "^The field (.+) must be a string with a minimum length of ([0-9]+) and a maximum length of ([0-9]+)\\.$", RegexOptions.CultureInvariant);
        if (boundedLength.Success) return Get("The field {0} must be a string with a minimum length of {2} and a maximum length of {1}.", Field(boundedLength.Groups[1].Value), boundedLength.Groups[3].Value, boundedLength.Groups[2].Value);
        var length = Regex.Match(message, "^The field (.+) must be a string with a maximum length of ([0-9]+)\\.$", RegexOptions.CultureInvariant);
        if (length.Success) return Get("The field {0} must be a string with a maximum length of {1}.", Field(length.Groups[1].Value), length.Groups[2].Value);
        var arrayLength = Regex.Match(message, "^The field (.+) must be a string or array type with a (maximum|minimum) length of '([0-9]+)'\\.$", RegexOptions.CultureInvariant);
        if (arrayLength.Success) return Get(arrayLength.Groups[2].Value == "maximum" ? "The field {0} must be a string or array type with a maximum length of '{1}'." : "The field {0} must be a string or array type with a minimum length of '{1}'.", Field(arrayLength.Groups[1].Value), arrayLength.Groups[3].Value);
        var pattern = Regex.Match(message, "^The field (.+) must match the regular expression '(.+)'\\.$", RegexOptions.CultureInvariant);
        if (pattern.Success) return Get("The field {0} must match the regular expression '{1}'.", Field(pattern.Groups[1].Value), pattern.Groups[2].Value);
        var email = Regex.Match(message, "^The (.+) field is not a valid e-mail address\\.$", RegexOptions.CultureInvariant);
        if (email.Success) return Get("The {0} field is not a valid e-mail address.", Field(email.Groups[1].Value));
        var invalid = Regex.Match(message, "^The value '(.*)' is invalid\\.$", RegexOptions.CultureInvariant);
        if (invalid.Success) return Get("The value '{0}' is invalid.", invalid.Groups[1].Value);
        var invalidField = Regex.Match(message, "^The value '(.*)' is not valid for (.+)\\.$", RegexOptions.CultureInvariant);
        if (invalidField.Success) return Get("The value '{0}' is not valid for {1}.", invalidField.Groups[1].Value, Field(invalidField.Groups[2].Value));
        return message;
    }

    public static string Messages(IEnumerable<string> messages)
        => string.Join("; ", messages.Select(Message));
}
