using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Workflow;
using SOPDB.Persistence;
using SOPMODEL.Entities.Workflow;

namespace SOPDB.Workflow;

public sealed class NotificationService(
    ApplicationDbContext db) : INotificationService
{
    private static readonly HashSet<string> MandatoryEvents = new(
        StringComparer.OrdinalIgnoreCase)
    {
        "APPROVAL",
        "PAYMENT_FAILURE",
        "SECURITY",
        "SYSTEM_ERROR"
    };

    public async Task<bool> CreateAsync(
        CreateNotificationCommand command,
        CancellationToken cancellationToken = default)
    {
        if (await db.Notifications.AnyAsync(
                x =>
                    x.RecipientUserId == command.RecipientUserId &&
                    x.DeduplicationKey == command.DeduplicationKey,
                cancellationToken))
        {
            return false;
        }

        var userActive = await db.Users.AnyAsync(
            x =>
                x.Id == command.RecipientUserId &&
                !x.IsDeleted &&
                x.Status == SOPMODEL.Entities.UserStatuses.Active,
            cancellationToken);
        if (!userActive)
        {
            return false;
        }

        var mandatory = command.Mandatory ||
                        IsMandatoryEvent(command.EventCode);
        var preference = await db.NotificationPreferences.AsNoTracking()
            .SingleOrDefaultAsync(
                x =>
                    x.UserId == command.RecipientUserId &&
                    x.EventCode == command.EventCode,
                cancellationToken);
        if (!mandatory && preference is { InAppEnabled: false })
        {
            return false;
        }

        db.Notifications.Add(new Notification
        {
            RecipientUserId = command.RecipientUserId,
            EventCode = Limit(command.EventCode, 50),
            Title = Limit(command.Title, 250),
            Message = Limit(command.Message, 1000),
            Severity = Limit(command.Severity, 20),
            Resource = Optional(command.Resource, 50),
            EntityId = command.EntityId,
            TaskId = command.TaskId,
            DeepLink = Optional(command.DeepLink, 500),
            DeduplicationKey = Limit(command.DeduplicationKey, 150)
        });
        await db.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<int> MarkAllReadAsync(
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default)
    {
        var userId = UserId(principal);
        if (!userId.HasValue)
        {
            return 0;
        }
        var unread = await db.Notifications
            .Where(x =>
                x.RecipientUserId == userId &&
                x.ReadAt == null &&
                x.DismissedAt == null)
            .ToListAsync(cancellationToken);
        var now = DateTime.UtcNow;
        foreach (var item in unread)
        {
            item.ReadAt = now;
        }
        await db.SaveChangesAsync(cancellationToken);
        return unread.Count;
    }

    public Task<bool> MarkReadAsync(
        ClaimsPrincipal principal,
        Guid notificationId,
        CancellationToken cancellationToken = default) =>
        UpdateAsync(principal, notificationId, dismiss: false, cancellationToken);

    public Task<bool> DismissAsync(
        ClaimsPrincipal principal,
        Guid notificationId,
        CancellationToken cancellationToken = default) =>
        UpdateAsync(principal, notificationId, dismiss: true, cancellationToken);

    private async Task<bool> UpdateAsync(
        ClaimsPrincipal principal,
        Guid notificationId,
        bool dismiss,
        CancellationToken cancellationToken)
    {
        var userId = UserId(principal);
        if (!userId.HasValue)
        {
            return false;
        }
        var item = await db.Notifications.SingleOrDefaultAsync(
            x =>
                x.Id == notificationId &&
                x.RecipientUserId == userId,
            cancellationToken);
        if (item is null)
        {
            return false;
        }
        var now = DateTime.UtcNow;
        if (dismiss)
        {
            item.DismissedAt ??= now;
            item.ReadAt ??= now;
        }
        else
        {
            item.ReadAt ??= now;
        }
        await db.SaveChangesAsync(cancellationToken);
        return true;
    }

    private static Guid? UserId(ClaimsPrincipal principal) =>
        Guid.TryParse(
            principal.FindFirstValue(ClaimTypes.NameIdentifier),
            out var userId)
            ? userId
            : null;

    private static bool IsMandatoryEvent(string eventCode) =>
        MandatoryEvents.Any(prefix =>
            eventCode.Equals(prefix, StringComparison.OrdinalIgnoreCase) ||
            eventCode.StartsWith(
                prefix + "_",
                StringComparison.OrdinalIgnoreCase));

    private static string Limit(string value, int length)
    {
        var normalized = value?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(normalized))
        {
            throw new InvalidOperationException("Nilai notifikasi wajib diisi.");
        }
        return normalized.Length <= length
            ? normalized
            : normalized[..length];
    }

    private static string? Optional(string? value, int length)
    {
        var normalized = value?.Trim();
        if (string.IsNullOrWhiteSpace(normalized))
        {
            return null;
        }
        return normalized.Length <= length
            ? normalized
            : normalized[..length];
    }
}
