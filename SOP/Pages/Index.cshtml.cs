using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPMODEL.Entities;

namespace SOP.Pages;

[Authorize(Policy = PermissionPolicies.DashboardView)]
public sealed class IndexModel(ApplicationDbContext db, SOPAPPLICATION.Demo.IDemoScenarioService scenarios) : PageModel
{
    public IReadOnlyList<SOPAPPLICATION.Demo.DemoScenario> Scenarios { get; private set; } = [];
    public string FirstName { get; private set; } = "User";
    public string CompanyName { get; private set; } = "Company belum diatur";
    public string Timezone { get; private set; } = "Asia/Jakarta";
    public string Currency { get; private set; } = "IDR";
    public DateOnly Today { get; private set; }
    public int CompanyCount { get; private set; }
    public int ActiveUserCount { get; private set; }
    public int InvitedUserCount { get; private set; }
    public int RoleCount { get; private set; }
    public int SettingCount { get; private set; }
    public int CriticalSettingCount { get; private set; }
    public int SetupProgress { get; private set; }
    public IReadOnlyList<ActivityItem> RecentActivities { get; private set; } = [];

    public async Task OnGetAsync()
    {
        Today = await SOPDB.Services.BusinessDateClock.CompanyTodayAsync(db, HttpContext.RequestAborted);
        Scenarios = await scenarios.GetAsync(User, HttpContext.RequestAborted);
        var idValue = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (Guid.TryParse(idValue, out var userId))
        {
            var fullName = await db.Users.Where(x => x.Id == userId).Select(x => x.FullName).SingleOrDefaultAsync();
            FirstName = fullName?.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? "User";
        }

        var company = await (
            from item in db.Companies.AsNoTracking()
            join currency in db.Currencies.AsNoTracking()
                on item.BaseCurrencyId equals currency.Id
            where !item.IsDeleted
            select new
            {
                Company = item,
                CurrencyCode = currency.CurrencyCode
            }).FirstOrDefaultAsync();
        if (company is not null)
        {
            CompanyName = company.Company.DisplayName;
            Timezone = company.Company.Timezone;
            Currency = company.CurrencyCode;
        }

        CompanyCount = await db.Companies.CountAsync(x => !x.IsDeleted);
        ActiveUserCount = await db.Users.CountAsync(x => !x.IsDeleted && x.Status == UserStatuses.Active);
        InvitedUserCount = await db.Users.CountAsync(x => !x.IsDeleted && x.Status == UserStatuses.Invited);
        RoleCount = await db.Roles.CountAsync(x => !x.IsDeleted);
        SettingCount = await db.SystemSettings.CountAsync();
        CriticalSettingCount = await db.SystemSettings.CountAsync(x => x.IsCritical);
        SetupProgress = company is null ? 60 : 88;

        var activities = await db.AuditLogs.AsNoTracking()
            .OrderByDescending(x => x.CreatedAt)
            .Take(6)
            .ToListAsync();
        RecentActivities = activities.Select(x => new ActivityItem(
            x.ActorName,
            x.Action,
            x.Resource,
            x.Summary,
            x.CreatedAt,
            Initials(x.ActorName))).ToList();
    }

    public sealed record ActivityItem(
        string ActorName,
        string Action,
        string Resource,
        string Summary,
        DateTime CreatedAt,
        string Initials)
    {
        private TimeSpan Age => DateTime.UtcNow - CreatedAt;
        public string RelativeTimeKey => Age.TotalMinutes < 1 ? "Just now" : Age.TotalHours < 1 ? "{0} minutes ago" : Age.TotalDays < 1 ? "{0} hours ago" : "{0} days ago";
        public int RelativeTimeValue => Age.TotalHours < 1 ? (int)Age.TotalMinutes : Age.TotalDays < 1 ? (int)Age.TotalHours : (int)Age.TotalDays;
        public string RelativeTime
        {
            get
            {
                var elapsed = DateTime.UtcNow - CreatedAt;
                if (elapsed.TotalMinutes < 1) return "baru saja";
                if (elapsed.TotalHours < 1) return $"{(int)elapsed.TotalMinutes} menit lalu";
                if (elapsed.TotalDays < 1) return $"{(int)elapsed.TotalHours} jam lalu";
                return $"{(int)elapsed.TotalDays} hari lalu";
            }
        }
    }

    private static string Initials(string value) => string.Concat(value
        .Split(' ', StringSplitOptions.RemoveEmptyEntries)
        .Take(2)
        .Select(x => char.ToUpperInvariant(x[0])));
}
