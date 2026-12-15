using Microsoft.EntityFrameworkCore;
using SOPDB.Persistence;

namespace SOPDB.Services;

public sealed class UiPreferenceService(ApplicationDbContext db)
{
    public const string ListPageSizeKey = "ui.list_page_size";
    public const int DefaultListPageSize = 10;
    public const int MinimumListPageSize = 5;
    public const int MaximumListPageSize = 100;

    public async Task<int> GetListPageSizeAsync()
    {
        var value = await db.SystemSettings.AsNoTracking()
            .Where(x => x.SettingKey == ListPageSizeKey)
            .Select(x => x.Value)
            .SingleOrDefaultAsync();

        return int.TryParse(value, out var pageSize)
            ? Math.Clamp(pageSize, MinimumListPageSize, MaximumListPageSize)
            : DefaultListPageSize;
    }
}
