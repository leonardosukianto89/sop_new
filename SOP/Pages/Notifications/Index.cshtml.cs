using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Workflow;
using SOPDB.Persistence;

namespace SOP.Pages.Notifications;

[Authorize]
public sealed class IndexModel(
    ApplicationDbContext db,
    INotificationService notificationService) : PageModel
{
    public IReadOnlyList<NotificationRow> Items { get; private set; } = [];
    public IReadOnlyList<PreferenceRow> Preferences { get; private set; } = [];

    private static readonly (string Code, string Label, bool Mandatory)[] Events =
    [
        ("TASK_ASSIGNED", "Task baru", false),
        ("TASK_MENTION", "Mention pada komentar", false),
        ("TASK_COMPLETED", "Perubahan status task", false),
        ("TASK_STATUS_CHANGED", "Task dimulai/dibatalkan", false),
        ("REMINDER", "Reminder due date", false),
        ("TRANSACTION_DUE", "Transaksi jatuh tempo", false),
        ("APPROVAL", "Approval dan keputusan", true),
        ("PAYMENT_FAILURE", "Kegagalan payment", true),
        ("SECURITY", "Keamanan akun", true),
        ("SYSTEM_ERROR", "Error sistem kritis", true)
    ];

    public async Task OnGetAsync()
    {
        var userId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        Items = await db.Notifications.AsNoTracking()
            .Where(x => x.RecipientUserId == userId && x.DismissedAt == null)
            .OrderBy(x => x.ReadAt != null)
            .ThenByDescending(x => x.CreatedAt)
            .Select(x => new NotificationRow(
                x.Id, x.EventCode, x.Title, x.Message, x.Severity,
                x.DeepLink, x.CreatedAt, x.ReadAt))
            .ToListAsync();
        var saved = await db.NotificationPreferences.AsNoTracking()
            .Where(x => x.UserId == userId)
            .ToDictionaryAsync(x => x.EventCode, StringComparer.OrdinalIgnoreCase);
        Preferences = Events.Select(x =>
        {
            saved.TryGetValue(x.Code, out var preference);
            return new PreferenceRow(
                x.Code,
                x.Label,
                x.Mandatory,
                x.Mandatory || preference?.InAppEnabled != false,
                preference?.EmailEnabled == true);
        }).ToList();
    }

    public async Task<IActionResult> OnPostReadAsync(Guid id, string? returnUrl)
    {
        await notificationService.MarkReadAsync(User, id);
        if (!string.IsNullOrWhiteSpace(returnUrl) &&
            Url.IsLocalUrl(returnUrl))
        {
            return LocalRedirect(returnUrl);
        }
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostReadAllAsync()
    {
        await notificationService.MarkAllReadAsync(User);
        TempData["Success"] = "Semua notifikasi ditandai sudah dibaca.";
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostDismissAsync(Guid id)
    {
        await notificationService.DismissAsync(User, id);
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostPreferenceAsync(
        string eventCode,
        bool inAppEnabled,
        bool emailEnabled)
    {
        var definition = Events.SingleOrDefault(x =>
            x.Code.Equals(eventCode, StringComparison.OrdinalIgnoreCase));
        if (string.IsNullOrWhiteSpace(definition.Code))
        {
            return BadRequest();
        }
        var userId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var item = await db.NotificationPreferences.SingleOrDefaultAsync(x =>
            x.UserId == userId && x.EventCode == definition.Code);
        if (item is null)
        {
            item = new SOPMODEL.Entities.Workflow.NotificationPreference
            {
                UserId = userId,
                EventCode = definition.Code
            };
            db.NotificationPreferences.Add(item);
        }
        item.InAppEnabled = definition.Mandatory || inAppEnabled;
        item.EmailEnabled = emailEnabled;
        await db.SaveChangesAsync();
        TempData["Success"] = $"Preferensi {definition.Label} diperbarui.";
        return RedirectToPage(
            pageName: null,
            pageHandler: null,
            routeValues: null,
            fragment: "preference");
    }

    public sealed record NotificationRow(
        Guid Id, string EventCode, string Title, string Message,
        string Severity, string? DeepLink, DateTime CreatedAt, DateTime? ReadAt);
    public sealed record PreferenceRow(
        string Code,
        string Label,
        bool Mandatory,
        bool InAppEnabled,
        bool EmailEnabled);
}
