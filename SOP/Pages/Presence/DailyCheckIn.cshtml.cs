using System.Globalization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using SOPDB.Presence;
using SOPMODEL.Entities.Presence;

namespace SOP.Pages.Presence;

[Authorize]
public sealed class DailyCheckInModel(PresenceService presence) : PageModel
{
    public PresenceContext? Workspace { get; private set; }
    public DailyPresence? Today { get; private set; }

    public async Task OnGetAsync(CancellationToken token)
    {
        Workspace = await presence.ContextAsync(User, token);
        if (Workspace is not null) Today = await presence.TodayAsync(Workspace, token);
    }

    public Task<IActionResult> OnPostCheckInAsync(Guid companyId, DateOnly date, string? latitude,
        string? longitude, string? accuracy, IFormFile? photo, CancellationToken token) =>
        CaptureAsync(companyId, date, true, latitude, longitude, accuracy, photo, token);

    public Task<IActionResult> OnPostCheckOutAsync(Guid companyId, DateOnly date, string? latitude,
        string? longitude, string? accuracy, IFormFile? photo, CancellationToken token) =>
        CaptureAsync(companyId, date, false, latitude, longitude, accuracy, photo, token);

    private async Task<IActionResult> CaptureAsync(Guid companyId, DateOnly date, bool checkIn,
        string? latitude, string? longitude, string? accuracy, IFormFile? photo, CancellationToken token)
    {
        if (!ModelState.IsValid || !Parse(latitude, out var lat) || !Parse(longitude, out var lon) ||
            !Parse(accuracy, out var measuredAccuracy))
            return BadRequest(new { error = "Lokasi GPS wajib diperoleh sebelum melanjutkan." });
        if (photo is null || photo.Length is <= 0 or > 5 * 1024 * 1024)
            return BadRequest(new { error = "Ambil foto kamera dengan ukuran maksimal 5 MB." });
        await using var stream = photo?.OpenReadStream();
        var result = await presence.CaptureAsync(User, companyId, date, checkIn, new(lat, lon, measuredAccuracy),
            stream is null ? null : new(stream, checkIn ? "check-in.jpg" : "check-out.jpg", photo!.ContentType), token);
        if (!result.Succeeded) return BadRequest(new { error = result.Error });
        return new JsonResult(new { redirectUrl = Url.Page("/Presence/Detail", new { id = result.PresenceId, company = companyId }) });
    }

    private static bool Parse(string? value, out double parsed) =>
        double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out parsed);
}
