using System.Security.Claims;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Workflow;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Core;
using SOPMODEL.Entities.Workflow;

namespace SOPDB.Workflow;

public sealed class WorkflowRuntimeService(
    ApplicationDbContext db,
    IPermissionChecker permissionChecker,
    TransactionNumberService numberService,
    DocumentWorkflowBridge? documents = null) : IWorkflowRuntimeService
{
    private const int MaximumContextLength = 64 * 1024;

    public async Task<WorkflowInstanceResult> StartAsync(
        ClaimsPrincipal principal,
        StartWorkflowCommand command,
        CancellationToken cancellationToken = default)
    {
        var resource = command.Resource.Trim().ToUpperInvariant();
        var eventCode = command.EventCode.Trim().ToUpperInvariant();
        var actorId = UserId(principal);
        if (!actorId.HasValue ||
            !await permissionChecker.HasPermissionAsync(
                principal,
                resource,
                PermissionActions.Submit))
        {
            return Failure("Permission Submit pada resource diperlukan.");
        }
        var commandError = ValidateStart(command);
        if (commandError is not null) return Failure(commandError);

        var existing = await db.WorkflowInstances.AsNoTracking()
            .SingleOrDefaultAsync(
                x =>
                    x.Resource == resource &&
                    x.StartIdempotencyKey == command.IdempotencyKey,
                cancellationToken);
        if (existing is not null)
        {
            return Success(existing);
        }
        if (await db.WorkflowInstances.AnyAsync(
                x =>
                    x.Resource == resource &&
                    x.EntityId == command.EntityId &&
                    x.EventCode == eventCode &&
                    x.DocumentRevisionNo == command.DocumentRevisionNo,
                cancellationToken))
        {
            return Failure(
                "Workflow instance untuk record/event/revision tersebut sudah tersedia.");
        }

        var now = DateTime.UtcNow;
        var candidates = await (
            from definition in db.WorkflowDefinitions.AsNoTracking()
            join version in db.WorkflowVersions.AsNoTracking()
                on definition.Id equals version.WorkflowDefinitionId
            where definition.IsActive &&
                  definition.Resource == resource &&
                  definition.EventCode == eventCode &&
                  version.Status == WorkflowVersionStatuses.Published &&
                  (!version.EffectiveFrom.HasValue ||
                   version.EffectiveFrom <= now) &&
                  (!version.EffectiveTo.HasValue ||
                   version.EffectiveTo >= now)
            select new Candidate(definition, version))
            .ToListAsync(cancellationToken);
        var matches = candidates
            .Where(x =>
            {
                var evaluation = SafeConditionEvaluator.Evaluate(
                    x.Version.MatchConditionJson,
                    command.ContextJson);
                return evaluation.Succeeded && evaluation.IsMatch;
            })
            .ToList();
        if (matches.Count != 1)
        {
            var reason = matches.Count == 0
                ? "Tidak ada Published workflow yang match."
                : "Lebih dari satu Published workflow match; submit ambigu.";
            await CreateConfigurationIssueAsync(
                resource,
                command.EntityId,
                null,
                reason,
                cancellationToken);
            db.AuditLogs.Add(Audit(
                principal,
                "WORKFLOW_MATCH_FAILED",
                resource,
                command.EntityId,
                reason));
            await db.SaveChangesAsync(cancellationToken);
            return Failure(reason);
        }

        var match = matches[0];
        var instance = new WorkflowInstance
        {
            WorkflowVersionId = match.Version.Id,
            Resource = resource,
            EntityId = command.EntityId,
            EventCode = eventCode,
            DocumentRevisionNo = command.DocumentRevisionNo,
            ContextSnapshotJson = NormalizeContext(command.ContextJson),
            StartIdempotencyKey = command.IdempotencyKey,
            StartedBy = actorId.Value
        };
        var activation = await ResolveNextStepAsync(
            match.Version.Id,
            afterSequence: 0,
            instance.ContextSnapshotJson,
            cancellationToken);
        if (activation.Error is not null)
        {
            instance.Status = WorkflowInstanceStatuses.Failed;
            instance.CompletedAt = now;
            await CreateConfigurationIssueAsync(
                resource,
                command.EntityId,
                instance.Id,
                activation.Error,
                cancellationToken);
        }
        else
        {
            instance.CurrentStepId = activation.Step!.Id;
        }

        db.WorkflowInstances.Add(instance);
        if (activation.Error is null)
        {
            AddAssignments(
                instance,
                activation.Step!,
                activation.Approvers!);
        }
        db.AuditLogs.Add(Audit(
            principal,
            activation.Error is null
                ? "WORKFLOW_START"
                : "WORKFLOW_START_FAILED",
            resource,
            command.EntityId,
            activation.Error is null
                ? $"Workflow {match.Definition.Code} version {match.Version.VersionNumber} dimulai."
                : activation.Error));
        await db.SaveChangesAsync(cancellationToken);
        return activation.Error is null
            ? Success(instance)
            : Failure(activation.Error, instance);
    }

    public async Task<WorkflowInstanceResult> ActAsync(
        ClaimsPrincipal principal,
        WorkflowActionCommand command,
        CancellationToken cancellationToken = default)
    {
        var actorId = UserId(principal);
        var permissionAction = PermissionFor(command.Action);
        if (!actorId.HasValue || permissionAction is null)
        {
            return Failure("Action workflow tidak valid.");
        }
        var existingAction = await db.ApprovalActions.AsNoTracking()
            .SingleOrDefaultAsync(
                x =>
                    x.WorkflowInstanceId == command.InstanceId &&
                    x.IdempotencyKey == command.IdempotencyKey,
                cancellationToken);
        if (existingAction is not null)
        {
            if (existingAction.ActedBy != actorId) return Failure("Idempotency key belongs to another actor.");
            var repeated = await db.WorkflowInstances.AsNoTracking()
                .SingleAsync(x => x.Id == command.InstanceId, cancellationToken);
            if (!await permissionChecker.HasPermissionAsync(principal, repeated.Resource, permissionAction))
                return Failure($"Permission {permissionAction} diperlukan.");
            return Success(repeated);
        }
        if (!await permissionChecker.HasPermissionAsync(
                principal,
                (await db.WorkflowInstances.AsNoTracking()
                    .Where(x => x.Id == command.InstanceId)
                    .Select(x => x.Resource)
                    .SingleOrDefaultAsync(cancellationToken)) ?? string.Empty,
                permissionAction))
        {
            return Failure($"Permission {permissionAction} diperlukan.");
        }
        if (!ValidIdempotencyKey(command.IdempotencyKey))
        {
            return Failure("Idempotency key wajib 8–100 karakter.");
        }
        if (command.Action is
                WorkflowActions.Rejected or
                WorkflowActions.RevisionRequested or
                WorkflowActions.Returned &&
            string.IsNullOrWhiteSpace(command.Comment))
        {
            return Failure(
                "Komentar wajib untuk Reject, Request Revision, dan Return.");
        }

        var instance = await db.WorkflowInstances.SingleOrDefaultAsync(
            x => x.Id == command.InstanceId,
            cancellationToken);
        if (instance is null) return Failure("Workflow instance tidak ditemukan.");
        if (instance.Version != command.ExpectedVersion)
        {
            return Failure($"VERSION_CONFLICT:{instance.Version}", instance);
        }
        if (instance.Status != WorkflowInstanceStatuses.Running ||
            !instance.CurrentStepId.HasValue)
        {
            return Failure("Workflow instance tidak sedang Running.", instance);
        }

        var administrator = await WorkflowActorAccess.IsAdministratorAsync(db, principal, cancellationToken);
        if (administrator && documents is not null)
        {
            var sourceError = await documents.ValidateDecisionSourceAsync(instance, permissionAction, cancellationToken);
            if (sourceError is not null) return Failure(sourceError, instance);
        }
        var assignment = await db.ApprovalActions.AsNoTracking()
            .Where(x =>
                x.WorkflowInstanceId == instance.Id &&
                x.WorkflowStepId == instance.CurrentStepId &&
                x.CycleNumber == instance.CycleNumber &&
                (x.AssignedUserId == actorId || administrator) &&
                x.Action == WorkflowActions.Assigned &&
                !db.ApprovalActions.Any(decision => decision.WorkflowInstanceId == instance.Id &&
                    decision.WorkflowStepId == x.WorkflowStepId && decision.CycleNumber == x.CycleNumber &&
                    decision.AssignedUserId == x.AssignedUserId && decision.Action != WorkflowActions.Assigned &&
                    decision.Action != WorkflowActions.Viewed))
            .OrderByDescending(x => x.AssignedUserId == actorId)
            .ThenBy(x => x.ActedAt).ThenBy(x => x.Id)
            .FirstOrDefaultAsync(cancellationToken);
        if (assignment is null ||
            !administrator && !await AssignmentStillValidAsync(
                assignment,
                actorId.Value,
                command.ActingPositionId,
                cancellationToken))
        {
            return Failure(
                "User bukan approver aktif pada step ini atau assignment sudah tidak valid.",
                instance);
        }

        var alreadyActed = await db.ApprovalActions.AnyAsync(
            x =>
                x.WorkflowInstanceId == instance.Id &&
                x.WorkflowStepId == instance.CurrentStepId &&
                x.CycleNumber == instance.CycleNumber &&
                x.AssignedUserId == assignment.AssignedUserId &&
                x.Action != WorkflowActions.Assigned &&
                x.Action != WorkflowActions.Viewed,
            cancellationToken);
        if (alreadyActed)
        {
            return Failure("User sudah memberikan keputusan pada step ini.", instance);
        }

        var step = await db.WorkflowSteps.AsNoTracking().SingleAsync(
            x => x.Id == instance.CurrentStepId,
            cancellationToken);
        StepActivation? nextActivation = null;
        var terminalStatus = TerminalStatus(command.Action);
        var stepCompleted = false;
        if (command.Action == WorkflowActions.Approved)
        {
            var assignedCount = await db.ApprovalActions
                .Where(x =>
                    x.WorkflowInstanceId == instance.Id &&
                    x.WorkflowStepId == step.Id &&
                    x.CycleNumber == instance.CycleNumber &&
                    x.Action == WorkflowActions.Assigned)
                .Select(x => x.AssignedUserId)
                .Distinct()
                .CountAsync(cancellationToken);
            var approvedCount = await db.ApprovalActions
                .Where(x =>
                    x.WorkflowInstanceId == instance.Id &&
                    x.WorkflowStepId == step.Id &&
                    x.CycleNumber == instance.CycleNumber &&
                    x.Action == WorkflowActions.Approved)
                .Select(x => x.AssignedUserId)
                .Distinct()
                .CountAsync(cancellationToken) + 1;
            stepCompleted = ReachedDecision(
                step, assignedCount, approvedCount);
            if (stepCompleted)
            {
                nextActivation = await ResolveNextStepAsync(
                    instance.WorkflowVersionId,
                    step.Sequence,
                    instance.ContextSnapshotJson,
                    cancellationToken);
                if (nextActivation.Error is not null)
                {
                    await CreateConfigurationIssueAsync(
                        instance.Resource,
                        instance.EntityId,
                        instance.Id,
                        nextActivation.Error,
                        cancellationToken);
                    terminalStatus = WorkflowInstanceStatuses.Failed;
                }
                else if (nextActivation.Step is null)
                {
                    terminalStatus = WorkflowInstanceStatuses.Approved;
                }
            }
        }
        else if (command.Action == WorkflowActions.Returned)
        {
            nextActivation = await ResolvePreviousStepAsync(
                instance,
                step.Sequence,
                cancellationToken);
            if (nextActivation.Error is not null)
            {
                await CreateConfigurationIssueAsync(
                    instance.Resource,
                    instance.EntityId,
                    instance.Id,
                    nextActivation.Error,
                    cancellationToken);
                terminalStatus = WorkflowInstanceStatuses.Failed;
            }
        }

        var actingFor = administrator && assignment.AssignedUserId != actorId
            ? await db.Users.Where(x => x.Id == assignment.AssignedUserId)
                .Select(x => x.UserName).SingleOrDefaultAsync(cancellationToken) ?? assignment.AssignedUserId.ToString() : null;
        var decisionCycle = instance.CycleNumber;
        db.ApprovalActions.Add(new ApprovalAction
        {
            WorkflowInstanceId = instance.Id,
            WorkflowStepId = step.Id,
            CycleNumber = instance.CycleNumber,
            AssignedUserId = assignment.AssignedUserId,
            AssignedPositionId = assignment.AssignedPositionId,
            AssignmentSource = assignment.AssignmentSource,
            Action = command.Action,
            Comment = Text(actingFor is not null
                ? $"Administrator on behalf of {actingFor}. {command.Comment}" : command.Comment, 2000),
            ActedBy = actorId,
            ActingPositionId = administrator ? null : command.ActingPositionId,
            IdempotencyKey = command.IdempotencyKey
        });
        if (!administrator && command.ActingPositionId.HasValue)
        {
            var actor = await db.Users.SingleAsync(
                x => x.Id == actorId.Value,
                cancellationToken);
            actor.LastActingPositionId = command.ActingPositionId;
        }

        if (terminalStatus is not null)
        {
            instance.Status = terminalStatus;
            instance.CompletedAt = DateTime.UtcNow;
            instance.CurrentStepId = null;
            if (documents is not null)
            {
                var sourceError = await documents.ApplyAsync(instance, principal, command.Comment, cancellationToken);
                if (sourceError is not null) throw new DocumentWorkflowTransitionException(sourceError);
                if (terminalStatus == WorkflowInstanceStatuses.Cancelled)
                    await documents.CloseCancelledWorkAsync(instance, actorId.Value, instance.CompletedAt.Value, cancellationToken);
            }
        }
        else if ((stepCompleted || command.Action == WorkflowActions.Returned) &&
                 nextActivation?.Step is not null)
        {
            // Prior decisions remain in history and must not satisfy the reopened steps.
            if (command.Action == WorkflowActions.Returned)
                instance.CycleNumber++;

            instance.CurrentStepId = nextActivation.Step.Id;
            AddAssignments(
                instance,
                nextActivation.Step,
                nextActivation.Approvers!);
        }
        instance.Version++;
        AddStatusNotification(
            instance,
            instance.StartedBy,
            command.Action,
            actorId.Value);
        db.AuditLogs.Add(Audit(
            principal,
            $"WORKFLOW_{command.Action.ToUpperInvariant()}",
            instance.Resource,
            instance.EntityId,
            $"{command.Action} pada workflow instance {instance.Id}, cycle {decisionCycle}, step {step.Code}."));
        await db.SaveChangesAsync(cancellationToken);
        return Success(instance);
    }

    public async Task<WorkflowInstanceResult> ResubmitAsync(
        ClaimsPrincipal principal,
        Guid instanceId,
        string contextJson,
        string idempotencyKey,
        long expectedVersion,
        CancellationToken cancellationToken = default)
    {
        var actorId = UserId(principal);
        var instance = await db.WorkflowInstances.SingleOrDefaultAsync(
            x => x.Id == instanceId,
            cancellationToken);
        if (actorId is null || instance is null)
        {
            return Failure("Workflow instance tidak ditemukan.");
        }
        if (await db.ApprovalActions.AsNoTracking().AnyAsync(
                x =>
                    x.WorkflowInstanceId == instanceId &&
                    x.IdempotencyKey == idempotencyKey,
                cancellationToken))
        {
            return Success(instance);
        }
        if (!await permissionChecker.HasPermissionAsync(
                principal,
                instance.Resource,
                PermissionActions.Submit))
        {
            return Failure("Permission Submit diperlukan.");
        }
        if (instance.Version != expectedVersion)
        {
            return Failure($"VERSION_CONFLICT:{instance.Version}", instance);
        }
        if (instance.Status != WorkflowInstanceStatuses.RevisionRequested)
        {
            return Failure(
                "Hanya workflow RevisionRequested yang dapat disubmit ulang.",
                instance);
        }
        if (!ValidIdempotencyKey(idempotencyKey))
        {
            return Failure("Idempotency key resubmit tidak valid.");
        }
        var normalized = ValidateContext(contextJson);
        if (normalized.Error is not null) return Failure(normalized.Error, instance);

        var revisionAction = await db.ApprovalActions.AsNoTracking()
            .Where(x =>
                x.WorkflowInstanceId == instanceId &&
                x.CycleNumber == instance.CycleNumber &&
                x.Action == WorkflowActions.RevisionRequested)
            .OrderByDescending(x => x.ActedAt)
            .FirstOrDefaultAsync(cancellationToken);
        if (revisionAction is null)
        {
            return Failure(
                "Histori Request Revision tidak ditemukan.",
                instance);
        }

        var activation = await ResolveNextStepAsync(
            instance.WorkflowVersionId,
            0,
            normalized.Json!,
            cancellationToken);
        if (activation.Error is not null)
        {
            await CreateConfigurationIssueAsync(
                instance.Resource,
                instance.EntityId,
                instance.Id,
                activation.Error,
                cancellationToken);
            instance.Status = WorkflowInstanceStatuses.Failed;
            instance.CompletedAt = DateTime.UtcNow;
            instance.CurrentStepId = null;
        }
        else
        {
            instance.CycleNumber++;
            instance.ContextSnapshotJson = normalized.Json!;
            instance.Status = WorkflowInstanceStatuses.Running;
            instance.CompletedAt = null;
            instance.CurrentStepId = activation.Step!.Id;
            AddAssignments(
                instance,
                activation.Step,
                activation.Approvers!);
        }
        db.ApprovalActions.Add(new ApprovalAction
        {
            WorkflowInstanceId = instance.Id,
            WorkflowStepId = revisionAction.WorkflowStepId,
            CycleNumber = instance.CycleNumber,
            AssignedUserId = actorId.Value,
            AssignmentSource = "Resubmit",
            Action = WorkflowActions.Resubmitted,
            Comment = "Dokumen disubmit ulang.",
            ActedBy = actorId,
            IdempotencyKey = idempotencyKey
        });
        instance.Version++;
        db.AuditLogs.Add(Audit(
            principal,
            "WORKFLOW_RESUBMIT",
            instance.Resource,
            instance.EntityId,
            $"Workflow instance {instance.Id} memasuki cycle {instance.CycleNumber}."));
        await db.SaveChangesAsync(cancellationToken);
        return activation.Error is null
            ? Success(instance)
            : Failure(activation.Error, instance);
    }

    private async Task<StepActivation> ResolveNextStepAsync(
        Guid versionId,
        int afterSequence,
        string contextJson,
        CancellationToken cancellationToken)
    {
        var steps = await db.WorkflowSteps.AsNoTracking()
            .Where(x =>
                x.WorkflowVersionId == versionId &&
                x.Sequence > afterSequence)
            .OrderBy(x => x.Sequence)
            .ToListAsync(cancellationToken);
        foreach (var step in steps)
        {
            var evaluation = SafeConditionEvaluator.Evaluate(
                step.ConditionJson,
                contextJson);
            if (!evaluation.Succeeded)
            {
                return StepActivation.Fail(
                    $"Condition step {step.Code} invalid: {evaluation.Error}");
            }
            if (!evaluation.IsMatch) continue;
            var approvers = await ResolveApproversAsync(
                step, contextJson, cancellationToken);
            return approvers.Count == 0
                ? StepActivation.Fail(
                    $"Approver aktif untuk step {step.Code} tidak ditemukan.")
                : StepActivation.Ok(step, approvers);
        }
        return StepActivation.Complete();
    }

    private async Task<StepActivation> ResolvePreviousStepAsync(
        WorkflowInstance instance,
        int beforeSequence,
        CancellationToken cancellationToken)
    {
        var steps = await db.WorkflowSteps.AsNoTracking()
            .Where(x =>
                x.WorkflowVersionId == instance.WorkflowVersionId &&
                x.Sequence < beforeSequence)
            .OrderByDescending(x => x.Sequence)
            .ToListAsync(cancellationToken);
        foreach (var step in steps)
        {
            var evaluation = SafeConditionEvaluator.Evaluate(
                step.ConditionJson,
                instance.ContextSnapshotJson);
            if (!evaluation.Succeeded)
            {
                return StepActivation.Fail(
                    $"Condition step {step.Code} invalid: {evaluation.Error}");
            }
            if (!evaluation.IsMatch) continue;
            var approvers = await ResolveApproversAsync(
                step,
                instance.ContextSnapshotJson,
                cancellationToken);
            return approvers.Count == 0
                ? StepActivation.Fail(
                    $"Approver aktif untuk step {step.Code} tidak ditemukan.")
                : StepActivation.Ok(step, approvers);
        }
        return StepActivation.Fail(
            "Tidak ada step sebelumnya yang dapat menerima Return.");
    }

    private async Task<IReadOnlyList<ResolvedApprover>> ResolveApproversAsync(
        WorkflowStep step,
        string contextJson,
        CancellationToken cancellationToken)
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        List<ResolvedApprover> result;
        if (step.ApproverType == WorkflowApproverTypes.User &&
            Guid.TryParse(step.ApproverReference, out var userId))
        {
            result =
            [
                new(userId, null, $"User:{userId}")
            ];
        }
        else if (step.ApproverType == WorkflowApproverTypes.Role &&
                 Guid.TryParse(step.ApproverReference, out var roleId))
        {
            var users = await db.Users.AsNoTracking()
                .Where(x =>
                    !x.IsDeleted &&
                    x.Status == UserStatuses.Active &&
                    (x.PrimaryRoleId == roleId ||
                     db.UserRoles.Any(r =>
                         r.UserId == x.Id &&
                         r.RoleId == roleId)))
                .Select(x => x.Id)
                .Distinct()
                .ToListAsync(cancellationToken);
            result = users.Select(x =>
                    new ResolvedApprover(x, null, $"Role:{roleId}"))
                .ToList();
        }
        else if (step.ApproverType == WorkflowApproverTypes.Position &&
                 Guid.TryParse(step.ApproverReference, out var positionId))
        {
            result = await ActivePositionUsersAsync(
                [positionId], today, cancellationToken);
        }
        else if (step.ApproverType == WorkflowApproverTypes.ParentPosition &&
                 Guid.TryParse(step.ApproverReference, out var childPositionId))
        {
            var parentIds = await db.PositionParents.AsNoTracking()
                .Where(x =>
                    x.ChildPositionId == childPositionId &&
                    x.ValidFrom <= today &&
                    x.ValidTo >= today)
                .Select(x => x.ParentPositionId)
                .Distinct()
                .ToListAsync(cancellationToken);
            result = await ActivePositionUsersAsync(
                parentIds, today, cancellationToken);
        }
        else if (step.ApproverType ==
                 WorkflowApproverTypes.DocumentOwnerManager)
        {
            var managerId = ContextGuids(
                    contextJson,
                    "ownerManagerUserId")
                .FirstOrDefault();
            if (managerId != Guid.Empty)
            {
                result =
                [
                    new(
                        managerId,
                        null,
                        $"DocumentOwnerManager:{managerId}")
                ];
            }
            else
            {
                var ownerId = ContextGuids(
                        contextJson,
                        "documentOwnerUserId")
                    .FirstOrDefault();
                var ownerPositionIds = await db.UserPositions.AsNoTracking()
                    .Where(x =>
                        x.UserId == ownerId &&
                        x.IsPrimary &&
                        x.ValidFrom <= today &&
                        x.ValidTo >= today)
                    .Select(x => x.PositionId)
                    .ToListAsync(cancellationToken);
                var parentIds = await db.PositionParents.AsNoTracking()
                    .Where(x =>
                        ownerPositionIds.Contains(x.ChildPositionId) &&
                        x.ValidFrom <= today &&
                        x.ValidTo >= today)
                    .Select(x => x.ParentPositionId)
                    .Distinct()
                    .ToListAsync(cancellationToken);
                result = await ActivePositionUsersAsync(
                    parentIds, today, cancellationToken);
            }
        }
        else if (step.ApproverType == WorkflowApproverTypes.ReferenceField &&
                 !string.IsNullOrWhiteSpace(step.ApproverReference))
        {
            result = ContextGuids(contextJson, step.ApproverReference)
                .Select(x => new ResolvedApprover(
                    x,
                    null,
                    $"ReferenceField:{step.ApproverReference}"))
                .ToList();
        }
        else
        {
            result = [];
        }

        var activeIds = await db.Users.AsNoTracking()
            .Where(x =>
                result.Select(r => r.UserId).Contains(x.Id) &&
                !x.IsDeleted &&
                x.Status == UserStatuses.Active)
            .Select(x => x.Id)
            .ToListAsync(cancellationToken);
        return result
            .Where(x => activeIds.Contains(x.UserId))
            .DistinctBy(x => x.UserId)
            .ToList();
    }

    private async Task<List<ResolvedApprover>> ActivePositionUsersAsync(
        IReadOnlyCollection<Guid> positionIds,
        DateOnly today,
        CancellationToken cancellationToken) =>
        await db.UserPositions.AsNoTracking()
            .Where(x =>
                positionIds.Contains(x.PositionId) &&
                x.ValidFrom <= today &&
                x.ValidTo >= today &&
                db.Users.Any(u =>
                    u.Id == x.UserId &&
                    !u.IsDeleted &&
                    u.Status == UserStatuses.Active))
            .Select(x => new ResolvedApprover(
                x.UserId,
                x.PositionId,
                "Position:" + x.PositionId))
            .Distinct()
            .ToListAsync(cancellationToken);

    private async Task<bool> AssignmentStillValidAsync(
        ApprovalAction assignment,
        Guid actorId,
        Guid? actingPositionId,
        CancellationToken cancellationToken)
    {
        if (!await db.Users.AnyAsync(
                x =>
                    x.Id == actorId &&
                    !x.IsDeleted &&
                    x.Status == UserStatuses.Active,
                cancellationToken))
        {
            return false;
        }
        if (assignment.AssignedPositionId.HasValue)
        {
            if (actingPositionId != assignment.AssignedPositionId)
            {
                return false;
            }
            var today = DateOnly.FromDateTime(DateTime.UtcNow);
            return await db.UserPositions.AnyAsync(
                x =>
                    x.UserId == actorId &&
                    x.PositionId == assignment.AssignedPositionId &&
                    x.ValidFrom <= today &&
                    x.ValidTo >= today,
                cancellationToken);
        }
        if (assignment.AssignmentSource.StartsWith(
                "Role:",
                StringComparison.OrdinalIgnoreCase) &&
            Guid.TryParse(
                assignment.AssignmentSource["Role:".Length..],
                out var roleId))
        {
            return await db.Users.AnyAsync(
                x =>
                    x.Id == actorId &&
                    (x.PrimaryRoleId == roleId ||
                     db.UserRoles.Any(r =>
                         r.UserId == actorId &&
                         r.RoleId == roleId)),
                cancellationToken);
        }
        return true;
    }

    private void AddAssignments(
        WorkflowInstance instance,
        WorkflowStep step,
        IReadOnlyList<ResolvedApprover> approvers)
    {
        foreach (var approver in approvers)
        {
            var key =
                $"assigned:{instance.CycleNumber}:{step.Id:N}:{approver.UserId:N}";
            db.ApprovalActions.Add(new ApprovalAction
            {
                WorkflowInstanceId = instance.Id,
                WorkflowStepId = step.Id,
                CycleNumber = instance.CycleNumber,
                AssignedUserId = approver.UserId,
                AssignedPositionId = approver.PositionId,
                AssignmentSource = approver.Source,
                Action = WorkflowActions.Assigned,
                IdempotencyKey = key
            });
            AddNotification(
                approver.UserId,
                "APPROVAL_REQUESTED",
                "Approval baru",
                $"{instance.Resource} · {instance.EntityId}",
                NotificationSeverities.Urgent,
                $"approval-assigned:{instance.Id}:{instance.CycleNumber}:{step.Id}:{approver.UserId}",
                instance,
                "/Workflow/Inbox");
        }
    }

    private async Task CreateConfigurationIssueAsync(
        string resource,
        Guid entityId,
        Guid? instanceId,
        string reason,
        CancellationToken cancellationToken)
    {
        if (await db.WorkTasks.AsNoTracking().AnyAsync(
                x =>
                    x.SourceType == TaskSourceTypes.Exception &&
                    x.Resource == resource &&
                    x.EntityId == entityId &&
                    x.WorkflowInstanceId == instanceId &&
                    x.Title == "Perbaiki konfigurasi workflow" &&
                    x.Status != TaskStatuses.Done &&
                    x.Status != TaskStatuses.Cancelled,
                cancellationToken))
        {
            return;
        }
        var administrators = await db.Users.AsNoTracking()
            .Where(x =>
                x.IsBuiltinAdmin &&
                !x.IsDeleted &&
                x.Status == UserStatuses.Active)
            .Select(x => x.Id)
            .ToListAsync(cancellationToken);
        if (administrators.Count == 0) return;

        var task = new WorkTask
        {
            Number = await numberService.NextAsync("TASK", "TSK", 6),
            Title = "Perbaiki konfigurasi workflow",
            Description = Text(reason, 4000),
            SourceType = TaskSourceTypes.Exception,
            Resource = resource,
            EntityId = entityId,
            WorkflowInstanceId = instanceId,
            Priority = TaskPriorities.Urgent,
            DueAt = DateTime.UtcNow.AddHours(4),
            CreatedBy = administrators[0]
        };
        db.WorkTasks.Add(task);
        foreach (var administratorId in administrators)
        {
            db.TaskAssignees.Add(new TaskAssignee
            {
                TaskId = task.Id,
                UserId = administratorId,
                AssignedBy = administrators[0]
            });
            AddNotification(
                administratorId,
                "SYSTEM_ERROR",
                "Konfigurasi workflow bermasalah",
                reason,
                NotificationSeverities.Error,
                $"workflow-error:{resource}:{entityId}:{instanceId}:{administratorId}",
                null,
                $"/Tasks/Overview?id={task.Id}",
                task.Id,
                resource,
                entityId);
        }
    }

    private void AddStatusNotification(
        WorkflowInstance instance,
        Guid recipientId,
        string action,
        Guid actorId) =>
        AddNotification(
            recipientId,
            "APPROVAL_STATUS",
            $"Workflow {action}",
            $"{instance.Resource} · {instance.EntityId} · actor {actorId}",
            NotificationSeverities.Info,
            $"workflow-status:{instance.Id}:{instance.Version}:{recipientId}",
            instance,
            "/Workflow/Inbox");

    private void AddNotification(
        Guid recipientId,
        string eventCode,
        string title,
        string message,
        string severity,
        string deduplicationKey,
        WorkflowInstance? instance,
        string? deepLink,
        Guid? taskId = null,
        string? resource = null,
        Guid? entityId = null)
    {
        if (db.Notifications.Local.Any(x =>
                x.RecipientUserId == recipientId &&
                x.DeduplicationKey == deduplicationKey))
        {
            return;
        }
        db.Notifications.Add(new Notification
        {
            RecipientUserId = recipientId,
            EventCode = eventCode,
            Title = title,
            Message = message,
            Severity = severity,
            Resource = resource ?? instance?.Resource,
            EntityId = entityId ?? instance?.EntityId,
            TaskId = taskId,
            DeepLink = deepLink,
            DeduplicationKey = deduplicationKey.Length <= 150
                ? deduplicationKey
                : deduplicationKey[..150]
        });
    }

    private static bool ReachedDecision(
        WorkflowStep step,
        int assignedCount,
        int approvedCount) =>
        step.DecisionMethod switch
        {
            WorkflowDecisionMethods.AnyOne => approvedCount >= 1,
            WorkflowDecisionMethods.AllApprovers =>
                approvedCount >= assignedCount,
            WorkflowDecisionMethods.MinimumCount =>
                approvedCount >= step.MinimumCount.GetValueOrDefault(1),
            WorkflowDecisionMethods.MinimumPercentage =>
                assignedCount > 0 &&
                approvedCount * 100m / assignedCount >=
                step.MinimumPercentage.GetValueOrDefault(100),
            _ => false
        };

    private static string? PermissionFor(string action) => action switch
    {
        WorkflowActions.Approved => PermissionActions.Approve,
        WorkflowActions.Rejected => PermissionActions.Reject,
        WorkflowActions.RevisionRequested => PermissionActions.RequestRevision,
        WorkflowActions.Returned => PermissionActions.Return,
        WorkflowActions.Cancelled => PermissionActions.Cancel,
        _ => null
    };

    private static string? TerminalStatus(string action) => action switch
    {
        WorkflowActions.Rejected => WorkflowInstanceStatuses.Rejected,
        WorkflowActions.RevisionRequested =>
            WorkflowInstanceStatuses.RevisionRequested,
        WorkflowActions.Cancelled => WorkflowInstanceStatuses.Cancelled,
        _ => null
    };

    private static string? ValidateStart(StartWorkflowCommand command)
    {
        if (string.IsNullOrWhiteSpace(command.Resource) ||
            command.Resource.Length > 50 ||
            string.IsNullOrWhiteSpace(command.EventCode) ||
            command.EventCode.Length > 50 ||
            command.DocumentRevisionNo < 1)
        {
            return "Resource, event, dan document revision wajib valid.";
        }
        if (!ValidIdempotencyKey(command.IdempotencyKey))
        {
            return "Idempotency key wajib 8–100 karakter.";
        }
        return ValidateContext(command.ContextJson).Error;
    }

    private static ContextValidation ValidateContext(string contextJson)
    {
        var normalized = NormalizeContext(contextJson);
        if (normalized.Length > MaximumContextLength)
        {
            return new(null, $"Context maksimum {MaximumContextLength} karakter.");
        }
        try
        {
            using var document = JsonDocument.Parse(normalized);
            return document.RootElement.ValueKind == JsonValueKind.Object
                ? new(normalized, null)
                : new(null, "Context workflow harus berupa JSON object.");
        }
        catch (JsonException exception)
        {
            return new(null, $"Context JSON tidak valid: {exception.Message}");
        }
    }

    private static IReadOnlyList<Guid> ContextGuids(
        string contextJson,
        string path)
    {
        using var document = JsonDocument.Parse(contextJson);
        var current = document.RootElement;
        foreach (var segment in path.Split('.'))
        {
            if (current.ValueKind != JsonValueKind.Object)
            {
                return [];
            }
            var found = current.EnumerateObject().FirstOrDefault(x =>
                x.Name.Equals(segment, StringComparison.OrdinalIgnoreCase));
            if (found.Equals(default(JsonProperty))) return [];
            current = found.Value;
        }
        if (current.ValueKind == JsonValueKind.Array)
        {
            return current.EnumerateArray()
                .Select(x => x.ValueKind == JsonValueKind.String &&
                             Guid.TryParse(x.GetString(), out var id)
                    ? id
                    : Guid.Empty)
                .Where(x => x != Guid.Empty)
                .Distinct()
                .ToList();
        }
        return current.ValueKind == JsonValueKind.String &&
               Guid.TryParse(current.GetString(), out var value)
            ? [value]
            : [];
    }

    private static bool ValidIdempotencyKey(string? key) =>
        !string.IsNullOrWhiteSpace(key) &&
        key.Trim().Length is >= 8 and <= 100;

    private static string NormalizeContext(string? value) =>
        string.IsNullOrWhiteSpace(value) ? "{}" : value.Trim();

    private static string? Text(string? value, int length)
    {
        var normalized = value?.Trim();
        if (string.IsNullOrWhiteSpace(normalized)) return null;
        return normalized.Length <= length
            ? normalized
            : normalized[..length];
    }

    private static Guid? UserId(ClaimsPrincipal principal) =>
        Guid.TryParse(
            principal.FindFirstValue(ClaimTypes.NameIdentifier),
            out var userId)
            ? userId
            : null;

    private static AuditLog Audit(
        ClaimsPrincipal principal,
        string action,
        string resource,
        Guid entityId,
        string summary) => new()
    {
        ActorUserId = UserId(principal),
        ActorName = principal.FindFirstValue(ClaimTypes.Name) ?? "Unknown",
        Action = action,
        Resource = resource,
        EntityId = entityId.ToString(),
        Summary = summary
    };

    private static WorkflowInstanceResult Success(
        WorkflowInstance instance) =>
        new(
            true,
            instance.Id,
            instance.Status,
            instance.CurrentStepId,
            instance.Version,
            null);

    private static WorkflowInstanceResult Failure(
        string error,
        WorkflowInstance? instance = null) =>
        new(
            false,
            instance?.Id,
            instance?.Status,
            instance?.CurrentStepId,
            instance?.Version,
            error);

    private sealed record Candidate(
        WorkflowDefinition Definition,
        WorkflowVersion Version);

    private sealed record ResolvedApprover(
        Guid UserId,
        Guid? PositionId,
        string Source);

    private sealed record ContextValidation(string? Json, string? Error);

    private sealed record StepActivation(
        WorkflowStep? Step,
        IReadOnlyList<ResolvedApprover>? Approvers,
        string? Error)
    {
        public static StepActivation Ok(
            WorkflowStep step,
            IReadOnlyList<ResolvedApprover> approvers) =>
            new(step, approvers, null);

        public static StepActivation Complete() =>
            new(null, [], null);

        public static StepActivation Fail(string error) =>
            new(null, null, error);
    }
}
