using System.Net.Mail;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Service;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;
using SOPMODEL.Entities;
using SOPMODEL.Entities.MasterData;
using SOPMODEL.Entities.Service;

namespace SOPDB.Service;

public sealed class ServiceCaseService(
    ApplicationDbContext db,
    IPermissionChecker permissionChecker,
    TransactionNumberService numberService,
    AuditService audit) : IServiceCaseService
{
    public const string CaseDocumentType = "SERVICE_CASE";

    public async Task<ServiceCaseResult> CreateAsync(
        CreateServiceCaseCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default)
    {
        if (!await CanAsync(principal, PermissionActions.Create))
        {
            return ServiceCaseResult.Failure(
                "Tidak memiliki akses membuat Case.");
        }
        var actorId = ActorId(principal);
        if (!actorId.HasValue)
        {
            return ServiceCaseResult.Failure("Identitas actor tidak valid.");
        }

        NormalizedCase normalized;
        try
        {
            normalized = await NormalizeAsync(
                command.BusinessPartnerId,
                command.OwnerUserId,
                command.Subject,
                command.Description,
                command.Priority,
                command.Origin,
                command.ContactName,
                command.ContactEmail,
                command.ContactPhone,
                command.TargetResolutionAt,
                null,
                null,
                cancellationToken);
        }
        catch (InvalidOperationException exception)
        {
            return ServiceCaseResult.Failure(exception.Message);
        }

        string customData;
        try
        {
            customData = NormalizeJsonObject(command.CustomData);
        }
        catch (InvalidOperationException exception)
        {
            return ServiceCaseResult.Failure(exception.Message);
        }

        var now = DateTime.UtcNow;
        var serviceCase = new ServiceCase
        {
            BusinessPartnerId = normalized.BusinessPartnerId,
            OwnerUserId = normalized.OwnerUserId,
            Number = await numberService.NextAsync(
                CaseDocumentType,
                "CASE",
                5),
            Subject = normalized.Subject,
            Description = normalized.Description,
            Status = ServiceCaseStatuses.New,
            Priority = normalized.Priority,
            Origin = normalized.Origin,
            ContactName = normalized.ContactName,
            ContactEmail = normalized.ContactEmail,
            ContactPhone = normalized.ContactPhone,
            TargetResolutionAt = normalized.TargetResolutionAt,
            CustomData = customData,
            ReportedAt = now,
            CreatedAt = now,
            CreatedBy = actorId.Value,
            UpdatedAt = now,
            UpdatedBy = actorId.Value
        };
        db.ServiceCases.Add(serviceCase);
        await db.SaveChangesAsync(cancellationToken);

        await audit.WriteAsync(
            principal,
            "CREATE",
            PermissionResources.Case,
            serviceCase.Id.ToString(),
            $"membuat Case {serviceCase.Number}.",
            after: Snapshot(serviceCase),
            cancellationToken: cancellationToken);
        return Success(serviceCase);
    }

    public async Task<ServiceCaseResult> UpdateAsync(
        UpdateServiceCaseCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default)
    {
        if (!await CanAsync(principal, PermissionActions.Edit))
        {
            return ServiceCaseResult.Failure(
                "Tidak memiliki akses mengubah Case.");
        }
        var actorId = ActorId(principal);
        if (!actorId.HasValue)
        {
            return ServiceCaseResult.Failure("Identitas actor tidak valid.");
        }
        var serviceCase = await LoadAsync(command.CaseId, cancellationToken);
        if (serviceCase is null)
        {
            return ServiceCaseResult.Failure("Case tidak ditemukan.");
        }
        if (serviceCase.Version != command.BaseVersion)
        {
            return VersionConflict(serviceCase);
        }
        if (ServiceCaseStatuses.IsTerminal(serviceCase.Status))
        {
            return ServiceCaseResult.Failure(
                "Case Closed/Cancelled tidak dapat diubah.");
        }

        NormalizedCase normalized;
        try
        {
            normalized = await NormalizeAsync(
                command.BusinessPartnerId,
                serviceCase.OwnerUserId,
                command.Subject,
                command.Description,
                command.Priority,
                command.Origin,
                command.ContactName,
                command.ContactEmail,
                command.ContactPhone,
                command.TargetResolutionAt,
                serviceCase.Id,
                serviceCase.ReportedAt,
                cancellationToken);
        }
        catch (InvalidOperationException exception)
        {
            return ServiceCaseResult.Failure(exception.Message);
        }

        var before = Snapshot(serviceCase);
        serviceCase.BusinessPartnerId = normalized.BusinessPartnerId;
        serviceCase.Subject = normalized.Subject;
        serviceCase.Description = normalized.Description;
        serviceCase.Priority = normalized.Priority;
        serviceCase.Origin = normalized.Origin;
        serviceCase.ContactName = normalized.ContactName;
        serviceCase.ContactEmail = normalized.ContactEmail;
        serviceCase.ContactPhone = normalized.ContactPhone;
        serviceCase.TargetResolutionAt = normalized.TargetResolutionAt;
        Touch(serviceCase, actorId.Value);
        await db.SaveChangesAsync(cancellationToken);

        await audit.WriteAsync(
            principal,
            "UPDATE",
            PermissionResources.Case,
            serviceCase.Id.ToString(),
            $"mengubah detail Case {serviceCase.Number}.",
            before,
            Snapshot(serviceCase),
            cancellationToken: cancellationToken);
        return Success(serviceCase);
    }

    public async Task<ServiceCaseResult> ChangeStatusAsync(
        ChangeServiceCaseStatusCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default)
    {
        if (!await CanAsync(principal, PermissionActions.Edit))
        {
            return ServiceCaseResult.Failure(
                "Tidak memiliki akses mengubah status Case.");
        }
        var actorId = ActorId(principal);
        if (!actorId.HasValue)
        {
            return ServiceCaseResult.Failure("Identitas actor tidak valid.");
        }
        var serviceCase = await LoadAsync(command.CaseId, cancellationToken);
        if (serviceCase is null)
        {
            return ServiceCaseResult.Failure("Case tidak ditemukan.");
        }
        if (serviceCase.Version != command.BaseVersion)
        {
            return VersionConflict(serviceCase);
        }

        string targetStatus;
        try
        {
            targetStatus = RequiredAllowed(
                command.Status,
                ServiceCaseStatuses.All,
                "Status");
        }
        catch (InvalidOperationException exception)
        {
            return ServiceCaseResult.Failure(exception.Message);
        }
        if (!IsValidTransition(serviceCase.Status, targetStatus))
        {
            return ServiceCaseResult.Failure(
                $"Perubahan status Case {serviceCase.Status} ke {targetStatus} tidak valid.");
        }
        if (targetStatus is ServiceCaseStatuses.Resolved or
                ServiceCaseStatuses.Closed or
                ServiceCaseStatuses.Cancelled &&
            await db.WorkOrders.AsNoTracking().AnyAsync(
                x => x.ServiceCaseId == serviceCase.Id &&
                     !x.IsDeleted &&
                     x.Status != WorkOrderStatuses.Completed &&
                     x.Status != WorkOrderStatuses.Cancelled,
                cancellationToken))
        {
            return ServiceCaseResult.Failure(
                "Semua Work Order aktif harus Completed/Cancelled sebelum Case diselesaikan.");
        }

        var note = Clean(command.ResolutionNote, 2000);
        if (targetStatus is ServiceCaseStatuses.Resolved or
                ServiceCaseStatuses.Closed or
                ServiceCaseStatuses.Cancelled &&
            string.IsNullOrWhiteSpace(note) &&
            string.IsNullOrWhiteSpace(serviceCase.ResolutionNote))
        {
            return ServiceCaseResult.Failure(
                "Resolution/closure note wajib diisi untuk menyelesaikan atau membatalkan Case.");
        }

        var before = Snapshot(serviceCase);
        var now = DateTime.UtcNow;
        serviceCase.Status = targetStatus;
        if (targetStatus == ServiceCaseStatuses.Resolved)
        {
            serviceCase.ResolutionNote = note;
            serviceCase.ResolvedAt = now;
            serviceCase.ResolvedBy = actorId.Value;
            serviceCase.ClosedAt = null;
            serviceCase.ClosedBy = null;
        }
        else if (targetStatus == ServiceCaseStatuses.Closed)
        {
            serviceCase.ResolutionNote = note ?? serviceCase.ResolutionNote;
            serviceCase.ClosedAt = now;
            serviceCase.ClosedBy = actorId.Value;
        }
        else if (targetStatus == ServiceCaseStatuses.Cancelled)
        {
            serviceCase.ResolutionNote = note;
            serviceCase.ClosedAt = now;
            serviceCase.ClosedBy = actorId.Value;
        }
        else if (targetStatus == ServiceCaseStatuses.InProgress &&
                 before.Status == ServiceCaseStatuses.Resolved)
        {
            serviceCase.ResolutionNote = null;
            serviceCase.ResolvedAt = null;
            serviceCase.ResolvedBy = null;
            serviceCase.ClosedAt = null;
            serviceCase.ClosedBy = null;
        }
        Touch(serviceCase, actorId.Value);
        await db.SaveChangesAsync(cancellationToken);

        await audit.WriteAsync(
            principal,
            "CHANGE_STATUS",
            PermissionResources.Case,
            serviceCase.Id.ToString(),
            $"mengubah status Case {serviceCase.Number} ke {targetStatus}.",
            before,
            Snapshot(serviceCase),
            cancellationToken: cancellationToken);
        return Success(serviceCase);
    }

    public async Task<ServiceCaseResult> TransferOwnerAsync(
        TransferServiceCaseOwnerCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default)
    {
        if (!await CanAsync(principal, PermissionActions.Edit))
        {
            return ServiceCaseResult.Failure(
                "Tidak memiliki akses memindahkan owner Case.");
        }
        var actorId = ActorId(principal);
        if (!actorId.HasValue)
        {
            return ServiceCaseResult.Failure("Identitas actor tidak valid.");
        }
        var serviceCase = await LoadAsync(command.CaseId, cancellationToken);
        if (serviceCase is null)
        {
            return ServiceCaseResult.Failure("Case tidak ditemukan.");
        }
        if (serviceCase.Version != command.BaseVersion)
        {
            return VersionConflict(serviceCase);
        }
        if (ServiceCaseStatuses.IsTerminal(serviceCase.Status))
        {
            return ServiceCaseResult.Failure(
                "Owner Case Closed/Cancelled tidak dapat dipindahkan.");
        }
        if (!await IsActiveUserAsync(command.NewOwnerUserId, cancellationToken))
        {
            return ServiceCaseResult.Failure("Owner baru wajib user aktif.");
        }
        if (command.NewOwnerUserId == serviceCase.OwnerUserId)
        {
            return ServiceCaseResult.Failure("Owner baru masih sama dengan owner saat ini.");
        }

        var before = Snapshot(serviceCase);
        serviceCase.OwnerUserId = command.NewOwnerUserId;
        Touch(serviceCase, actorId.Value);
        await db.SaveChangesAsync(cancellationToken);

        await audit.WriteAsync(
            principal,
            "TRANSFER_OWNER",
            PermissionResources.Case,
            serviceCase.Id.ToString(),
            $"memindahkan owner Case {serviceCase.Number}.",
            before,
            new
            {
                Case = Snapshot(serviceCase),
                Reason = Clean(command.Reason, 500)
            },
            cancellationToken: cancellationToken);
        return Success(serviceCase);
    }

    private async Task<NormalizedCase> NormalizeAsync(
        Guid businessPartnerId,
        Guid ownerUserId,
        string? subject,
        string? description,
        string? priority,
        string? origin,
        string? contactName,
        string? contactEmail,
        string? contactPhone,
        DateTime? targetResolutionAt,
        Guid? currentCaseId,
        DateTime? reportedAt,
        CancellationToken cancellationToken)
    {
        if (!await db.BusinessPartners.AsNoTracking().AnyAsync(
                x => x.Id == businessPartnerId &&
                     x.IsActive &&
                     (x.PartnerType == "Customer" ||
                      x.PartnerType == "Both" ||
                      x.PartnerType == "Prospect"),
                cancellationToken))
        {
            throw new InvalidOperationException(
                "Case wajib menunjuk Business Partner customer/prospect aktif.");
        }
        if (!await IsActiveUserAsync(ownerUserId, cancellationToken))
        {
            throw new InvalidOperationException("Owner Case wajib user aktif.");
        }

        var normalizedSubject = Required(subject, "Subject", 200);
        var duplicateSubjects = await db.ServiceCases.AsNoTracking()
            .Where(x =>
                x.BusinessPartnerId == businessPartnerId &&
                !x.IsDeleted &&
                ServiceCaseStatuses.OpenStatuses.Contains(x.Status) &&
                (!currentCaseId.HasValue || x.Id != currentCaseId.Value))
            .Select(x => x.Subject)
            .ToListAsync(cancellationToken);
        if (duplicateSubjects.Any(x => x.Equals(
                normalizedSubject,
                StringComparison.OrdinalIgnoreCase)))
        {
            throw new InvalidOperationException(
                "Case aktif dengan subject yang sama untuk Business Partner ini sudah ada.");
        }

        var normalizedEmail = Clean(contactEmail, 254)?.ToLowerInvariant();
        if (normalizedEmail is not null &&
            !MailAddress.TryCreate(normalizedEmail, out _))
        {
            throw new InvalidOperationException("Email contact tidak valid.");
        }
        targetResolutionAt = await BusinessDateClock.CompanyToUtcAsync(db, targetResolutionAt, cancellationToken);
        if (targetResolutionAt.HasValue &&
            targetResolutionAt.Value <= (reportedAt ?? DateTime.UtcNow))
        {
            throw new InvalidOperationException(
                "Target Resolution harus setelah waktu Case dilaporkan.");
        }

        return new NormalizedCase(
            businessPartnerId,
            ownerUserId,
            normalizedSubject,
            Required(description, "Description", 4000),
            RequiredAllowed(priority, ServiceCasePriorities.All, "Priority"),
            RequiredAllowed(origin, ServiceCaseOrigins.All, "Origin"),
            Clean(contactName, 150),
            normalizedEmail,
            Clean(contactPhone, 50),
            targetResolutionAt);
    }

    private async Task<bool> IsActiveUserAsync(
        Guid userId,
        CancellationToken cancellationToken) =>
        await db.Users.AsNoTracking().AnyAsync(
            x => x.Id == userId && x.Status == UserStatuses.Active,
            cancellationToken);

    private async Task<ServiceCase?> LoadAsync(
        Guid id,
        CancellationToken cancellationToken) =>
        await db.ServiceCases.SingleOrDefaultAsync(
            x => x.Id == id && !x.IsDeleted,
            cancellationToken);

    private async Task<bool> CanAsync(
        ClaimsPrincipal principal,
        string action) =>
        await permissionChecker.HasPermissionAsync(
            principal,
            PermissionResources.Case,
            action);

    private static bool IsValidTransition(string current, string target) =>
        current switch
        {
            ServiceCaseStatuses.New => target is
                ServiceCaseStatuses.InProgress or
                ServiceCaseStatuses.OnHold or
                ServiceCaseStatuses.Resolved or
                ServiceCaseStatuses.Cancelled,
            ServiceCaseStatuses.InProgress => target is
                ServiceCaseStatuses.OnHold or
                ServiceCaseStatuses.Resolved or
                ServiceCaseStatuses.Cancelled,
            ServiceCaseStatuses.OnHold => target is
                ServiceCaseStatuses.InProgress or
                ServiceCaseStatuses.Resolved or
                ServiceCaseStatuses.Cancelled,
            ServiceCaseStatuses.Resolved => target is
                ServiceCaseStatuses.InProgress or
                ServiceCaseStatuses.Closed,
            _ => false
        };

    private static Guid? ActorId(ClaimsPrincipal principal)
    {
        var value = principal.FindFirstValue(ClaimTypes.NameIdentifier);
        return Guid.TryParse(value, out var id) ? id : null;
    }

    private static ServiceCaseResult VersionConflict(ServiceCase serviceCase) =>
        ServiceCaseResult.Failure(
            $"VERSION_CONFLICT: Case sudah berubah. Version saat ini {serviceCase.Version}.");

    private static ServiceCaseResult Success(ServiceCase serviceCase) =>
        ServiceCaseResult.Success(
            serviceCase.Id,
            serviceCase.Number,
            serviceCase.Version);

    private static void Touch(ServiceCase serviceCase, Guid actorId)
    {
        serviceCase.UpdatedAt = DateTime.UtcNow;
        serviceCase.UpdatedBy = actorId;
        serviceCase.Version++;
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

    private static string NormalizeJsonObject(string? json)
    {
        var candidate = string.IsNullOrWhiteSpace(json) ? "{}" : json.Trim();
        try
        {
            using var document = JsonDocument.Parse(candidate);
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                throw new InvalidOperationException(
                    "Custom Data harus berupa object JSON.");
            }
            return document.RootElement.GetRawText();
        }
        catch (JsonException)
        {
            throw new InvalidOperationException("Custom Data harus berupa JSON valid.");
        }
    }

    private static CaseSnapshot Snapshot(ServiceCase serviceCase) => new(
        serviceCase.Id,
        serviceCase.Number,
        serviceCase.BusinessPartnerId,
        serviceCase.OwnerUserId,
        serviceCase.Subject,
        serviceCase.Status,
        serviceCase.Priority,
        serviceCase.Origin,
        serviceCase.ContactName,
        serviceCase.ContactEmail,
        serviceCase.ContactPhone,
        serviceCase.ReportedAt,
        serviceCase.TargetResolutionAt,
        serviceCase.ResolvedAt,
        serviceCase.ClosedAt,
        serviceCase.ResolutionNote,
        serviceCase.Version);

    private sealed record NormalizedCase(
        Guid BusinessPartnerId,
        Guid OwnerUserId,
        string Subject,
        string Description,
        string Priority,
        string Origin,
        string? ContactName,
        string? ContactEmail,
        string? ContactPhone,
        DateTime? TargetResolutionAt);

    private sealed record CaseSnapshot(
        Guid Id,
        string Number,
        Guid BusinessPartnerId,
        Guid OwnerUserId,
        string Subject,
        string Status,
        string Priority,
        string Origin,
        string? ContactName,
        string? ContactEmail,
        string? ContactPhone,
        DateTime ReportedAt,
        DateTime? TargetResolutionAt,
        DateTime? ResolvedAt,
        DateTime? ClosedAt,
        string? ResolutionNote,
        long Version);
}
