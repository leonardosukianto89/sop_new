namespace SOPMODEL.Security;

public static class EmailCanonicalizer
{
    public static string Canonicalize(string? email)
    {
        if (string.IsNullOrWhiteSpace(email))
        {
            return string.Empty;
        }

        var trimmed = email.Trim();
        var atIndex = trimmed.LastIndexOf('@');
        if (atIndex <= 0 || atIndex == trimmed.Length - 1)
        {
            return trimmed.ToLowerInvariant();
        }

        var local = trimmed[..atIndex];
        var domain = trimmed[(atIndex + 1)..].ToLowerInvariant();
        if (domain is "gmail.com" or "googlemail.com")
        {
            var plusIndex = local.IndexOf('+');
            if (plusIndex >= 0)
            {
                local = local[..plusIndex];
            }

            local = local.Replace(".", string.Empty, StringComparison.Ordinal).ToLowerInvariant();
            domain = "gmail.com";
        }

        return $"{local.ToLowerInvariant()}@{domain}";
    }
}
