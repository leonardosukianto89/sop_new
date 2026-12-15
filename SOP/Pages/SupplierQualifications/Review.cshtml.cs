using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Purchasing;
using SOPAPPLICATION.Security;
using SOPDB.Persistence;
using SOPDB.Purchasing;
using SOPDB.Security;
using SOPDB.Services;
using SOPMODEL.Entities.MasterData;
using SOPMODEL.Entities.Purchasing;

namespace SOP.Pages.SupplierQualifications;

public sealed class ReviewModel(ApplicationDbContext db, IPermissionChecker permissions, ISupplierQualificationService service,
    IFieldAccessService fields) : PageModel
{
    [BindProperty(SupportsGet = true)] public Guid SupplierId { get; set; }
    [BindProperty(SupportsGet = true)] public Guid? Id { get; set; }
    [BindProperty] public long ExpectedVersion { get; set; }
    [BindProperty] public long ExpectedWorkflowVersion { get; set; }
    [BindProperty] public string IdempotencyKey { get; set; } = Guid.NewGuid().ToString("N");
    [BindProperty] public DateOnly ValidFrom { get; set; }
    [BindProperty] public DateOnly ValidTo { get; set; }
    [BindProperty] public string? Summary { get; set; }
    [BindProperty] public string? Reason { get; set; }
    [BindProperty] public List<CriterionInput> Criteria { get; set; } = [];
    [TempData] public string? Message { get; set; }
    public BusinessPartner Supplier { get; private set; } = default!;
    public SupplierQualification? Qualification { get; private set; }
    public SupplierQualificationReview? Review { get; private set; }
    public SupplierEligibility Eligibility { get; private set; } = default!;
    public IReadOnlyList<SupplierQualificationReview> Reviews { get; private set; } = [];
    public IReadOnlyList<SupplierQualificationDecision> History { get; private set; } = [];
    public IReadOnlyList<Approver> Approvers { get; private set; } = [];
    public FieldAccessPolicy Policy { get; private set; } = new(new Dictionary<string, FieldAccessRule>());
    public bool CanCreate { get; private set; }
    public bool CanEdit { get; private set; }
    public bool CanSubmit { get; private set; }
    public bool CanSuspend { get; private set; }
    public Guid? WorkflowId { get; private set; }
    public string? DisplaySummary => Review is null ? null : Policy.Protect("summary", Review.Summary);
    public bool ShowAssessment => Policy.IsFormVisible("criteria");
    public bool UnmaskedAssessment => Policy.Rules.TryGetValue("criteria", out var rule) && (!rule.IsSensitive || rule.CanViewUnmasked);
    public bool UnmaskedDetails => new[] { "criteria", "summary", "validFrom", "validTo" }.All(key => Policy.IsFormVisible(key) &&
        Policy.Rules.TryGetValue(key, out var rule) && (!rule.IsSensitive || rule.CanViewUnmasked));
    public bool CanApprove { get; private set; }
    public bool CanReject { get; private set; }
    public bool CanRequestRevision { get; private set; }

    public async Task<IActionResult> OnGetAsync()
    {
        if (!await permissions.HasPermissionAsync(User, PermissionResources.SupplierQualification, PermissionActions.View) ||
            !await permissions.HasPermissionAsync(User, PermissionResources.BusinessPartner, PermissionActions.View)) return Forbid();
        if (Id.HasValue)
        {
            Review = await db.SupplierQualificationReviews.AsNoTracking().SingleOrDefaultAsync(x => x.Id == Id, HttpContext.RequestAborted);
            if (Review is null) return NotFound();
            SupplierId = Review.SupplierId;
        }
        var supplier = await db.BusinessPartners.AsNoTracking().SingleOrDefaultAsync(x => x.Id == SupplierId &&
            (x.PartnerType == "Supplier" || x.PartnerType == "Both"));
        if (supplier is null) return NotFound();Supplier = supplier;
        Qualification = await db.SupplierQualifications.AsNoTracking().SingleOrDefaultAsync(x => x.SupplierId == SupplierId);
        if (!Id.HasValue && Qualification?.CurrentReviewId is Guid current)
            Review = await db.SupplierQualificationReviews.AsNoTracking().SingleOrDefaultAsync(x => x.Id == current);
        Policy = await fields.GetPolicyAsync(User, PermissionResources.SupplierQualification, cancellationToken: HttpContext.RequestAborted);
        Eligibility = await new SupplierEligibilityService(db).CheckAsync(SupplierId, token: HttpContext.RequestAborted);
        Reviews = await db.SupplierQualificationReviews.AsNoTracking().Where(x => x.SupplierId == SupplierId).OrderByDescending(x => x.RevisionNumber).Take(50).ToListAsync();
        var reviewIds = Reviews.Select(x => x.Id).ToArray();
        History = await db.SupplierQualificationDecisions.AsNoTracking().Where(x => x.SupplierId == SupplierId &&
            (!x.ReviewId.HasValue || reviewIds.Contains(x.ReviewId.Value))).OrderByDescending(x => x.OccurredAt).Take(100).ToListAsync();
        CanCreate = await permissions.HasPermissionAsync(User, PermissionResources.SupplierQualification, PermissionActions.Create);
        var editable = new[] { "criteria", "summary", "validFrom", "validTo" }.All(key => Policy.CanEdit(key));
        CanCreate &= editable && UnmaskedDetails && Review?.Status is not ("Draft" or "PendingApproval");
        CanEdit = Review?.Status == "Draft" && editable && UnmaskedDetails && await permissions.HasPermissionAsync(User, PermissionResources.SupplierQualification, PermissionActions.Edit);
        CanSubmit = Review?.Status == "Draft" && UnmaskedDetails && SupplierQualificationRules.SubmissionError(Review.CriteriaJson) is null &&
            await permissions.HasPermissionAsync(User, PermissionResources.SupplierQualification, PermissionActions.Submit);
        CanSuspend = Qualification is not null && await permissions.HasPermissionAsync(User, PermissionResources.SupplierQualification, PermissionActions.Cancel);
        if (Review is not null)
        {
            ValidFrom = Review.ValidFrom;ValidTo = Review.ValidTo;Summary = DisplaySummary;
            if (ShowAssessment && UnmaskedAssessment)
                Criteria = (JsonSerializer.Deserialize<SupplierQualificationCriterion[]>(Review.CriteriaJson) ?? []).Select(x => new CriterionInput { Code = x.Code, Name = x.Name, Required = x.Required, Result = x.Result, Evidence = x.Evidence }).ToList();
            var workflow = await db.WorkflowInstances.AsNoTracking().Where(x => x.EntityId == Review.Id && x.Resource == PermissionResources.SupplierQualification)
                .OrderByDescending(x => x.DocumentRevisionNo).FirstOrDefaultAsync();
            WorkflowId = workflow?.Id;
            ExpectedWorkflowVersion = workflow?.Version ?? 0;
            if (workflow?.Status == "Running")
            {
                Approvers = await (from assignment in db.ApprovalActions.AsNoTracking() join user in db.Users.AsNoTracking() on assignment.AssignedUserId equals user.Id
                    where assignment.WorkflowInstanceId == workflow.Id && assignment.WorkflowStepId == workflow.CurrentStepId && assignment.Action == "Assigned" && assignment.CycleNumber == workflow.CycleNumber
                    select new Approver(user.Id, user.UserName ?? "Approver")).Distinct().ToListAsync();
                var actor = Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : Guid.Empty;
                var assigned = Approvers.Any(x => x.Id == actor);
                CanApprove = assigned && UnmaskedDetails && await permissions.HasPermissionAsync(User, PermissionResources.SupplierQualification, PermissionActions.Approve);
                CanReject = assigned && UnmaskedDetails && await permissions.HasPermissionAsync(User, PermissionResources.SupplierQualification, PermissionActions.Reject);
                CanRequestRevision = assigned && UnmaskedDetails && await permissions.HasPermissionAsync(User, PermissionResources.SupplierQualification, PermissionActions.RequestRevision);
            }
        }
        else { ValidFrom = await BusinessDateClock.CompanyTodayAsync(db);ValidTo = ValidFrom.AddYears(1).AddDays(-1); }
        return Page();
    }

    public Task<IActionResult> OnPostCreateAsync() => ExecuteAsync(() => service.CreateReviewAsync(new(SupplierId, ValidFrom, ValidTo, ExpectedVersion, IdempotencyKey), User, HttpContext.RequestAborted), [nameof(SupplierId), nameof(ValidFrom), nameof(ValidTo), nameof(ExpectedVersion), nameof(IdempotencyKey)]);
    public Task<IActionResult> OnPostSaveAsync() => ExecuteAsync(() => service.UpdateReviewAsync(new(Id ?? Guid.Empty, ExpectedVersion, ValidFrom, ValidTo,
        Criteria.Select(x => new SupplierQualificationCriterion(x.Code, x.Name, x.Required, x.Result, x.Evidence)).ToArray(), Summary, IdempotencyKey), User, HttpContext.RequestAborted), [nameof(Id), nameof(Criteria), nameof(ValidFrom), nameof(ValidTo), nameof(Summary), nameof(ExpectedVersion), nameof(IdempotencyKey)]);
    public Task<IActionResult> OnPostSubmitAsync() => ExecuteAsync(() => service.SubmitAsync(new(Id ?? Guid.Empty, ExpectedVersion, IdempotencyKey), User, HttpContext.RequestAborted), [nameof(Id), nameof(ExpectedVersion), nameof(IdempotencyKey)]);
    public Task<IActionResult> OnPostDecisionAsync(string decision) => ExecuteAsync(() => service.DecideAsync(new(Id ?? Guid.Empty, ExpectedVersion, decision, Reason, IdempotencyKey, ExpectedWorkflowVersion), User, HttpContext.RequestAborted), [nameof(Id), nameof(Reason), nameof(ExpectedVersion), nameof(ExpectedWorkflowVersion), nameof(IdempotencyKey)]);
    public Task<IActionResult> OnPostSuspendAsync() => ExecuteAsync(() => service.SuspendAsync(new(SupplierId, ExpectedVersion, Reason ?? "", IdempotencyKey), User, HttpContext.RequestAborted), [nameof(SupplierId), nameof(Reason), nameof(ExpectedVersion), nameof(IdempotencyKey)]);
    public Task<IActionResult> OnPostCancelAsync() => ExecuteAsync(() => service.CancelReviewAsync(new(Id ?? Guid.Empty, ExpectedVersion, "Cancelled", Reason, IdempotencyKey), User, HttpContext.RequestAborted), [nameof(Id), nameof(Reason), nameof(ExpectedVersion), nameof(IdempotencyKey)]);

    private async Task<IActionResult> ExecuteAsync(Func<Task<SupplierQualificationResult>> work, string[] inputs)
    {
        foreach (var key in ModelState.Keys.Where(x => !inputs.Any(input => x.Equals(input, StringComparison.OrdinalIgnoreCase) || x.StartsWith(input + "[", StringComparison.OrdinalIgnoreCase))).ToArray()) ModelState.Remove(key);
        if (!ModelState.IsValid) { Message = "Invalid qualification date, version or assessment value.";return RedirectToPage(new { SupplierId, Id }); }
        var result = await work();Message = result.Succeeded ? "Qualification updated." : SOP.Localization.UiText.Messages(result.Errors ?? []);
        return RedirectToPage(new { SupplierId, Id = result.Succeeded && result.Id != SupplierId ? result.Id : Id });
    }
    public sealed class CriterionInput
    {
        public string Code { get; set; } = "";public string Name { get; set; } = "";public bool Required { get; set; }
        public string Result { get; set; } = "NotReviewed";public string? Evidence { get; set; }
    }
    public sealed record Approver(Guid Id, string Login);
}
