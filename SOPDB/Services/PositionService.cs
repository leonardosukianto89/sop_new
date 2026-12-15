using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Core;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Core;

namespace SOPDB.Services;

public sealed class PositionService(
    ApplicationDbContext db,
    IPermissionChecker permissionChecker,
    MasterCodeService codeService) : IPositionService
{
    public async Task<PositionCommandResult> CreateAsync(
        ClaimsPrincipal principal,
        CreatePositionCommand command,
        CancellationToken cancellationToken = default)
    {
        var actorId = UserId(principal);
        if (!actorId.HasValue ||
            !await HasAsync(principal, PermissionActions.Create))
        {
            return Fail("Permission Create Position diperlukan.");
        }
        if (string.IsNullOrWhiteSpace(command.Name) ||
            command.Name.Trim().Length > 150)
        {
            return Fail("Nama Position wajib diisi dan maksimum 150 karakter.");
        }
        if (command.Level is < 0 or > 999)
        {
            return Fail("Level Position harus di antara 0 dan 999.");
        }
        if (!await db.Companies.AnyAsync(
                x => x.Id == command.CompanyId && !x.IsDeleted,
                cancellationToken))
        {
            return Fail("Company tidak ditemukan.");
        }
        if (command.DepartmentId.HasValue &&
            !await db.Departments.AnyAsync(
                x =>
                    x.Id == command.DepartmentId &&
                    x.CompanyId == command.CompanyId,
                cancellationToken))
        {
            return Fail("Department tidak ditemukan pada Company tersebut.");
        }

        var position = new Position
        {
            CompanyId = command.CompanyId,
            DepartmentId = command.DepartmentId,
            Code = await codeService.NextCodeAsync("POSITION", "POS", 4),
            ReferenceCode = Text(command.ReferenceCode, 100),
            Name = command.Name.Trim(),
            Description = Text(command.Description, 1000),
            Level = command.Level,
            IsManagerial = command.IsManagerial,
            IsActive = command.IsActive,
            InternalNote = Text(command.InternalNote, 1000),
            CreatedBy = actorId.Value,
            UpdatedBy = actorId.Value
        };
        db.Positions.Add(position);
        db.AuditLogs.Add(Audit(
            principal,
            "POSITION_CREATE",
            position.Id,
            $"Position {position.Code} dibuat."));
        await db.SaveChangesAsync(cancellationToken);
        return Ok(position);
    }

    public async Task<PositionCommandResult> UpdateAsync(
        ClaimsPrincipal principal,
        UpdatePositionCommand command,
        CancellationToken cancellationToken = default)
    {
        var actorId = UserId(principal);
        if (!actorId.HasValue || !await HasAsync(principal, PermissionActions.Edit))
            return Fail("Permission Edit Position diperlukan.");
        if (string.IsNullOrWhiteSpace(command.Name) || command.Name.Trim().Length > 150)
            return Fail("Nama Position wajib diisi dan maksimum 150 karakter.");
        if (command.Level is < 0 or > 999)
            return Fail("Level Position harus di antara 0 dan 999.");

        var position = await db.Positions.SingleOrDefaultAsync(
            x => x.Id == command.PositionId && !x.IsDeleted, cancellationToken);
        if (position is null) return Fail("Position tidak ditemukan.");
        if (position.Version != command.ExpectedVersion)
            return Fail($"VERSION_CONFLICT:{position.Version}", position);
        if (!await db.Companies.AnyAsync(
                x => x.Id == command.CompanyId && !x.IsDeleted, cancellationToken))
            return Fail("Company tidak ditemukan.", position);
        if (command.DepartmentId.HasValue && !await db.Departments.AnyAsync(
                x => x.Id == command.DepartmentId && x.CompanyId == command.CompanyId,
                cancellationToken))
            return Fail("Department tidak ditemukan pada Company tersebut.", position);

        position.CompanyId = command.CompanyId;
        position.DepartmentId = command.DepartmentId;
        position.ReferenceCode = Text(command.ReferenceCode, 100);
        position.Name = command.Name.Trim();
        position.Description = Text(command.Description, 1000);
        position.Level = command.Level;
        position.IsManagerial = command.IsManagerial;
        position.IsActive = command.IsActive;
        position.InternalNote = Text(command.InternalNote, 1000);
        position.UpdatedAt = DateTime.UtcNow;
        position.UpdatedBy = actorId.Value;
        position.Version++;
        db.AuditLogs.Add(Audit(
            principal, "POSITION_UPDATE", position.Id,
            $"Position {position.Code} diperbarui."));
        await db.SaveChangesAsync(cancellationToken);
        return Ok(position);
    }

    public async Task<PositionCommandResult> AddUserAsync(
        ClaimsPrincipal principal,
        AddUserPositionCommand command,
        CancellationToken cancellationToken = default)
    {
        var actorId = UserId(principal);
        if (!actorId.HasValue ||
            !await HasAsync(principal, PermissionActions.Edit))
        {
            return Fail("Permission Edit Position diperlukan.");
        }
        if (command.ValidTo < command.ValidFrom)
        {
            return Fail("Valid To tidak boleh sebelum Valid From.");
        }
        var position = await db.Positions.SingleOrDefaultAsync(
            x => x.Id == command.PositionId && !x.IsDeleted,
            cancellationToken);
        if (position is null) return Fail("Position tidak ditemukan.");
        if (position.Version != command.ExpectedVersion)
        {
            return Fail($"VERSION_CONFLICT:{position.Version}", position);
        }
        if (!await db.Users.AnyAsync(
                x =>
                    x.Id == command.UserId &&
                    !x.IsDeleted &&
                    x.Status == UserStatuses.Active,
                cancellationToken))
        {
            return Fail("User aktif tidak ditemukan.", position);
        }
        var overlaps = await db.UserPositions.AnyAsync(
            x =>
                x.UserId == command.UserId &&
                x.PositionId == position.Id &&
                x.ValidFrom <= command.ValidTo &&
                x.ValidTo >= command.ValidFrom,
            cancellationToken);
        if (overlaps)
        {
            return Fail(
                "Assignment User ke Position ini beririsan dengan periode yang sudah ada.",
                position);
        }
        if (command.IsPrimary &&
            await db.UserPositions.AnyAsync(
                x =>
                    x.UserId == command.UserId &&
                    x.IsPrimary &&
                    x.ValidFrom <= command.ValidTo &&
                    x.ValidTo >= command.ValidFrom,
                cancellationToken))
        {
            return Fail(
                "User sudah mempunyai primary Position pada periode tersebut.",
                position);
        }

        db.UserPositions.Add(new UserPosition
        {
            UserId = command.UserId,
            PositionId = position.Id,
            DepartmentId = command.DepartmentId ?? position.DepartmentId,
            IsPrimary = command.IsPrimary,
            ValidFrom = command.ValidFrom,
            ValidTo = command.ValidTo,
            CreatedBy = actorId.Value
        });
        position.UpdatedAt = DateTime.UtcNow;
        position.UpdatedBy = actorId.Value;
        position.Version++;
        db.AuditLogs.Add(Audit(
            principal,
            "POSITION_USER_ASSIGN",
            position.Id,
            $"User {command.UserId} ditugaskan ke Position {position.Code}."));
        await db.SaveChangesAsync(cancellationToken);
        return Ok(position);
    }

    public async Task<PositionCommandResult> AddParentAsync(
        ClaimsPrincipal principal,
        AddPositionParentCommand command,
        CancellationToken cancellationToken = default)
    {
        var actorId = UserId(principal);
        if (!actorId.HasValue ||
            !await HasAsync(principal, PermissionActions.Edit))
        {
            return Fail("Permission Edit Position diperlukan.");
        }
        if (command.ValidTo < command.ValidFrom)
        {
            return Fail("Valid To tidak boleh sebelum Valid From.");
        }
        if (command.ChildPositionId == command.ParentPositionId)
        {
            return Fail("Position tidak dapat menjadi parent dirinya sendiri.");
        }
        var child = await db.Positions.SingleOrDefaultAsync(
            x => x.Id == command.ChildPositionId && !x.IsDeleted,
            cancellationToken);
        var parent = await db.Positions.AsNoTracking().SingleOrDefaultAsync(
            x => x.Id == command.ParentPositionId && !x.IsDeleted,
            cancellationToken);
        if (child is null || parent is null)
        {
            return Fail("Child atau Parent Position tidak ditemukan.");
        }
        if (child.CompanyId != parent.CompanyId)
        {
            return Fail("Parent Position harus berada pada Company yang sama.", child);
        }
        if (child.Version != command.ExpectedVersion)
        {
            return Fail($"VERSION_CONFLICT:{child.Version}", child);
        }
        if (await db.PositionParents.AnyAsync(
                x =>
                    x.ChildPositionId == child.Id &&
                    x.ParentPositionId == parent.Id &&
                    x.ValidFrom <= command.ValidTo &&
                    x.ValidTo >= command.ValidFrom,
                cancellationToken))
        {
            return Fail("Relasi parent pada periode tersebut sudah tersedia.", child);
        }
        if (await CreatesCycleAsync(child.Id, parent.Id, cancellationToken))
        {
            return Fail("Relasi ditolak karena membentuk cycle Position.", child);
        }

        db.PositionParents.Add(new PositionParent
        {
            ChildPositionId = child.Id,
            ParentPositionId = parent.Id,
            ValidFrom = command.ValidFrom,
            ValidTo = command.ValidTo,
            CreatedBy = actorId.Value
        });
        child.UpdatedAt = DateTime.UtcNow;
        child.UpdatedBy = actorId.Value;
        child.Version++;
        db.AuditLogs.Add(Audit(
            principal,
            "POSITION_PARENT_ADD",
            child.Id,
            $"Position {parent.Code} ditambahkan sebagai parent {child.Code}."));
        await db.SaveChangesAsync(cancellationToken);
        return Ok(child);
    }

    private async Task<bool> CreatesCycleAsync(
        Guid childId,
        Guid proposedParentId,
        CancellationToken cancellationToken)
    {
        var edges = await db.PositionParents.AsNoTracking()
            .Select(x => new { x.ChildPositionId, x.ParentPositionId })
            .ToListAsync(cancellationToken);
        var parentsByChild = edges
            .GroupBy(x => x.ChildPositionId)
            .ToDictionary(
                x => x.Key,
                x => x.Select(y => y.ParentPositionId).ToArray());
        var pending = new Stack<Guid>();
        var visited = new HashSet<Guid>();
        pending.Push(proposedParentId);
        while (pending.Count > 0)
        {
            var current = pending.Pop();
            if (current == childId) return true;
            if (!visited.Add(current) ||
                !parentsByChild.TryGetValue(current, out var parents))
            {
                continue;
            }
            foreach (var parent in parents) pending.Push(parent);
        }
        return false;
    }

    private Task<bool> HasAsync(
        ClaimsPrincipal principal,
        string action) =>
        permissionChecker.HasPermissionAsync(
            principal,
            PermissionResources.Position,
            action);

    private static Guid? UserId(ClaimsPrincipal principal) =>
        Guid.TryParse(
            principal.FindFirstValue(ClaimTypes.NameIdentifier),
            out var userId)
            ? userId
            : null;

    private static string? Text(string? value, int maximumLength)
    {
        var normalized = value?.Trim();
        if (string.IsNullOrWhiteSpace(normalized)) return null;
        return normalized.Length <= maximumLength
            ? normalized
            : normalized[..maximumLength];
    }

    private static AuditLog Audit(
        ClaimsPrincipal principal,
        string action,
        Guid positionId,
        string summary) => new()
    {
        ActorUserId = UserId(principal),
        ActorName = principal.FindFirstValue(ClaimTypes.Name) ?? "Unknown",
        Action = action,
        Resource = PermissionResources.Position,
        EntityId = positionId.ToString(),
        Summary = summary
    };

    private static PositionCommandResult Ok(Position position) =>
        new(true, position.Id, position.Version, null);

    private static PositionCommandResult Fail(
        string error,
        Position? position = null) =>
        new(false, position?.Id, position?.Version, error);
}
