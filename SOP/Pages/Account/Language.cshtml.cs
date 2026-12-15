using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Localization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace SOP.Pages.Account;

[AllowAnonymous]
public sealed class LanguageModel(SOPDB.Persistence.ApplicationDbContext db, SOPDB.Services.AuditService audit) : PageModel
{
    public async Task<IActionResult> OnPostAsync(string language, string? returnUrl)
    {
        if (language is not "id" and not "en") return BadRequest();
        if (User.Identity?.IsAuthenticated == true)
        {
            if (!Guid.TryParse(User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value, out var actor)) return Forbid();
            await using var tx = db.Database.IsRelational() ? await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, HttpContext.RequestAborted) : null;
            var user = await db.Users.SingleOrDefaultAsync(x => x.Id == actor && !x.IsDeleted && x.Status == "Active", HttpContext.RequestAborted);
            if (user is null) return Forbid();
            if (user.PreferredLanguage != language)
            {
                user.PreferredLanguage = language;user.UpdatedAt = DateTime.UtcNow;user.Version++;
                await audit.WriteAsync(User, "CHANGE_LANGUAGE", "AUTH", actor.ToString(), "Changed personal interface language.", after: new { Language = language }, cancellationToken: HttpContext.RequestAborted);
            }
            if (tx is not null) await tx.CommitAsync(HttpContext.RequestAborted);
        }
        // Keep decimal/date form binding stable while switching interface language.
        Response.Cookies.Append(CookieRequestCultureProvider.DefaultCookieName,
            CookieRequestCultureProvider.MakeCookieValue(new RequestCulture("en-US", language)),
            new CookieOptions { Expires = DateTimeOffset.UtcNow.AddYears(1), HttpOnly = true, IsEssential = true, Secure = Request.IsHttps, SameSite = SameSiteMode.Lax });
        return LocalRedirect(Url.IsLocalUrl(returnUrl) ? returnUrl! : "/");
    }
    public IActionResult OnGet() => LocalRedirect("/");
}
