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

// Explicit preparation on a separate demo deployment. Existing workflows and
// source documents are preserved; source PRs still require their assigned approvers.
public sealed class PurchaseRfqDemoPreparation(ApplicationDbContext db, IConfiguration configuration, IPurchasingService purchasing,
    IPurchaseRfqService rfqs, IWorkflowConfigurationService workflows, AuditService audit)
{
    public const string SourcePrefix = "demo-rfq-20261103:";
    private static readonly SemaphoreSlim Gate = new(1, 1);
    private const string Resource = PermissionResources.PurchaseRfq;
    public async Task<PurchaseRfqResult> PrepareAsync(ClaimsPrincipal user, CancellationToken token = default)
    {
        if (!configuration.GetValue("PurchaseRfq:DemoPreparationEnabled", false) ||
            !Guid.TryParse(user.FindFirstValue(ClaimTypes.NameIdentifier), out var actor) ||
            !await db.Users.AnyAsync(x => x.Id == actor && x.IsBuiltinAdmin && x.Status == "Active" && !x.IsDeleted, token))
            return PurchaseRfqResult.Failure("Only an administrator of the separate demo deployment can prepare sourcing examples.");
        if (db.ActiveCompanyId.HasValue || db.ActiveBranchId.HasValue) return PurchaseRfqResult.Failure("Choose all permitted companies and branches before preparing sourcing examples.");
        await Gate.WaitAsync(token);
        try
        {
            await using var transaction = db.Database.IsRelational() ? await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, token) : null;
            try
            {
                await ConfigureAccessAsync(user, actor, token);
                if (!await db.WorkflowDefinitions.AnyAsync(x => x.Resource == Resource && x.EventCode == "SUBMIT", token))
                {
                    var created = await workflows.CreateAsync(user, new("Demo RFQ supplier selection", Resource, "SUBMIT", "One-level demo supplier selection approval.", "{}", null, null, false,
                        [new("Administrator approval", "{}", "User", actor.ToString(), "AnyOne", null, null, 1440, null, null, null, false)]), token);
                    if (!created.Succeeded) throw new InvalidOperationException(created.Error);
                    var tested = await workflows.MoveToTestAsync(user, created.VersionId!.Value, created.Version!.Value, token);
                    if (!tested.Succeeded) throw new InvalidOperationException(tested.Error);
                    var published = await workflows.PublishAsync(user, tested.VersionId!.Value, tested.Version!.Value, token);
                    if (!published.Succeeded) throw new InvalidOperationException(published.Error);
                }
                var preparedRfq = await db.PurchaseRfqs.SingleOrDefaultAsync(x => x.IdempotencyKey == SourcePrefix + "rfq", token);
                if (preparedRfq is not null)
                {
                    if (transaction is not null) await transaction.CommitAsync(token);
                    return PurchaseRfqResult.Success(preparedRfq.Id, preparedRfq.Number);
                }
                var branch = await db.Branches.Where(x => x.IsActive && db.Warehouses.Any(w => w.BranchId == x.Id && w.IsActive) &&
                    db.Departments.Any(d => d.BranchId == x.Id && d.IsActive)).OrderBy(x => x.Code).FirstOrDefaultAsync(token)
                    ?? throw new InvalidOperationException("An active demo branch, department and warehouse are required.");
                var warehouse = await db.Warehouses.Where(x => x.BranchId == branch.Id && x.IsActive).OrderBy(x => x.Code).FirstAsync(token);
                var department = await db.Departments.Where(x => x.BranchId == branch.Id && x.IsActive).OrderBy(x => x.Code).FirstAsync(token);
                var currency = await (from company in db.Companies join c in db.Currencies on company.BaseCurrencyId equals c.Id
                    where company.Id == branch.CompanyId && company.IsActive && !company.IsDeleted && c.IsActive && !c.IsDeleted && c.IsPurchaseEnabled select c).SingleAsync(token);
                var product = await db.Products.Where(x => x.IsActive && x.IsPurchasable && x.TrackingType == "None" &&
                    db.UnitsOfMeasure.Any(u => u.IsActive && u.Code == x.DefaultUom)).OrderBy(x => x.Code).FirstOrDefaultAsync(token)
                    ?? throw new InvalidOperationException("An active nonserial purchasing product with a configured base UOM is required.");
                var today = await BusinessDateClock.CompanyTodayAsync(db, token);
                var requests = new List<Guid>();
                for (var index = 1; index <= 2; index++)
                {
                    var key = SourcePrefix + "pr" + index;
                    var request = await db.PurchaseRequests.SingleOrDefaultAsync(x => x.IdempotencyKey == key, token);
                    if (request is null)
                    {
                        var created = await purchasing.CreatePurchaseRequestAsync(new(branch.Id, department.Id, warehouse.Id, currency.Id, actor,
                            today, today.AddDays(21), "Manual", key, "Fictional RFQ sourcing example; preserve original demo documents.", key), user, token);
                        Require(created.Succeeded, created.Errors);request = await db.PurchaseRequests.SingleAsync(x => x.Id == created.Id, token);
                    }
                    if (request.Status == "Draft")
                    {
                        if (!await db.PurchaseRequestLines.AnyAsync(x => x.PurchaseRequestId == request.Id, token))
                        {
                            var line = await purchasing.AddPurchaseRequestLineAsync(new(request.Id, product.Id, "Stock", product.DefaultUom, 5,
                                request.RequiredDate, null, 100000, "RFQ demonstration source quantity."), user, token);Require(line.Succeeded, line.Errors);
                        }
                        var submitted = await purchasing.SubmitPurchaseRequestAsync(request.Id, request.Version, user, token);Require(submitted.Succeeded, submitted.Errors);
                    }
                    requests.Add(request.Id);
                }
                var waiting = await db.PurchaseRequests.Where(x => requests.Contains(x.Id) && x.Status != "Approved" && x.Status != "PartiallySourced").CountAsync(token);
                if (waiting > 0)
                {
                    await audit.WriteAsync(user, "PREPARE_RFQ_SOURCE_REQUESTS", Resource, null, "Prepared demo source PRs through the purchasing domain; normal assigned approval remains required.", after: new { Requests = requests }, cancellationToken: token);
                    if (transaction is not null) await transaction.CommitAsync(token);
                    return PurchaseRfqResult.Success(Guid.Empty, "Source PRs await their assigned approvers. Approve them, then prepare again to create the RFQ.");
                }
                var existing = await db.PurchaseRfqs.SingleOrDefaultAsync(x => x.IdempotencyKey == SourcePrefix + "rfq", token);
                if (existing is null)
                {
                    var candidates = await db.BusinessPartners.Where(x => x.IsActive && !x.IsBlacklisted && (x.PartnerType == "Supplier" || x.PartnerType == "Both")).OrderBy(x => x.Code).ToListAsync(token);
                    var suppliers = new List<Guid>();
                    foreach (var candidate in candidates)
                    { if ((await new SupplierEligibilityService(db).CheckAsync(candidate.Id, token: token)).Eligible) suppliers.Add(candidate.Id);if (suppliers.Count == 2) break; }
                    if (suppliers.Count < 2) throw new InvalidOperationException("Prepare valid qualification for two existing demo suppliers first.");
                    var lines = await db.PurchaseRequestLines.Where(x => requests.Contains(x.PurchaseRequestId)).OrderBy(x => x.PurchaseRequestId).ThenBy(x => x.LineNumber).ToListAsync(token);
                    var created = await rfqs.CreateAsync(new("Demo supplier comparison · two PRs", today, today.AddDays(7),
                        lines.Select(x => new RfqSourceQuantity(x.Id, x.RequestedQuantity - x.SourcedQuantity, x.Version)).ToArray(), suppliers,
                        "Fictional supplier responses for the separate demonstration deployment.", SourcePrefix + "rfq"), user, token);
                    Require(created.Succeeded, created.Errors);existing = await db.PurchaseRfqs.SingleAsync(x => x.Id == created.Id, token);
                    RequireResult(await rfqs.IssueAsync(new(existing.Id, existing.Version, SourcePrefix + "issue"), user, token));
                    var demand = await db.PurchaseRfqLines.Where(x => x.PurchaseRfqId == existing.Id).OrderBy(x => x.LineNumber).ToListAsync(token);
                    var unit = await db.UnitsOfMeasure.SingleAsync(x => x.Code == product.DefaultUom && x.IsActive, token);
                    for (var index = 0; index < suppliers.Count; index++)
                        RequireResult(await rfqs.RecordBidAsync(new(existing.Id, suppliers[index], "DEMO-OFFER-" + (index + 1), currency.Id,
                            today, today.AddDays(90), null, index == 0 ? 7 : 2, index == 0 ? 3000 : 0, [],
                            demand.Select(x => new SupplierBidLineInput(x.Id, unit.Id, x.RequestedQuantity, index == 0 ? 100000 : 102000, 0, index == 0 ? 7 : 2, null)).ToArray(),
                            "Fictional commercial offer for demonstration only.", existing.Version, SourcePrefix + "bid" + index), user, token));
                }
                await audit.WriteAsync(user, "PREPARE_DEMO_RFQ", Resource, existing.Id.ToString(), "Prepared sourcing examples through domain commands. Supplier selection still requires normal approval.", after: new { Rfq = existing.Id, Requests = requests }, cancellationToken: token);
                if (transaction is not null) await transaction.CommitAsync(token);
                return PurchaseRfqResult.Success(existing.Id, existing.Number);
            }
            catch (InvalidOperationException error)
            {
                if (transaction is not null) await transaction.RollbackAsync(CancellationToken.None);db.ChangeTracker.Clear();return PurchaseRfqResult.Failure(error.Message);
            }
        }
        finally { Gate.Release(); }
    }
    private static void RequireResult(PurchaseRfqResult result) => Require(result.Succeeded, result.Errors);
    private static void Require(bool success, IReadOnlyList<string>? errors) { if (!success) throw new InvalidOperationException(string.Join("; ", errors ?? [])); }
    private async Task ConfigureAccessAsync(ClaimsPrincipal user, Guid actor, CancellationToken token)
    {
        var definitions = await db.FieldDefinitions.Where(x => x.Resource == Resource).ToListAsync(token);
        foreach (var key in new[] { "number", "status", "lines", "bids", "selectionReason" })
            if (definitions.All(x => x.FieldKey != key))
            {
                var field = new FieldDefinition { Resource = Resource, FieldKey = key, Name = "RFQ " + key, IsSensitive = key is "lines" or "bids" or "selectionReason", CreatedBy = actor, UpdatedBy = actor };
                definitions.Add(field);db.FieldDefinitions.Add(field);
            }
        var grants = await db.RolePermissions.Where(x => x.Resource == PermissionResources.Purchasing && x.IsAllowed &&
            db.Roles.Any(r => r.Id == x.RoleId && !r.IsDeleted)).ToListAsync(token);
        foreach (var role in grants.GroupBy(x => x.RoleId).Where(x => x.Any(g => g.Action == "VIEW")))
        {
            foreach (var grant in role)
                if (!await db.RolePermissions.AnyAsync(x => x.RoleId == role.Key && x.Resource == Resource && x.Action == grant.Action, token))
                    db.RolePermissions.Add(new() { RoleId = role.Key, Resource = Resource, Action = grant.Action, IsAllowed = true });
            var edit = role.Any(x => x.Action == "EDIT");var unmask = edit || role.Any(x => x.Action == "APPROVE");
            foreach (var field in definitions)
                if (!await db.RoleFieldAccesses.AnyAsync(x => x.RoleId == role.Key && x.FieldDefinitionId == field.Id, token))
                    db.RoleFieldAccesses.Add(new() { RoleId = role.Key, FieldDefinitionId = field.Id, TableVisible = true, FormVisible = true, IsReadOnly = !edit, CanViewUnmasked = !field.IsSensitive || unmask });
        }
        await audit.WriteAsync(user, "PREPARE_RFQ_ACCESS", Resource, null, "Added only missing demo RFQ fields and grants matching purchasing access; existing explicit rules retained.", cancellationToken: token);
    }
}
