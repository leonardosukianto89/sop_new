using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.MasterData;
using SOPMODEL.Entities.MasterData;

namespace SOP.Tests;

public sealed partial class PaymentTermServiceTests
{
    [Fact]
    public async Task Archive_retains_installment_and_audit_but_new_schedule_uses_only_replacement()
    {
        await using var db=CreateDatabase();var user=await SeedUserAsync(db);var service=Service(db);var principal=Principal(user);
        Assert.True((await service.CreateAsync(principal,CreateCommand(PaymentTermDueBases.InvoiceDate,30))).Succeeded);
        var term=await db.PaymentTerms.SingleAsync();var original=await db.PaymentTermLines.SingleAsync();
        var request=new PaymentScheduleRequest(term.Id,PaymentTermAppliesTo.Sales,new DateOnly(2026,10,31),100m,2,null);
        var oldSchedule=await service.BuildScheduleAsync(request);Assert.True(oldSchedule.Succeeded);
        var oldSnapshot=JsonSerializer.Serialize(oldSchedule);
        term.IsActive=false;term.Version++;await db.SaveChangesAsync();
        var stale=await service.DeleteLineAsync(principal,new(original.Id,original.Version+1));
        Assert.False(stale.Succeeded);Assert.False(original.IsDeleted);
        var result=await service.DeleteLineAsync(principal,new(original.Id,original.Version));
        Assert.True(result.Succeeded,result.Error);Assert.Empty(await db.PaymentTermLines.ToListAsync());
        var archived=await db.PaymentTermLines.IgnoreQueryFilters().SingleAsync();
        Assert.Equal(original.Id,archived.Id);Assert.True(archived.IsDeleted);Assert.Equal(user.Id,archived.DeletedBy);
        Assert.NotNull(archived.DeletedAt);Assert.Equal(2,archived.Version);Assert.Equal(100,archived.Percentage);Assert.Equal(30,archived.DueDays);
        var deletion=await db.AuditLogs.SingleAsync(x=>x.Action=="DELETE_LINE");
        Assert.Contains("\"IsDeleted\":true",deletion.AfterJson!);
        Assert.False((await service.DeleteLineAsync(principal,new(original.Id,archived.Version))).Succeeded);
        Assert.True((await service.CreateLineAsync(principal,new(term.Id,term.Version,100m,PaymentTermDueBases.InvoiceDate,60,null,"Replacement"))).Succeeded);
        var replacement=await db.PaymentTermLines.SingleAsync();Assert.Equal(2,replacement.SequenceNo);
        term.IsActive=true;term.Version++;await db.SaveChangesAsync();
        var newSchedule=await service.BuildScheduleAsync(request);Assert.True(newSchedule.Succeeded,newSchedule.Error);
        Assert.Equal(100,Assert.Single(newSchedule.Installments).Amount);
        Assert.NotEqual(oldSchedule.Installments[0].DueDate,newSchedule.Installments[0].DueDate);
        Assert.Equal(oldSnapshot,JsonSerializer.Serialize(oldSchedule));
        Assert.Equal(2,await db.PaymentTermLines.IgnoreQueryFilters().CountAsync());
    }

    [Theory]
    [InlineData("physical")]
    [InlineData("restore")]
    [InlineData("content")]
    public async Task Archive_guards_reject_physical_delete_restore_and_content_changes(string mutation)
    {
        await using var db=CreateDatabase();var user=await SeedUserAsync(db);var service=Service(db);var principal=Principal(user);
        await service.CreateAsync(principal,CreateCommand(PaymentTermDueBases.InvoiceDate,30));
        var term=await db.PaymentTerms.SingleAsync();term.IsActive=false;term.Version++;await db.SaveChangesAsync();
        var line=await db.PaymentTermLines.SingleAsync();
        if(mutation=="physical")db.PaymentTermLines.Remove(line);
        else if(mutation=="restore")
        {
            Assert.True((await service.DeleteLineAsync(principal,new(line.Id,line.Version))).Succeeded);
            line.IsDeleted=false;
        }
        else {line.IsDeleted=true;line.DeletedAt=DateTime.UtcNow;line.DeletedBy=user.Id;line.Percentage=50m;}
        await Assert.ThrowsAsync<InvalidOperationException>(()=>db.SaveChangesAsync());
    }
}
