using System.Security.Claims;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Crm;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Crm;
using SOPMODEL.Entities.MasterData;

namespace SOPDB.Crm;

public sealed class OpportunityService(
    ApplicationDbContext db,
    IPermissionChecker permissionChecker,
    TransactionNumberService numberService,
    AuditService audit) : IOpportunityService
{
    public const string OpportunityDocumentType = "OPPORTUNITY";

    public async Task<OpportunityResult> CreateAsync(
        CreateOpportunityCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default)
    {
        if (!await CanAsync(principal, PermissionActions.Create))
        {
            return OpportunityResult.Failure(
                "Tidak memiliki akses membuat Opportunity.");
        }
        var actorId = ActorId(principal);
        if (!actorId.HasValue)
        {
            return OpportunityResult.Failure("Identitas actor tidak valid.");
        }

        NormalizedCreate normalized;
        try
        {
            normalized = await NormalizeCreateAsync(
                command,
                cancellationToken);
        }
        catch (InvalidOperationException exception)
        {
            return OpportunityResult.Failure(exception.Message);
        }

        var now = DateTime.UtcNow;
        var opportunity = new Opportunity
        {
            BusinessPartnerId = normalized.BusinessPartnerId,
            OwnerUserId = normalized.OwnerUserId,
            CurrencyId = normalized.CurrencyId,
            Number = await numberService.NextAsync(
                OpportunityDocumentType,
                "OPP",
                4),
            Title = normalized.Title,
            Stage = normalized.Stage,
            Status = OpportunityStatuses.Open,
            Probability = normalized.Probability,
            EstimatedValue = normalized.EstimatedValue,
            ExpectedCloseDate = normalized.ExpectedCloseDate,
            Source = normalized.Source,
            LeadScore = normalized.LeadScore,
            CustomData = normalized.CustomData,
            CreatedAt = now,
            CreatedBy = actorId.Value,
            UpdatedAt = now,
            UpdatedBy = actorId.Value
        };
        db.Opportunities.Add(opportunity);
        await db.SaveChangesAsync(cancellationToken);

        await audit.WriteAsync(
            principal,
            "CREATE",
            PermissionResources.Opportunity,
            opportunity.Id.ToString(),
            $"membuat Opportunity {opportunity.Number}.",
            after: Snapshot(opportunity),
            cancellationToken: cancellationToken);
        return OpportunityResult.Success(
            opportunity.Id,
            opportunity.Number,
            opportunity.Version);
    }

    public async Task<OpportunityResult> UpdateStageAsync(
        UpdateOpportunityStageCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default)
    {
        if (!await CanAsync(principal, PermissionActions.Edit))
        {
            return OpportunityResult.Failure(
                "Tidak memiliki akses mengubah Opportunity.");
        }
        var actorId = ActorId(principal);
        if (!actorId.HasValue)
        {
            return OpportunityResult.Failure("Identitas actor tidak valid.");
        }
        var opportunity = await LoadAsync(
            command.OpportunityId,
            cancellationToken);
        if (opportunity is null)
        {
            return OpportunityResult.Failure("Opportunity tidak ditemukan.");
        }
        if (opportunity.Version != command.BaseVersion)
        {
            return VersionConflict(opportunity);
        }
        if (opportunity.Status != OpportunityStatuses.Open)
        {
            return OpportunityResult.Failure(
                "Stage hanya dapat diubah saat Opportunity masih Open.");
        }
        var stage = RequiredAllowed(
            command.Stage,
            OpportunityStages.OpenStages,
            "Stage");
        if (command.Probability is < 0 or > 100)
        {
            return OpportunityResult.Failure("Probability wajib 0 sampai 100.");
        }

        var before = Snapshot(opportunity);
        opportunity.Stage = stage;
        opportunity.Probability = command.Probability;
        opportunity.ExpectedCloseDate = BusinessDateClock.CalendarDateUtc(command.ExpectedCloseDate);
        Touch(opportunity, actorId.Value);
        await db.SaveChangesAsync(cancellationToken);

        await audit.WriteAsync(
            principal,
            "UPDATE_STAGE",
            PermissionResources.Opportunity,
            opportunity.Id.ToString(),
            $"mengubah stage Opportunity {opportunity.Number} ke {stage}.",
            before,
            Snapshot(opportunity),
            cancellationToken: cancellationToken);
        return OpportunityResult.Success(
            opportunity.Id,
            opportunity.Number,
            opportunity.Version);
    }

    public async Task<OpportunityResult> UpdateDetailsAsync(
        UpdateOpportunityDetailsCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default)
    {
        if (!await CanAsync(principal, PermissionActions.Edit))
        {
            return OpportunityResult.Failure(
                "Tidak memiliki akses edit Opportunity.");
        }
        var actorId = ActorId(principal);
        if (!actorId.HasValue)
        {
            return OpportunityResult.Failure("Identitas actor tidak valid.");
        }
        var opportunity = await LoadAsync(
            command.OpportunityId,
            cancellationToken);
        if (opportunity is null)
        {
            return OpportunityResult.Failure("Opportunity tidak ditemukan.");
        }
        if (opportunity.Version != command.BaseVersion)
        {
            return VersionConflict(opportunity);
        }
        if (opportunity.Status != OpportunityStatuses.Open)
        {
            return OpportunityResult.Failure(
                "Detail Opportunity hanya dapat diedit saat status Open.");
        }

        NormalizedUpdate normalized;
        try
        {
            normalized = await NormalizeUpdateAsync(
                command,
                cancellationToken);
        }
        catch (InvalidOperationException exception)
        {
            return OpportunityResult.Failure(exception.Message);
        }

        var before = Snapshot(opportunity);
        opportunity.BusinessPartnerId = normalized.BusinessPartnerId;
        opportunity.CurrencyId = normalized.CurrencyId;
        opportunity.Title = normalized.Title;
        opportunity.EstimatedValue = normalized.EstimatedValue;
        opportunity.Source = normalized.Source;
        opportunity.LeadScore = normalized.LeadScore;
        Touch(opportunity, actorId.Value);
        await db.SaveChangesAsync(cancellationToken);

        await audit.WriteAsync(
            principal,
            "UPDATE",
            PermissionResources.Opportunity,
            opportunity.Id.ToString(),
            $"mengubah detail Opportunity {opportunity.Number}.",
            before,
            Snapshot(opportunity),
            cancellationToken: cancellationToken);
        return OpportunityResult.Success(
            opportunity.Id,
            opportunity.Number,
            opportunity.Version);
    }

    public async Task<OpportunityResult> CloseAsync(
        CloseOpportunityCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default)
    {
        if (!await CanAsync(principal, PermissionActions.Edit))
        {
            return OpportunityResult.Failure(
                "Tidak memiliki akses menutup Opportunity.");
        }
        var actorId = ActorId(principal);
        if (!actorId.HasValue)
        {
            return OpportunityResult.Failure("Identitas actor tidak valid.");
        }
        var opportunity = await LoadAsync(
            command.OpportunityId,
            cancellationToken);
        if (opportunity is null)
        {
            return OpportunityResult.Failure("Opportunity tidak ditemukan.");
        }
        if (opportunity.Version != command.BaseVersion)
        {
            return VersionConflict(opportunity);
        }
        if (opportunity.Status != OpportunityStatuses.Open)
        {
            return OpportunityResult.Failure(
                "Opportunity hanya dapat ditutup dari status Open.");
        }
        if (string.IsNullOrWhiteSpace(command.Reason) || command.Reason.Trim().Length > 500)
            return OpportunityResult.Failure("Reason wajib diisi dan maksimum 500 karakter.");
        var reason = command.Reason.Trim();

        var before = Snapshot(opportunity);
        opportunity.Status = command.Won
            ? OpportunityStatuses.Won
            : OpportunityStatuses.Lost;
        opportunity.Stage = command.Won
            ? OpportunityStages.Won
            : OpportunityStages.Lost;
        opportunity.Probability = command.Won ? 100 : 0;
        opportunity.WonLostReason = reason;
        opportunity.ClosedAt = DateTime.UtcNow;
        opportunity.ClosedBy = actorId.Value;
        Touch(opportunity, actorId.Value);
        await db.SaveChangesAsync(cancellationToken);

        await audit.WriteAsync(
            principal,
            command.Won ? "WON" : "LOST",
            PermissionResources.Opportunity,
            opportunity.Id.ToString(),
            command.Won
                ? $"menandai Opportunity {opportunity.Number} sebagai Won."
                : $"menandai Opportunity {opportunity.Number} sebagai Lost.",
            before,
            Snapshot(opportunity),
            cancellationToken: cancellationToken);
        return OpportunityResult.Success(
            opportunity.Id,
            opportunity.Number,
            opportunity.Version);
    }

    public async Task<OpportunityResult> TransferOwnerAsync(
        TransferOpportunityOwnerCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default)
    {
        if (!await CanAsync(principal, PermissionActions.Edit))
        {
            return OpportunityResult.Failure(
                "Tidak memiliki akses memindahkan owner Opportunity.");
        }
        var actorId = ActorId(principal);
        if (!actorId.HasValue)
        {
            return OpportunityResult.Failure("Identitas actor tidak valid.");
        }
        var opportunity = await LoadAsync(
            command.OpportunityId,
            cancellationToken);
        if (opportunity is null)
        {
            return OpportunityResult.Failure("Opportunity tidak ditemukan.");
        }
        if (opportunity.Version != command.BaseVersion)
        {
            return VersionConflict(opportunity);
        }
        if (!await db.Users.AsNoTracking().AnyAsync(
                x => x.Id == command.NewOwnerUserId &&
                     x.Status == UserStatuses.Active,
                cancellationToken))
        {
            return OpportunityResult.Failure(
                "Owner baru wajib user aktif.");
        }

        var before = Snapshot(opportunity);
        opportunity.OwnerUserId = command.NewOwnerUserId;
        Touch(opportunity, actorId.Value);
        await db.SaveChangesAsync(cancellationToken);

        await audit.WriteAsync(
            principal,
            "TRANSFER_OWNER",
            PermissionResources.Opportunity,
            opportunity.Id.ToString(),
            $"memindahkan owner Opportunity {opportunity.Number}.",
            before,
            new
            {
                Opportunity = Snapshot(opportunity),
                Reason = Clean(command.Reason, 500)
            },
            cancellationToken: cancellationToken);
        return OpportunityResult.Success(
            opportunity.Id,
            opportunity.Number,
            opportunity.Version);
    }

    public async Task<OpportunityResult> AddActivityAsync(
        AddOpportunityActivityCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default)
    {
        if (!await CanAsync(principal, PermissionActions.Edit))
        {
            return OpportunityResult.Failure(
                "Tidak memiliki akses menambah Activity Opportunity.");
        }
        var actorId = ActorId(principal);
        if (!actorId.HasValue)
        {
            return OpportunityResult.Failure("Identitas actor tidak valid.");
        }
        var opportunity = await LoadAsync(
            command.OpportunityId,
            cancellationToken);
        if (opportunity is null)
        {
            return OpportunityResult.Failure("Opportunity tidak ditemukan.");
        }
        if (opportunity.Version != command.BaseVersion)
        {
            return VersionConflict(opportunity);
        }
        if (opportunity.Status != OpportunityStatuses.Open)
        {
            return OpportunityResult.Failure(
                "Activity hanya dapat ditambah saat Opportunity Open.");
        }
        var type = RequiredAllowed(
            command.ActivityType,
            OpportunityActivityTypes.All,
            "Activity Type");
        var status = RequiredAllowed(
            command.Status,
            OpportunityActivityStatuses.All,
            "Activity Status");
        var subject = Required(command.Subject, "Subject", 200);
        DateTime dueAt;
        try { dueAt = BusinessDateClock.ToUtc(command.DueAt, await BusinessDateClock.CompanyTimezoneAsync(db, cancellationToken)); }
        catch (InvalidOperationException exception) { return OpportunityResult.Failure(exception.Message); }
        var sequence = await db.OpportunityActivities
            .Where(x => x.OpportunityId == opportunity.Id)
            .Select(x => (int?)x.SequenceNumber)
            .MaxAsync(cancellationToken) ?? 0;
        var before = Snapshot(opportunity);
        var activity = new OpportunityActivity
        {
            OpportunityId = opportunity.Id,
            CreatedBy = actorId.Value,
            SequenceNumber = sequence + 1,
            ActivityType = type,
            Subject = subject,
            Status = status,
            DueAt = dueAt,
            Note = Clean(command.Note, 2000),
            CreatedAt = DateTime.UtcNow
        };
        db.OpportunityActivities.Add(activity);
        Touch(opportunity, actorId.Value);
        await db.SaveChangesAsync(cancellationToken);

        await audit.WriteAsync(
            principal,
            "ADD_ACTIVITY",
            PermissionResources.Opportunity,
            activity.Id.ToString(),
            $"menambah activity {activity.SequenceNumber} untuk Opportunity {opportunity.Number}.",
            before,
            new
            {
                Opportunity = Snapshot(opportunity),
                Activity = Snapshot(activity)
            },
            cancellationToken: cancellationToken);
        return OpportunityResult.Success(
            opportunity.Id,
            opportunity.Number,
            opportunity.Version);
    }

    public async Task<OpportunityResult> UpdateActivityAsync(UpdateOpportunityActivityCommand command,
        ClaimsPrincipal principal, CancellationToken cancellationToken = default)
    {
        if (!await CanAsync(principal, PermissionActions.Edit))
            return OpportunityResult.Failure("Tidak memiliki akses mengubah Activity Opportunity.");
        var actor = ActorId(principal);
        if (!actor.HasValue) return OpportunityResult.Failure("Identitas actor tidak valid.");
        var opportunity = await LoadAsync(command.OpportunityId, cancellationToken);
        if (opportunity is null) return OpportunityResult.Failure("Opportunity tidak ditemukan.");
        if (opportunity.Version != command.BaseVersion) return VersionConflict(opportunity);
        if (opportunity.Status != OpportunityStatuses.Open)
            return OpportunityResult.Failure("Activity hanya dapat diedit saat Opportunity Open.");
        var activity = await db.OpportunityActivities.SingleOrDefaultAsync(
            x => x.Id == command.ActivityId && x.OpportunityId == opportunity.Id, cancellationToken);
        if (activity is null) return OpportunityResult.Failure("Activity tidak ditemukan.");
        string type, status, subject;
        DateTime dueAt;
        try
        {
            type = RequiredAllowed(command.ActivityType, OpportunityActivityTypes.All, "Activity Type");
            status = RequiredAllowed(command.Status, OpportunityActivityStatuses.All, "Activity Status");
            subject = Required(command.Subject, "Subject", 200);
            dueAt = BusinessDateClock.ToUtc(command.DueAt, await BusinessDateClock.CompanyTimezoneAsync(db, cancellationToken));
        }
        catch (InvalidOperationException exception) { return OpportunityResult.Failure(exception.Message); }
        var before = Snapshot(activity);
        activity.ActivityType = type; activity.Status = status; activity.Subject = subject;
        activity.DueAt = dueAt; activity.Note = Clean(command.Note, 2000);
        Touch(opportunity, actor.Value);
        await db.SaveChangesAsync(cancellationToken);
        await audit.WriteAsync(principal, "UPDATE_ACTIVITY", PermissionResources.Opportunity, opportunity.Id.ToString(),
            $"mengubah activity {activity.SequenceNumber} untuk Opportunity {opportunity.Number}.",
            before, Snapshot(activity), cancellationToken: cancellationToken);
        return OpportunityResult.Success(opportunity.Id, opportunity.Number, opportunity.Version);
    }

    private async Task<Opportunity?> LoadAsync(
        Guid id,
        CancellationToken cancellationToken) =>
        await db.Opportunities.SingleOrDefaultAsync(
            x => x.Id == id && !x.IsDeleted,
            cancellationToken);

    private async Task<NormalizedCreate> NormalizeCreateAsync(
        CreateOpportunityCommand command,
        CancellationToken cancellationToken)
    {
        if (!await db.BusinessPartners.AsNoTracking().AnyAsync(
                x => x.Id == command.BusinessPartnerId &&
                     x.IsActive &&
                     (x.PartnerType == "Customer" ||
                      x.PartnerType == "Both" ||
                      x.PartnerType == "Prospect"),
                cancellationToken))
        {
            throw new InvalidOperationException(
                "Opportunity wajib menunjuk Business Partner customer/prospect aktif.");
        }
        if (!await db.Users.AsNoTracking().AnyAsync(
                x => x.Id == command.OwnerUserId &&
                     x.Status == UserStatuses.Active,
                cancellationToken))
        {
            throw new InvalidOperationException(
                "Owner Opportunity wajib user aktif.");
        }
        if (!await db.Currencies.AsNoTracking().AnyAsync(
                x => x.Id == command.CurrencyId &&
                     x.IsActive &&
                     !x.IsDeleted,
                cancellationToken))
        {
            throw new InvalidOperationException(
                "Currency Opportunity wajib aktif.");
        }
        var title = Required(command.Title, "Title", 200);
        if (await db.Opportunities.AsNoTracking().AnyAsync(
                x => x.BusinessPartnerId == command.BusinessPartnerId &&
                     x.Status == OpportunityStatuses.Open &&
                     x.Title == title &&
                     !x.IsDeleted,
                cancellationToken))
        {
            throw new InvalidOperationException(
                "Opportunity aktif dengan title yang sama untuk Business Partner ini sudah ada.");
        }
        var stage = RequiredAllowed(
            command.Stage,
            OpportunityStages.OpenStages,
            "Stage");
        if (command.Probability is < 0 or > 100)
        {
            throw new InvalidOperationException(
                "Probability wajib 0 sampai 100.");
        }
        if (command.EstimatedValue < 0)
        {
            throw new InvalidOperationException(
                "Estimated Value tidak boleh negatif.");
        }
        if (command.LeadScore is < 0 or > 100)
        {
            throw new InvalidOperationException(
                "Lead Score wajib 0 sampai 100.");
        }
        return new NormalizedCreate(
            command.BusinessPartnerId,
            command.OwnerUserId,
            command.CurrencyId,
            title,
            stage,
            command.Probability,
            command.EstimatedValue,
            BusinessDateClock.CalendarDateUtc(command.ExpectedCloseDate),
            Required(command.Source, "Source", 100),
            command.LeadScore,
            NormalizeJsonObject(command.CustomData, "Custom Data"));
    }

    private async Task<NormalizedUpdate> NormalizeUpdateAsync(
        UpdateOpportunityDetailsCommand command,
        CancellationToken cancellationToken)
    {
        if (!await db.BusinessPartners.AsNoTracking().AnyAsync(
                x => x.Id == command.BusinessPartnerId &&
                     x.IsActive &&
                     (x.PartnerType == "Customer" ||
                      x.PartnerType == "Both" ||
                      x.PartnerType == "Prospect"),
                cancellationToken))
        {
            throw new InvalidOperationException(
                "Opportunity wajib menunjuk Business Partner customer/prospect aktif.");
        }
        if (!await db.Currencies.AsNoTracking().AnyAsync(
                x => x.Id == command.CurrencyId &&
                     x.IsActive &&
                     !x.IsDeleted,
                cancellationToken))
        {
            throw new InvalidOperationException(
                "Currency Opportunity wajib aktif.");
        }
        var title = Required(command.Title, "Title", 200);
        if (await db.Opportunities.AsNoTracking().AnyAsync(
                x => x.Id != command.OpportunityId &&
                     x.BusinessPartnerId == command.BusinessPartnerId &&
                     x.Status == OpportunityStatuses.Open &&
                     x.Title == title &&
                     !x.IsDeleted,
                cancellationToken))
        {
            throw new InvalidOperationException(
                "Opportunity aktif dengan title yang sama untuk Business Partner ini sudah ada.");
        }
        if (command.EstimatedValue < 0)
        {
            throw new InvalidOperationException(
                "Estimated Value tidak boleh negatif.");
        }
        if (command.LeadScore is < 0 or > 100)
        {
            throw new InvalidOperationException(
                "Lead Score wajib 0 sampai 100.");
        }

        return new NormalizedUpdate(
            command.BusinessPartnerId,
            command.CurrencyId,
            title,
            command.EstimatedValue,
            Required(command.Source, "Source", 100),
            command.LeadScore);
    }

    private async Task<bool> CanAsync(
        ClaimsPrincipal principal,
        string action) =>
        await permissionChecker.HasPermissionAsync(
            principal,
            PermissionResources.Opportunity,
            action);

    private static Guid? ActorId(ClaimsPrincipal principal)
    {
        var value = principal.FindFirstValue(ClaimTypes.NameIdentifier);
        return Guid.TryParse(value, out var id) ? id : null;
    }

    private static OpportunityResult VersionConflict(Opportunity opportunity) =>
        OpportunityResult.Failure(
            $"VERSION_CONFLICT: Opportunity sudah berubah. Version saat ini {opportunity.Version}.");

    private static void Touch(Opportunity opportunity, Guid actorId)
    {
        opportunity.UpdatedAt = DateTime.UtcNow;
        opportunity.UpdatedBy = actorId;
        opportunity.Version++;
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

    private static string NormalizeJsonObject(string? json, string name)
    {
        var candidate = string.IsNullOrWhiteSpace(json)
            ? "{}"
            : json.Trim();
        try
        {
            using var document = JsonDocument.Parse(candidate);
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                throw new InvalidOperationException(
                    $"{name} harus berupa object JSON.");
            }
            return document.RootElement.GetRawText();
        }
        catch (JsonException)
        {
            throw new InvalidOperationException(
                $"{name} harus berupa JSON valid.");
        }
    }

    private static object Snapshot(Opportunity opportunity) => new
    {
        opportunity.Id,
        opportunity.Number,
        opportunity.BusinessPartnerId,
        opportunity.OwnerUserId,
        opportunity.CurrencyId,
        opportunity.Title,
        opportunity.Stage,
        opportunity.Status,
        opportunity.Probability,
        opportunity.EstimatedValue,
        opportunity.ExpectedCloseDate,
        opportunity.Source,
        opportunity.LeadScore,
        opportunity.WonLostReason,
        opportunity.ClosedAt,
        opportunity.Version
    };

    private static object Snapshot(OpportunityActivity activity) => new
    {
        activity.Id,
        activity.OpportunityId,
        activity.SequenceNumber,
        activity.ActivityType,
        activity.Subject,
        activity.Status,
        activity.DueAt
    };

    private sealed record NormalizedCreate(
        Guid BusinessPartnerId,
        Guid OwnerUserId,
        Guid CurrencyId,
        string Title,
        string Stage,
        int Probability,
        decimal EstimatedValue,
        DateTime ExpectedCloseDate,
        string Source,
        int LeadScore,
        string CustomData);

    private sealed record NormalizedUpdate(
        Guid BusinessPartnerId,
        Guid CurrencyId,
        string Title,
        decimal EstimatedValue,
        string Source,
        int LeadScore);
}
