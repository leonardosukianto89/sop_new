using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.MasterData;
using SOPDB.MasterData;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPMODEL.Entities.MasterData;

namespace SOP.Pages.FinanceAccounts;

[Authorize]
public sealed class EditModel(
    ApplicationDbContext db,
    IFinanceAccountService financeAccountService,
    IPermissionChecker permissionChecker) : PageModel
{
    [BindProperty] public Guid AccountId { get; set; }
    [BindProperty] public Guid? RequestId { get; set; }
    [BindProperty] public long ActionVersion { get; set; }
    [BindProperty] public string? DecisionNote { get; set; }

    public string Code { get; private set; } = string.Empty;
    public FinanceAccountDraftData Draft { get; private set; } =
        new(null, string.Empty, string.Empty, null, Guid.Empty, Guid.Empty,
            false, false, true, false, null, null,
            FinanceAccountStatuses.Active, null);
    public Guid MutationEntityId { get; private set; }
    public long MutationVersion { get; private set; }
    public string AccountStatus { get; private set; } = string.Empty;
    public string? RequestStatus { get; private set; }
    public int? RevisionNo { get; private set; }
    public bool IsEditable { get; private set; }
    public bool IsInitialDraft { get; private set; }
    public bool CanStartRevision { get; private set; }
    public bool CanSubmit { get; private set; }
    public bool CanApprove { get; private set; }
    public bool CanReject { get; private set; }
    public bool CanRequestDelete { get; private set; }
    public string NormalBalance { get; private set; } = string.Empty;
    public IReadOnlyList<CreateModel.AccountTypeOption> AccountTypes { get; private set; } = [];
    public IReadOnlyList<CreateModel.AccountSubtypeOption> AccountSubtypes { get; private set; } = [];
    public IReadOnlyList<CreateModel.ReferenceOption> ParentAccounts { get; private set; } = [];
    public IReadOnlyList<CreateModel.ReferenceOption> Currencies { get; private set; } = [];

    public async Task<IActionResult> OnGetAsync(Guid id)
    {
        if (!await permissionChecker.HasPermissionAsync(
                User,
                PermissionResources.FinanceAccount,
                PermissionActions.View))
        {
            return Forbid();
        }
        var account = await db.FinanceAccounts.AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == id && !x.IsDeleted);
        if (account is null)
        {
            return NotFound();
        }
        await BindAsync(account);
        return Page();
    }

    public async Task<IActionResult> OnPostStartRevisionAsync(
        CancellationToken cancellationToken)
    {
        var result = await financeAccountService.StartRevisionAsync(
            User,
            new StartFinanceAccountRevisionCommand(
                AccountId,
                ActionVersion),
            cancellationToken);
        return HandleResult(result, "Revision draft berhasil dibuat.");
    }

    public async Task<IActionResult> OnPostSubmitAsync(
        CancellationToken cancellationToken)
    {
        var result = await financeAccountService.SubmitAsync(
            User,
            new SubmitFinanceAccountChangeCommand(
                AccountId,
                RequestId,
                ActionVersion),
            cancellationToken);
        return HandleResult(result, "Revision berhasil diajukan untuk approval.");
    }

    public async Task<IActionResult> OnPostApproveAsync(
        CancellationToken cancellationToken)
    {
        if (!RequestId.HasValue)
        {
            TempData["Error"] = "Approval request tidak ditemukan.";
            return RedirectToPage(new { id = AccountId });
        }
        var result = await financeAccountService.ApproveAsync(
            User,
            new DecideFinanceAccountChangeCommand(
                RequestId.Value,
                ActionVersion,
                DecisionNote),
            cancellationToken);
        if (!result.Succeeded)
        {
            return HandleResult(result, string.Empty);
        }
        TempData["Success"] = $"Account {result.Code} disetujui.";
        if (await db.FinanceAccounts.IgnoreQueryFilters().AsNoTracking()
                .AnyAsync(x => x.Id == AccountId && x.IsDeleted, cancellationToken))
        {
            return RedirectToPage("/MasterData/Index", new { type = "finance-account" });
        }
        return RedirectToPage(
            "/MasterData/Overview",
            new { type = "finance-account", id = AccountId });
    }

    public async Task<IActionResult> OnPostRejectAsync(
        CancellationToken cancellationToken)
    {
        if (!RequestId.HasValue)
        {
            TempData["Error"] = "Approval request tidak ditemukan.";
            return RedirectToPage(new { id = AccountId });
        }
        var result = await financeAccountService.RejectAsync(
            User,
            new DecideFinanceAccountChangeCommand(
                RequestId.Value,
                ActionVersion,
                DecisionNote),
            cancellationToken);
        return HandleResult(result, "Revision ditolak dan draft dapat dibuat kembali.");
    }

    public async Task<IActionResult> OnPostRequestDeleteAsync(
        CancellationToken cancellationToken)
    {
        var result = await financeAccountService.RequestDeleteAsync(
            User,
            new StartFinanceAccountRevisionCommand(
                AccountId,
                ActionVersion),
            cancellationToken);
        return HandleResult(result, "Permintaan delete diajukan untuk approval.");
    }

    private IActionResult HandleResult(
        MasterMutationResult result,
        string success)
    {
        if (!result.Succeeded)
        {
            TempData["Error"] = result.Error;
        }
        else if (!string.IsNullOrWhiteSpace(success))
        {
            TempData["Success"] = success;
        }
        return RedirectToPage(new { id = AccountId });
    }

    private async Task BindAsync(FinanceAccount account)
    {
        AccountId = account.Id;
        Code = account.Code;
        AccountStatus = account.Status;
        var request = await db.FinanceAccountChangeRequests.AsNoTracking()
            .Where(x =>
                x.FinanceAccountId == account.Id &&
                (x.Status == FinanceAccountApprovalStatuses.Draft ||
                 x.Status == FinanceAccountApprovalStatuses.Pending))
            .OrderByDescending(x => x.RevisionNo)
            .FirstOrDefaultAsync();

        if (request is not null)
        {
            RequestId = request.Id;
            RequestStatus = request.Status;
            RevisionNo = request.RevisionNo;
            Draft = FinanceAccountService.Deserialize(
                request.ProposedDataJson);
            MutationEntityId = request.Id;
            MutationVersion = request.Version;
            ActionVersion = request.Version;
            IsEditable =
                request.Status == FinanceAccountApprovalStatuses.Draft &&
                request.ChangeType == FinanceAccountChangeTypes.Update;
        }
        else
        {
            Draft = new FinanceAccountDraftData(
                account.ReferenceCode,
                account.AccountNumber,
                account.Name,
                account.ParentAccountId,
                account.AccountTypeId,
                account.AccountSubtypeId,
                account.IsPostable,
                account.IsControlAccount,
                account.AllowManualJournal,
                account.RequiresReconciliation,
                account.CurrencyId,
                account.SystemAccountKey,
                account.Status == FinanceAccountStatuses.Draft
                    ? FinanceAccountStatuses.Active
                    : account.Status,
                account.InternalNote);
            MutationEntityId = account.Id;
            MutationVersion = account.Version;
            ActionVersion = account.Version;
            IsInitialDraft =
                account.Status == FinanceAccountStatuses.Draft;
            IsEditable = IsInitialDraft;
        }

        await LoadOptionsAsync(account.Id);
        NormalBalance = AccountTypes
            .SingleOrDefault(x => x.Id == Draft.AccountTypeId)
            ?.NormalBalance ?? account.NormalBalance;
        var canEdit = await permissionChecker.HasPermissionAsync(
            User,
            PermissionResources.FinanceAccount,
            PermissionActions.Edit);
        CanStartRevision =
            canEdit &&
            request is null &&
            account.Status != FinanceAccountStatuses.Draft;
        CanSubmit = IsEditable &&
            await permissionChecker.HasPermissionAsync(
                User,
                PermissionResources.FinanceAccount,
                PermissionActions.Submit);
        CanApprove = request?.Status ==
                FinanceAccountApprovalStatuses.Pending &&
            await permissionChecker.HasPermissionAsync(
                User,
                PermissionResources.FinanceAccount,
                PermissionActions.Approve);
        CanReject = request?.Status ==
                FinanceAccountApprovalStatuses.Pending &&
            await permissionChecker.HasPermissionAsync(
                User,
                PermissionResources.FinanceAccount,
                PermissionActions.Reject);
        CanRequestDelete =
            request is null &&
            account.Status != FinanceAccountStatuses.Draft &&
            !account.HasPostedActivity &&
            await permissionChecker.HasPermissionAsync(
                User,
                PermissionResources.FinanceAccount,
                PermissionActions.Delete);
    }

    private async Task LoadOptionsAsync(Guid accountId)
    {
        AccountTypes = await db.FinanceAccountTypes.AsNoTracking()
            .Where(x => x.IsActive)
            .OrderBy(x => x.SystemType)
            .Select(x => new CreateModel.AccountTypeOption(
                x.Id,
                x.Name,
                x.SystemType,
                x.NormalBalance))
            .ToListAsync();
        AccountSubtypes = await db.FinanceAccountSubtypes.AsNoTracking()
            .Where(x => x.IsActive)
            .OrderBy(x => x.Name)
            .Select(x => new CreateModel.AccountSubtypeOption(
                x.Id,
                x.AccountTypeId,
                x.Name,
                x.SystemBehaviorKey))
            .ToListAsync();
        ParentAccounts = await db.FinanceAccounts.AsNoTracking()
            .Where(x =>
                x.Id != accountId &&
                !x.IsDeleted &&
                x.Status == FinanceAccountStatuses.Active &&
                !x.IsPostable)
            .OrderBy(x => x.AccountNumber)
            .Select(x => new CreateModel.ReferenceOption(
                x.Id,
                x.AccountNumber + " / " + x.Name))
            .ToListAsync();
        Currencies = await db.Currencies.AsNoTracking()
            .Where(x => x.IsActive && !x.IsDeleted)
            .OrderBy(x => x.CurrencyCode)
            .Select(x => new CreateModel.ReferenceOption(
                x.Id,
                x.CurrencyCode + " / " + x.Name))
            .ToListAsync();
    }
}
