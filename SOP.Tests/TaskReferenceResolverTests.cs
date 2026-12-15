using Microsoft.EntityFrameworkCore;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Workflow;
using SOPMODEL.Entities.Finance;

namespace SOP.Tests;

public sealed class TaskReferenceResolverTests
{
    [Fact]
    public async Task Fiscal_period_reference_uses_period_code_name_and_page()
    {
        await using var db = new ApplicationDbContext(
            new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
                .Options);
        var actorId = Guid.NewGuid();
        var year = new FiscalYear
        {
            Code = "FY0006",
            Name = "Fiscal Year 2022",
            StartDate = new DateOnly(2022, 1, 1),
            EndDate = new DateOnly(2022, 12, 31),
            CreatedBy = actorId,
            UpdatedBy = actorId
        };
        var period = new FiscalPeriod
        {
            FiscalYearId = year.Id,
            PeriodNo = 3,
            Name = "2022 Period 03",
            StartDate = new DateOnly(2022, 3, 1),
            EndDate = new DateOnly(2022, 3, 31),
            CreatedBy = actorId,
            UpdatedBy = actorId
        };
        db.AddRange(year, period);
        await db.SaveChangesAsync();

        var result = await new TaskReferenceResolver(db).ResolveAsync(
            PermissionResources.FiscalPeriod,
            period.Id);

        Assert.NotNull(result);
        Assert.Equal("FY0006-P03", result.Number);
        Assert.Equal("2022 Period 03", result.Name);
        Assert.Equal("/FiscalCalendar/Period", result.Page);
        Assert.Null(result.Type);
    }
}
