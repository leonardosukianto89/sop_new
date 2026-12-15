using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Service;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Service;

namespace SOPDB.Service;

public sealed class ServiceAssignmentService(
    ApplicationDbContext db,
    IPermissionChecker permissionChecker,
    AuditService audit) : IServiceAssignmentService
{
    public async Task<ServiceAssignmentResult> CreateAsync(
        CreateServiceAssignmentCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default)
    {
        if (!await CanAsync(principal, PermissionActions.Create))
        {
            return ServiceAssignmentResult.Failure(
                "Tidak memiliki akses membuat Service Assignment.");
        }
        var actorId = ActorId(principal);
        if (!actorId.HasValue)
        {
            return ServiceAssignmentResult.Failure("Identitas actor tidak valid.");
        }

        NormalizedAssignment normalized;
        try
        {
            normalized = await NormalizeAsync(
                command.WorkOrderId,
                command.TechnicianUserId,
                command.Role,
                command.Instructions,
                command.ScheduledStart,
                command.ScheduledEnd,
                null,
                cancellationToken);
        }
        catch (InvalidOperationException exception)
        {
            return ServiceAssignmentResult.Failure(exception.Message);
        }

        var sequence = await db.ServiceAssignments
            .Where(x => x.WorkOrderId == command.WorkOrderId)
            .Select(x => (int?)x.SequenceNumber)
            .MaxAsync(cancellationToken) ?? 0;
        var now = DateTime.UtcNow;
        var assignment = new ServiceAssignment
        {
            WorkOrderId = normalized.WorkOrderId,
            TechnicianUserId = normalized.TechnicianUserId,
            SequenceNumber = sequence + 1,
            Role = normalized.Role,
            Status = ServiceAssignmentStatuses.Assigned,
            Instructions = normalized.Instructions,
            ScheduledStart = normalized.ScheduledStart,
            ScheduledEnd = normalized.ScheduledEnd,
            CreatedAt = now,
            CreatedBy = actorId.Value,
            UpdatedAt = now,
            UpdatedBy = actorId.Value
        };
        db.ServiceAssignments.Add(assignment);
        await db.SaveChangesAsync(cancellationToken);

        await audit.WriteAsync(
            principal,
            "CREATE",
            PermissionResources.ServiceAssignment,
            assignment.Id.ToString(),
            $"membuat Service Assignment #{assignment.SequenceNumber} untuk Work Order {normalized.WorkOrderNumber}.",
            after: Snapshot(assignment),
            cancellationToken: cancellationToken);
        return Success(assignment);
    }

    public async Task<ServiceAssignmentResult> UpdateAsync(
        UpdateServiceAssignmentCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default)
    {
        if (!await CanAsync(principal, PermissionActions.Edit))
        {
            return ServiceAssignmentResult.Failure(
                "Tidak memiliki akses mengubah Service Assignment.");
        }
        var actorId = ActorId(principal);
        if (!actorId.HasValue)
        {
            return ServiceAssignmentResult.Failure("Identitas actor tidak valid.");
        }
        var assignment = await LoadAsync(command.AssignmentId, cancellationToken);
        if (assignment is null)
        {
            return ServiceAssignmentResult.Failure(
                "Service Assignment tidak ditemukan.");
        }
        if (assignment.Version != command.BaseVersion)
        {
            return VersionConflict(assignment);
        }
        if (assignment.Status != ServiceAssignmentStatuses.Assigned)
        {
            return ServiceAssignmentResult.Failure(
                "Service Assignment hanya dapat diedit saat status Assigned.");
        }

        NormalizedAssignment normalized;
        try
        {
            normalized = await NormalizeAsync(
                assignment.WorkOrderId,
                command.TechnicianUserId,
                command.Role,
                command.Instructions,
                command.ScheduledStart,
                command.ScheduledEnd,
                assignment.Id,
                cancellationToken);
        }
        catch (InvalidOperationException exception)
        {
            return ServiceAssignmentResult.Failure(exception.Message);
        }

        var before = Snapshot(assignment);
        assignment.TechnicianUserId = normalized.TechnicianUserId;
        assignment.Role = normalized.Role;
        assignment.Instructions = normalized.Instructions;
        assignment.ScheduledStart = normalized.ScheduledStart;
        assignment.ScheduledEnd = normalized.ScheduledEnd;
        Touch(assignment, actorId.Value);
        await db.SaveChangesAsync(cancellationToken);

        await audit.WriteAsync(
            principal,
            "UPDATE",
            PermissionResources.ServiceAssignment,
            assignment.Id.ToString(),
            $"mengubah Service Assignment #{assignment.SequenceNumber} pada Work Order {normalized.WorkOrderNumber}.",
            before,
            Snapshot(assignment),
            cancellationToken: cancellationToken);
        return Success(assignment);
    }

    public async Task<ServiceAssignmentResult> ChangeStatusAsync(
        ChangeServiceAssignmentStatusCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default)
    {
        if (!await CanAsync(principal, PermissionActions.Edit))
        {
            return ServiceAssignmentResult.Failure(
                "Tidak memiliki akses mengubah status Service Assignment.");
        }
        var actorId = ActorId(principal);
        if (!actorId.HasValue)
        {
            return ServiceAssignmentResult.Failure("Identitas actor tidak valid.");
        }
        var assignment = await LoadAsync(command.AssignmentId, cancellationToken);
        if (assignment is null)
        {
            return ServiceAssignmentResult.Failure(
                "Service Assignment tidak ditemukan.");
        }
        if (assignment.Version != command.BaseVersion)
        {
            return VersionConflict(assignment);
        }
        var workOrder = await db.WorkOrders.AsNoTracking()
            .SingleOrDefaultAsync(
                x => x.Id == assignment.WorkOrderId && !x.IsDeleted,
                cancellationToken);
        if (workOrder is null || WorkOrderStatuses.IsTerminal(workOrder.Status))
        {
            return ServiceAssignmentResult.Failure(
                "Work Order parent tidak aktif untuk perubahan assignment.");
        }

        string targetStatus;
        try
        {
            targetStatus = RequiredAllowed(
                command.Status,
                ServiceAssignmentStatuses.All,
                "Status");
        }
        catch (InvalidOperationException exception)
        {
            return ServiceAssignmentResult.Failure(exception.Message);
        }
        if (!IsValidTransition(assignment.Status, targetStatus))
        {
            return ServiceAssignmentResult.Failure(
                $"Perubahan status Service Assignment {assignment.Status} ke {targetStatus} tidak valid.");
        }
        if (targetStatus == ServiceAssignmentStatuses.Accepted &&
            workOrder.Status == WorkOrderStatuses.Draft)
        {
            return ServiceAssignmentResult.Failure(
                "Assignment baru dapat diterima setelah Work Order dijadwalkan.");
        }
        if (targetStatus is ServiceAssignmentStatuses.InProgress or
                ServiceAssignmentStatuses.Completed &&
            workOrder.Status != WorkOrderStatuses.InProgress)
        {
            return ServiceAssignmentResult.Failure(
                "Assignment hanya dapat dimulai/diselesaikan saat Work Order In Progress.");
        }

        var outcomeNote = Clean(command.OutcomeNote, 2000);
        if (targetStatus is ServiceAssignmentStatuses.Completed or
                ServiceAssignmentStatuses.Declined or
                ServiceAssignmentStatuses.Cancelled &&
            string.IsNullOrWhiteSpace(outcomeNote))
        {
            return ServiceAssignmentResult.Failure(
                "Outcome note wajib diisi untuk Completed/Declined/Cancelled.");
        }

        var before = Snapshot(assignment);
        assignment.Status = targetStatus;
        if (targetStatus == ServiceAssignmentStatuses.InProgress &&
            assignment.ActualStart is null)
        {
            assignment.ActualStart = DateTime.UtcNow;
        }
        if (ServiceAssignmentStatuses.IsTerminal(targetStatus))
        {
            assignment.OutcomeNote = outcomeNote;
            assignment.ActualEnd = DateTime.UtcNow;
        }
        Touch(assignment, actorId.Value);
        await db.SaveChangesAsync(cancellationToken);

        await audit.WriteAsync(
            principal,
            "CHANGE_STATUS",
            PermissionResources.ServiceAssignment,
            assignment.Id.ToString(),
            $"mengubah status Service Assignment #{assignment.SequenceNumber} ke {targetStatus}.",
            before,
            Snapshot(assignment),
            cancellationToken: cancellationToken);
        return Success(assignment);
    }

    private async Task<NormalizedAssignment> NormalizeAsync(
        Guid workOrderId,
        Guid technicianUserId,
        string? role,
        string? instructions,
        DateTime scheduledStart,
        DateTime scheduledEnd,
        Guid? currentAssignmentId,
        CancellationToken cancellationToken)
    {
        var workOrder = await db.WorkOrders.AsNoTracking()
            .SingleOrDefaultAsync(
                x => x.Id == workOrderId && !x.IsDeleted,
                cancellationToken);
        if (workOrder is null || WorkOrderStatuses.IsTerminal(workOrder.Status))
        {
            throw new InvalidOperationException(
                "Service Assignment wajib menunjuk Work Order aktif.");
        }
        if (!await db.Users.AsNoTracking().AnyAsync(
                x => x.Id == technicianUserId && x.Status == UserStatuses.Active,
                cancellationToken))
        {
            throw new InvalidOperationException("Technician wajib user aktif.");
        }
        scheduledStart = (await BusinessDateClock.CompanyToUtcAsync(db, scheduledStart, cancellationToken))!.Value;
        scheduledEnd = (await BusinessDateClock.CompanyToUtcAsync(db, scheduledEnd, cancellationToken))!.Value;
        if (scheduledEnd <= scheduledStart)
        {
            throw new InvalidOperationException(
                "Scheduled End harus setelah Scheduled Start.");
        }
        if (workOrder.ScheduledStart.HasValue &&
            (scheduledStart < workOrder.ScheduledStart.Value ||
             scheduledEnd > workOrder.ScheduledEnd!.Value))
        {
            throw new InvalidOperationException(
                "Jadwal Service Assignment harus berada dalam jadwal Work Order.");
        }
        if (await db.ServiceAssignments.AsNoTracking().AnyAsync(
                x => x.WorkOrderId == workOrderId &&
                     x.TechnicianUserId == technicianUserId &&
                     !x.IsDeleted &&
                     x.Status != ServiceAssignmentStatuses.Completed &&
                     x.Status != ServiceAssignmentStatuses.Declined &&
                     x.Status != ServiceAssignmentStatuses.Cancelled &&
                     (!currentAssignmentId.HasValue || x.Id != currentAssignmentId.Value),
                cancellationToken))
        {
            throw new InvalidOperationException(
                "Technician sudah memiliki assignment aktif pada Work Order ini.");
        }

        return new NormalizedAssignment(
            workOrderId,
            workOrder.Number,
            technicianUserId,
            RequiredAllowed(role, ServiceAssignmentRoles.All, "Role"),
            Required(instructions, "Instructions", 2000),
            scheduledStart,
            scheduledEnd);
    }

    private async Task<ServiceAssignment?> LoadAsync(
        Guid id,
        CancellationToken cancellationToken) =>
        await db.ServiceAssignments.SingleOrDefaultAsync(
            x => x.Id == id && !x.IsDeleted,
            cancellationToken);

    private async Task<bool> CanAsync(
        ClaimsPrincipal principal,
        string action) =>
        await permissionChecker.HasPermissionAsync(
            principal,
            PermissionResources.ServiceAssignment,
            action);

    private static bool IsValidTransition(string current, string target) =>
        current switch
        {
            ServiceAssignmentStatuses.Assigned => target is
                ServiceAssignmentStatuses.Accepted or
                ServiceAssignmentStatuses.Declined or
                ServiceAssignmentStatuses.Cancelled,
            ServiceAssignmentStatuses.Accepted => target is
                ServiceAssignmentStatuses.InProgress or
                ServiceAssignmentStatuses.Cancelled,
            ServiceAssignmentStatuses.InProgress => target is
                ServiceAssignmentStatuses.Completed or
                ServiceAssignmentStatuses.Cancelled,
            _ => false
        };

    private static Guid? ActorId(ClaimsPrincipal principal)
    {
        var value = principal.FindFirstValue(ClaimTypes.NameIdentifier);
        return Guid.TryParse(value, out var id) ? id : null;
    }

    private static ServiceAssignmentResult VersionConflict(
        ServiceAssignment assignment) =>
        ServiceAssignmentResult.Failure(
            $"VERSION_CONFLICT: Service Assignment sudah berubah. Version saat ini {assignment.Version}.");

    private static ServiceAssignmentResult Success(ServiceAssignment assignment) =>
        ServiceAssignmentResult.Success(
            assignment.Id,
            assignment.SequenceNumber,
            assignment.Version);

    private static void Touch(ServiceAssignment assignment, Guid actorId)
    {
        assignment.UpdatedAt = DateTime.UtcNow;
        assignment.UpdatedBy = actorId;
        assignment.Version++;
    }

    private static string Required(string? value, string name, int maxLength)
    {
        var cleaned = Clean(value, maxLength);
        if (string.IsNullOrWhiteSpace(cleaned))
        {
            throw new InvalidOperationException($"{name} wajib diisi.");
        }
        return cleaned;
    }

    private static string RequiredAllowed(
        string? value,
        IReadOnlyCollection<string> allowed,
        string name)
    {
        var cleaned = Required(value, name, 50);
        if (!allowed.Contains(cleaned))
        {
            throw new InvalidOperationException($"{name} tidak valid.");
        }
        return cleaned;
    }

    private static string? Clean(string? value, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }
        var trimmed = value.Trim();
        return trimmed.Length <= maxLength ? trimmed : trimmed[..maxLength];
    }

    private static object Snapshot(ServiceAssignment assignment) => new
    {
        assignment.Id,
        assignment.WorkOrderId,
        assignment.TechnicianUserId,
        assignment.SequenceNumber,
        assignment.Role,
        assignment.Status,
        assignment.ScheduledStart,
        assignment.ScheduledEnd,
        assignment.ActualStart,
        assignment.ActualEnd,
        assignment.OutcomeNote,
        assignment.Version
    };

    private sealed record NormalizedAssignment(
        Guid WorkOrderId,
        string WorkOrderNumber,
        Guid TechnicianUserId,
        string Role,
        string Instructions,
        DateTime ScheduledStart,
        DateTime ScheduledEnd);
}
