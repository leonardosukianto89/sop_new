using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPMODEL.Entities;

namespace SOP.Tests;

public sealed class AuthSessionTests
{
    [Fact]
    public async Task Cookie_sign_in_creates_server_side_revocable_session()
    {
        await using var db = CreateDatabase();
        var user = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            UserName = "session.user",
            Email = "session.user@example.test",
            EmailCanonical = "session.user@example.test",
            FullName = "Session User",
            Status = UserStatuses.Active,
            SecurityStamp = Guid.NewGuid().ToString()
        };
        db.Users.Add(user);
        await db.SaveChangesAsync();
        var principal = new ClaimsPrincipal(new ClaimsIdentity(
        [
            new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new Claim(ClaimTypes.Name, user.UserName)
        ], IdentityConstants.ApplicationScheme));
        var httpContext = new DefaultHttpContext();
        httpContext.Connection.RemoteIpAddress =
            System.Net.IPAddress.Parse("127.0.0.1");
        httpContext.Request.Headers.UserAgent = "SOP.Tests";
        var scheme = new AuthenticationScheme(
            IdentityConstants.ApplicationScheme,
            IdentityConstants.ApplicationScheme,
            typeof(CookieAuthenticationHandler));
        var context = new CookieSigningInContext(
            httpContext,
            scheme,
            new CookieAuthenticationOptions(),
            principal,
            new AuthenticationProperties(),
            new CookieOptions());

        await new ErpCookieAuthenticationEvents(db).SigningIn(context);

        var session = await db.AuthSessions.SingleAsync();
        Assert.Equal(user.Id, session.UserId);
        Assert.Equal(user.SecurityStamp, session.SecurityStampSnapshot);
        Assert.Equal(
            session.Id.ToString(),
            principal.FindFirstValue(
                ErpCookieAuthenticationEvents.SessionIdClaim));
        Assert.Null(session.RevokedAt);
    }

    private static ApplicationDbContext CreateDatabase()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;
        return new ApplicationDbContext(options);
    }
}
