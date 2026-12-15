using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.MasterData;
using SOPDB.Persistence;
using SOPDB.Security;

namespace SOP.Pages.FinanceAccounts;

[Authorize]
public sealed class CreateModel(
    ApplicationDbContext db,
    IFinanceAccountService financeAccountService,
    IPermissionChecker permissionChecker) : PageModel
{
    [BindProperty] public FinanceAccountInput Input { get; set; } = new();
    [BindProperty(SupportsGet = true)] public string? ParentType { get; set; }
    [BindProperty(SupportsGet = true)] public Guid? ParentId { get; set; }
    public IReadOnlyList<AccountTypeOption> AccountTypes { get; private set; } = [];
    public IReadOnlyList<AccountSubtypeOption> AccountSubtypes { get; private set; } = [];
    public IReadOnlyList<ReferenceOption> ParentAccounts { get; private set; } = [];
    public IReadOnlyList<ReferenceOption> Currencies { get; private set; } = [];

    public async Task<IActionResult> OnGetAsync()
    {
        if (!await CanCreateAsync())
        {
            return Forbid();
        }
        await LoadOptionsAsync();
        Input.ParentAccountId = ParentType == "finance-account"
            ? ParentId
            : null;
        var requestedSubtype = ParentType ==
                "finance-account-subtype" &&
            ParentId.HasValue
                ? AccountSubtypes.SingleOrDefault(x =>
                    x.Id == ParentId.Value)
                : null;
        if (requestedSubtype is not null)
        {
            Input.AccountTypeId = requestedSubtype.AccountTypeId;
            Input.AccountSubtypeId = requestedSubtype.Id;
        }
        else
        {
            var firstType = AccountTypes.FirstOrDefault();
            if (firstType is not null)
            {
                Input.AccountTypeId = firstType.Id;
                Input.AccountSubtypeId = AccountSubtypes
                    .FirstOrDefault(x =>
                        x.AccountTypeId == firstType.Id)?.Id ??
                    Guid.Empty;
            }
        }
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(
        CancellationToken cancellationToken)
    {
        if (!await CanCreateAsync())
        {
            return Forbid();
        }
        if (!ModelState.IsValid)
        {
            await LoadOptionsAsync();
            return Page();
        }
        var result = await financeAccountService.CreateDraftAsync(
            User,
            new CreateFinanceAccountDraftCommand(
                Input.ReferenceCode,
                Input.AccountNumber,
                Input.Name,
                Input.ParentAccountId,
                Input.AccountTypeId,
                Input.AccountSubtypeId,
                Input.IsPostable,
                Input.IsControlAccount,
                Input.AllowManualJournal,
                Input.RequiresReconciliation,
                Input.CurrencyId,
                Input.SystemAccountKey,
                Input.InternalNote),
            cancellationToken);
        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, result.Error!);
            await LoadOptionsAsync();
            return Page();
        }
        TempData["Success"] =
            $"Draft account {result.Code} dibuat. Periksa lalu ajukan approval.";
        return RedirectToPage("/FinanceAccounts/Edit", new { id = result.EntityId });
    }

    private Task<bool> CanCreateAsync() =>
        permissionChecker.HasPermissionAsync(
            User,
            PermissionResources.FinanceAccount,
            PermissionActions.Create);

    private async Task LoadOptionsAsync()
    {
        AccountTypes = await db.FinanceAccountTypes.AsNoTracking()
            .Where(x => x.IsActive)
            .OrderBy(x => x.SystemType)
            .Select(x => new AccountTypeOption(
                x.Id,
                x.Name,
                x.SystemType,
                x.NormalBalance))
            .ToListAsync();
        AccountSubtypes = await db.FinanceAccountSubtypes.AsNoTracking()
            .Where(x => x.IsActive)
            .OrderBy(x => x.Name)
            .Select(x => new AccountSubtypeOption(
                x.Id,
                x.AccountTypeId,
                x.Name,
                x.SystemBehaviorKey))
            .ToListAsync();
        ParentAccounts = await db.FinanceAccounts.AsNoTracking()
            .Where(x =>
                !x.IsDeleted &&
                x.Status == SOPMODEL.Entities.MasterData.FinanceAccountStatuses.Active &&
                !x.IsPostable)
            .OrderBy(x => x.AccountNumber)
            .Select(x => new ReferenceOption(
                x.Id,
                x.AccountNumber + " / " + x.Name))
            .ToListAsync();
        Currencies = await db.Currencies.AsNoTracking()
            .Where(x => x.IsActive && !x.IsDeleted)
            .OrderBy(x => x.CurrencyCode)
            .Select(x => new ReferenceOption(
                x.Id,
                x.CurrencyCode + " / " + x.Name))
            .ToListAsync();
    }

    public sealed class FinanceAccountInput
    {
        [MaxLength(100)]
        public string? ReferenceCode { get; set; }

        [Required, MaxLength(50)]
        public string AccountNumber { get; set; } = string.Empty;

        [Required, MaxLength(200)]
        public string Name { get; set; } = string.Empty;

        public Guid? ParentAccountId { get; set; }
        [Required] public Guid AccountTypeId { get; set; }
        [Required] public Guid AccountSubtypeId { get; set; }
        public bool IsPostable { get; set; }
        public bool IsControlAccount { get; set; }
        public bool AllowManualJournal { get; set; } = true;
        public bool RequiresReconciliation { get; set; }
        public Guid? CurrencyId { get; set; }

        [MaxLength(50)]
        public string? SystemAccountKey { get; set; }

        [MaxLength(2000)]
        public string? InternalNote { get; set; }
    }

    public sealed record AccountTypeOption(
        Guid Id,
        string Name,
        string SystemType,
        string NormalBalance);

    public sealed record AccountSubtypeOption(
        Guid Id,
        Guid AccountTypeId,
        string Name,
        string SystemBehaviorKey);

    public sealed record ReferenceOption(Guid Id, string Label);
}
