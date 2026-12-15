using Microsoft.Extensions.Localization;

namespace SOP.Localization;

/// <summary>Uses the same canonical, case-insensitive lookup for dynamic Razor metadata.</summary>
public sealed class UiStringLocalizer : IStringLocalizer<SharedResource>
{
    public LocalizedString this[string name] => Lookup(name, []);
    public LocalizedString this[string name, params object[] arguments] => Lookup(name, arguments);
    private static LocalizedString Lookup(string name, object[] arguments)
    {
        var found = UiText.TryGet(name, out _);
        return new(name, UiText.Get(name, arguments), !found);
    }
    public IEnumerable<LocalizedString> GetAllStrings(bool includeParentCultures)
        => UiText.AllStrings(includeParentCultures).Select(pair => new LocalizedString(pair.Key, pair.Value));
}
