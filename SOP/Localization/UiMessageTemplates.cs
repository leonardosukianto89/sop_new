using System.Collections;
using System.Globalization;
using System.Resources;
using System.Text;
using System.Text.RegularExpressions;

namespace SOP.Localization;

/// <summary>Matches translated command messages while keeping their values intact.</summary>
internal static class UiMessageTemplates
{
    // This parser reads only embedded resource keys. A startup timeout would be
    // cached by Lazy and disable message translation for the process lifetime.
    private static readonly Regex Placeholder = new(@"(?<!\{)\{([0-9]+)(?:,-?[0-9]+)?(?::[^{}]*)?\}(?!\})",
        RegexOptions.CultureInvariant, Regex.InfiniteMatchTimeout);
    private static readonly Lazy<Template[]> Templates = new(Load);
    private static readonly HashSet<string> NonCommandFormats = new(StringComparer.Ordinal)
    {
        "The {0} field is required.", "The field {0} must be between {1} and {2}.",
        "The field {0} must be a string with a maximum length of {1}.",
        "The field {0} must be a string with a minimum length of {2} and a maximum length of {1}.",
        "The {0} field is not a valid e-mail address.", "The value '{0}' is invalid.",
        "The field {0} must match the regular expression '{1}'.",
        "The field {0} must be a string or array type with a maximum length of '{1}'.",
        "The field {0} must be a string or array type with a minimum length of '{1}'.",
        "The value '{0}' is not valid for {1}.",
        // This is a relation-list caption. Its open-ended alias must not consume
        // a group of independent command errors beginning with "Belum ada".
        "No {0} yet"
    };
    private static readonly Dictionary<string, int[]> NestedArguments = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Invalid condition: {0}"] = [0], ["Invalid match condition: {0}"] = [0],
        ["Invalid context JSON: {0}"] = [0], ["Component {0}: invalid condition: {1}"] = [1],
        ["Closing checklist is not clear: {0}"] = [0], ["Failed: {0}"] = [0]
    };

    public static bool TryTranslate(string message, Func<string, string> translateNested, out string translated)
    {
        translated = message;
        if (message.Length > 8000) return false;
        foreach (var template in Templates.Value)
        {
            if (template.HasLeadingArgument && (message.StartsWith("The ", StringComparison.Ordinal) || message.Contains("; ", StringComparison.Ordinal))) continue;
            var match = template.Pattern.Match(message);
            if (!match.Success) continue;
            var arguments = new object?[template.ArgumentCount];
            var consistent = true;
            for (var occurrence = 0; occurrence < template.Indices.Length; occurrence++)
            {
                var index = template.Indices[occurrence];
                var value = match.Groups["a" + occurrence].Value;
                if (arguments[index] is string previous && previous != value) { consistent = false; break; }
                arguments[index] = value;
            }
            if (!consistent) continue;
            foreach (var index in template.NestedIndices)
                if (arguments[index] is string nested) arguments[index] = translateNested(nested);
            translated = UiText.Get(template.Key, arguments);
            return true;
        }
        return false;
    }

    private static Template[] Load()
    {
        var resources = new ResourceManager("SOP.Resources.Localization.SharedResource", typeof(SharedResource).Assembly)
            .GetResourceSet(CultureInfo.GetCultureInfo("en"), true, false);
        if (resources is null) return [];
        var templates = new List<Template>();
        foreach (DictionaryEntry entry in resources)
        {
            var key = (string)entry.Key;
            var placeholders = Placeholder.Matches(key);
            // Framework validation has field-name rules handled by UiText.Message.
            if (placeholders.Count == 0 || entry.Value is string value && NonCommandFormats.Contains(value)) continue;
            var literalLength = key.Length - placeholders.Sum(match => match.Length);
            if (literalLength < 5) continue;
            var indices = placeholders.Select(match => int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture)).ToArray();
            var count = indices.Max() + 1;
            if (count > 16) continue;
            try { _ = string.Format(CultureInfo.InvariantCulture, key, Enumerable.Repeat<object?>("", count).ToArray()); }
            catch (FormatException) { continue; }
            var pattern = new StringBuilder(@"\A");
            var start = 0;
            for (var occurrence = 0; occurrence < placeholders.Count; occurrence++)
            {
                var placeholder = placeholders[occurrence];
                pattern.Append(Regex.Escape(RenderLiteral(key[start..placeholder.Index])));
                pattern.Append("(?<a").Append(occurrence).Append(">.*?)");
                start = placeholder.Index + placeholder.Length;
            }
            pattern.Append(Regex.Escape(RenderLiteral(key[start..]))).Append(@"\z");
            templates.Add(new(key, new Regex(pattern.ToString(), RegexOptions.CultureInvariant | RegexOptions.IgnoreCase |
                RegexOptions.Singleline | RegexOptions.NonBacktracking, TimeSpan.FromMilliseconds(100)), indices, count, literalLength,
                placeholders[0].Index == 0, NestedArguments.GetValueOrDefault(entry.Value as string ?? "", [])));
        }
        return templates.OrderByDescending(template => template.NestedIndices.Length > 0)
            .ThenByDescending(template => template.LiteralLength).ThenBy(template => template.Key, StringComparer.Ordinal).ToArray();
    }

    private static string RenderLiteral(string value) => value.Replace("{{", "{", StringComparison.Ordinal).Replace("}}", "}", StringComparison.Ordinal);
    private sealed record Template(string Key, Regex Pattern, int[] Indices, int ArgumentCount, int LiteralLength, bool HasLeadingArgument, int[] NestedIndices);
}
