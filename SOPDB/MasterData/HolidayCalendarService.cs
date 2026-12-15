using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.MasterData;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;
using SOPMODEL.Entities.Core;

namespace SOPDB.MasterData;

public sealed class HolidayCalendarService(
    ApplicationDbContext db,
    IPermissionChecker permissionChecker,
    MasterCodeService codeService,
    AuditService audit) : IHolidayCalendarService
{
    public const string SequenceName = "HOLIDAY_CALENDAR";

    public async Task<MasterMutationResult> CreateAsync(
        ClaimsPrincipal principal,
        CreateHolidayCalendarEventCommand command,
        CancellationToken cancellationToken = default)
    {
        if (!await CanAsync(principal, PermissionActions.Create))
        {
            return Failure("Tidak memiliki akses membuat Holiday Calendar.");
        }
        var actorId = ActorId(principal);
        if (!actorId.HasValue)
        {
            return Failure("Identitas actor tidak valid.");
        }

        NormalizedHoliday normalized;
        try
        {
            normalized = await NormalizeAsync(
                command.CompanyId,
                command.BranchId,
                command.HolidayDate,
                command.ReferenceCode,
                command.Name,
                command.HolidayType,
                command.IsRecurringAnnual,
                true,
                command.Description,
                null,
                cancellationToken);
        }
        catch (InvalidOperationException exception)
        {
            return Failure(exception.Message);
        }

        var now = DateTime.UtcNow;
        var item = new HolidayCalendarEvent
        {
            Code = await codeService.NextCodeAsync(SequenceName, "HLD", 4),
            CompanyId = normalized.CompanyId,
            BranchId = normalized.BranchId,
            HolidayDate = normalized.HolidayDate,
            ReferenceCode = normalized.ReferenceCode,
            Name = normalized.Name,
            HolidayType = normalized.HolidayType,
            IsRecurringAnnual = normalized.IsRecurringAnnual,
            IsActive = true,
            Description = normalized.Description,
            CreatedAt = now,
            CreatedBy = actorId.Value,
            UpdatedAt = now,
            UpdatedBy = actorId.Value
        };
        db.HolidayCalendarEvents.Add(item);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            return Failure("Kode atau Reference Code Holiday Calendar sudah digunakan.");
        }

        await audit.WriteAsync(
            principal,
            "CREATE",
            PermissionResources.HolidayCalendar,
            item.Id.ToString(),
            $"membuat Holiday Calendar {item.Code}.",
            after: Snapshot(item),
            cancellationToken: cancellationToken);
        return Success(item.Id, item.Code, item.Version);
    }

    public async Task<MasterMutationResult> UpdateAsync(
        ClaimsPrincipal principal,
        UpdateHolidayCalendarEventCommand command,
        CancellationToken cancellationToken = default)
    {
        if (!await CanAsync(principal, PermissionActions.Edit))
        {
            return Failure("Tidak memiliki akses mengubah Holiday Calendar.");
        }
        var actorId = ActorId(principal);
        if (!actorId.HasValue)
        {
            return Failure("Identitas actor tidak valid.");
        }
        var item = await db.HolidayCalendarEvents.SingleOrDefaultAsync(
            x => x.Id == command.EventId && !x.IsDeleted,
            cancellationToken);
        if (item is null)
        {
            return Failure("Holiday Calendar tidak ditemukan.");
        }
        if (item.Version != command.ExpectedVersion)
        {
            return Failure($"Holiday Calendar sudah berubah. Version saat ini {item.Version}.");
        }

        NormalizedHoliday normalized;
        try
        {
            normalized = await NormalizeAsync(
                command.CompanyId,
                command.BranchId,
                command.HolidayDate,
                command.ReferenceCode,
                command.Name,
                command.HolidayType,
                command.IsRecurringAnnual,
                command.IsActive,
                command.Description,
                item.Id,
                cancellationToken);
        }
        catch (InvalidOperationException exception)
        {
            return Failure(exception.Message);
        }

        var before = Snapshot(item);
        Apply(item, normalized, actorId.Value);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return Failure("Holiday Calendar berubah oleh user lain.");
        }
        catch (DbUpdateException)
        {
            return Failure("Reference Code Holiday Calendar sudah digunakan.");
        }

        await audit.WriteAsync(
            principal,
            "UPDATE",
            PermissionResources.HolidayCalendar,
            item.Id.ToString(),
            $"mengubah Holiday Calendar {item.Code}.",
            before,
            Snapshot(item),
            cancellationToken: cancellationToken);
        return Success(item.Id, item.Code, item.Version);
    }

    public async Task<MasterMutationResult> SoftDeleteAsync(
        ClaimsPrincipal principal,
        Guid eventId,
        long expectedVersion,
        CancellationToken cancellationToken = default)
    {
        if (!await CanAsync(principal, PermissionActions.Delete))
        {
            return Failure("Tidak memiliki akses mengarsipkan Holiday Calendar.");
        }
        var actorId = ActorId(principal);
        if (!actorId.HasValue)
        {
            return Failure("Identitas actor tidak valid.");
        }
        var item = await db.HolidayCalendarEvents.SingleOrDefaultAsync(
            x => x.Id == eventId && !x.IsDeleted,
            cancellationToken);
        if (item is null)
        {
            return Failure("Holiday Calendar tidak ditemukan.");
        }
        if (item.Version != expectedVersion)
        {
            return Failure($"Holiday Calendar sudah berubah. Version saat ini {item.Version}.");
        }
        var before = Snapshot(item);
        var now = DateTime.UtcNow;
        item.IsDeleted = true;
        item.IsActive = false;
        item.DeletedAt = now;
        item.DeletedBy = actorId.Value;
        item.UpdatedAt = now;
        item.UpdatedBy = actorId.Value;
        item.Version++;
        await db.SaveChangesAsync(cancellationToken);
        await audit.WriteAsync(
            principal,
            "DELETE",
            PermissionResources.HolidayCalendar,
            item.Id.ToString(),
            $"mengarsipkan Holiday Calendar {item.Code}.",
            before,
            Snapshot(item),
            cancellationToken: cancellationToken);
        return Success(item.Id, item.Code, item.Version);
    }

    public async Task<HolidayCalendarResult> GetNonBusinessDatesAsync(
        HolidayCalendarRequest request,
        CancellationToken cancellationToken = default)
    {
        if (request.ToDate < request.FromDate)
        {
            return CalendarFailure(request, "Rentang tanggal tidak valid.");
        }
        var companyExists = await db.Companies.AsNoTracking().AnyAsync(
            x => x.Id == request.CompanyId && !x.IsDeleted,
            cancellationToken);
        if (!companyExists)
        {
            return CalendarFailure(request, "Company tidak ditemukan.");
        }
        if (request.BranchId.HasValue &&
            !await db.Branches.AsNoTracking().AnyAsync(
                x => x.Id == request.BranchId.Value &&
                     x.CompanyId == request.CompanyId &&
                     x.IsActive,
                cancellationToken))
        {
            return CalendarFailure(request, "Branch tidak aktif atau bukan milik Company.");
        }

        var events = await db.HolidayCalendarEvents.AsNoTracking()
            .Where(x =>
                x.CompanyId == request.CompanyId &&
                (x.BranchId == null || x.BranchId == request.BranchId) &&
                x.IsActive &&
                !x.IsDeleted)
            .ToListAsync(cancellationToken);
        var dates = events
            .SelectMany(x => Expand(x, request.FromDate, request.ToDate))
            .ToHashSet();
        return new HolidayCalendarResult(
            true,
            request.CompanyId,
            request.BranchId,
            request.FromDate,
            request.ToDate,
            dates,
            null);
    }

    private async Task<NormalizedHoliday> NormalizeAsync(
        Guid companyId,
        Guid? branchId,
        DateOnly holidayDate,
        string? referenceCode,
        string name,
        string holidayType,
        bool isRecurringAnnual,
        bool isActive,
        string? description,
        Guid? currentId,
        CancellationToken cancellationToken)
    {
        var normalizedReference = NormalizeOptional(referenceCode, 100);
        var normalizedName = Required(name, "Nama Holiday Calendar", 150);
        var normalizedType = Required(holidayType, "Tipe Holiday", 30);
        if (!HolidayCalendarEventTypes.All.Contains(normalizedType))
        {
            throw new InvalidOperationException("Tipe Holiday Calendar tidak valid.");
        }
        if (!await db.Companies.AsNoTracking().AnyAsync(
                x => x.Id == companyId && !x.IsDeleted,
                cancellationToken))
        {
            throw new InvalidOperationException("Company tidak ditemukan.");
        }
        if (branchId.HasValue &&
            !await db.Branches.AsNoTracking().AnyAsync(
                x => x.Id == branchId.Value &&
                     x.CompanyId == companyId &&
                     x.IsActive,
                cancellationToken))
        {
            throw new InvalidOperationException("Branch tidak aktif atau bukan milik Company.");
        }
        if (branchId.HasValue &&
            normalizedType == HolidayCalendarEventTypes.CompanyHoliday)
        {
            throw new InvalidOperationException(
                "Company Holiday tidak boleh memakai Branch.");
        }
        if (!branchId.HasValue &&
            normalizedType == HolidayCalendarEventTypes.BranchHoliday)
        {
            throw new InvalidOperationException(
                "Branch Holiday wajib memilih Branch.");
        }
        if (!string.IsNullOrWhiteSpace(normalizedReference) &&
            await db.HolidayCalendarEvents.AsNoTracking().AnyAsync(
                x => x.Id != currentId &&
                     !x.IsDeleted &&
                     x.ReferenceCode == normalizedReference,
                cancellationToken))
        {
            throw new InvalidOperationException(
                "Reference Code Holiday Calendar sudah digunakan.");
        }
        if (await DuplicateScopeDateAsync(
                companyId,
                branchId,
                holidayDate,
                currentId,
                cancellationToken))
        {
            throw new InvalidOperationException(
                "Tanggal Holiday Calendar pada scope Company/Branch sudah ada.");
        }

        return new NormalizedHoliday(
            companyId,
            branchId,
            holidayDate,
            normalizedReference,
            normalizedName,
            normalizedType,
            isRecurringAnnual,
            isActive,
            NormalizeOptional(description, 2000));
    }

    private async Task<bool> DuplicateScopeDateAsync(
        Guid companyId,
        Guid? branchId,
        DateOnly holidayDate,
        Guid? currentId,
        CancellationToken cancellationToken)
    {
        return await db.HolidayCalendarEvents.AsNoTracking().AnyAsync(
            x => x.Id != currentId &&
                 !x.IsDeleted &&
                 x.CompanyId == companyId &&
                 x.BranchId == branchId &&
                 x.HolidayDate == holidayDate,
            cancellationToken);
    }

    private static IEnumerable<DateOnly> Expand(
        HolidayCalendarEvent item,
        DateOnly fromDate,
        DateOnly toDate)
    {
        if (!item.IsRecurringAnnual)
        {
            if (item.HolidayDate >= fromDate && item.HolidayDate <= toDate)
            {
                yield return item.HolidayDate;
            }
            yield break;
        }
        for (var year = fromDate.Year; year <= toDate.Year; year++)
        {
            var day = Math.Min(
                item.HolidayDate.Day,
                DateTime.DaysInMonth(year, item.HolidayDate.Month));
            var occurrence = new DateOnly(year, item.HolidayDate.Month, day);
            if (occurrence >= fromDate && occurrence <= toDate)
            {
                yield return occurrence;
            }
        }
    }

    private static void Apply(
        HolidayCalendarEvent item,
        NormalizedHoliday normalized,
        Guid actorId)
    {
        item.CompanyId = normalized.CompanyId;
        item.BranchId = normalized.BranchId;
        item.HolidayDate = normalized.HolidayDate;
        item.ReferenceCode = normalized.ReferenceCode;
        item.Name = normalized.Name;
        item.HolidayType = normalized.HolidayType;
        item.IsRecurringAnnual = normalized.IsRecurringAnnual;
        item.IsActive = normalized.IsActive;
        item.Description = normalized.Description;
        item.UpdatedAt = DateTime.UtcNow;
        item.UpdatedBy = actorId;
        item.Version++;
    }

    private Task<bool> CanAsync(
        ClaimsPrincipal principal,
        string action) =>
        permissionChecker.HasPermissionAsync(
            principal,
            PermissionResources.HolidayCalendar,
            action);

    private static string Required(string? value, string label, int maxLength)
    {
        var text = value?.Trim();
        if (string.IsNullOrWhiteSpace(text))
        {
            throw new InvalidOperationException($"{label} wajib diisi.");
        }
        if (text.Length > maxLength)
        {
            throw new InvalidOperationException(
                $"{label} maksimal {maxLength} karakter.");
        }
        return text;
    }

    private static string? NormalizeOptional(string? value, int maxLength)
    {
        var text = value?.Trim();
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }
        if (text.Length > maxLength)
        {
            throw new InvalidOperationException(
                $"Nilai maksimal {maxLength} karakter.");
        }
        return text;
    }

    private static Guid? ActorId(ClaimsPrincipal principal) =>
        Guid.TryParse(
            principal.FindFirstValue(ClaimTypes.NameIdentifier),
            out var id)
            ? id
            : null;

    private static object Snapshot(HolidayCalendarEvent item) => new
    {
        item.Id,
        item.Code,
        item.ReferenceCode,
        item.Name,
        item.CompanyId,
        item.BranchId,
        item.HolidayDate,
        item.HolidayType,
        item.IsRecurringAnnual,
        item.IsActive,
        item.IsDeleted,
        item.Version
    };

    private static MasterMutationResult Success(
        Guid id,
        string? code,
        long? version) => new(true, id, code, version, null);

    private static MasterMutationResult Failure(string error) =>
        new(false, null, null, null, error);

    private static HolidayCalendarResult CalendarFailure(
        HolidayCalendarRequest request,
        string error) =>
        new(
            false,
            request.CompanyId,
            request.BranchId,
            request.FromDate,
            request.ToDate,
            new HashSet<DateOnly>(),
            error);

    private sealed record NormalizedHoliday(
        Guid CompanyId,
        Guid? BranchId,
        DateOnly HolidayDate,
        string? ReferenceCode,
        string Name,
        string HolidayType,
        bool IsRecurringAnnual,
        bool IsActive,
        string? Description);
}
