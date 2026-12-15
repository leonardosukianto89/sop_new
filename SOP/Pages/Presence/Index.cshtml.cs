using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using SOPDB.Presence;
using SOPMODEL.Entities.Presence;

namespace SOP.Pages.Presence;

[Authorize]
public sealed class IndexModel(PresenceService presence) : PageModel
{
    [BindProperty(SupportsGet = true)] public Guid? Company { get; set; }
    [BindProperty(SupportsGet = true)] public DateOnly? From { get; set; }
    [BindProperty(SupportsGet = true)] public DateOnly? To { get; set; }
    [BindProperty(SupportsGet = true)] public Guid? Branch { get; set; }
    [BindProperty(SupportsGet = true)] public string? Status { get; set; }
    [BindProperty(SupportsGet = true)] public int PageNumber { get; set; } = 1;
    [BindProperty(SupportsGet = true)] public int RequestPage { get; set; } = 1;
    public PresenceContext? Workspace { get; private set; }
    public PresencePage? Results { get; private set; }

    public async Task OnGetAsync(CancellationToken token)
    {
        Workspace = await presence.ContextAsync(User, token, Company);
        PageNumber = Math.Clamp(PageNumber, 1, int.MaxValue / PresenceService.PageSize);
        RequestPage = Math.Clamp(RequestPage, 1, int.MaxValue / PresenceService.PageSize);
        if (Workspace is not null)
            Results = await presence.ReadAsync(User, Workspace, From, To, Branch, Status, PageNumber, RequestPage, token);
    }

    public async Task<IActionResult> OnPostRequestAsync(Guid companyId, DateOnly date, CorrectionKind kind,
        TimeOnly? checkIn, TimeOnly? checkOut, string? reason, IFormFile? attachment, CancellationToken token)
    {
        if (!ModelState.IsValid)
        {
            TempData["Error"] = "Periksa tanggal, jenis, dan jam perbaikan.";
            return RedirectToPage(new { Company = companyId });
        }

        await using var stream = attachment?.Length > 0 ? attachment.OpenReadStream() : null;
        var result = await presence.RequestCorrectionAsync(User, companyId, date, kind, checkIn, checkOut, reason,
            stream is null ? null : new(stream, attachment!.FileName, attachment.ContentType), token);
        return Result(result, "Pengajuan perbaikan dikirim.", companyId);
    }

    public async Task<IActionResult> OnPostDecideAsync(Guid companyId, Guid id, bool approve, string? reason, CancellationToken token)
    {
        if (!ModelState.IsValid) return BadRequest();
        return Result(await presence.DecideAsync(User, companyId, id, approve, reason, token), "Keputusan disimpan.", companyId);
    }

    public async Task<IActionResult> OnGetFileAsync(Guid id, CancellationToken token)
    {
        var download = await presence.OpenFileAsync(User, Company, id, token);
        if (download is null) return NotFound();
        Response.Headers.CacheControl = "private, no-store";
        return File(download.Content, download.ContentType, download.FileName);
    }

    private IActionResult Result(PresenceResult result, string message, Guid companyId)
    {
        TempData[result.Succeeded ? "Success" : "Error"] = result.Error ?? message;
        return RedirectToPage(pageName: null, pageHandler: null, routeValues: new { Company = companyId }, fragment: "perbaikan");
    }
}
