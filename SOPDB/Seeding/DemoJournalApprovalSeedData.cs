using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Workflow;

namespace SOPDB.Seeding;

/// <summary>Version the untouched legacy demo rule whose original approver has no document scope.</summary>
public static class DemoJournalApprovalSeedData
{
    public const string UpgradeKey = "demo.journal.approval.20261105";
    public static async Task EnsureAsync(ApplicationDbContext db, CancellationToken token = default)
    {
        if (!await db.SystemSettings.AnyAsync(x => x.SettingKey == "setup.mode" && x.Value == "Demo", token) ||
            await db.SystemSettings.AnyAsync(x => x.SettingKey == UpgradeKey, token)) return;
        var actor = await db.Users.SingleOrDefaultAsync(x => x.IsBuiltinAdmin && !x.IsDeleted && x.Status == UserStatuses.Active, token);
        var definition = await db.WorkflowDefinitions.SingleOrDefaultAsync(x => x.Code == "WF-DEMO-GENERAL_JOURNAL" &&
            x.Resource == "GENERAL_JOURNAL" && x.EventCode == "SUBMIT" && x.IsActive && x.Version == 1, token);
        if (actor is null || definition is null) return;
        var versions = await db.WorkflowVersions.Where(x => x.WorkflowDefinitionId == definition.Id).ToArrayAsync(token);
        var original = versions.SingleOrDefault(x => x.Status == "Published");
        if (original is null || versions.Length != 1 || original.VersionNumber != 1 || original.Version != 1 || original.MatchConditionJson != "{}") return;
        var steps = await db.WorkflowSteps.Where(x => x.WorkflowVersionId == original.Id).ToArrayAsync(token);
        if (steps.Length != 1 || steps[0].Code != "APPROVAL" || steps[0].Name != "Manager approval" || steps[0].ConditionJson != "{}" ||
            steps[0].ApproverType != "User" || steps[0].DecisionMethod != "AnyOne" || !Guid.TryParse(steps[0].ApproverReference, out var oldActor) || oldActor == actor.Id) return;
        var policies = await db.UserRoleScopePolicies.Where(p => p.UserId == oldActor &&
            db.UserRoles.Any(r => r.UserId == oldActor && r.RoleId == p.RoleId) &&
            db.RolePermissions.Any(r => r.RoleId == p.RoleId && r.Resource == "GENERAL_JOURNAL" && r.Action == "APPROVE" && r.IsAllowed)).ToArrayAsync(token);
        // Respect deliberate administrator restrictions, even in an old definition.
        if (policies.Length == 0 || policies.Any(x => x.ScopeMode != ScopeModes.None || x.Version != 1) ||
            ScopeDimensions.All.Any(d => !policies.Any(p => p.DimensionType == d))) return;
        await using var transaction = db.Database.IsRelational() && db.Database.CurrentTransaction is null ? await db.Database.BeginTransactionAsync(token) : null;
        var now = DateTime.UtcNow;
        original.Status = "Retired"; original.RetiredAt = now; original.RetiredBy = actor.Id; original.Version++;
        var replacement = new WorkflowVersion { WorkflowDefinitionId = definition.Id, VersionNumber = 2, Status = "Published",
            MatchConditionJson = original.MatchConditionJson, EffectiveFrom = original.EffectiveFrom, EffectiveTo = original.EffectiveTo,
            AllowDelegation = original.AllowDelegation, CreatedBy = actor.Id, TestedAt = now, TestedBy = actor.Id, PublishedAt = now, PublishedBy = actor.Id };
        db.WorkflowVersions.Add(replacement);
        db.WorkflowSteps.Add(new WorkflowStep { WorkflowVersionId = replacement.Id, Sequence = 1, Code = "APPROVAL", Name = "Administrator approval",
            ConditionJson = "{}", ApproverType = "User", ApproverReference = actor.Id.ToString(), DecisionMethod = "AnyOne",
            DueMinutes = steps[0].DueMinutes, ReminderOffsetMinutes = steps[0].ReminderOffsetMinutes, ReminderRepeatMinutes = steps[0].ReminderRepeatMinutes,
            EscalationMinutes = steps[0].EscalationMinutes, AllowDelegation = steps[0].AllowDelegation });
        definition.Version++; definition.UpdatedAt = now; definition.UpdatedBy = actor.Id;
        db.SystemSettings.Add(new SystemSetting { Module = "Demo", SettingKey = UpgradeKey, Label = "Demo journal approval prepared", Value = "true" });
        db.AuditLogs.Add(new AuditLog { ActorUserId = actor.Id, ActorName = actor.FullName, Resource = PermissionResources.Setting, EntityId = UpgradeKey,
            Action = "DEMO_JOURNAL_APPROVAL", Summary = "Versioned the untouched legacy journal approval whose original approver has no document scope. New journals use one administrator approval; existing instances and all user scope policies are retained.",
            BeforeJson = JsonSerializer.Serialize(new { Version = original.Id, Approver = oldActor, ScopePolicies = policies.Select(p => p.Id).ToArray() }),
            AfterJson = JsonSerializer.Serialize(new { Version = replacement.Id, Approver = actor.Id }) });
        await db.SaveChangesAsync(token); if (transaction is not null) await transaction.CommitAsync(token);
    }
}
