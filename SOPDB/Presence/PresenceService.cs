using System.Globalization;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Attachments;
using SOPDB.Attachments;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Presence;

namespace SOPDB.Presence;

public sealed record PresenceContext(Guid UserId, Company Company, TimeZoneInfo Zone, DateOnly Today, IReadOnlyList<WorkspaceCompanyOption> Companies)
{
    public DateOnly DateAt(DateTime utc) => DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(utc, Zone));
}

public sealed record PresenceLocation(double Latitude, double Longitude, double Accuracy)
{
    public bool IsValid => Latitude is >= -90 and <= 90 && Longitude is >= -180 and <= 180 &&
        double.IsFinite(Accuracy) && Accuracy >= 0;
}

public sealed record PresenceFile(Stream Content, string Name, string? ContentType);
public sealed record PresenceResult(string? Error = null, Guid? PresenceId = null)
{
    public bool Succeeded => Error is null;
}

public sealed partial class PresenceService(
    ApplicationDbContext db,
    WorkspaceSelectionService workspace,
    IPermissionChecker permissions,
    AttachmentService attachments,
    AuditService audit)
{
    public const string ValidateLocationKey = "presence.validate_location";
    public const string RadiusKey = "presence.radius_meters";
    private const int DefaultRadius = 100;
    private const string Conflict = "Data absensi berubah. Muat ulang halaman dan coba lagi.";

    public static bool ValidRadius(string? value) =>
        int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var radius) && radius > 0;

    public async Task<PresenceContext?> ContextAsync(ClaimsPrincipal principal, CancellationToken token,
        Guid? selectedCompany = null)
    {
        if (!Guid.TryParse(principal.FindFirstValue(ClaimTypes.NameIdentifier), out var userId))
            return null;
        var options = await workspace.OptionsAsync(principal, token);
        var companyId = selectedCompany ?? options.CompanyId;
        if (companyId is null)
        {
            var defaultCompany = await db.Users.Where(x => x.Id == userId)
                .Select(x => x.DefaultCompanyId).SingleOrDefaultAsync(token);
            companyId = options.Companies.Any(x => x.Id == defaultCompany)
                ? defaultCompany
                : options.Companies.Count == 1 ? options.Companies[0].Id : null;
        }
        if (!options.Companies.Any(x => x.Id == companyId)) return null;
        var company = await db.Companies.IgnoreQueryFilters().AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == companyId && x.IsActive && !x.IsDeleted, token);
        if (company is null) return null;
        var zone = ResolveZone(company.Timezone);
        var now = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, zone);
        return new(userId, company, zone, DateOnly.FromDateTime(now), options.Companies);
    }

    public Task<DailyPresence?> TodayAsync(PresenceContext context, CancellationToken token) =>
        OwnDay(context, context.Today).AsNoTracking().SingleOrDefaultAsync(token);

    public async Task<PresenceResult> CaptureAsync(ClaimsPrincipal principal, Guid expectedCompany, DateOnly expectedDate,
        bool checkIn, PresenceLocation location, PresenceFile? photo, CancellationToken token)
    {
        var context = await ContextAsync(principal, token);
        if (context is null || context.Company.Id != expectedCompany) return new(Conflict);

        var now = DateTime.UtcNow;
        var date = context.DateAt(now);
        if (date != expectedDate) return new("Tanggal absensi berubah. Muat ulang halaman.");
        if (!location.IsValid) return new("Lokasi GPS tidak valid.");
        var row = await OwnDay(context, date).SingleOrDefaultAsync(token);
        if (checkIn && row is not null) return new("Anda sudah check in hari ini.");
        if (!checkIn && row is null) return new("Lakukan check in terlebih dahulu.");
        if (!checkIn && (row!.CheckInUtc >= now || row.CheckOutUtc > now))
            return new("Jam check out harus lebih akhir dari jam masuk dan check out yang tersimpan.");

        var rules = await db.SystemSettings.AsNoTracking()
            .Where(x => x.SettingKey == ValidateLocationKey || x.SettingKey == RadiusKey)
            .ToDictionaryAsync(x => x.SettingKey, x => x.Value, token);
        Guid? branchId = null;
        string? branchName = null;
        if (bool.TryParse(rules.GetValueOrDefault(ValidateLocationKey), out var enforce) && enforce)
        {
            var radiusText = rules.GetValueOrDefault(RadiusKey);
            var radius = ValidRadius(radiusText) ? int.Parse(radiusText!, CultureInfo.InvariantCulture) : DefaultRadius;
            var branches = await db.Branches.IgnoreQueryFilters().AsNoTracking()
                .Where(x => x.CompanyId == expectedCompany && x.IsActive && x.Latitude != null && x.Longitude != null)
                .Select(x => new { x.Id, x.Code, x.Name, Latitude = x.Latitude!.Value, Longitude = x.Longitude!.Value })
                .ToListAsync(token);
            var match = branches.Select(x => new { Branch = x, Distance = DistanceMeters(location, x.Latitude, x.Longitude) })
                .Where(x => x.Distance <= radius)
                .OrderBy(x => x.Distance).ThenBy(x => x.Branch.Id).FirstOrDefault();
            if (match is null)
                return new(branches.Count == 0 ? "Belum ada cabang dengan koordinat absensi." :
                    $"Lokasi Anda berada di luar radius {radius} meter dari cabang.");
            branchId = match.Branch.Id;
            branchName = $"{match.Branch.Code} - {match.Branch.Name}";
        }

        row ??= NewDay(context, date, context.Zone.Id, now);
        var capture = new PresenceCapture
        {
            PresenceId = row.Id, CapturedAtUtc = now, IsCheckIn = checkIn,
            Latitude = location.Latitude, Longitude = location.Longitude, Accuracy = location.Accuracy,
            BranchId = branchId, BranchName = branchName
        };
        if (photo is null) return new("Ambil foto absensi terlebih dahulu.");
        var upload = await UploadAsync(principal, capture.Id, photo, checkIn ? "CheckInPhoto" : "CheckOutPhoto", token);
        if (!upload.Succeeded) return new(upload.Error ?? "Foto absensi gagal disimpan.");
        capture.PhotoId = upload.AttachmentId;

        var previousCheckout = row.CheckOutUtc;
        if (checkIn) db.DailyPresences.Add(row);
        else
        {
            row.CheckOutUtc = now;
            row.Version++;
        }
        db.PresenceCaptures.Add(capture);
        var result = await SaveAsync(principal, checkIn ? "CHECK_IN" : "CHECK_OUT", row.Id,
            checkIn ? "Check in karyawan." : "Check out karyawan.", new { previousCheckout },
            new { capture.Id, capture.CapturedAtUtc, capture.BranchId }, token, capture.PhotoId);
        return result.Succeeded ? new(PresenceId: row.Id) : result;
    }

    public static double DistanceMeters(PresenceLocation from, double latitude, double longitude)
    {
        const double radians = Math.PI / 180;
        var a = Math.Pow(Math.Sin((latitude - from.Latitude) * radians / 2), 2) +
            Math.Cos(from.Latitude * radians) * Math.Cos(latitude * radians) *
            Math.Pow(Math.Sin((longitude - from.Longitude) * radians / 2), 2);
        return 2 * 6_371_000 * Math.Asin(Math.Sqrt(Math.Clamp(a, 0, 1)));
    }

    private IQueryable<DailyPresence> OwnDay(PresenceContext context, DateOnly date) =>
        db.DailyPresences.Where(x => x.CompanyId == context.Company.Id && x.UserId == context.UserId && x.Date == date);

    private static DailyPresence NewDay(PresenceContext context, DateOnly date, string timezone, DateTime checkIn)
        => new() { CompanyId = context.Company.Id, UserId = context.UserId, Date = date, Timezone = timezone, CheckInUtc = checkIn };

    private static TimeZoneInfo ResolveZone(string timezone)
    {
        try { return TimeZoneInfo.FindSystemTimeZoneById(timezone); }
        catch (TimeZoneNotFoundException) { return TimeZoneInfo.FindSystemTimeZoneById("Asia/Jakarta"); }
        catch (InvalidTimeZoneException) { return TimeZoneInfo.FindSystemTimeZoneById("Asia/Jakarta"); }
    }

    private async Task<AttachmentUploadResult> UploadAsync(ClaimsPrincipal principal, Guid ownerId, PresenceFile file,
        string category, CancellationToken token)
    {
        var result = await attachments.UploadPresenceFileAsync(principal, new(file.Content, file.Name, file.ContentType,
            PermissionResources.Presence, ownerId, Category: category), token);
        if (!result.Succeeded && result.AttachmentId is { } id)
            await attachments.AbandonPresenceFileAsync(id, token);
        return result;
    }

    private async Task<PresenceResult> SaveAsync(ClaimsPrincipal principal, string action, Guid id, string summary,
        object? before, object? after, CancellationToken token, Guid? newAttachmentId = null)
    {
        try
        {
            await audit.WriteAsync(principal, action, PermissionResources.Presence, id.ToString(), summary,
                before, after, isSensitive: true, cancellationToken: token);
            return new();
        }
        catch (DbUpdateException error) when (error is DbUpdateConcurrencyException ||
            DatabaseFailure.IsUniqueViolation(error) || DatabaseFailure.IsRetryable(error))
        {
            db.ChangeTracker.Clear();
            if (newAttachmentId is { } attachmentId)
                await attachments.AbandonPresenceFileAsync(attachmentId, token);
            return new(Conflict);
        }
    }
}
