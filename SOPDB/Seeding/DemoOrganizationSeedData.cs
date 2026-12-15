using Microsoft.EntityFrameworkCore;
using SOPDB.Persistence;
using SOPMODEL.Entities;

namespace SOPDB.Seeding;

public static class DemoOrganizationSeedData
{
    public static async Task EnsureAsync(ApplicationDbContext db, CancellationToken token = default)
    {
        if (!await db.SystemSettings.AnyAsync(x => x.SettingKey == "setup.mode" && x.Value == "Demo", token) ||
            await db.SystemSettings.AnyAsync(x => x.SettingKey == DemoWorkspaceSeedData.OrganizationMarker, token)) return;
        var admin = await db.Users.SingleOrDefaultAsync(x => x.IsBuiltinAdmin && !x.IsDeleted, token);
        var branch = await db.Branches.IgnoreQueryFilters().SingleOrDefaultAsync(x =>
            x.Code == "BR0001" && x.IsActive && db.Companies.IgnoreQueryFilters().Any(c => c.Id == x.CompanyId &&
                c.Code == "CMP0001" && !c.IsDeleted), token);
        if (admin is null || branch is null) return;
        await using var transaction = db.Database.IsRelational() && db.Database.CurrentTransaction is null
            ? await db.Database.BeginTransactionAsync(token) : null;
        var result = await db.RepairDemoOrganizationAsync(admin.Id, branch.Id, token);
        db.SystemSettings.Add(new SystemSetting { Module = "Demo", SettingKey = DemoWorkspaceSeedData.OrganizationMarker,
            Label = "Klasifikasi organisasi demo lama diperiksa", Value = "true", IsSystem = true,
            Description = $"Diperbaiki {result.Repaired}. Perlu peninjauan {result.Unresolved.Count}." });
        db.AuditLogs.Add(new AuditLog { ActorUserId = admin.Id, ActorName = "Demo organization repair",
            Action = "DEMO_ORGANIZATION_REPORT", Resource = "SYSTEM",
            Summary = $"Klasifikasi organisasi diperbaiki {result.Repaired}; perlu peninjauan {result.Unresolved.Count}.",
            AfterJson = System.Text.Json.JsonSerializer.Serialize(result) });
        await db.SaveChangesAsync(token);
        if (transaction is not null) await transaction.CommitAsync(token);
    }
}
