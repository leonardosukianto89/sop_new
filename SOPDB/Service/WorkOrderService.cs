using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Service;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Service;

namespace SOPDB.Service;

public sealed class WorkOrderService(
    ApplicationDbContext db,
    IPermissionChecker permissionChecker,
    TransactionNumberService numberService,
    AuditService audit) : IWorkOrderService
{
    public const string WorkOrderDocumentType = "WORK_ORDER";

    public async Task<WorkOrderResult> CreateAsync(
        CreateWorkOrderCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default)
    {
        if (!await CanAsync(principal, PermissionActions.Create))
        {
            return WorkOrderResult.Failure(
                "Tidak memiliki akses membuat Work Order.");
        }
        var actorId = ActorId(principal);
        if (!actorId.HasValue)
        {
            return WorkOrderResult.Failure("Identitas actor tidak valid.");
        }

        using var entry = db.BeginTransactionEntry();
        var entryBranch = await db.ResolveTransactionEntryBranchAsync(command.BranchId, principal,
            PermissionResources.WorkOrder, cancellationToken);
        if (entryBranch == Guid.Empty)
            return WorkOrderResult.Failure("Pilih Branch yang diizinkan atau atur Default Branch pada profil User.");
        command = command with { BranchId = entryBranch };

        NormalizedWorkOrder normalized;
        try
        {
            normalized = await NormalizeAsync(
                command.ServiceCaseId,
                command.BranchId,
                command.OwnerUserId,
                command.Subject,
                command.Description,
                command.WorkType,
                command.Priority,
                command.ServiceAddress,
                command.ScheduledStart,
                command.ScheduledEnd,
                null,
                cancellationToken);
        }
        catch (InvalidOperationException exception)
        {
            return WorkOrderResult.Failure(exception.Message);
        }
        var now = DateTime.UtcNow;
        var workOrder = new WorkOrder
        {
            ServiceCaseId = normalized.ServiceCaseId,
            BranchId = normalized.BranchId,
            OwnerUserId = normalized.OwnerUserId,
            Number = await numberService.NextAsync(
                WorkOrderDocumentType,
                "WO",
                5),
            Subject = normalized.Subject,
            Description = normalized.Description,
            WorkType = normalized.WorkType,
            Status = WorkOrderStatuses.Draft,
            Priority = normalized.Priority,
            ServiceAddress = normalized.ServiceAddress,
            ScheduledStart = normalized.ScheduledStart,
            ScheduledEnd = normalized.ScheduledEnd,
            CreatedAt = now,
            CreatedBy = actorId.Value,
            UpdatedAt = now,
            UpdatedBy = actorId.Value
        };
        db.WorkOrders.Add(workOrder);
        await db.SaveChangesAsync(cancellationToken);

        await audit.WriteAsync(
            principal,
            "CREATE",
            PermissionResources.WorkOrder,
            workOrder.Id.ToString(),
            $"membuat Work Order {workOrder.Number} untuk Case {normalized.CaseNumber}.",
            after: Snapshot(workOrder),
            cancellationToken: cancellationToken);
        return Success(workOrder);
    }

    public async Task<WorkOrderResult> UpdateAsync(
        UpdateWorkOrderCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default)
    {
        if (!await CanAsync(principal, PermissionActions.Edit))
        {
            return WorkOrderResult.Failure(
                "Tidak memiliki akses mengubah Work Order.");
        }
        var actorId = ActorId(principal);
        if (!actorId.HasValue)
        {
            return WorkOrderResult.Failure("Identitas actor tidak valid.");
        }
        var workOrder = await LoadAsync(command.WorkOrderId, cancellationToken);
        if (workOrder is null)
        {
            return WorkOrderResult.Failure("Work Order tidak ditemukan.");
        }
        if (workOrder.Version != command.BaseVersion)
        {
            return VersionConflict(workOrder);
        }
        if (WorkOrderStatuses.IsTerminal(workOrder.Status))
        {
            return WorkOrderResult.Failure(
                "Work Order Completed/Cancelled tidak dapat diubah.");
        }

        NormalizedWorkOrder normalized;
        try
        {
            normalized = await NormalizeAsync(
                workOrder.ServiceCaseId,
                command.BranchId,
                command.OwnerUserId,
                command.Subject,
                command.Description,
                command.WorkType,
                command.Priority,
                command.ServiceAddress,
                command.ScheduledStart,
                command.ScheduledEnd,
                workOrder.Id,
                cancellationToken);
        }
        catch (InvalidOperationException exception)
        {
            return WorkOrderResult.Failure(exception.Message);
        }
        if (normalized.ScheduledStart.HasValue &&
            await db.ServiceAssignments.AsNoTracking().AnyAsync(
                x => x.WorkOrderId == workOrder.Id &&
                     !x.IsDeleted &&
                     (x.ScheduledStart < normalized.ScheduledStart.Value ||
                      x.ScheduledEnd > normalized.ScheduledEnd!.Value),
                cancellationToken))
        {
            return WorkOrderResult.Failure(
                "Jadwal Work Order harus mencakup seluruh Service Assignment.");
        }

        var before = Snapshot(workOrder);
        workOrder.BranchId = normalized.BranchId;
        workOrder.OwnerUserId = normalized.OwnerUserId;
        workOrder.Subject = normalized.Subject;
        workOrder.Description = normalized.Description;
        workOrder.WorkType = normalized.WorkType;
        workOrder.Priority = normalized.Priority;
        workOrder.ServiceAddress = normalized.ServiceAddress;
        workOrder.ScheduledStart = normalized.ScheduledStart;
        workOrder.ScheduledEnd = normalized.ScheduledEnd;
        Touch(workOrder, actorId.Value);
        await db.SaveChangesAsync(cancellationToken);

        await audit.WriteAsync(
            principal,
            "UPDATE",
            PermissionResources.WorkOrder,
            workOrder.Id.ToString(),
            $"mengubah detail Work Order {workOrder.Number}.",
            before,
            Snapshot(workOrder),
            cancellationToken: cancellationToken);
        return Success(workOrder);
    }

    public async Task<WorkOrderResult> ChangeStatusAsync(
        ChangeWorkOrderStatusCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default)
    {
        if (!await CanAsync(principal, PermissionActions.Edit))
        {
            return WorkOrderResult.Failure(
                "Tidak memiliki akses mengubah status Work Order.");
        }
        var actorId = ActorId(principal);
        if (!actorId.HasValue)
        {
            return WorkOrderResult.Failure("Identitas actor tidak valid.");
        }
        var workOrder = await LoadAsync(command.WorkOrderId, cancellationToken);
        if (workOrder is null)
        {
            return WorkOrderResult.Failure("Work Order tidak ditemukan.");
        }
        if (workOrder.Version != command.BaseVersion)
        {
            return VersionConflict(workOrder);
        }

        string targetStatus;
        try
        {
            targetStatus = RequiredAllowed(
                command.Status,
                WorkOrderStatuses.All,
                "Status");
        }
        catch (InvalidOperationException exception)
        {
            return WorkOrderResult.Failure(exception.Message);
        }
        if (!IsValidTransition(workOrder.Status, targetStatus))
        {
            return WorkOrderResult.Failure(
                $"Perubahan status Work Order {workOrder.Status} ke {targetStatus} tidak valid.");
        }
        if (targetStatus == WorkOrderStatuses.Scheduled &&
            (!workOrder.ScheduledStart.HasValue || !workOrder.ScheduledEnd.HasValue))
        {
            return WorkOrderResult.Failure(
                "Scheduled Start dan Scheduled End wajib diisi sebelum Work Order dijadwalkan.");
        }
        if (targetStatus == WorkOrderStatuses.Scheduled &&
            !await db.ServiceAssignments.AsNoTracking().AnyAsync(
                x => x.WorkOrderId == workOrder.Id &&
                     !x.IsDeleted &&
                     x.Status != ServiceAssignmentStatuses.Declined &&
                     x.Status != ServiceAssignmentStatuses.Cancelled,
                cancellationToken))
        {
            return WorkOrderResult.Failure(
                "Minimal satu Service Assignment aktif wajib tersedia sebelum Work Order dijadwalkan.");
        }
        if (targetStatus == WorkOrderStatuses.Scheduled &&
            !await db.WorkOrderLineItems.AsNoTracking().AnyAsync(
                x => x.WorkOrderId == workOrder.Id &&
                     !x.IsDeleted &&
                     x.Status == WorkOrderLineItemStatuses.Planned,
                cancellationToken))
        {
            return WorkOrderResult.Failure(
                "Minimal satu Work Order Line Item Planned wajib tersedia sebelum Work Order dijadwalkan.");
        }
        if (targetStatus == WorkOrderStatuses.InProgress &&
            !await db.ServiceAssignments.AsNoTracking().AnyAsync(
                x => x.WorkOrderId == workOrder.Id &&
                     !x.IsDeleted &&
                     (x.Status == ServiceAssignmentStatuses.Accepted ||
                      x.Status == ServiceAssignmentStatuses.InProgress),
                cancellationToken))
        {
            return WorkOrderResult.Failure(
                "Minimal satu Service Assignment harus Accepted sebelum Work Order dimulai.");
        }
        if (targetStatus == WorkOrderStatuses.OnHold &&
            await db.ServiceAssignments.AsNoTracking().AnyAsync(
                x => x.WorkOrderId == workOrder.Id &&
                     !x.IsDeleted &&
                     x.Status == ServiceAssignmentStatuses.InProgress,
                cancellationToken))
        {
            return WorkOrderResult.Failure(
                "Service Assignment In Progress harus diselesaikan/dibatalkan sebelum Work Order ditahan.");
        }
        if (targetStatus == WorkOrderStatuses.OnHold &&
            await db.WorkOrderLineItems.AsNoTracking().AnyAsync(
                x => x.WorkOrderId == workOrder.Id &&
                     !x.IsDeleted &&
                     x.Status == WorkOrderLineItemStatuses.InProgress,
                cancellationToken))
        {
            return WorkOrderResult.Failure(
                "Line Item In Progress harus diselesaikan/dibatalkan sebelum Work Order ditahan.");
        }
        if (targetStatus is WorkOrderStatuses.Completed or WorkOrderStatuses.Cancelled &&
            await db.ServiceAssignments.AsNoTracking().AnyAsync(
                x => x.WorkOrderId == workOrder.Id &&
                     !x.IsDeleted &&
                     x.Status != ServiceAssignmentStatuses.Completed &&
                     x.Status != ServiceAssignmentStatuses.Declined &&
                     x.Status != ServiceAssignmentStatuses.Cancelled,
                cancellationToken))
        {
            return WorkOrderResult.Failure(
                "Semua Service Assignment harus terminal sebelum Work Order diselesaikan/dibatalkan.");
        }
        if (targetStatus is WorkOrderStatuses.Completed or WorkOrderStatuses.Cancelled &&
            await db.WorkOrderLineItems.AsNoTracking().AnyAsync(
                x => x.WorkOrderId == workOrder.Id &&
                     !x.IsDeleted &&
                     x.Status != WorkOrderLineItemStatuses.Completed &&
                     x.Status != WorkOrderLineItemStatuses.Cancelled,
                cancellationToken))
        {
            return WorkOrderResult.Failure(
                "Semua Work Order Line Item harus terminal sebelum Work Order diselesaikan/dibatalkan.");
        }

        var note = Clean(command.Note, 2000);
        if (targetStatus is WorkOrderStatuses.Completed or WorkOrderStatuses.Cancelled &&
            string.IsNullOrWhiteSpace(note))
        {
            return WorkOrderResult.Failure(
                "Completion note/cancellation reason wajib diisi.");
        }

        var before = Snapshot(workOrder);
        var now = DateTime.UtcNow;
        workOrder.Status = targetStatus;
        if (targetStatus == WorkOrderStatuses.InProgress &&
            workOrder.ActualStart is null)
        {
            workOrder.ActualStart = now;
        }
        else if (targetStatus == WorkOrderStatuses.Completed)
        {
            workOrder.CompletionNote = note;
            workOrder.CompletedAt = now;
            workOrder.CompletedBy = actorId.Value;
        }
        else if (targetStatus == WorkOrderStatuses.Cancelled)
        {
            workOrder.CancellationReason = note;
            workOrder.CancelledAt = now;
            workOrder.CancelledBy = actorId.Value;
        }
        Touch(workOrder, actorId.Value);
        await db.SaveChangesAsync(cancellationToken);

        await audit.WriteAsync(
            principal,
            "CHANGE_STATUS",
            PermissionResources.WorkOrder,
            workOrder.Id.ToString(),
            $"mengubah status Work Order {workOrder.Number} ke {targetStatus}.",
            before,
            Snapshot(workOrder),
            cancellationToken: cancellationToken);
        return Success(workOrder);
    }

    private async Task<NormalizedWorkOrder> NormalizeAsync(
        Guid serviceCaseId,
        Guid branchId,
        Guid ownerUserId,
        string? subject,
        string? description,
        string? workType,
        string? priority,
        string? serviceAddress,
        DateTime? scheduledStart,
        DateTime? scheduledEnd,
        Guid? currentWorkOrderId,
        CancellationToken cancellationToken)
    {
        var serviceCase = await db.ServiceCases.AsNoTracking()
            .SingleOrDefaultAsync(
                x => x.Id == serviceCaseId && !x.IsDeleted,
                cancellationToken);
        if (serviceCase is null ||
            !ServiceCaseStatuses.OpenStatuses.Contains(serviceCase.Status))
        {
            throw new InvalidOperationException(
                "Work Order wajib menunjuk Case aktif yang belum Resolved/Closed/Cancelled.");
        }
        if (!await db.Branches.AsNoTracking().AnyAsync(
                x => x.Id == branchId && x.IsActive,
                cancellationToken))
        {
            throw new InvalidOperationException("Branch Work Order wajib aktif.");
        }
        if (!await db.Users.AsNoTracking().AnyAsync(
                x => x.Id == ownerUserId && x.Status == UserStatuses.Active,
                cancellationToken))
        {
            throw new InvalidOperationException("Owner Work Order wajib user aktif.");
        }

        var normalizedSubject = Required(subject, "Subject", 200);
        var duplicateSubjects = await db.WorkOrders.AsNoTracking()
            .Where(x =>
                x.ServiceCaseId == serviceCaseId &&
                !x.IsDeleted &&
                x.Status != WorkOrderStatuses.Completed &&
                x.Status != WorkOrderStatuses.Cancelled &&
                (!currentWorkOrderId.HasValue || x.Id != currentWorkOrderId.Value))
            .Select(x => x.Subject)
            .ToListAsync(cancellationToken);
        if (duplicateSubjects.Any(x => x.Equals(
                normalizedSubject,
                StringComparison.OrdinalIgnoreCase)))
        {
            throw new InvalidOperationException(
                "Work Order aktif dengan subject yang sama untuk Case ini sudah ada.");
        }
        scheduledStart = await BusinessDateClock.CompanyToUtcAsync(db, scheduledStart, cancellationToken);
        scheduledEnd = await BusinessDateClock.CompanyToUtcAsync(db, scheduledEnd, cancellationToken);
        ValidateSchedule(scheduledStart, scheduledEnd);

        return new NormalizedWorkOrder(
            serviceCaseId,
            serviceCase.Number,
            branchId,
            ownerUserId,
            normalizedSubject,
            Required(description, "Description", 4000),
            RequiredAllowed(workType, WorkOrderTypes.All, "Work Type"),
            RequiredAllowed(priority, ServiceCasePriorities.All, "Priority"),
            Required(serviceAddress, "Service Address", 1000),
            scheduledStart,
            scheduledEnd);
    }

    private static void ValidateSchedule(
        DateTime? scheduledStart,
        DateTime? scheduledEnd)
    {
        if (scheduledStart.HasValue != scheduledEnd.HasValue)
        {
            throw new InvalidOperationException(
                "Scheduled Start dan Scheduled End harus diisi bersamaan.");
        }
        if (scheduledStart.HasValue && scheduledEnd <= scheduledStart)
        {
            throw new InvalidOperationException(
                "Scheduled End harus setelah Scheduled Start.");
        }
    }

    private async Task<WorkOrder?> LoadAsync(
        Guid id,
        CancellationToken cancellationToken) =>
        await db.WorkOrders.SingleOrDefaultAsync(
            x => x.Id == id && !x.IsDeleted,
            cancellationToken);

    private async Task<bool> CanAsync(
        ClaimsPrincipal principal,
        string action) =>
        await permissionChecker.HasPermissionAsync(
            principal,
            PermissionResources.WorkOrder,
            action);

    private static bool IsValidTransition(string current, string target) =>
        current switch
        {
            WorkOrderStatuses.Draft => target is
                WorkOrderStatuses.Scheduled or
                WorkOrderStatuses.Cancelled,
            WorkOrderStatuses.Scheduled => target is
                WorkOrderStatuses.InProgress or
                WorkOrderStatuses.OnHold or
                WorkOrderStatuses.Cancelled,
            WorkOrderStatuses.InProgress => target is
                WorkOrderStatuses.OnHold or
                WorkOrderStatuses.Completed or
                WorkOrderStatuses.Cancelled,
            WorkOrderStatuses.OnHold => target is
                WorkOrderStatuses.Scheduled or
                WorkOrderStatuses.InProgress or
                WorkOrderStatuses.Cancelled,
            _ => false
        };

    private static Guid? ActorId(ClaimsPrincipal principal)
    {
        var value = principal.FindFirstValue(ClaimTypes.NameIdentifier);
        return Guid.TryParse(value, out var id) ? id : null;
    }

    private static WorkOrderResult VersionConflict(WorkOrder workOrder) =>
        WorkOrderResult.Failure(
            $"VERSION_CONFLICT: Work Order sudah berubah. Version saat ini {workOrder.Version}.");

    private static WorkOrderResult Success(WorkOrder workOrder) =>
        WorkOrderResult.Success(
            workOrder.Id,
            workOrder.Number,
            workOrder.Version);

    private static void Touch(WorkOrder workOrder, Guid actorId)
    {
        workOrder.UpdatedAt = DateTime.UtcNow;
        workOrder.UpdatedBy = actorId;
        workOrder.Version++;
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

    private static object Snapshot(WorkOrder workOrder) => new
    {
        workOrder.Id,
        workOrder.Number,
        workOrder.ServiceCaseId,
        workOrder.BranchId,
        workOrder.OwnerUserId,
        workOrder.Subject,
        workOrder.WorkType,
        workOrder.Status,
        workOrder.Priority,
        workOrder.ServiceAddress,
        workOrder.ScheduledStart,
        workOrder.ScheduledEnd,
        workOrder.ActualStart,
        workOrder.CompletedAt,
        workOrder.CancelledAt,
        workOrder.CompletionNote,
        workOrder.CancellationReason,
        workOrder.Version
    };

    private sealed record NormalizedWorkOrder(
        Guid ServiceCaseId,
        string CaseNumber,
        Guid BranchId,
        Guid OwnerUserId,
        string Subject,
        string Description,
        string WorkType,
        string Priority,
        string ServiceAddress,
        DateTime? ScheduledStart,
        DateTime? ScheduledEnd);
}
