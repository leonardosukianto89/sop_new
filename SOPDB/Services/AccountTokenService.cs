using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using SOPDB.Persistence;
using SOPMODEL.Entities;

namespace SOPDB.Services;

public sealed class AccountTokenService(ApplicationDbContext db)
{
    public async Task<string> CreateAsync(Guid userId, string purpose, TimeSpan lifetime)
    {
        var activeTokens = await db.PasswordResetTokens
            .Where(x => x.UserId == userId && x.Purpose == purpose && x.UsedAt == null)
            .ToListAsync();
        foreach (var activeToken in activeTokens)
        {
            activeToken.UsedAt = DateTime.UtcNow;
        }

        var rawBytes = RandomNumberGenerator.GetBytes(32);
        var rawToken = WebEncoders.Base64UrlEncode(rawBytes);
        db.PasswordResetTokens.Add(new PasswordResetToken
        {
            UserId = userId,
            Purpose = purpose,
            TokenHash = Hash(rawToken),
            ExpiresAt = DateTime.UtcNow.Add(lifetime)
        });
        await db.SaveChangesAsync();
        return rawToken;
    }

    public Task<PasswordResetToken?> ValidateAsync(Guid userId, string rawToken, string purpose)
    {
        var hash = Hash(rawToken);
        return db.PasswordResetTokens.SingleOrDefaultAsync(x =>
            x.UserId == userId &&
            x.TokenHash == hash &&
            x.Purpose == purpose &&
            x.UsedAt == null &&
            x.ExpiresAt > DateTime.UtcNow);
    }

    public async Task MarkUsedAsync(PasswordResetToken token)
    {
        token.UsedAt = DateTime.UtcNow;
        await db.SaveChangesAsync();
    }

    private static string Hash(string rawToken)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(rawToken));
        return Convert.ToHexString(bytes);
    }
}
