using System.Data;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using SOPAPPLICATION.Purchasing;
using SOPAPPLICATION.Workflow;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;
using SOPMODEL.Entities;

namespace SOPDB.Purchasing;

// Explicit administrator action. Startup and migrations never approve suppliers.
public sealed class SupplierQualificationDemoPreparation(ApplicationDbContext db, IConfiguration configuration,
    ISupplierQualificationService reviews, IWorkflowConfigurationService workflows, AuditService audit)
{
    private static readonly SemaphoreSlim Gate = new(1, 1);
    private const string Resource = PermissionResources.SupplierQualification;
    private const string WorkflowName = "Demo supplier qualification approval";
    private static readonly string[] Actions = ["VIEW", "CREATE", "EDIT", "SUBMIT", "APPROVE", "REJECT", "REQUEST_REVISION", "CANCEL"];

    public async Task<SupplierQualificationResult> PrepareAsync(ClaimsPrincipal principal, CancellationToken token = default)
    {
        if (!(configuration.GetValue("DemoData:Enabled", false) || configuration.GetValue("SupplierQualification:DemoPreparationEnabled", false)) ||
            !Guid.TryParse(principal.FindFirstValue(ClaimTypes.NameIdentifier), out var actor) ||
            !await db.Users.AnyAsync(x => x.Id == actor && x.IsBuiltinAdmin && !x.IsDeleted && x.Status == UserStatuses.Active, token))
            return SupplierQualificationResult.Failure("Only an active administrator of the demo deployment can prepare supplier qualification.");
        if (db.ActiveCompanyId.HasValue || db.ActiveBranchId.HasValue)
            return SupplierQualificationResult.Failure("Choose all permitted companies and branches before preparing the default demo reviews.");
        await Gate.WaitAsync(token);
        try
        {
            await using var tx = db.Database.IsRelational() ? await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, token) : null;
            try
            {
                await ConfigureAccessAsync(principal, actor, token);
                var existing = await (from definition in db.WorkflowDefinitions join version in db.WorkflowVersions on definition.Id equals version.WorkflowDefinitionId
                    where definition.Resource == Resource && definition.EventCode == "SUBMIT" && definition.IsActive && version.Status == "Published"
                    select new { definition.Name, version.Id }).ToListAsync(token);
                if (existing.Count == 0)
                {
                    if (await db.WorkflowDefinitions.AnyAsync(x => x.Resource == Resource && x.EventCode == "SUBMIT", token))
                        throw new InvalidOperationException("An existing supplier qualification workflow needs administrator publication. Its configuration was preserved.");
                    var created = await workflows.CreateAsync(principal, new(WorkflowName, Resource, "SUBMIT",
                        "One-level demo approval; administrator can configure additional levels.", "{}", null, null, false,
                        [new("Administrator approval", "{}", "User", actor.ToString(), "AnyOne", null, null, 1440, null, null, null, false)]), token);
                    if (!created.Succeeded) throw new InvalidOperationException(created.Error);
                    var tested = await workflows.MoveToTestAsync(principal, created.VersionId!.Value, created.Version!.Value, token);
                    if (!tested.Succeeded) throw new InvalidOperationException(tested.Error);
                    var published = await workflows.PublishAsync(principal, tested.VersionId!.Value, tested.Version!.Value, token);
                    if (!published.Succeeded) throw new InvalidOperationException(published.Error);
                }
                else
                {
                    var versionIds = existing.Select(x => x.Id).ToArray();
                    var steps = await db.WorkflowSteps.Where(x => versionIds.Contains(x.WorkflowVersionId)).ToListAsync(token);
                    if (existing.Count != 1 || existing[0].Name != WorkflowName || steps.Count != 1 || steps[0].ApproverType != "User" || steps[0].ApproverReference != actor.ToString())
                        throw new InvalidOperationException("The configured approval workflow is preserved. Complete qualification using its assigned approvers instead of demo preparation.");
                }
                var codes = Enumerable.Range(1, 10).Select(x => $"BP{x:0000}").ToArray();
                var suppliers = await db.BusinessPartners.Where(x => codes.Contains(x.Code) && x.IsActive && !x.IsBlacklisted &&
                    (x.PartnerType == "Supplier" || x.PartnerType == "Both") && !db.SupplierQualifications.Any(q => q.SupplierId == x.Id)).OrderBy(x => x.Code).ToListAsync(token);
                var today = await BusinessDateClock.CompanyTodayAsync(db, token);
                var prepared = new List<Guid>();
                foreach (var supplier in suppliers)
                {
                    var prefix = $"demo-qualification:{supplier.Id:N}";
                    var created = await reviews.CreateReviewAsync(new(supplier.Id, today.AddYears(-1), today.AddYears(1), 0, prefix + ":create"), principal, token);
                    Require(created);
                    var review = await db.SupplierQualificationReviews.SingleAsync(x => x.Id == created.Id, token);
                    var criteria = SupplierQualificationRules.InitialCriteria().Select(x => x with { Result = "Pass", Evidence = $"DEMO reference {supplier.Code}/{x.Code}: fictional assessment of the existing demo supplier profile." }).ToArray();
                    Require(await reviews.UpdateReviewAsync(new(review.Id, review.Version, review.ValidFrom, review.ValidTo, criteria,
                        "Fictional demonstration assessment; does not represent a real supplier certification.", prefix + ":assessment"), principal, token));
                    Require(await reviews.SubmitAsync(new(review.Id, review.Version, prefix + ":submit"), principal, token));
                    var approvalVersion = await db.WorkflowInstances.Where(x => x.Resource == Resource && x.EntityId == review.Id && x.Status == "Running").Select(x => x.Version).SingleAsync(token);
                    Require(await reviews.DecideAsync(new(review.Id, review.Version, "Approved", "Approved for the separate demonstration dataset.", prefix + ":approve", approvalVersion), principal, token));
                    prepared.Add(supplier.Id);
                }
                if (prepared.Count > 0)
                    await audit.WriteAsync(principal, "PREPARE_DEMO_QUALIFICATION", Resource, null,
                        "Prepared untouched default demo suppliers using assessment, submission and workflow approval; existing masters, reviews and transactions retained.", after: new { Suppliers = prepared }, cancellationToken: token);
                if (tx is not null) await tx.CommitAsync(token);
                return SupplierQualificationResult.Success(Guid.Empty, prepared.Count.ToString(System.Globalization.CultureInfo.InvariantCulture));
            }
            catch (InvalidOperationException error)
            {
                if (tx is not null) await tx.RollbackAsync(CancellationToken.None);
                db.ChangeTracker.Clear();return SupplierQualificationResult.Failure(error.Message);
            }
        }
        finally { Gate.Release(); }
    }

    private static void Require(SupplierQualificationResult result)
    { if (!result.Succeeded) throw new InvalidOperationException(string.Join("; ", result.Errors ?? [])); }

    private async Task ConfigureAccessAsync(ClaimsPrincipal principal, Guid actor, CancellationToken token)
    {
        var added = 0;
        var definitions = await db.FieldDefinitions.Where(x => x.Resource == Resource).ToListAsync(token);
        foreach (var spec in new[] { ("number", "Review number", false), ("status", "Qualification status", false),
            ("validFrom", "Valid from", false), ("validTo", "Valid to", false), ("criteria", "Assessment and evidence", true), ("summary", "Review summary", true) })
        {
            if (definitions.Any(x => x.FieldKey == spec.Item1)) continue;
            var field = new FieldDefinition { Resource = Resource, FieldKey = spec.Item1, Name = spec.Item2, IsSensitive = spec.Item3,
                DataType = spec.Item1.StartsWith("valid", StringComparison.Ordinal) ? "Date" : "Text", CreatedBy = actor, UpdatedBy = actor };
            definitions.Add(field);db.FieldDefinitions.Add(field);added++;
        }
        var grants = await db.RolePermissions.Where(x => x.Resource == PermissionResources.Purchasing && x.IsAllowed && Actions.Contains(x.Action) &&
            db.Roles.Any(r => r.Id == x.RoleId && !r.IsDeleted)).ToListAsync(token);
        foreach (var role in grants.GroupBy(x => x.RoleId))
        {
            if (!role.Any(x => x.Action == "VIEW")) continue;
            foreach (var grant in role)
                if (!await db.RolePermissions.AnyAsync(x => x.RoleId == role.Key && x.Resource == Resource && x.Action == grant.Action, token))
                { db.RolePermissions.Add(new() { RoleId = role.Key, Resource = Resource, Action = grant.Action, IsAllowed = true });added++; }
            var edit = role.Any(x => x.Action == "EDIT");var sensitive = edit || role.Any(x => x.Action == "APPROVE");
            foreach (var field in definitions)
                if (!await db.RoleFieldAccesses.AnyAsync(x => x.RoleId == role.Key && x.FieldDefinitionId == field.Id, token))
                { db.RoleFieldAccesses.Add(new() { RoleId = role.Key, FieldDefinitionId = field.Id, TableVisible = true, FormVisible = true, IsReadOnly = !edit, CanViewUnmasked = !field.IsSensitive || sensitive });added++; }
        }
        if (added > 0) await audit.WriteAsync(principal, "PREPARE_QUALIFICATION_ACCESS", Resource, null,
            "Added missing qualification fields and demo role grants matching existing purchasing permissions; existing access rules retained.", after: new { Added = added }, cancellationToken: token);
    }
}
