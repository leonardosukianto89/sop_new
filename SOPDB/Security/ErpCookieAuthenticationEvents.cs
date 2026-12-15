using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using SOPDB.Persistence;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Identity;

namespace SOPDB.Security;

public sealed class ErpCookieAuthenticationEvents(
    ApplicationDbContext db) : CookieAuthenticationEvents
{
    public const string SessionIdClaim = "erp_session_id";

    public override async Task SigningIn(CookieSigningInContext context)
    {
        if (context.Principal?.Identity is not ClaimsIdentity identity ||
            !Guid.TryParse(
                context.Principal.FindFirstValue(ClaimTypes.NameIdentifier),
                out var userId))
        {
            throw new InvalidOperationException(
                "Principal login tidak memiliki user identifier yang valid.");
        }

        var user = await db.Users.SingleOrDefaultAsync(
            x => x.Id == userId,
            context.HttpContext.RequestAborted);
        if (user is null ||
            user.IsDeleted ||
            user.Status != UserStatuses.Active)
        {
            throw new InvalidOperationException(
                "User tidak aktif sehingga sesi tidak dapat dibuat.");
        }

        var sessionId = Guid.NewGuid();
        identity.AddClaim(new Claim(SessionIdClaim, sessionId.ToString()));
        var now = DateTime.UtcNow;
        var configuredLimit = await db.SystemSettings
            .Where(x => x.SettingKey == "session.limit_per_user")
            .Select(x => x.Value)
            .SingleOrDefaultAsync(context.HttpContext.RequestAborted);
        if (int.TryParse(configuredLimit, out var limit) && limit > 0)
        {
            var activeSessions = await db.AuthSessions
                .Where(x =>
                    x.UserId == userId &&
                    x.RevokedAt == null &&
                    x.ExpiresAt > now)
                .OrderByDescending(x => x.LastSeenAt)
                .ToListAsync(context.HttpContext.RequestAborted);
            foreach (var stale in activeSessions.Skip(Math.Max(0, limit - 1)))
            {
                stale.RevokedAt = now;
                stale.RevokedReason = "SESSION_LIMIT";
            }
        }

        db.AuthSessions.Add(new AuthSession
        {
            Id = sessionId,
            UserId = userId,
            SecurityStampSnapshot = user.SecurityStamp ?? string.Empty,
            IpAddress = Limit(
                context.HttpContext.Connection.RemoteIpAddress?.ToString(), 64),
            UserAgent = Limit(
                context.HttpContext.Request.Headers.UserAgent.ToString(), 500),
            CreatedAt = now,
            LastSeenAt = now,
            ExpiresAt = context.Properties.ExpiresUtc?.UtcDateTime
                ?? now.AddHours(context.Properties.IsPersistent ? 168 : 8)
        });
        await db.SaveChangesAsync(context.HttpContext.RequestAborted);
    }

    public override async Task ValidatePrincipal(
        CookieValidatePrincipalContext context)
    {
        if (!Guid.TryParse(
                context.Principal?.FindFirstValue(SessionIdClaim),
                out var sessionId))
        {
            await RejectAsync(context);
            return;
        }

        var now = DateTime.UtcNow;
        var session = await db.AuthSessions.SingleOrDefaultAsync(
            x => x.Id == sessionId,
            context.HttpContext.RequestAborted);
        if (session is null ||
            session.RevokedAt is not null ||
            session.ExpiresAt <= now)
        {
            await RejectAsync(context);
            return;
        }

        var user = await db.Users.AsNoTracking()
            .Where(x => x.Id == session.UserId)
            .Select(x => new
            {
                x.IsDeleted,
                x.Status,
                x.SecurityStamp
            })
            .SingleOrDefaultAsync(context.HttpContext.RequestAborted);
        if (user is null ||
            user.IsDeleted ||
            user.Status != UserStatuses.Active ||
            !string.Equals(
                user.SecurityStamp ?? string.Empty,
                session.SecurityStampSnapshot,
                StringComparison.Ordinal))
        {
            session.RevokedAt = now;
            session.RevokedReason = "SECURITY_CONTEXT_CHANGED";
            await db.SaveChangesAsync(context.HttpContext.RequestAborted);
            await RejectAsync(context);
            return;
        }

        if (now - session.LastSeenAt >= TimeSpan.FromMinutes(5))
        {
            session.LastSeenAt = now;
            await db.SaveChangesAsync(context.HttpContext.RequestAborted);
        }
    }

    public override async Task SigningOut(CookieSigningOutContext context)
    {
        if (!Guid.TryParse(
                context.HttpContext.User.FindFirstValue(SessionIdClaim),
                out var sessionId))
        {
            return;
        }

        var session = await db.AuthSessions.SingleOrDefaultAsync(
            x => x.Id == sessionId,
            context.HttpContext.RequestAborted);
        if (session is null || session.RevokedAt is not null)
        {
            return;
        }

        session.RevokedAt = DateTime.UtcNow;
        session.RevokedReason = "LOGOUT";
        await db.SaveChangesAsync(context.HttpContext.RequestAborted);
    }

    private static async Task RejectAsync(
        CookieValidatePrincipalContext context)
    {
        context.RejectPrincipal();
        await context.HttpContext.SignOutAsync(
            IdentityConstants.ApplicationScheme);
    }

    private static string? Limit(string? value, int maximumLength)
    {
        var normalized = value?.Trim();
        if (string.IsNullOrEmpty(normalized))
        {
            return null;
        }
        return normalized.Length <= maximumLength
            ? normalized
            : normalized[..maximumLength];
    }
}
