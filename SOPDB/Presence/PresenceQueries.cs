using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Attachments;
using SOPDB.Security;
using SOPMODEL.Entities.Presence;

namespace SOPDB.Presence;

public sealed record PresenceRow(DailyPresence Day, string Name, PresenceCapture? In, PresenceCapture? Out);
public sealed record CorrectionRow(PresenceCorrection Request, string Name, bool CanDecide, Guid? CheckInPhotoId, string? ReviewerName);
public sealed record PresenceBranch(Guid Id, string Name);
public sealed record PresencePage(IReadOnlyList<PresenceRow> Rows, IReadOnlyList<CorrectionRow> Corrections,
    IReadOnlyList<PresenceBranch> Branches, bool HasNext, bool CorrectionsHaveNext, bool CanViewCompany);

public sealed partial class PresenceService
{
    public const int PageSize = 20;

    public async Task<PresenceRow?> ReadDetailAsync(ClaimsPrincipal principal, PresenceContext context, Guid id,
        CancellationToken token)
    {
        var all = await CanViewCompanyAsync(principal);
        var row = await (from day in db.DailyPresences.AsNoTracking()
                         join user in db.Users on day.UserId equals user.Id
                         where day.Id == id && day.CompanyId == context.Company.Id &&
                             (all || day.UserId == context.UserId)
                         select new { Day = day, Name = user.FullName }).SingleOrDefaultAsync(token);
        if (row is null) return null;

        var captures = db.PresenceCaptures.AsNoTracking().Where(x => x.PresenceId == id)
            .OrderByDescending(x => x.CapturedAtUtc).ThenByDescending(x => x.Id);
        return new(row.Day, row.Name, await captures.FirstOrDefaultAsync(x => x.IsCheckIn, token),
            await captures.FirstOrDefaultAsync(x => !x.IsCheckIn, token));
    }

    public async Task<PresencePage> ReadAsync(ClaimsPrincipal principal, PresenceContext context,
        DateOnly? from, DateOnly? to, Guid? branchId, string? status, int page, int correctionPage,
        CancellationToken token)
    {
        var companyId = context.Company.Id;
        var canViewCompany = await CanViewCompanyAsync(principal);
        var days = db.DailyPresences.AsNoTracking().Where(x => x.CompanyId == companyId);
        if (!canViewCompany) days = days.Where(x => x.UserId == context.UserId);
        if (from.HasValue) days = days.Where(x => x.Date >= from);
        if (to.HasValue) days = days.Where(x => x.Date <= to);
        days = status switch
        {
            "open" => days.Where(x => x.CheckOutUtc == null),
            "complete" => days.Where(x => x.CheckOutUtc != null),
            "corrected" => days.Where(x => x.Corrected),
            _ => days
        };
        if (branchId.HasValue)
        {
            days = days.Where(day =>
                db.PresenceCaptures.Any(x => x.PresenceId == day.Id && x.IsCheckIn && x.BranchId == branchId) ||
                db.PresenceCaptures.Where(x => x.PresenceId == day.Id && !x.IsCheckIn)
                    .OrderByDescending(x => x.CapturedAtUtc).ThenByDescending(x => x.Id)
                    .Select(x => x.BranchId).FirstOrDefault() == branchId);
        }

        var selected = await (from day in days
                              join user in db.Users on day.UserId equals user.Id
                              orderby day.Date descending, user.FullName, day.Id
                              select new { Day = day, Name = user.FullName })
            .Skip((page - 1) * PageSize).Take(PageSize + 1).ToListAsync(token);
        var ids = selected.Take(PageSize).Select(x => x.Day.Id).ToArray();
        var captures = await db.PresenceCaptures.AsNoTracking().Where(x => ids.Contains(x.PresenceId))
            .GroupBy(x => new { x.PresenceId, x.IsCheckIn })
            .Select(x => x.OrderByDescending(c => c.CapturedAtUtc).ThenByDescending(c => c.Id).First())
            .ToListAsync(token);
        var byDay = captures.ToLookup(x => x.PresenceId);
        var rows = selected.Take(PageSize).Select(x => new PresenceRow(x.Day, x.Name,
            byDay[x.Day.Id].FirstOrDefault(c => c.IsCheckIn), byDay[x.Day.Id].FirstOrDefault(c => !c.IsCheckIn))).ToArray();

        var subordinates = (await HierarchyAsync(context, token)).Subordinates(context.UserId).ToArray();
        var corrections = db.PresenceCorrections.AsNoTracking().Where(x => x.CompanyId == companyId);
        if (!canViewCompany)
            corrections = corrections.Where(x => x.UserId == context.UserId || subordinates.Contains(x.UserId) ||
                x.DecidedBy == context.UserId);
        var requests = await (from request in corrections
                              join user in db.Users on request.UserId equals user.Id
                              orderby request.Status == CorrectionStatus.Pending descending, request.RequestedAtUtc descending, request.Id
                              select new { Request = request, Name = user.FullName })
            .Skip((correctionPage - 1) * PageSize).Take(PageSize + 1).ToListAsync(token);

        var requestPage = requests.Take(PageSize).ToArray();
        var users = requestPage.Select(x => x.Request.UserId).Distinct().ToArray();
        var dates = requestPage.Select(x => x.Request.Date).Distinct().ToArray();
        var evidence = await (from day in db.DailyPresences.AsNoTracking()
                              join capture in db.PresenceCaptures on day.Id equals capture.PresenceId
                              where day.CompanyId == companyId && users.Contains(day.UserId) && dates.Contains(day.Date) &&
                                  capture.IsCheckIn
                              select new { day.UserId, day.Date, capture.PhotoId }).ToListAsync(token);
        var photos = evidence.ToDictionary(x => (x.UserId, x.Date), x => x.PhotoId);
        var reviewerIds = requestPage.Where(x => x.Request.DecidedBy.HasValue)
            .Select(x => x.Request.DecidedBy!.Value).Distinct().ToArray();
        var reviewers = await db.Users.Where(x => reviewerIds.Contains(x.Id))
            .ToDictionaryAsync(x => x.Id, x => x.FullName, token);
        var branches = await db.Branches.IgnoreQueryFilters().AsNoTracking().Where(x => x.CompanyId == companyId)
            .OrderBy(x => x.Code).Select(x => new PresenceBranch(x.Id, x.Code + " - " + x.Name)).ToListAsync(token);
        return new(rows, requestPage.Select(x => new CorrectionRow(x.Request, x.Name,
            x.Request.Status == CorrectionStatus.Pending && subordinates.Contains(x.Request.UserId),
            photos.GetValueOrDefault((x.Request.UserId, x.Request.Date)),
            x.Request.DecidedBy is { } reviewer ? reviewers.GetValueOrDefault(reviewer) : null)).ToArray(),
            branches, selected.Count > PageSize, requests.Count > PageSize, canViewCompany);
    }

    public async Task<AttachmentDownload?> OpenFileAsync(ClaimsPrincipal principal, Guid? companyId, Guid id, CancellationToken token)
    {
        var context = await ContextAsync(principal, token, companyId);
        if (context is null) return null;
        var canViewCompany = await CanViewCompanyAsync(principal);
        var activeCompanyId = context.Company.Id;
        var request = await db.PresenceCorrections.AsNoTracking()
            .SingleOrDefaultAsync(x => x.CompanyId == activeCompanyId && x.AttachmentId == id, token);
        if (request is not null && (request.UserId == context.UserId || canViewCompany ||
            request.DecidedBy == context.UserId ||
            (await HierarchyAsync(context, token)).Superiors(request.UserId).Contains(context.UserId)))
            return await attachments.OpenPresenceFileAsync(principal, id, token);

        var photoOwner = await (from capture in db.PresenceCaptures
                                join day in db.DailyPresences on capture.PresenceId equals day.Id
                                where day.CompanyId == activeCompanyId && capture.PhotoId == id
                                select (Guid?)day.UserId).SingleOrDefaultAsync(token);
        if (photoOwner.HasValue && (photoOwner == context.UserId || canViewCompany ||
            await CanViewSubordinatePhotoAsync(context, photoOwner.Value, id, token)))
            return await attachments.OpenPresenceFileAsync(principal, id, token);
        return null;
    }

    private async Task<bool> CanViewSubordinatePhotoAsync(PresenceContext context, Guid ownerId, Guid fileId,
        CancellationToken token)
    {
        var isSuperior = (await HierarchyAsync(context, token)).Superiors(ownerId).Contains(context.UserId);
        return await (from capture in db.PresenceCaptures
                      join day in db.DailyPresences on capture.PresenceId equals day.Id
                      join request in db.PresenceCorrections on new { day.CompanyId, day.UserId, day.Date }
                          equals new { request.CompanyId, request.UserId, request.Date }
                      where capture.PhotoId == fileId && day.CompanyId == context.Company.Id &&
                          (isSuperior || request.DecidedBy == context.UserId)
                      select request.Id).AnyAsync(token);
    }

    private Task<bool> CanViewCompanyAsync(ClaimsPrincipal principal) =>
        permissions.HasPermissionAsync(principal, PermissionResources.Presence, PermissionActions.View);

    public static string FormatTime(DateTime? utc, string timezone) => utc is { } value
        ? TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(value, DateTimeKind.Utc), ResolveZone(timezone)).ToString("HH:mm:ss")
        : "-";
}
