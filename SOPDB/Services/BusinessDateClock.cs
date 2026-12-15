using Microsoft.EntityFrameworkCore;
using SOPDB.Persistence;

namespace SOPDB.Services;

public static class BusinessDateClock
{
    public static async Task<string> CompanyTimezoneAsync(ApplicationDbContext db, CancellationToken token = default) =>
        await db.Companies.AsNoTracking().Where(x => !x.IsDeleted && x.IsActive).OrderBy(x => x.Code)
            .Select(x => x.Timezone).FirstOrDefaultAsync(token) ?? "Asia/Jakarta";

    public static DateTime ToUtc(DateTime value, string timezone)
    {
        if (value.Kind == DateTimeKind.Utc) return value;
        if (value.Kind == DateTimeKind.Local) return value.ToUniversalTime();
        var zone = TimeZoneInfo.FindSystemTimeZoneById(timezone);
        if (zone.IsInvalidTime(value) || zone.IsAmbiguousTime(value))
            throw new InvalidOperationException("Waktu lokal tidak valid atau ambigu pada timezone perusahaan. Pilih waktu lain atau kirim offset waktu eksplisit.");
        return TimeZoneInfo.ConvertTimeToUtc(value, zone);
    }

    public static DateTime ToCompanyLocal(DateTime utc, string timezone) =>
        DateTime.SpecifyKind(TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc),
            TimeZoneInfo.FindSystemTimeZoneById(timezone)), DateTimeKind.Unspecified);

    public static async Task<DateTime?> CompanyToUtcAsync(ApplicationDbContext db, DateTime? value, CancellationToken token = default) =>
        value.HasValue ? ToUtc(value.Value, await CompanyTimezoneAsync(db, token)) : null;

    // Preserve the calendar day; date-only input has no timezone offset.
    public static DateTime CalendarDateUtc(DateTime value) => DateTime.SpecifyKind(value.Date, DateTimeKind.Utc);

    public static async Task<DateOnly> CompanyTodayAsync(ApplicationDbContext db, CancellationToken token = default)
    {
        var zone = await db.Companies.AsNoTracking().Where(x => !x.IsDeleted && x.IsActive).OrderBy(x => x.Code)
            .Select(x => x.Timezone).FirstOrDefaultAsync(token) ?? "Asia/Jakarta";
        return DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, TimeZoneInfo.FindSystemTimeZoneById(zone)));
    }
    public static async Task<DateOnly> TodayAsync(ApplicationDbContext db, Guid branchId, CancellationToken token = default)
    {
        var zone = await (from branch in db.Branches.AsNoTracking() join company in db.Companies.AsNoTracking() on branch.CompanyId equals company.Id where branch.Id == branchId select company.Timezone).SingleOrDefaultAsync(token);
        if (string.IsNullOrWhiteSpace(zone)) throw new InvalidOperationException("Zona waktu company belum dikonfigurasi.");
        return DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, TimeZoneInfo.FindSystemTimeZoneById(zone)));
    }
}
