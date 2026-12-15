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
public sealed class IndexModel(ApplicationDbContext db, LocalDemoEmailDelivery inbox, IEmailDelivery active, AuditService audit) : PageModel
{
    public IReadOnlyList<DemoEmailSummary> Messages { get; private set; } = [];
    public bool Ready { get; private set; }
    public async Task<IActionResult> OnGetAsync(CancellationToken token)
    {
        if (!await InboxAccess.AllowsAsync(db, User, token)) return Forbid();
        if (active.Channel != "local-demo") return NotFound();
        Response.Headers["Referrer-Policy"] = "no-referrer";
        Ready = await inbox.CheckHealthAsync(token);
        Messages = await inbox.ListAsync(token);
        return Page();
    }
    public async Task<IActionResult> OnPostCleanupAsync(CancellationToken token)
    {
        if (!await InboxAccess.AllowsAsync(db, User, token)) return Forbid();
        if (active.Channel != "local-demo") return NotFound();
        var count = await inbox.RemoveExpiredAsync(token);
        await audit.WriteAsync(User, "DEMO_EMAIL_CLEANUP", "SETTING", null, $"Removed {count} expired local demo email captures.", cancellationToken: token);
        TempData["Success"] = $"{count} expired demo messages removed.";
        return RedirectToPage();
    }
}
