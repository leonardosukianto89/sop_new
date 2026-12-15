using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.EntityFrameworkCore;
using SOP.Localization;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPMODEL.Entities.Identity;

namespace SOP.Pages.Users;

public sealed partial class EditModel
{
    public IReadOnlyList<AccessList> AccessLists { get; private set; } = [];

    public async Task<IActionResult> OnGetAccessSearchAsync(Guid id, string kind, string? term, CancellationToken token)
    {
        if (!await CanEditAccessAsync()) return Forbid();
        if (kind is not ("company" or "branch") || term?.Length > 100) return BadRequest();
        var target = await db.Users.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id && !x.IsDeleted, token);
        if (target is null) return NotFound();
        if (target.IsBuiltinAdmin && target.Id.ToString() != User.FindFirstValue(ClaimTypes.NameIdentifier)) return Forbid();
        using var scope = db.BeginTransactionEntry();
        var search = (term ?? "").Trim().ToLowerInvariant();
        var pattern = "%" + search.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_") + "%";
        IQueryable<AccessSearchRow> query;
        if (kind == "company")
            query = db.Companies.AsNoTracking().Where(x => x.IsActive && !x.IsDeleted &&
                    !db.UserCompanyAccesses.Any(a => a.UserId == id && a.CompanyId == x.Id) &&
                    (EF.Functions.Like(x.Code.ToLower(), pattern, "\\") ||
                     EF.Functions.Like(x.DisplayName.ToLower(), pattern, "\\") ||
                     EF.Functions.Like(x.LegalName.ToLower(), pattern, "\\") ||
                     EF.Functions.Like((x.Address ?? "").ToLower(), pattern, "\\")))
                .OrderBy(x => x.Code).ThenBy(x => x.Id)
                .Select(x => new AccessSearchRow(x.Id, x.Code, x.DisplayName, x.Address ?? ""));
        else
            query = db.Branches.AsNoTracking().Where(x => x.IsActive &&
                    db.Companies.Any(c => c.Id == x.CompanyId && c.IsActive && !c.IsDeleted) &&
                    !db.UserBranchAccesses.Any(a => a.UserId == id && a.BranchId == x.Id) &&
                    (EF.Functions.Like(x.Code.ToLower(), pattern, "\\") ||
                     EF.Functions.Like(x.Name.ToLower(), pattern, "\\") ||
                     EF.Functions.Like(x.Address.ToLower(), pattern, "\\")))
                .OrderBy(x => x.Code).ThenBy(x => x.Id)
                .Select(x => new AccessSearchRow(x.Id, x.Code, x.Name, x.Address));
        Response.Headers.CacheControl = "no-store";
        return new JsonResult(await query.Take(100).ToListAsync(token));
    }

    public sealed record AccessSearchRow(Guid Id, string Code, string Name, string Address);

    public async Task<IActionResult> OnGetAccessPartnersAsync(Guid id, string? term, CancellationToken token)
    {
        if (!await CanEditAccessAsync()) return Forbid();
        if (!await db.Users.AnyAsync(x => x.Id == id && !x.IsDeleted, token)) return NotFound();
        var search = term?.Trim().ToLowerInvariant() ?? "";
        if (search.Length < 3 || search.Length > 100) return new JsonResult(Array.Empty<AccessOption>());
        using var scope = db.BeginTransactionEntry();
        var options = await db.BusinessPartners.AsNoTracking().Where(x => x.IsActive &&
                (x.Code.ToLower().Contains(search) || x.Name.ToLower().Contains(search)) &&
                !db.UserBusinessPartnerAccesses.Any(y => y.UserId == id && y.BusinessPartnerId == x.Id))
            .OrderBy(x => x.Code).Select(x => new AccessOption(x.Id, x.Code + " · " + x.Name, true)).Take(100).ToListAsync(token);
        return new JsonResult(options);
    }

    public async Task<IActionResult> OnPostAccessAsync(Guid id, string kind, Guid entryId, bool remove, CancellationToken token)
    {
        if (!await CanEditAccessAsync()) return Forbid();
        if (ModelState.GetFieldValidationState(nameof(BaseVersion)) == ModelValidationState.Invalid ||
            ModelState.GetFieldValidationState(nameof(remove)) == ModelValidationState.Invalid || entryId == Guid.Empty ||
            kind is not ("company" or "branch" or "business-partner")) return BadRequest();
        var target = await db.Users.AsTracking().SingleOrDefaultAsync(x => x.Id == id && !x.IsDeleted, token);
        if (target is null) return NotFound();
        if (target.IsBuiltinAdmin && target.Id.ToString() != User.FindFirstValue(ClaimTypes.NameIdentifier)) return Forbid();
        if (BaseVersion <= 0 || target.Version != BaseVersion)
            return Finish("The user has changed. Reload the page.", true);

        using var scope = db.BeginTransactionEntry();
        if (!remove && !await CanAddAccessEntryAsync(kind, entryId, token))
            return Finish("This access option is unavailable.", true);

        var changed = kind switch
        {
            "company" => await ChangeAccessAsync(db.UserCompanyAccesses, id, entryId, remove,
                new UserCompanyAccess { UserId = id, CompanyId = entryId }, token),
            "branch" => await ChangeAccessAsync(db.UserBranchAccesses, id, entryId, remove,
                new UserBranchAccess { UserId = id, BranchId = entryId }, token),
            _ => await ChangeAccessAsync(db.UserBusinessPartnerAccesses, id, entryId, remove,
                new UserBusinessPartnerAccess { UserId = id, BusinessPartnerId = entryId }, token)
        };
        if (!changed) return Finish("The access list is already up to date.");

        target.Version++;
        target.UpdatedAt = DateTime.UtcNow;
        target.SecurityStamp = Guid.NewGuid().ToString();
        try
        {
            await audit.WriteAsync(User, "UPDATE_ACCESS_LIST", PermissionResources.User, id.ToString(),
                remove ? "Removed user access list entry." : "Added user access list entry.",
                before: remove ? new { kind, entryId } : null,
                after: remove ? null : new { kind, entryId }, cancellationToken: token);
            return Finish("Access list saved.");
        }
        catch (DbUpdateConcurrencyException)
        {
            return Finish("The user has changed. Reload the page.", true);
        }
        catch (DbUpdateException exception) when (DatabaseFailure.IsUniqueViolation(exception))
        {
            return Finish("The access list has changed. Reload the page.", true);
        }

        IActionResult Finish(string message, bool error = false)
        {
            TempData[error ? "UserAccessError" : "Success"] = UiText.Get(message);
            return RedirectToPage("/Users/Edit", null, new { id }, "access-" + kind);
        }
    }

    private async Task<bool> ChangeAccessAsync<T>(DbSet<T> entries, Guid userId, Guid entryId, bool remove, T newEntry,
        CancellationToken token) where T : class
    {
        var existing = await entries.FindAsync([userId, entryId], token);
        if (remove && existing is not null) entries.Remove(existing);
        else if (!remove && existing is null) entries.Add(newEntry);
        else return false;
        return true;
    }

    private Task<bool> CanEditAccessAsync() =>
        permissionChecker.HasPermissionAsync(User, PermissionResources.User, PermissionActions.Edit);

    private Task<bool> CanAddAccessEntryAsync(string kind, Guid id, CancellationToken token) => kind switch
    {
        "company" => db.Companies.AnyAsync(x => x.Id == id && x.IsActive && !x.IsDeleted, token),
        "branch" => db.Branches.AnyAsync(x => x.Id == id && x.IsActive &&
            db.Companies.Any(c => c.Id == x.CompanyId && c.IsActive && !c.IsDeleted), token),
        _ => db.BusinessPartners.AnyAsync(x => x.Id == id && x.IsActive, token)
    };

    private async Task LoadAccessListsAsync(Guid userId, CancellationToken token)
    {
        var companyIds = await db.UserCompanyAccesses.Where(x => x.UserId == userId).Select(x => x.CompanyId).ToListAsync(token);
        var branchIds = await db.UserBranchAccesses.Where(x => x.UserId == userId).Select(x => x.BranchId).ToListAsync(token);
        var partnerIds = await db.UserBusinessPartnerAccesses.Where(x => x.UserId == userId).Select(x => x.BusinessPartnerId).ToListAsync(token);
        using var scope = db.BeginTransactionEntry();
        var companies = await db.Companies.AsNoTracking().Where(x => companyIds.Contains(x.Id)).OrderBy(x => x.Code)
            .Select(x => new AccessOption(x.Id, x.Code + " · " + x.DisplayName, x.IsActive && !x.IsDeleted)).ToListAsync(token);
        var branches = await (from branch in db.Branches.AsNoTracking()
            join company in db.Companies.AsNoTracking() on branch.CompanyId equals company.Id
            where branchIds.Contains(branch.Id)
            orderby company.Code, branch.Code
            select new AccessOption(branch.Id, company.Code + " · " + company.DisplayName + " / " + branch.Code + " · " + branch.Name,
                branch.IsActive && company.IsActive && !company.IsDeleted)).ToListAsync(token);
        var partners = await db.BusinessPartners.AsNoTracking().Where(x => partnerIds.Contains(x.Id)).OrderBy(x => x.Code)
            .Select(x => new AccessOption(x.Id, x.Code + " · " + x.Name, x.IsActive)).ToListAsync(token);
        AccessLists =
        [
            Build("company", "Company", companyIds, companies),
            Build("branch", "Branch", branchIds, branches),
            Build("business-partner", "Business Partner", partnerIds, partners)
        ];

        static AccessList Build(string key, string title, List<Guid> ids, List<AccessOption> options) =>
            new(key, title,
                options.Where(x => ids.Contains(x.Id)).Concat(ids.Where(id => options.All(x => x.Id != id))
                    .Select(id => new AccessOption(id, id.ToString(), false))).ToArray(),
                options.Where(x => x.Active && !ids.Contains(x.Id)).ToArray());
    }

    public sealed record AccessOption(Guid Id, string Text, bool Active = true);
    public sealed record AccessList(string Key, string Title, IReadOnlyList<AccessOption> Entries, IReadOnlyList<AccessOption> Options);
}
