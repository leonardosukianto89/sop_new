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
public sealed class CreateSubtypeModel(
    ApplicationDbContext db,
    IFinanceAccountService financeAccountService,
    IPermissionChecker permissionChecker) : PageModel
{
    [BindProperty] public SubtypeInput Input { get; set; } = new();
    public IReadOnlyList<CreateModel.AccountTypeOption> AccountTypes { get; private set; } = [];

    public async Task<IActionResult> OnGetAsync()
    {
        if (!await CanCreateAsync())
        {
            return Forbid();
        }
        await LoadOptionsAsync();
        Input.AccountTypeId =
            AccountTypes.FirstOrDefault()?.Id ?? Guid.Empty;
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
        var result = await financeAccountService.CreateSubtypeAsync(
            User,
            new CreateFinanceAccountSubtypeCommand(
                Input.Code,
                Input.Name,
                Input.AccountTypeId,
                Input.SystemBehaviorKey),
            cancellationToken);
        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, result.Error!);
            await LoadOptionsAsync();
            return Page();
        }
        TempData["Success"] =
            $"Account Subtype {result.Code} berhasil dibuat.";
        return RedirectToPage(
            "/MasterData/Overview",
            new
            {
                type = "finance-account-subtype",
                id = result.EntityId
            });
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
            .Select(x => new CreateModel.AccountTypeOption(
                x.Id,
                x.Name,
                x.SystemType,
                x.NormalBalance))
            .ToListAsync();
    }

    public sealed class SubtypeInput
    {
        [Required, MaxLength(30)]
        public string Code { get; set; } = string.Empty;

        [Required, MaxLength(100)]
        public string Name { get; set; } = string.Empty;

        [Required]
        public Guid AccountTypeId { get; set; }

        [Required, MaxLength(50)]
        public string SystemBehaviorKey { get; set; } = string.Empty;
    }
}
