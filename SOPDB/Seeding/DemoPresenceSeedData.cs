using Microsoft.EntityFrameworkCore;
using SOPDB.Persistence;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Core;
using SOPMODEL.Entities.Presence;

namespace SOPDB.Seeding;

public static class DemoPresenceSeedData
{
    public const string Marker = "demo.presence.20261116";

    public static async Task EnsureAsync(ApplicationDbContext db, CancellationToken token = default)
    {
        if (!await db.SystemSettings.AnyAsync(x => x.SettingKey == "setup.mode" && x.Value == "Demo", token) ||
            await db.SystemSettings.AnyAsync(x => x.SettingKey == Marker, token)) return;
        var users = await db.Users.Where(x => !x.IsDeleted && x.UserName != null &&
            x.UserName.StartsWith("demo.user") && x.Email != null && x.Email.EndsWith("@example.co.id"))
            .OrderBy(x => x.UserName).ToListAsync(token);
        users = users.Where(x => Enumerable.Range(1, 9).Any(i => x.UserName == $"demo.user{i:00}" &&
            x.Email == $"demo.user{i:00}@example.co.id")).ToList();
        var admin = await db.Users.SingleOrDefaultAsync(x => x.IsBuiltinAdmin && !x.IsDeleted, token);
        var company = await db.Companies.IgnoreQueryFilters().SingleOrDefaultAsync(x => x.Code == "CMP0001" && !x.IsDeleted, token);
        if (admin is null || company is null || users.Count != 9) return;
        await using var transaction = db.Database.IsRelational() && db.Database.CurrentTransaction is null
            ? await db.Database.BeginTransactionAsync(token) : null;
        var today = await SOPDB.Services.BusinessDateClock.CompanyTodayAsync(db, token);
        string[] titles = ["Demo Sales Manager", "Demo Sales Representative", "Demo Purchasing Manager",
            "Demo Warehouse Operator", "Demo Finance Manager", "Demo Approver", "Demo Auditor",
            "Demo General Manager", "Demo Sales Representative (inactive example)"];
        var positions = new List<Position>();
        foreach (var index in Enumerable.Range(0, users.Count))
        {
            var code = $"DEMO-JOB-{index + 1:00}";
            var position = await db.Positions.IgnoreQueryFilters().SingleOrDefaultAsync(x => x.Code == code, token);
            if (position is null)
            {
                position = new Position { Code = code, Name = titles[index], CompanyId = company.Id,
                    IsManagerial = index is 0 or 2 or 4 or 7, Level = index == 7 ? 1 : index is 1 or 3 or 8 ? 3 : 2,
                    CreatedBy = admin.Id, UpdatedBy = admin.Id,
                    Description = "Jabatan contoh sesuai role demo untuk menguji approval absensi." };
                db.Positions.Add(position);
            }
            positions.Add(position);
            var user = users[index];
            // Retain historical organization assignments, ending only the original generated examples.
            var previous = await (from assignment in db.UserPositions
                                  join job in db.Positions.IgnoreQueryFilters() on assignment.PositionId equals job.Id
                                  where assignment.UserId == user.Id && assignment.ValidFrom < today && assignment.ValidTo >= today &&
                                      job.CompanyId == company.Id && job.Code.StartsWith("POS") &&
                                      job.InternalNote == "Position demo otomatis."
                                  select assignment).ToListAsync(token);
            foreach (var assignment in previous) assignment.ValidTo = today.AddDays(-1);
            if (!await db.UserPositions.AnyAsync(x => x.UserId == user.Id && x.PositionId == position.Id, token))
                db.UserPositions.Add(new UserPosition { UserId = user.Id, PositionId = position.Id,
                    IsPrimary = true, ValidFrom = today, CreatedBy = admin.Id });
        }
        await db.SaveChangesAsync(token);
        // Existing published workflows can reference the original POS codes.
        // Keep one role-appropriate active holder on each original position.
        var originalJobs = await db.Positions.IgnoreQueryFilters().Where(x => x.CompanyId == company.Id &&
            x.IsActive && !x.IsDeleted && x.InternalNote == "Position demo otomatis.").ToDictionaryAsync(x => x.Code, token);
        int[] holders = [7, 0, 2, 4, 3, 1, 2, 5, 3, 6];
        int[] parentNumbers = [0, 1, 1, 1, 3, 2, 3, 1, 5, 1];
        for (var number = 1; number <= holders.Length; number++)
        {
            if (!originalJobs.TryGetValue($"POS{number:0000}", out var original)) continue;
            var holder = users[holders[number - 1]];
            if (!await db.UserPositions.AnyAsync(x => x.PositionId == original.Id && x.UserId == holder.Id &&
                x.ValidTo >= today, token))
                db.UserPositions.Add(new UserPosition { PositionId = original.Id, UserId = holder.Id,
                    IsPrimary = false, DepartmentId = original.DepartmentId, ValidFrom = today, CreatedBy = admin.Id });
            var parentNumber = parentNumbers[number - 1];
            var parent = originalJobs.GetValueOrDefault($"POS{parentNumber:0000}");
            foreach (var edge in await db.PositionParents.Where(x => x.ChildPositionId == original.Id &&
                x.ValidFrom < today && x.ValidTo >= today && (parent == null || x.ParentPositionId != parent.Id)).ToListAsync(token))
                edge.ValidTo = today.AddDays(-1);
            if (parent is not null && !await db.PositionParents.AnyAsync(x =>
                x.ChildPositionId == original.Id && x.ParentPositionId == parent.Id && x.ValidTo >= today, token))
                db.PositionParents.Add(new PositionParent { ChildPositionId = original.Id, ParentPositionId = parent.Id,
                    ValidFrom = today, CreatedBy = admin.Id });
        }
        await db.SaveChangesAsync(token);
        for (var index = 0; index < positions.Count; index++)
        {
            if (index == 7) continue;
            var parent = index is 1 or 8 ? 0 : index == 3 ? 2 : 7;
            if (!await db.PositionParents.AnyAsync(x => x.ChildPositionId == positions[index].Id &&
                x.ParentPositionId == positions[parent].Id, token))
                db.PositionParents.Add(new PositionParent { ChildPositionId = positions[index].Id,
                    ParentPositionId = positions[parent].Id, ValidFrom = today, CreatedBy = admin.Id });
        }

        var zone = TimeZoneInfo.FindSystemTimeZoneById(company.Timezone);
        var exampleDate = today.AddDays(-1);
        DateTime At(int hour) => TimeZoneInfo.ConvertTimeToUtc(exampleDate.ToDateTime(new TimeOnly(hour, 0)), zone);
        foreach (var index in new[] { 0, 1, 2, 3, 4 })
        {
            var user = users[index];
            if (await db.DailyPresences.AnyAsync(x => x.UserId == user.Id && x.CompanyId == company.Id &&
                x.Date == exampleDate, token)) continue;
            db.DailyPresences.Add(new DailyPresence { UserId = user.Id, CompanyId = company.Id, Date = exampleDate,
                Timezone = company.Timezone, CheckInUtc = At(8), CheckOutUtc = At(17), Corrected = true });
            db.PresenceCorrections.Add(new PresenceCorrection { UserId = user.Id, CompanyId = company.Id,
                Date = exampleDate, Timezone = company.Timezone, Kind = CorrectionKind.FullDay,
                ProposedInUtc = At(8), ProposedOutUtc = At(17), Status = CorrectionStatus.Approved,
                PendingSlot = null, RequestedAtUtc = DateTime.UtcNow, DecidedBy = users[7].Id,
                DecidedAtUtc = DateTime.UtcNow, Reason = "Contoh data demo Full Day untuk latihan melihat Presence.",
                DecisionReason = "Contoh koreksi disetujui pada data demo." });
        }
        var pendingDate = today.AddDays(-2);
        if (!await db.PresenceCorrections.AnyAsync(x => x.UserId == users[1].Id && x.CompanyId == company.Id &&
            x.Date == pendingDate, token) && !await db.DailyPresences.AnyAsync(x =>
            x.UserId == users[1].Id && x.CompanyId == company.Id && x.Date == pendingDate, token))
        {
            db.PresenceCorrections.Add(new PresenceCorrection { UserId = users[1].Id, CompanyId = company.Id,
                Date = pendingDate, Timezone = company.Timezone, Kind = CorrectionKind.FullDay,
                ProposedInUtc = TimeZoneInfo.ConvertTimeToUtc(pendingDate.ToDateTime(new TimeOnly(8, 0)), zone),
                ProposedOutUtc = TimeZoneInfo.ConvertTimeToUtc(pendingDate.ToDateTime(new TimeOnly(17, 0)), zone),
                RequestedAtUtc = DateTime.UtcNow, Reason = "Contoh pengajuan demo. Sales Manager atau General Manager dapat menyetujui." });
        }
        db.AuditLogs.Add(new AuditLog { ActorUserId = admin.Id, ActorName = "Demo preparation",
            Resource = "PRESENCE", Action = "DEMO_PRESENCE_PREPARE",
            Summary = "Menyiapkan jabatan demo dan contoh koreksi Full Day. GPS dan foto hanya direkam melalui aksi absensi langsung." });
        db.SystemSettings.Add(new SystemSetting { Module = "Demo", SettingKey = Marker,
            Label = "Jabatan dan contoh Presence demo disiapkan", Value = "true", IsSystem = true });
        await db.SaveChangesAsync(token);
        if (transaction is not null) await transaction.CommitAsync(token);
    }
}
