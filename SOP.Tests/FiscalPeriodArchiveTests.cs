using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Finance;
using SOPMODEL.Entities.Finance;

namespace SOP.Tests;

public sealed partial class FiscalCalendarServiceTests
{
    [Fact]
    public async Task Archive_retains_period_and_locks_and_replacement_can_complete_and_open_year()
    {
        await using var db=CreateDatabase();var seed=await SeedAsync(db);var service=Service(db);var principal=Principal(seed.User);
        Assert.True((await service.CreateYearAsync(principal,CreateCommand(FiscalCalendarTypes.Monthly))).Succeeded);
        var year=await db.FiscalYears.SingleAsync();var original=await db.FiscalPeriods.SingleAsync(x=>x.PeriodNo==1);
        var oldId=original.Id;var lockIds=await db.FiscalPeriodModuleLocks.Where(x=>x.FiscalPeriodId==oldId).Select(x=>x.Id).ToArrayAsync();
        var stale=await service.DeletePeriodAsync(principal,new(original.Id,original.Version+1));
        Assert.False(stale.Succeeded);Assert.False(original.IsDeleted);
        var result=await service.DeletePeriodAsync(principal,new(original.Id,original.Version));
        Assert.True(result.Succeeded,result.Error);
        Assert.Equal(11,await db.FiscalPeriods.CountAsync());Assert.Equal(44,await db.FiscalPeriodModuleLocks.CountAsync());
        var archived=await db.FiscalPeriods.IgnoreQueryFilters().SingleAsync(x=>x.Id==oldId);
        Assert.True(archived.IsDeleted);Assert.Equal(oldId,archived.ArchiveKey);Assert.Equal(seed.User.Id,archived.DeletedBy);
        Assert.NotNull(archived.DeletedAt);Assert.Equal(2,archived.Version);
        var locks=await db.FiscalPeriodModuleLocks.IgnoreQueryFilters().Where(x=>x.FiscalPeriodId==oldId).ToListAsync();
        Assert.Equal(4,locks.Count);Assert.All(locks,x=>{Assert.Contains(x.Id,lockIds);Assert.True(x.IsDeleted);Assert.Equal(seed.User.Id,x.DeletedBy);Assert.Equal(archived.DeletedAt,x.DeletedAt);Assert.Equal(2,x.Version);});
        Assert.Single(await db.AuditLogs.Where(x=>x.Action=="DELETE_PERIOD").ToListAsync());
        Assert.False((await service.DeletePeriodAsync(principal,new(oldId,archived.Version))).Succeeded);
        var incomplete=await service.OpenYearAsync(principal,year.Id,year.Version);Assert.False(incomplete.Succeeded);
        var replacement=await service.CreatePeriodAsync(principal,new(year.Id,year.Version,"Replacement January",archived.StartDate,archived.EndDate));
        Assert.True(replacement.Succeeded,replacement.Error);
        var activeJanuary=await db.FiscalPeriods.SingleAsync(x=>x.PeriodNo==1);
        Assert.NotEqual(oldId,activeJanuary.Id);Assert.Equal(Guid.Empty,activeJanuary.ArchiveKey);
        Assert.Equal(13,await db.FiscalPeriods.IgnoreQueryFilters().CountAsync());
        Assert.Equal(52,await db.FiscalPeriodModuleLocks.IgnoreQueryFilters().CountAsync());
        Assert.True((await service.OpenYearAsync(principal,year.Id,year.Version)).Succeeded);
        var posting=await service.CheckPostingAsync(principal,new(activeJanuary.StartDate,FiscalModules.Finance,false,null));
        Assert.True(posting.Allowed,posting.Error);
        var notDraft=await service.DeletePeriodAsync(principal,new(activeJanuary.Id,activeJanuary.Version));
        Assert.False(notDraft.Succeeded);Assert.False(activeJanuary.IsDeleted);
    }

    [Theory]
    [InlineData("physical_period")]
    [InlineData("physical_lock")]
    [InlineData("partial_archive")]
    [InlineData("archive_content")]
    [InlineData("restore")]
    [InlineData("archive_key_bypass")]
    public async Task Fiscal_archive_guards_preserve_history_and_require_complete_archive(string mutation)
    {
        await using var db=CreateDatabase();var seed=await SeedAsync(db);var service=Service(db);var principal=Principal(seed.User);
        await service.CreateYearAsync(principal,CreateCommand(FiscalCalendarTypes.Monthly));
        var period=await db.FiscalPeriods.SingleAsync(x=>x.PeriodNo==1);
        if(mutation=="physical_period")
        {
            // Exercise the persistence guard with dependents unloaded, as in a direct command.
            db.ChangeTracker.Clear();
            period=await db.FiscalPeriods.SingleAsync(x=>x.PeriodNo==1);
            db.FiscalPeriods.Remove(period);
        }
        else if(mutation=="physical_lock")db.FiscalPeriodModuleLocks.Remove(await db.FiscalPeriodModuleLocks.FirstAsync(x=>x.FiscalPeriodId==period.Id));
        else if(mutation=="restore")
        {
            Assert.True((await service.DeletePeriodAsync(principal,new(period.Id,period.Version))).Succeeded);
            period.IsDeleted=false;period.ArchiveKey=Guid.Empty;
        }
        else if(mutation=="archive_key_bypass")period.ArchiveKey=Guid.NewGuid();
        else
        {
            period.IsDeleted=true;period.ArchiveKey=period.Id;period.DeletedBy=seed.User.Id;period.DeletedAt=DateTime.UtcNow;
            if(mutation=="archive_content")period.Name="Changed during archive";
        }
        await Assert.ThrowsAsync<InvalidOperationException>(()=>db.SaveChangesAsync());
    }
}
