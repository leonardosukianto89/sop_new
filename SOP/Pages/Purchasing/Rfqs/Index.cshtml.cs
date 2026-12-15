using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using SOPDB.Persistence;
using SOPDB.Purchasing;
using SOPDB.Security;

namespace SOP.Pages.Purchasing.Rfqs;

public sealed class IndexModel(ApplicationDbContext db, IPermissionChecker permissions) : PageModel
{
    [BindProperty(SupportsGet = true)] public string? Search { get; set; }
    [BindProperty(SupportsGet = true)] public int PageNumber { get; set; } = 1;
    public int Total { get; private set; }
    public bool CanCreate { get; private set; }
    public bool CanPrepare { get; private set; }
    public IReadOnlyList<SourceRequest> DemoRequests { get; private set; } = [];
    public Dictionary<Guid, string> SourceApprovers { get; private set; } = [];
    [TempData] public string? Message { get; set; }
    public IReadOnlyList<Row> Items { get; private set; } = [];
    public async Task<IActionResult> OnGetAsync()
    {
        if (!await PurchaseRfqAccess.CanAsync(db, permissions, User, "VIEW", false)) return Forbid();
        CanCreate = await PurchaseRfqAccess.CanAsync(db, permissions, User, "CREATE", editing: true);
        var actor = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
        CanPrepare = HttpContext.RequestServices.GetRequiredService<IConfiguration>().GetValue("PurchaseRfq:DemoPreparationEnabled", false) &&
            Guid.TryParse(actor, out var actorId) && await db.Users.AnyAsync(x => x.Id == actorId && x.IsBuiltinAdmin && !x.IsDeleted && x.Status == "Active");
        DemoRequests = await db.PurchaseRequests.AsNoTracking().Where(x => x.IdempotencyKey != null && x.IdempotencyKey.StartsWith(PurchaseRfqDemoPreparation.SourcePrefix))
            .OrderBy(x => x.Number).Select(x => new SourceRequest(x.Id, x.Number, x.Status)).ToListAsync();
        var sourceIds = DemoRequests.Select(x => x.Id).ToArray();
        var assignments = await (from workflow in db.WorkflowInstances.AsNoTracking() join action in db.ApprovalActions.AsNoTracking() on workflow.Id equals action.WorkflowInstanceId
            join account in db.Users.AsNoTracking() on action.AssignedUserId equals account.Id
            where sourceIds.Contains(workflow.EntityId) && workflow.Resource == PermissionResources.Purchasing && workflow.Status == "Running" &&
                action.WorkflowStepId == workflow.CurrentStepId && action.CycleNumber == workflow.CycleNumber && action.Action == "Assigned"
            select new { workflow.EntityId, Login = account.UserName }).Distinct().ToListAsync();
        SourceApprovers = assignments.GroupBy(x => x.EntityId).ToDictionary(x => x.Key, x => string.Join(", ", x.Select(y => y.Login)));
        var query = db.PurchaseRfqs.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(Search)) { var term = Search.Trim().ToLower();query = query.Where(x => x.Number.ToLower().Contains(term)); }
        Total = await query.CountAsync();PageNumber = Math.Clamp(PageNumber, 1, Math.Max(1, (Total + 19) / 20));
        Items = await query.OrderByDescending(x => x.CreatedAt).ThenBy(x => x.Id).Skip((PageNumber - 1) * 20).Take(20)
            .Select(x => new Row(x.Id, x.Number, x.Status, x.RequestDate, x.ResponseDeadline)).ToListAsync();
        return Page();
    }
    public async Task<IActionResult> OnPostPrepareAsync()
    {
        var result = await HttpContext.RequestServices.GetRequiredService<PurchaseRfqDemoPreparation>().PrepareAsync(User, HttpContext.RequestAborted);
        Message = result.Succeeded ? result.Number : SOP.Localization.UiText.Messages(result.Errors ?? []);
        return result.Succeeded && result.Id != Guid.Empty ? RedirectToPage("Overview", new { id = result.Id }) : RedirectToPage();
    }
    public sealed record SourceRequest(Guid Id, string Number, string Status);
    public sealed record Row(Guid Id, string Number, string Status, DateOnly Date, DateOnly Deadline);
}
