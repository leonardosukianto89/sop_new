using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using SOPDB.Persistence;
using SOPDB.Security;

namespace SOP.Pages.FinanceAccounts;

[Authorize]
public sealed class EditSubtypeModel(
    ApplicationDbContext db,
    IPermissionChecker permissionChecker) : PageModel
{
    public SOPMODEL.Entities.MasterData.FinanceAccountSubtype Subtype { get; private set; } =
        new();
    public IReadOnlyList<CreateModel.AccountTypeOption> AccountTypes { get; private set; } = [];
    public bool StructureLocked { get; private set; }

    public async Task<IActionResult> OnGetAsync(Guid id)
    {
        if (!await permissionChecker.HasPermissionAsync(
                User,
                PermissionResources.FinanceAccount,
                PermissionActions.Edit))
        {
            return Forbid();
        }
        var subtype = await db.FinanceAccountSubtypes.AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == id);
        if (subtype is null)
        {
            return NotFound();
        }
        Subtype = subtype;
        AccountTypes = await db.FinanceAccountTypes.AsNoTracking()
            .Where(x => x.IsActive)
            .OrderBy(x => x.SystemType)
            .Select(x => new CreateModel.AccountTypeOption(
                x.Id,
                x.Name,
                x.SystemType,
                x.NormalBalance))
            .ToListAsync();
        StructureLocked = subtype.IsSystem ||
            await db.FinanceAccounts.AsNoTracking().AnyAsync(
                x => x.AccountSubtypeId == subtype.Id &&
                     !x.IsDeleted);
        return Page();
    }
}
