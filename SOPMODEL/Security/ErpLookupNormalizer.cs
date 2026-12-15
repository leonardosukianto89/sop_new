using Microsoft.AspNetCore.Identity;

namespace SOPMODEL.Security;

public sealed class ErpLookupNormalizer : ILookupNormalizer
{
    public string? NormalizeName(string? name) => name?.Trim().ToUpperInvariant();

    public string? NormalizeEmail(string? email) => EmailCanonicalizer.Canonicalize(email).ToUpperInvariant();
}
