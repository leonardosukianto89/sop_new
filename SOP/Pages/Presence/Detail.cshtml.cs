using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using SOPDB.Presence;

namespace SOP.Pages.Presence;

[Authorize]
public sealed class DetailModel(PresenceService presence) : PageModel
{
    public PresenceContext Workspace { get; private set; } = null!;
    public PresenceRow Record { get; private set; } = null!;

    public async Task<IActionResult> OnGetAsync(Guid id, Guid company, CancellationToken token)
    {
        var workspace = await presence.ContextAsync(User, token, company);
        if (workspace is null) return NotFound();
        var row = await presence.ReadDetailAsync(User, workspace, id, token);
        if (row is null) return NotFound();

        Workspace = workspace;
        Record = row;
        Response.Headers.CacheControl = "private, no-store";
        return Page();
    }

    public async Task<IActionResult> OnGetPhotoAsync(Guid id, Guid company, Guid photoId, CancellationToken token)
    {
        var workspace = await presence.ContextAsync(User, token, company);
        if (workspace is null) return NotFound();
        var row = await presence.ReadDetailAsync(User, workspace, id, token);
        if (row is null || (row.In?.PhotoId != photoId && row.Out?.PhotoId != photoId)) return NotFound();

        var photo = await presence.OpenFileAsync(User, company, photoId, token);
        if (photo is null) return NotFound();
        Response.Headers.CacheControl = "private, no-store";
        Response.Headers.XContentTypeOptions = "nosniff";
        return File(photo.Content, "image/jpeg");
    }
}
