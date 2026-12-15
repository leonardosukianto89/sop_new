using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Service;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Service;

namespace SOP.Pages.Cases;

public sealed class OverviewModel(
    ApplicationDbContext db,
    IServiceCaseService serviceCaseService,
    IPermissionChecker permissionChecker,
    UiPreferenceService preferences) : PageModel
{
    [BindProperty(SupportsGet = true)] public Guid Id { get; set; }

    [BindProperty] public Guid EditBusinessPartnerId { get; set; }
    [BindProperty] public string EditSubject { get; set; } = string.Empty;
    [BindProperty] public string EditDescription { get; set; } = string.Empty;
    [BindProperty] public string EditPriority { get; set; } = ServiceCasePriorities.Medium;
    [BindProperty] public string EditOrigin { get; set; } = ServiceCaseOrigins.Phone;
    [BindProperty] public string? EditContactName { get; set; }
    [BindProperty] public string? EditContactEmail { get; set; }
    [BindProperty] public string? EditContactPhone { get; set; }
    [BindProperty] public DateTime? EditTargetResolutionAt { get; set; }
    [BindProperty] public string NewStatus { get; set; } = ServiceCaseStatuses.InProgress;
    [BindProperty] public string? ResolutionNote { get; set; }
    [BindProperty] public Guid NewOwnerUserId { get; set; }
    [BindProperty] public string? TransferReason { get; set; }

    [TempData] public string? Flash { get; set; }

    public CaseDetails? Item { get; private set; }
    public IReadOnlyList<OverviewField> Fields { get; private set; } = [];
    public IReadOnlyList<SelectListItem> BusinessPartnerOptions { get; private set; } = [];
    public IReadOnlyList<SelectListItem> OwnerOptions { get; private set; } = [];
    public IReadOnlyList<SelectListItem> PriorityOptions { get; private set; } = [];
    public IReadOnlyList<SelectListItem> OriginOptions { get; private set; } = [];
    public IReadOnlyList<SelectListItem> StatusOptions { get; private set; } = [];
    public IReadOnlyList<WorkOrderRow> WorkOrders { get; private set; } = [];
    public bool CanEdit { get; private set; }
    public bool CanViewWorkOrder { get; private set; }
    public bool CanCreateWorkOrder { get; private set; }
    public int PageSize { get; private set; }

    public string CompanyTimezone { get; private set; } = "Asia/Jakarta";
    public string FormatTime(DateTime? instant, string empty = "-") =>
        SOP.Services.CompanyTimeDisplay.Format(instant, CompanyTimezone, "yyyy-MM-dd HH:mm", empty);

    public async Task<IActionResult> OnGetAsync() => await LoadAsync();

    public async Task<IActionResult> OnPostEditAsync(Guid id, long version)
    {
        var result = await serviceCaseService.UpdateAsync(
            new UpdateServiceCaseCommand(
                id,
                EditBusinessPartnerId,
                EditSubject,
                EditDescription,
                EditPriority,
                EditOrigin,
                EditContactName,
                EditContactEmail,
                EditContactPhone,
                EditTargetResolutionAt,
                version),
            User);
        Flash = Message(result, "Detail Case berhasil diperbarui.");
        return RedirectToPage("/Cases/Overview", new { id });
    }

    public async Task<IActionResult> OnPostStatusAsync(Guid id, long version)
    {
        var result = await serviceCaseService.ChangeStatusAsync(
            new ChangeServiceCaseStatusCommand(
                id,
                NewStatus,
                ResolutionNote,
                version),
            User);
        Flash = Message(result, $"Status Case berhasil diubah ke {NewStatus}.");
        return RedirectToPage("/Cases/Overview", new { id });
    }

    public async Task<IActionResult> OnPostTransferOwnerAsync(Guid id, long version)
    {
        var result = await serviceCaseService.TransferOwnerAsync(
            new TransferServiceCaseOwnerCommand(
                id,
                NewOwnerUserId,
                TransferReason,
                version),
            User);
        Flash = Message(result, "Owner Case berhasil dipindahkan.");
        return RedirectToPage("/Cases/Overview", new { id });
    }

    private async Task<IActionResult> LoadAsync()
    {
        if (!await permissionChecker.HasPermissionAsync(
                User,
                PermissionResources.Case,
                PermissionActions.View))
        {
            return Forbid();
        }
        CanEdit = await permissionChecker.HasPermissionAsync(
            User,
            PermissionResources.Case,
            PermissionActions.Edit);
        CanViewWorkOrder = await permissionChecker.HasPermissionAsync(
            User,
            PermissionResources.WorkOrder,
            PermissionActions.View);
        CanCreateWorkOrder = await permissionChecker.HasPermissionAsync(
            User,
            PermissionResources.WorkOrder,
            PermissionActions.Create);
        PageSize = await preferences.GetListPageSizeAsync();

        Item = await (
            from serviceCase in db.ServiceCases.AsNoTracking()
            join partner in db.BusinessPartners.AsNoTracking()
                on serviceCase.BusinessPartnerId equals partner.Id
            join owner in db.Users.AsNoTracking()
                on serviceCase.OwnerUserId equals owner.Id
            where serviceCase.Id == Id && !serviceCase.IsDeleted
            select new CaseDetails(
                serviceCase.Id,
                serviceCase.Number,
                serviceCase.BusinessPartnerId,
                partner.Code,
                partner.Name,
                serviceCase.OwnerUserId,
                owner.FullName,
                serviceCase.Subject,
                serviceCase.Description,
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
                serviceCase.Version))
            .SingleOrDefaultAsync();
        if (Item is null)
        {
            return NotFound();
        }
        CompanyTimezone = await BusinessDateClock.CompanyTimezoneAsync(db);

        await LoadOptionsAsync(Item.Status);
        EditBusinessPartnerId = Item.BusinessPartnerId;
        EditSubject = Item.Subject;
        EditDescription = Item.Description;
        EditPriority = Item.Priority;
        EditOrigin = Item.Origin;
        EditContactName = Item.ContactName;
        EditContactEmail = Item.ContactEmail;
        EditContactPhone = Item.ContactPhone;
        EditTargetResolutionAt = Item.TargetResolutionAt;
        NewOwnerUserId = Item.OwnerUserId;
        NewStatus = StatusOptions.FirstOrDefault()?.Value ?? Item.Status;

        Fields =
        [
            new("Business Partner", $"{Item.BusinessPartnerCode} · {Item.BusinessPartnerName}", "/MasterData/Overview", "business-partner", Item.BusinessPartnerId),
            new("Owner", Item.OwnerName, "/Users/Edit", null, Item.OwnerUserId),
            new("Status", Item.Status, null, null, null),
            new("Priority", Item.Priority, null, null, null),
            new("Origin", Item.Origin, null, null, null),
            new("Reported At", FormatTime(Item.ReportedAt), null, null, null),
            new("Target Resolution", FormatTime(Item.TargetResolutionAt), null, null, null),
            new("Contact Name", Item.ContactName ?? "-", null, null, null),
            new("Contact Email", Item.ContactEmail ?? "-", null, null, null),
            new("Contact Phone", Item.ContactPhone ?? "-", null, null, null),
            new("Resolved At", FormatTime(Item.ResolvedAt), null, null, null),
            new("Closed At", FormatTime(Item.ClosedAt), null, null, null),
            new("Resolution Note", Item.ResolutionNote ?? "-", null, null, null),
            new("Version", Item.Version.ToString(), null, null, null)
        ];
        if (CanViewWorkOrder)
        {
            WorkOrders = await (
                from workOrder in db.WorkOrders.AsNoTracking()
                join branch in db.Branches.AsNoTracking()
                    on workOrder.BranchId equals branch.Id
                join owner in db.Users.AsNoTracking()
                    on workOrder.OwnerUserId equals owner.Id
                where workOrder.ServiceCaseId == Item.Id && !workOrder.IsDeleted
                orderby workOrder.Number
                select new WorkOrderRow(
                    workOrder.Id,
                    workOrder.Number,
                    workOrder.Subject,
                    workOrder.WorkType,
                    workOrder.Status,
                    workOrder.Priority,
                    branch.Code + " · " + branch.Name,
                    owner.FullName,
                    workOrder.ScheduledStart,
                    workOrder.ScheduledEnd))
                .ToListAsync();
        }
        return Page();
    }

    private async Task LoadOptionsAsync(string currentStatus)
    {
        BusinessPartnerOptions = await db.BusinessPartners.AsNoTracking()
            .Where(x =>
                x.IsActive &&
                (x.PartnerType == "Customer" ||
                 x.PartnerType == "Both" ||
                 x.PartnerType == "Prospect"))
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
        PriorityOptions = ServiceCasePriorities.All
            .Select(x => new SelectListItem(x, x))
            .ToList();
        OriginOptions = ServiceCaseOrigins.All
            .Select(x => new SelectListItem(x, x))
            .ToList();
        StatusOptions = AllowedNextStatuses(currentStatus)
            .Select(x => new SelectListItem(x, x))
            .ToList();
    }

    private static IReadOnlyList<string> AllowedNextStatuses(string status) =>
        status switch
        {
            ServiceCaseStatuses.New =>
            [
                ServiceCaseStatuses.InProgress,
                ServiceCaseStatuses.OnHold,
                ServiceCaseStatuses.Resolved,
                ServiceCaseStatuses.Cancelled
            ],
            ServiceCaseStatuses.InProgress =>
            [
                ServiceCaseStatuses.OnHold,
                ServiceCaseStatuses.Resolved,
                ServiceCaseStatuses.Cancelled
            ],
            ServiceCaseStatuses.OnHold =>
            [
                ServiceCaseStatuses.InProgress,
                ServiceCaseStatuses.Resolved,
                ServiceCaseStatuses.Cancelled
            ],
            ServiceCaseStatuses.Resolved =>
            [
                ServiceCaseStatuses.InProgress,
                ServiceCaseStatuses.Closed
            ],
            _ => []
        };

    private static string Message(ServiceCaseResult result, string success) =>
        result.Succeeded
            ? success
            : "Gagal: " + SOP.Localization.UiText.Messages(result.Errors ?? []);

    public sealed record CaseDetails(
        Guid Id,
        string Number,
        Guid BusinessPartnerId,
        string BusinessPartnerCode,
        string BusinessPartnerName,
        Guid OwnerUserId,
        string OwnerName,
        string Subject,
        string Description,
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

    public sealed record OverviewField(
        string Label,
        string Value,
        string? Page,
        string? Type,
        Guid? Id);

    public sealed record WorkOrderRow(
        Guid Id,
        string Number,
        string Subject,
        string WorkType,
        string Status,
        string Priority,
        string Branch,
        string Owner,
        DateTime? ScheduledStart,
        DateTime? ScheduledEnd);
}
