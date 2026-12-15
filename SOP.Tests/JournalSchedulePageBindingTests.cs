using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using SOP.Pages.Finance;
using SOPAPPLICATION.Finance;
using SOPDB.Persistence;
using SOPDB.Security;

namespace SOP.Tests;

public sealed class JournalSchedulePageBindingTests
{
    [Theory]
    [InlineData("Name")]
    [InlineData("Description")]
    [InlineData("Input.Name")]
    [InlineData("Input.Description")]
    public async Task Generating_an_occurrence_does_not_validate_the_unposted_template_configuration(string unrelatedKey)
    {
        await using var db=new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        var schedules=new ScheduleStub();var model=new JournalSchedulesModel(schedules,db,new PermissionStub()) {Id=Guid.NewGuid()};
        model.ModelState.AddModelError(unrelatedKey,"Required configuration field was not submitted.");
        var request=Guid.NewGuid();var result=await model.OnPostGenerateAsync(2,new(2026,11,3),request,default);
        var redirect=Assert.IsType<RedirectToPageResult>(result);Assert.Equal("/GeneralJournals/Overview",redirect.PageName);
        Assert.Equal(new GenerateScheduledJournalCommand(model.Id.Value,2,new(2026,11,3),request),schedules.Generated);
    }
    [Fact]
    public async Task Generating_an_occurrence_still_rejects_an_invalid_command_date()
    {
        await using var db=new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        var schedules=new ScheduleStub();var model=new JournalSchedulesModel(schedules,db,new PermissionStub()) {Id=Guid.NewGuid()};
        model.ModelState.AddModelError("dueDate","Invalid command date.");
        Assert.IsType<BadRequestResult>(await model.OnPostGenerateAsync(2,default,Guid.NewGuid(),default));Assert.Null(schedules.Generated);
    }
    private sealed class PermissionStub:IPermissionChecker
    {
        public Task<bool> HasPermissionAsync(ClaimsPrincipal principal,string resource,string action)=>Task.FromResult(true);
    }
    private sealed class ScheduleStub:IJournalScheduleService
    {
        public GenerateScheduledJournalCommand? Generated {get;private set;}
        public Task<JournalScheduleResult> GenerateAsync(GenerateScheduledJournalCommand command,ClaimsPrincipal user,CancellationToken token=default)
        {Generated=command;return Task.FromResult(JournalScheduleResult.Success(Guid.NewGuid(),Guid.NewGuid()));}
        public Task<IReadOnlyList<JournalScheduleSummary>> ListAsync(ClaimsPrincipal user,CancellationToken token=default)=>throw new NotSupportedException();
        public Task<JournalScheduleView?> GetAsync(Guid id,ClaimsPrincipal user,CancellationToken token=default)=>throw new NotSupportedException();
        public Task<JournalScheduleResult> CreateAsync(CreateJournalScheduleCommand command,ClaimsPrincipal user,CancellationToken token=default)=>throw new NotSupportedException();
        public Task<JournalScheduleResult> UpdateAsync(UpdateJournalScheduleCommand command,ClaimsPrincipal user,CancellationToken token=default)=>throw new NotSupportedException();
        public Task<JournalScheduleResult> PublishAsync(PublishJournalScheduleCommand command,ClaimsPrincipal user,CancellationToken token=default)=>throw new NotSupportedException();
        public Task<JournalScheduleResult> ReverseAccrualAsync(ReverseScheduledAccrualCommand command,ClaimsPrincipal user,CancellationToken token=default)=>throw new NotSupportedException();
        public Task<JournalScheduleResult> RetireAsync(RetireJournalScheduleCommand command,ClaimsPrincipal user,CancellationToken token=default)=>throw new NotSupportedException();
    }
}
