using SOP.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Service;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Service;

namespace SOP.Pages.WorkOrders;

public sealed class CreateModel(
    ApplicationDbContext db,
    IWorkOrderService workOrderService,
    IPermissionChecker permissionChecker) : PageModel
{
    [BindProperty(SupportsGet = true)] public Guid CaseId { get; set; }
    [BindProperty] public InputModel Input { get; set; } = new();

    public CaseSummary? ParentCase { get; private set; }
    public IReadOnlyList<SelectListItem> BranchOptions { get; private set; } = [];
    public IReadOnlyList<SelectListItem> OwnerOptions { get; private set; } = [];
    public IReadOnlyList<SelectListItem> WorkTypeOptions { get; private set; } = [];
    public IReadOnlyList<SelectListItem> PriorityOptions { get; private set; } = [];

    public async Task<IActionResult> OnGetAsync()
    {
        if (!await CanCreateAsync())
        {
            return Forbid();
        }
        if (!await LoadAsync())
        {
            return NotFound();
        }
        Input.Subject = ParentCase!.Subject;
        Input.BranchId = (await db.ReadTransactionDefaultsAsync(User, HttpContext.RequestAborted))?.BranchId ?? Guid.Empty;
        Input.Priority = ParentCase.Priority;
        Input.ServiceAddress = ParentCase.CustomerAddress ?? string.Empty;
        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        if (!await CanCreateAsync())
        {
            return Forbid();
        }
        if (!await LoadAsync())
        {
            return NotFound();
        }
        if (!ModelState.IsValid)
        {
            return Page();
        }

        var result = await workOrderService.CreateAsync(
            new CreateWorkOrderCommand(
                CaseId,
                Input.BranchId,
                Input.OwnerUserId,
                Input.Subject,
                Input.Description,
                Input.WorkType,
                Input.Priority,
                Input.ServiceAddress,
                Input.ScheduledStart,
                Input.ScheduledEnd),
            User);
        if (!result.Succeeded)
        {
            foreach (var error in result.Errors ?? [])
            {
                ModelState.AddModelError(string.Empty, error);
            }
            return Page();
        }

        return await this.ToTransactionAsync<SOPMODEL.Entities.Service.WorkOrder>(db, result.Id, "/WorkOrders/Overview", "/WorkOrders/Index");
    }

    private async Task<bool> CanCreateAsync() =>
        await permissionChecker.HasPermissionAsync(
            User,
            PermissionResources.WorkOrder,
            PermissionActions.Create);

    private async Task<bool> LoadAsync()
    {
        ParentCase = await (
            from serviceCase in db.ServiceCases.AsNoTracking()
            join partner in db.BusinessPartners.AsNoTracking()
                on serviceCase.BusinessPartnerId equals partner.Id
            where serviceCase.Id == CaseId &&
                  !serviceCase.IsDeleted &&
                  ServiceCaseStatuses.OpenStatuses.Contains(serviceCase.Status)
            select new CaseSummary(
                serviceCase.Id,
                serviceCase.Number,
                serviceCase.Subject,
                serviceCase.Priority,
                partner.Code,
                partner.Name,
                partner.Address))
            .SingleOrDefaultAsync();
        if (ParentCase is null)
        {
            return false;
        }

        using var entry = db.BeginTransactionEntry();
        BranchOptions = await db.Branches.AsNoTracking()
            .Where(x => x.IsActive)
            .OrderBy(x => x.Code)
            .Select(x => new SelectListItem(
                x.Code + " · " + x.Name,
                x.Id.ToString()))
            .ToListAsync();
        OwnerOptions = await db.Users.AsNoTracking()
            .Where(x => x.Status == UserStatuses.Active)
            .OrderBy(x => x.FullName)
            .Select(x => new SelectListItem(x.FullName, x.Id.ToString()))
            .ToListAsync();
        WorkTypeOptions = WorkOrderTypes.All
            .Select(x => new SelectListItem(x, x))
            .ToList();
        PriorityOptions = ServiceCasePriorities.All
            .Select(x => new SelectListItem(x, x))
            .ToList();

        if (Input.OwnerUserId == Guid.Empty &&
            Guid.TryParse(OwnerOptions.FirstOrDefault()?.Value, out var ownerId))
        {
            Input.OwnerUserId = ownerId;
        }
        return true;
    }

    public sealed class InputModel
    {
        public Guid BranchId { get; set; }
        public Guid OwnerUserId { get; set; }
        public string Subject { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public string WorkType { get; set; } = WorkOrderTypes.Repair;
        public string Priority { get; set; } = ServiceCasePriorities.Medium;
        public string ServiceAddress { get; set; } = string.Empty;
        public DateTime? ScheduledStart { get; set; }
        public DateTime? ScheduledEnd { get; set; }
    }

    public sealed record CaseSummary(
        Guid Id,
        string Number,
        string Subject,
        string Priority,
        string CustomerCode,
        string CustomerName,
        string? CustomerAddress);
}
