using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Workflow;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Core;
using SOPMODEL.Entities.Workflow;

namespace SOPDB.Workflow;

public sealed class WorkflowConfigurationService(
    ApplicationDbContext db,
    IPermissionChecker permissionChecker,
    MasterCodeService codeService) : IWorkflowConfigurationService
{
    public async Task<WorkflowCommandResult> CreateAsync(
        ClaimsPrincipal principal,
        CreateWorkflowDefinitionCommand command,
        CancellationToken cancellationToken = default)
    {
        var actorId = UserId(principal);
        if (!actorId.HasValue ||
            !await HasAsync(principal, PermissionActions.Create))
        {
            return Failure("Permission Create Workflow diperlukan.");
        }
        var validationError = ValidateCommand(command);
        if (validationError is not null)
        {
            return Failure(validationError);
        }

        var definition = new WorkflowDefinition
        {
            Code = await codeService.NextCodeAsync("WORKFLOW", "WF", 4),
            Name = command.Name.Trim(),
            Resource = command.Resource.Trim().ToUpperInvariant(),
            EventCode = command.EventCode.Trim().ToUpperInvariant(),
            Description = Text(command.Description, 1000),
            CreatedBy = actorId.Value,
            UpdatedBy = actorId.Value
        };
        var version = new WorkflowVersion
        {
            WorkflowDefinitionId = definition.Id,
            VersionNumber = 1,
            MatchConditionJson = NormalizeJson(command.MatchConditionJson, "{}"),
            EffectiveFrom = command.EffectiveFrom,
            EffectiveTo = command.EffectiveTo,
            AllowDelegation = command.AllowDelegation,
            CreatedBy = actorId.Value
        };
        db.WorkflowDefinitions.Add(definition);
        db.WorkflowVersions.Add(version);
        AddSteps(version.Id, command.Steps);
        db.AuditLogs.Add(Audit(
            principal,
            "WORKFLOW_CREATE",
            definition.Id,
            $"Workflow {definition.Code} version 1 dibuat sebagai Draft."));
        await db.SaveChangesAsync(cancellationToken);
        return Success(definition, version);
    }

    public async Task<WorkflowCommandResult> UpdateDraftAsync(
        ClaimsPrincipal principal,
        Guid versionId,
        long expectedVersion,
        CreateWorkflowDefinitionCommand command,
        CancellationToken cancellationToken = default)
    {
        var actorId = UserId(principal);
        if (!actorId.HasValue ||
            !await HasAsync(principal, PermissionActions.Edit))
        {
            return Failure("Permission Edit Workflow diperlukan.");
        }
        var validationError = ValidateCommand(command);
        if (validationError is not null)
        {
            return Failure(validationError);
        }
        var loaded = await LoadVersionAsync(
            versionId, expectedVersion, cancellationToken);
        if (loaded.Error is not null) return Failure(loaded.Error);
        var (definition, version) = loaded.Value;
        if (version.Status != WorkflowVersionStatuses.Draft)
        {
            return Failure(
                "Hanya Workflow Draft yang dapat diedit. Clone version menjadi Draft terlebih dahulu.");
        }

        definition.Name = command.Name.Trim();
        definition.Resource = command.Resource.Trim().ToUpperInvariant();
        definition.EventCode = command.EventCode.Trim().ToUpperInvariant();
        definition.Description = Text(command.Description, 1000);
        definition.UpdatedAt = DateTime.UtcNow;
        definition.UpdatedBy = actorId.Value;
        definition.Version++;

        version.MatchConditionJson = NormalizeJson(
            command.MatchConditionJson, "{}");
        version.EffectiveFrom = command.EffectiveFrom;
        version.EffectiveTo = command.EffectiveTo;
        version.AllowDelegation = command.AllowDelegation;
        version.Version++;

        var existingSteps = await db.WorkflowSteps
            .Where(x => x.WorkflowVersionId == version.Id)
            .ToListAsync(cancellationToken);
        db.WorkflowSteps.RemoveRange(existingSteps);
        AddSteps(version.Id, command.Steps);
        db.AuditLogs.Add(Audit(
            principal,
            "WORKFLOW_DRAFT_UPDATE",
            definition.Id,
            $"Workflow {definition.Code} Draft version {version.VersionNumber} diperbarui."));
        await db.SaveChangesAsync(cancellationToken);
        return Success(definition, version);
    }

    public async Task<WorkflowCommandResult> MoveToTestAsync(
        ClaimsPrincipal principal,
        Guid versionId,
        long expectedVersion,
        CancellationToken cancellationToken = default)
    {
        var actorId = UserId(principal);
        if (!actorId.HasValue ||
            !await HasAsync(principal, PermissionActions.Test))
        {
            return Failure("Permission Test Workflow diperlukan.");
        }
        var loaded = await LoadVersionAsync(
            versionId, expectedVersion, cancellationToken);
        if (loaded.Error is not null) return Failure(loaded.Error);
        var (definition, version) = loaded.Value;
        if (version.Status != WorkflowVersionStatuses.Draft)
        {
            return Failure("Hanya Workflow Draft yang dapat dipindahkan ke Test.");
        }
        var validationError = await ValidateVersionAsync(
            version, cancellationToken);
        if (validationError is not null)
        {
            return Failure(validationError);
        }

        version.Status = WorkflowVersionStatuses.Test;
        version.TestedAt = DateTime.UtcNow;
        version.TestedBy = actorId;
        version.Version++;
        db.AuditLogs.Add(Audit(
            principal,
            "WORKFLOW_TEST",
            definition.Id,
            $"Workflow {definition.Code} version {version.VersionNumber} lolos validasi Test."));
        await db.SaveChangesAsync(cancellationToken);
        return Success(definition, version);
    }

    public async Task<WorkflowCommandResult> PublishAsync(
        ClaimsPrincipal principal,
        Guid versionId,
        long expectedVersion,
        CancellationToken cancellationToken = default)
    {
        var actorId = UserId(principal);
        if (!actorId.HasValue ||
            !await HasAsync(principal, PermissionActions.Publish))
        {
            return Failure("Permission Publish Workflow diperlukan.");
        }
        var loaded = await LoadVersionAsync(
            versionId, expectedVersion, cancellationToken);
        if (loaded.Error is not null) return Failure(loaded.Error);
        var (definition, version) = loaded.Value;
        if (version.Status != WorkflowVersionStatuses.Test)
        {
            return Failure("Hanya Workflow Test yang dapat dipublish.");
        }
        var validationError = await ValidateVersionAsync(
            version, cancellationToken);
        if (validationError is not null)
        {
            return Failure(validationError);
        }

        await RetireCurrentAsync(
            definition.Id, actorId.Value, version.Id, cancellationToken);
        version.Status = WorkflowVersionStatuses.Published;
        version.PublishedAt = DateTime.UtcNow;
        version.PublishedBy = actorId;
        version.Version++;
        db.AuditLogs.Add(Audit(
            principal,
            "WORKFLOW_PUBLISH",
            definition.Id,
            $"Workflow {definition.Code} version {version.VersionNumber} dipublish oleh approver {actorId}."));
        await db.SaveChangesAsync(cancellationToken);
        return Success(definition, version);
    }

    public async Task<WorkflowCommandResult> CloneDraftAsync(
        ClaimsPrincipal principal,
        Guid sourceVersionId,
        CancellationToken cancellationToken = default)
    {
        var actorId = UserId(principal);
        if (!actorId.HasValue ||
            !await HasAsync(principal, PermissionActions.Edit))
        {
            return Failure("Permission Edit Workflow diperlukan.");
        }
        var source = await db.WorkflowVersions.AsNoTracking()
            .SingleOrDefaultAsync(
                x => x.Id == sourceVersionId,
                cancellationToken);
        if (source is null) return Failure("Workflow version tidak ditemukan.");
        var definition = await db.WorkflowDefinitions.SingleAsync(
            x => x.Id == source.WorkflowDefinitionId,
            cancellationToken);
        var version = await CloneAsync(
            source,
            WorkflowVersionStatuses.Draft,
            actorId.Value,
            rollbackSourceId: null,
            cancellationToken);
        db.AuditLogs.Add(Audit(
            principal,
            "WORKFLOW_CLONE",
            definition.Id,
            $"Workflow {definition.Code} version {source.VersionNumber} di-clone menjadi Draft version {version.VersionNumber}."));
        await db.SaveChangesAsync(cancellationToken);
        return Success(definition, version);
    }

    public async Task<WorkflowCommandResult> RollbackAsync(
        ClaimsPrincipal principal,
        Guid sourceVersionId,
        CancellationToken cancellationToken = default)
    {
        var actorId = UserId(principal);
        if (!actorId.HasValue ||
            !await HasAsync(principal, PermissionActions.Publish))
        {
            return Failure("Permission Publish Workflow diperlukan untuk rollback.");
        }
        var source = await db.WorkflowVersions.AsNoTracking()
            .SingleOrDefaultAsync(
                x => x.Id == sourceVersionId,
                cancellationToken);
        if (source is null ||
            source.Status is not (
                WorkflowVersionStatuses.Published or
                WorkflowVersionStatuses.Retired))
        {
            return Failure(
                "Rollback hanya dapat memakai Workflow Published/Retired.");
        }
        var currentId = await db.WorkflowVersions.AsNoTracking()
            .Where(x =>
                x.WorkflowDefinitionId == source.WorkflowDefinitionId &&
                x.Status == WorkflowVersionStatuses.Published)
            .Select(x => (Guid?)x.Id)
            .SingleOrDefaultAsync(cancellationToken);
        if (currentId == source.Id)
        {
            return Failure("Version tersebut sudah menjadi Published aktif.");
        }
        var definition = await db.WorkflowDefinitions.SingleAsync(
            x => x.Id == source.WorkflowDefinitionId,
            cancellationToken);

        await RetireCurrentAsync(
            definition.Id, actorId.Value, null, cancellationToken);
        var version = await CloneAsync(
            source,
            WorkflowVersionStatuses.Published,
            actorId.Value,
            source.Id,
            cancellationToken);
        version.TestedAt = DateTime.UtcNow;
        version.TestedBy = actorId;
        version.PublishedAt = DateTime.UtcNow;
        version.PublishedBy = actorId;
        db.AuditLogs.Add(Audit(
            principal,
            "WORKFLOW_ROLLBACK",
            definition.Id,
            $"Workflow {definition.Code} rollback dari version {source.VersionNumber} menjadi Published version {version.VersionNumber}."));
        await db.SaveChangesAsync(cancellationToken);
        return Success(definition, version);
    }

    private async Task<WorkflowVersion> CloneAsync(
        WorkflowVersion source,
        string status,
        Guid actorId,
        Guid? rollbackSourceId,
        CancellationToken cancellationToken)
    {
        var nextNumber = await db.WorkflowVersions
            .Where(x => x.WorkflowDefinitionId == source.WorkflowDefinitionId)
            .MaxAsync(x => (int?)x.VersionNumber, cancellationToken) + 1 ?? 1;
        var version = new WorkflowVersion
        {
            WorkflowDefinitionId = source.WorkflowDefinitionId,
            VersionNumber = nextNumber,
            Status = status,
            MatchConditionJson = source.MatchConditionJson,
            MaterialFieldsJson = source.MaterialFieldsJson,
            EffectiveFrom = source.EffectiveFrom,
            EffectiveTo = source.EffectiveTo,
            AllowDelegation = source.AllowDelegation,
            RollbackSourceVersionId = rollbackSourceId,
            CreatedBy = actorId
        };
        db.WorkflowVersions.Add(version);
        var steps = await db.WorkflowSteps.AsNoTracking()
            .Where(x => x.WorkflowVersionId == source.Id)
            .OrderBy(x => x.Sequence)
            .ToListAsync(cancellationToken);
        foreach (var step in steps)
        {
            db.WorkflowSteps.Add(CopyStep(step, version.Id));
        }
        return version;
    }

    private async Task RetireCurrentAsync(
        Guid definitionId,
        Guid actorId,
        Guid? exceptVersionId,
        CancellationToken cancellationToken)
    {
        var current = await db.WorkflowVersions
            .Where(x =>
                x.WorkflowDefinitionId == definitionId &&
                x.Status == WorkflowVersionStatuses.Published &&
                (!exceptVersionId.HasValue || x.Id != exceptVersionId))
            .ToListAsync(cancellationToken);
        foreach (var item in current)
        {
            item.Status = WorkflowVersionStatuses.Retired;
            item.RetiredAt = DateTime.UtcNow;
            item.RetiredBy = actorId;
            item.Version++;
        }
    }

    private async Task<string?> ValidateVersionAsync(
        WorkflowVersion version,
        CancellationToken cancellationToken)
    {
        var condition = SafeConditionEvaluator.Validate(
            version.MatchConditionJson);
        if (!condition.IsValid)
        {
            return $"Match condition tidak valid: {condition.Error}";
        }
        if (version.EffectiveFrom.HasValue &&
            version.EffectiveTo.HasValue &&
            version.EffectiveTo < version.EffectiveFrom)
        {
            return "Effective To tidak boleh sebelum Effective From.";
        }
        var steps = await db.WorkflowSteps.AsNoTracking()
            .Where(x => x.WorkflowVersionId == version.Id)
            .OrderBy(x => x.Sequence)
            .ToListAsync(cancellationToken);
        if (steps.Count == 0)
        {
            return "Workflow wajib mempunyai minimal satu step.";
        }
        if (NormalizeJson(steps[^1].ConditionJson, "{}") != "{}")
        {
            return "Step terakhir wajib unconditional agar workflow tidak berhenti tanpa approver.";
        }
        foreach (var step in steps)
        {
            var error = ValidateStep(step);
            if (error is not null) return $"Step {step.Sequence}: {error}";
            error = await ValidateStaticApproverAsync(step, cancellationToken);
            if (error is not null) return $"Step {step.Sequence}: {error}";
        }
        return null;
    }

    private async Task<string?> ValidateStaticApproverAsync(
        WorkflowStep step,
        CancellationToken cancellationToken)
    {
        if (step.ApproverType is
            WorkflowApproverTypes.DocumentOwnerManager or
            WorkflowApproverTypes.ReferenceField)
        {
            return null;
        }
        if (!Guid.TryParse(step.ApproverReference, out var referenceId))
        {
            return "Approver reference harus berupa UUID.";
        }
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        return step.ApproverType switch
        {
            WorkflowApproverTypes.User =>
                await db.Users.AnyAsync(
                    x =>
                        x.Id == referenceId &&
                        !x.IsDeleted &&
                        x.Status == UserStatuses.Active,
                    cancellationToken)
                    ? null
                    : "Approver User tidak aktif atau tidak ditemukan.",
            WorkflowApproverTypes.Role =>
                await db.Users.AnyAsync(
                    x =>
                        !x.IsDeleted &&
                        x.Status == UserStatuses.Active &&
                        (x.PrimaryRoleId == referenceId ||
                         db.UserRoles.Any(r =>
                             r.UserId == x.Id &&
                             r.RoleId == referenceId)),
                    cancellationToken)
                    ? null
                    : "Role tidak mempunyai user aktif.",
            WorkflowApproverTypes.Position =>
                await db.UserPositions.AnyAsync(
                    x =>
                        x.PositionId == referenceId &&
                        x.ValidFrom <= today &&
                        x.ValidTo >= today &&
                        db.Users.Any(u =>
                            u.Id == x.UserId &&
                            !u.IsDeleted &&
                            u.Status == UserStatuses.Active),
                    cancellationToken)
                    ? null
                    : "Position tidak mempunyai user aktif.",
            WorkflowApproverTypes.ParentPosition =>
                await db.PositionParents.AnyAsync(
                    x =>
                        x.ChildPositionId == referenceId &&
                        x.ValidFrom <= today &&
                        x.ValidTo >= today &&
                        db.UserPositions.Any(up =>
                            up.PositionId == x.ParentPositionId &&
                            up.ValidFrom <= today &&
                            up.ValidTo >= today),
                    cancellationToken)
                    ? null
                    : "Parent Position aktif tidak ditemukan.",
            _ => "Approver type tidak didukung."
        };
    }

    private static string? ValidateCommand(
        CreateWorkflowDefinitionCommand command)
    {
        if (string.IsNullOrWhiteSpace(command.Name) ||
            command.Name.Trim().Length > 200)
        {
            return "Nama workflow wajib diisi dan maksimum 200 karakter.";
        }
        if (string.IsNullOrWhiteSpace(command.Resource) ||
            command.Resource.Trim().Length > 50 ||
            string.IsNullOrWhiteSpace(command.EventCode) ||
            command.EventCode.Trim().Length > 50)
        {
            return "Resource dan event workflow wajib diisi.";
        }
        if (command.EffectiveFrom.HasValue &&
            command.EffectiveTo.HasValue &&
            command.EffectiveTo < command.EffectiveFrom)
        {
            return "Effective To tidak boleh sebelum Effective From.";
        }
        var condition = SafeConditionEvaluator.Validate(
            command.MatchConditionJson);
        if (!condition.IsValid)
        {
            return $"Match condition tidak valid: {condition.Error}";
        }
        if (command.Steps.Count == 0)
        {
            return "Workflow wajib mempunyai minimal satu step.";
        }
        var index = 0;
        foreach (var step in command.Steps)
        {
            index++;
            var error = ValidateStep(step);
            if (error is not null) return $"Step {index}: {error}";
        }
        if (NormalizeJson(command.Steps.Last().ConditionJson, "{}") != "{}")
        {
            return "Step terakhir wajib unconditional.";
        }
        return null;
    }

    private static string? ValidateStep(
        CreateWorkflowStepCommand step) =>
        ValidateStep(
            new WorkflowStep
            {
                Name = step.Name,
                ConditionJson = step.ConditionJson,
                ApproverType = step.ApproverType,
                ApproverReference = step.ApproverReference,
                DecisionMethod = step.DecisionMethod,
                MinimumCount = step.MinimumCount,
                MinimumPercentage = step.MinimumPercentage,
                DueMinutes = step.DueMinutes,
                ReminderOffsetMinutes = step.ReminderOffsetMinutes,
                ReminderRepeatMinutes = step.ReminderRepeatMinutes,
                EscalationMinutes = step.EscalationMinutes
            });

    private static string? ValidateStep(WorkflowStep step)
    {
        if (string.IsNullOrWhiteSpace(step.Name) ||
            step.Name.Trim().Length > 200)
        {
            return "Nama step wajib diisi.";
        }
        var condition = SafeConditionEvaluator.Validate(step.ConditionJson);
        if (!condition.IsValid)
        {
            return $"Condition tidak valid: {condition.Error}";
        }
        if (!WorkflowApproverTypes.All.Contains(step.ApproverType))
        {
            return "Approver type tidak valid.";
        }
        if (!WorkflowDecisionMethods.All.Contains(step.DecisionMethod))
        {
            return "Decision method tidak valid.";
        }
        if (step.ApproverType == WorkflowApproverTypes.ReferenceField)
        {
            var referenceValidation = SafeConditionEvaluator.Validate(
                $"{{\"field\":\"{step.ApproverReference}\",\"operator\":\"IsNotEmpty\"}}");
            if (!referenceValidation.IsValid)
            {
                return "Reference Field harus berupa safe field path.";
            }
        }
        else if (step.ApproverType !=
                 WorkflowApproverTypes.DocumentOwnerManager &&
                 !Guid.TryParse(step.ApproverReference, out _))
        {
            return "Approver reference wajib berupa UUID.";
        }
        if (step.DecisionMethod == WorkflowDecisionMethods.MinimumCount &&
            (!step.MinimumCount.HasValue || step.MinimumCount < 1))
        {
            return "Minimum Count wajib lebih besar dari 0.";
        }
        if (step.DecisionMethod ==
                WorkflowDecisionMethods.MinimumPercentage &&
            (!step.MinimumPercentage.HasValue ||
             step.MinimumPercentage <= 0 ||
             step.MinimumPercentage > 100))
        {
            return "Minimum Percentage wajib di antara 0 dan 100.";
        }
        if (new[]
            {
                step.DueMinutes,
                step.ReminderOffsetMinutes,
                step.ReminderRepeatMinutes,
                step.EscalationMinutes
            }.Any(x => x.HasValue && x < 0))
        {
            return "Konfigurasi waktu tidak boleh negatif.";
        }
        return null;
    }

    private void AddSteps(
        Guid versionId,
        IReadOnlyCollection<CreateWorkflowStepCommand> commands)
    {
        var sequence = 0;
        foreach (var command in commands)
        {
            sequence++;
            db.WorkflowSteps.Add(new WorkflowStep
            {
                WorkflowVersionId = versionId,
                Sequence = sequence,
                Code = $"STEP{sequence:000}",
                Name = command.Name.Trim(),
                ConditionJson = NormalizeJson(command.ConditionJson, "{}"),
                ApproverType = command.ApproverType,
                ApproverReference = Text(command.ApproverReference, 150),
                DecisionMethod = command.DecisionMethod,
                MinimumCount = command.MinimumCount,
                MinimumPercentage = command.MinimumPercentage,
                DueMinutes = command.DueMinutes,
                ReminderOffsetMinutes = command.ReminderOffsetMinutes,
                ReminderRepeatMinutes = command.ReminderRepeatMinutes,
                EscalationMinutes = command.EscalationMinutes,
                AllowDelegation = command.AllowDelegation
            });
        }
    }

    private static WorkflowStep CopyStep(
        WorkflowStep source,
        Guid versionId) => new()
    {
        WorkflowVersionId = versionId,
        Sequence = source.Sequence,
        Code = source.Code,
        Name = source.Name,
        ConditionJson = source.ConditionJson,
        ApproverType = source.ApproverType,
        ApproverReference = source.ApproverReference,
        DecisionMethod = source.DecisionMethod,
        MinimumCount = source.MinimumCount,
        MinimumPercentage = source.MinimumPercentage,
        DueMinutes = source.DueMinutes,
        ReminderOffsetMinutes = source.ReminderOffsetMinutes,
        ReminderRepeatMinutes = source.ReminderRepeatMinutes,
        EscalationMinutes = source.EscalationMinutes,
        AllowDelegation = source.AllowDelegation
    };

    private async Task<LoadResult> LoadVersionAsync(
        Guid versionId,
        long expectedVersion,
        CancellationToken cancellationToken)
    {
        var version = await db.WorkflowVersions.SingleOrDefaultAsync(
            x => x.Id == versionId,
            cancellationToken);
        if (version is null)
        {
            return LoadResult.Fail("Workflow version tidak ditemukan.");
        }
        if (version.Version != expectedVersion)
        {
            return LoadResult.Fail($"VERSION_CONFLICT:{version.Version}");
        }
        var definition = await db.WorkflowDefinitions.SingleAsync(
            x => x.Id == version.WorkflowDefinitionId,
            cancellationToken);
        return LoadResult.Ok(definition, version);
    }

    private Task<bool> HasAsync(
        ClaimsPrincipal principal,
        string action) =>
        permissionChecker.HasPermissionAsync(
            principal,
            PermissionResources.Workflow,
            action);

    private static Guid? UserId(ClaimsPrincipal principal) =>
        Guid.TryParse(
            principal.FindFirstValue(ClaimTypes.NameIdentifier),
            out var userId)
            ? userId
            : null;

    private static string NormalizeJson(string? value, string fallback)
    {
        var normalized = value?.Trim();
        return string.IsNullOrWhiteSpace(normalized)
            ? fallback
            : normalized;
    }

    private static string? Text(string? value, int length)
    {
        var normalized = value?.Trim();
        if (string.IsNullOrWhiteSpace(normalized)) return null;
        return normalized.Length <= length
            ? normalized
            : normalized[..length];
    }

    private static AuditLog Audit(
        ClaimsPrincipal principal,
        string action,
        Guid definitionId,
        string summary) => new()
    {
        ActorUserId = UserId(principal),
        ActorName = principal.FindFirstValue(ClaimTypes.Name) ?? "Unknown",
        Action = action,
        Resource = PermissionResources.Workflow,
        EntityId = definitionId.ToString(),
        Summary = summary
    };

    private static WorkflowCommandResult Success(
        WorkflowDefinition definition,
        WorkflowVersion version) =>
        new(
            true,
            definition.Id,
            version.Id,
            version.VersionNumber,
            version.Version,
            null);

    private static WorkflowCommandResult Failure(string error) =>
        new(false, null, null, null, null, error);

    private sealed record LoadValue(
        WorkflowDefinition Definition,
        WorkflowVersion Version);

    private sealed record LoadResult(LoadValue Value, string? Error)
    {
        public static LoadResult Ok(
            WorkflowDefinition definition,
            WorkflowVersion version) =>
            new(new(definition, version), null);

        public static LoadResult Fail(string error) =>
            new(null!, error);
    }
}
