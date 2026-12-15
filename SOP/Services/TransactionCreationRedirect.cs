using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using SOP.Localization;
using SOPDB.Persistence;
using SOPMODEL.Entities;

namespace SOP.Services;

internal static class TransactionCreationRedirect
{
    public static async Task<IActionResult> ToTransactionAsync<TEntity>(this PageModel page, ApplicationDbContext db,
        Guid? id, string details, string index, object? detailRoute = null, object? indexRoute = null)
        where TEntity : class, ICompanyTransaction
    {
        if (id.HasValue && await db.Set<TEntity>().AsNoTracking()
                .AnyAsync(x => EF.Property<Guid>(x, "Id") == id.Value, page.HttpContext.RequestAborted))
            return page.RedirectToPage(details, detailRoute ?? new { id });

        page.TempData["Success"] = UiText.Get("Transaksi tersimpan. Sesuaikan filter Company dan Branch untuk melihatnya.");
        return page.RedirectToPage(index, indexRoute);
    }
}
