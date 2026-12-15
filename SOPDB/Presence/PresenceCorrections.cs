using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Presence;

namespace SOPDB.Presence;

public sealed partial class PresenceService
{
    public async Task<PresenceResult> RequestCorrectionAsync(ClaimsPrincipal principal, Guid companyId,
        DateOnly date, CorrectionKind kind, TimeOnly? checkIn, TimeOnly? checkOut, string? reason, PresenceFile? file,
        CancellationToken token)
    {
        var context = await ContextAsync(principal, token, companyId);
        if (context is null || context.Company.Id != companyId) return new(Conflict);
        if (date == default || date > context.Today || !Enum.IsDefined(kind))
            return new("Tanggal atau jenis perbaikan tidak valid.");
        if (string.IsNullOrWhiteSpace(reason) || reason.Length > 1000)
            return new("Alasan wajib diisi, maksimal 1000 karakter.");
        if ((kind != CorrectionKind.CheckOut && checkIn is null) ||
            (kind != CorrectionKind.CheckIn && checkOut is null))
            return new("Isi jam sesuai jenis perbaikan.");

        var row = await OwnDay(context, date).AsNoTracking().SingleOrDefaultAsync(token);
        if (row is null && kind != CorrectionKind.FullDay)
            return new("Gunakan Full Day jika belum ada absensi pada tanggal tersebut.");
        var zone = row is null ? context.Zone : ResolveZone(row.Timezone);
        var proposedIn = kind == CorrectionKind.CheckOut ? null : ToUtc(date, checkIn!.Value, zone);
        var proposedOut = kind == CorrectionKind.CheckIn ? null : ToUtc(date, checkOut!.Value, zone);
        if ((kind != CorrectionKind.CheckOut && proposedIn is null) ||
            (kind != CorrectionKind.CheckIn && proposedOut is null))
            return new("Jam yang dipilih tidak valid dalam zona waktu company.");
        if ((proposedOut ?? row?.CheckOutUtc) <= (proposedIn ?? row?.CheckInUtc))
            return new("Jam keluar harus setelah jam masuk.");
        if (proposedIn > DateTime.UtcNow || proposedOut > DateTime.UtcNow)
            return new("Jam perbaikan belum terjadi.");

        var hierarchy = await HierarchyAsync(context, token);
        if (hierarchy.Superiors(context.UserId).Count == 0)
            return new("Belum ada atasan aktif pada struktur jabatan Anda.");

        var pending = await db.PresenceCorrections.SingleOrDefaultAsync(x => x.CompanyId == companyId &&
            x.UserId == context.UserId && x.Date == date && x.PendingSlot == 1, token);
        if (pending is not null)
        {
            if (pending.SourceVersion == row?.Version)
                return new("Sudah ada pengajuan pending pada tanggal ini.");
            Close(pending, CorrectionStatus.Superseded, null, "Data absensi berubah.");
            var result = await SaveAsync(principal, "SUPERSEDE_CORRECTION", pending.Id,
                "Pengajuan kedaluwarsa karena absensi berubah.", null, null, token);
            if (!result.Succeeded) return result;
        }

        var correction = new PresenceCorrection
        {
            CompanyId = companyId, UserId = context.UserId, Date = date, Timezone = zone.Id,
            Kind = kind, Reason = reason.Trim(), ProposedInUtc = proposedIn, ProposedOutUtc = proposedOut,
            PreviousInUtc = row?.CheckInUtc, PreviousOutUtc = row?.CheckOutUtc,
            SourceVersion = row?.Version, RequestedAtUtc = DateTime.UtcNow
        };
        if (file is not null)
        {
            var upload = await UploadAsync(principal, correction.Id, file, "CorrectionEvidence", token);
            if (!upload.Succeeded) return new(upload.Error ?? "Attachment gagal disimpan.");
            correction.AttachmentId = upload.AttachmentId;
        }
        db.PresenceCorrections.Add(correction);
        return await SaveAsync(principal, "REQUEST_CORRECTION", correction.Id, "Mengajukan perbaikan absensi.",
            null, new { correction.Kind, correction.Date }, token, correction.AttachmentId);
    }

    public async Task<PresenceResult> DecideAsync(ClaimsPrincipal principal, Guid companyId, Guid id, bool approve,
        string? reason, CancellationToken token)
    {
        var context = await ContextAsync(principal, token, companyId);
        if (context is null) return new("Company absensi belum tersedia.");
        var request = await db.PresenceCorrections.SingleOrDefaultAsync(x =>
            x.Id == id && x.CompanyId == context.Company.Id && x.Status == CorrectionStatus.Pending, token);
        if (request is null || !(await HierarchyAsync(context, token)).Superiors(request.UserId).Contains(context.UserId))
            return new("Pengajuan tidak tersedia untuk diputuskan.");
        if ((!approve && string.IsNullOrWhiteSpace(reason)) || reason?.Length > 1000)
            return new("Alasan penolakan wajib diisi, maksimal 1000 karakter.");

        var employee = context with { UserId = request.UserId };
        var row = await OwnDay(employee, request.Date).SingleOrDefaultAsync(token);
        if (approve && request.SourceVersion != row?.Version)
        {
            Close(request, CorrectionStatus.Superseded, context.UserId, "Data absensi berubah. Ajukan ulang.");
            var result = await SaveAsync(principal, "SUPERSEDE_CORRECTION", request.Id,
                "Pengajuan kedaluwarsa karena absensi berubah.", null, null, token);
            return result.Succeeded ? new("Data absensi berubah. Karyawan perlu mengajukan ulang.") : result;
        }

        if (approve)
        {
            if (row is null)
            {
                row = NewDay(employee, request.Date, request.Timezone, request.ProposedInUtc!.Value);
                db.DailyPresences.Add(row);
            }
            else row.Version++;
            row.CheckInUtc = request.ProposedInUtc ?? row.CheckInUtc;
            row.CheckOutUtc = request.ProposedOutUtc ?? row.CheckOutUtc;
            row.Corrected = true;
        }
        Close(request, approve ? CorrectionStatus.Approved : CorrectionStatus.Rejected,
            context.UserId, reason?.Trim());
        return await SaveAsync(principal, approve ? "APPROVE_CORRECTION" : "REJECT_CORRECTION", request.Id,
            approve ? "Menyetujui perbaikan absensi." : "Menolak perbaikan absensi.",
            new { request.PreviousInUtc, request.PreviousOutUtc },
            new { request.Status, request.ProposedInUtc, request.ProposedOutUtc }, token);
    }

    private static DateTime? ToUtc(DateOnly date, TimeOnly time, TimeZoneInfo zone)
    {
        var local = date.ToDateTime(time);
        return zone.IsInvalidTime(local) || zone.IsAmbiguousTime(local) ? null : TimeZoneInfo.ConvertTimeToUtc(local, zone);
    }

    private static void Close(PresenceCorrection request, CorrectionStatus status, Guid? reviewer, string? reason)
    {
        request.Status = status;
        request.PendingSlot = null;
        request.DecidedBy = reviewer;
        request.DecisionReason = reason;
        request.DecidedAtUtc = DateTime.UtcNow;
    }

    private async Task<PresenceHierarchy> HierarchyAsync(PresenceContext context, CancellationToken token)
    {
        var today = context.Today;
        var positions = db.Positions.IgnoreQueryFilters().Where(x =>
            x.CompanyId == context.Company.Id && x.IsActive && !x.IsDeleted);
        var assignments = await (from assignment in db.UserPositions.IgnoreQueryFilters()
                                 join position in positions on assignment.PositionId equals position.Id
                                 join user in db.Users on assignment.UserId equals user.Id
                                 where assignment.ValidFrom <= today && assignment.ValidTo >= today &&
                                     user.Status == UserStatuses.Active && !user.IsDeleted
                                 select new { assignment.UserId, assignment.PositionId }).ToListAsync(token);
        var edges = await db.PositionParents.IgnoreQueryFilters().Where(x => x.ValidFrom <= today && x.ValidTo >= today &&
            positions.Any(p => p.Id == x.ChildPositionId) && positions.Any(p => p.Id == x.ParentPositionId))
            .Select(x => new { x.ChildPositionId, x.ParentPositionId }).ToListAsync(token);
        return new(assignments.ToLookup(x => x.UserId, x => x.PositionId),
            assignments.ToLookup(x => x.PositionId, x => x.UserId),
            edges.ToLookup(x => x.ChildPositionId, x => x.ParentPositionId),
            edges.ToLookup(x => x.ParentPositionId, x => x.ChildPositionId));
    }
}

internal sealed class PresenceHierarchy(ILookup<Guid, Guid> userPositions, ILookup<Guid, Guid> positionUsers,
    ILookup<Guid, Guid> parents, ILookup<Guid, Guid> children)
{
    public HashSet<Guid> Superiors(Guid userId) => RelatedUsers(userId, parents);
    public HashSet<Guid> Subordinates(Guid userId) => RelatedUsers(userId, children);

    private HashSet<Guid> RelatedUsers(Guid userId, ILookup<Guid, Guid> edges)
    {
        var seen = userPositions[userId].ToHashSet();
        var queue = new Queue<Guid>(seen);
        var users = new HashSet<Guid>();
        while (queue.TryDequeue(out var position))
        {
            foreach (var next in edges[position])
            {
                if (!seen.Add(next)) continue;
                queue.Enqueue(next);
                users.UnionWith(positionUsers[next]);
            }
        }
        users.Remove(userId);
        return users;
    }
}
