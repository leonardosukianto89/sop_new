using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using SOPAPPLICATION.Communication;
using SOPDB.Communication;
using SOPDB.Persistence;
using SOPDB.Services;

namespace SOP.Pages.DemoMail;

[Authorize]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class DetailsModel(ApplicationDbContext db, LocalDemoEmailDelivery inbox, IEmailDelivery active, AuditService audit) : PageModel
{
    public DemoEmailPreview Item { get; private set; } = null!;
    public string? ActionPath { get; private set; }
    public async Task<IActionResult> OnGetAsync(Guid id, CancellationToken token)
    {
        if (!await InboxAccess.AllowsAsync(db, User, token)) return Forbid();
        if (active.Channel != "local-demo") return NotFound();
        var item = await inbox.PreviewAsync(id, token);
        if (item is null) return NotFound();
        Response.Headers["Referrer-Policy"] = "no-referrer";
        Response.Headers["X-Robots-Tag"] = "noindex, nofollow";
        Item = item;
        if (item.TextBody is not null)
        {
            foreach (Match match in Regex.Matches(item.TextBody, @"https?://[^\s<>""']+"))
                if (Uri.TryCreate(match.Value, UriKind.Absolute, out var uri) && uri.AbsolutePath is "/Account/Register" or "/Account/ResetPassword")
                { ActionPath = uri.PathAndQuery; break; }
        }
        await audit.WriteAsync(User, "DEMO_EMAIL_PREVIEW", "SETTING", id.ToString(), "Viewed a protected local demo email capture.", cancellationToken: token);
        return Page();
    }
}
