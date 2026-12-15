using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Razor.TagHelpers;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SOP.TagHelpers;
using SOPMODEL.Entities.Finance;

namespace SOP.Tests;

public sealed partial class GeneralJournalServiceTests
{
    [Fact]
    public async Task Schedule_source_card_expands_a_self_closing_tag_and_preserves_the_occurrence_and_template_text()
    {
        await using var db=CreateDatabase();var seed=await BudgetSeedAsync(db);var user=Principal(seed.User);var service=Schedules(db);
        var created=await service.CreateAsync(ScheduleCommand(seed,JournalScheduleKinds.Accrual),user);Assert.True(created.Succeeded,created.Error);
        var header=await db.JournalSchedules.SingleAsync();Assert.True((await service.PublishAsync(new(header.Id,header.Version,Guid.NewGuid()),user)).Succeeded);
        var generated=await service.GenerateAsync(new(header.Id,header.Version,new(2026,7,10),Guid.NewGuid()),user);Assert.True(generated.Succeeded,generated.Error);
        using var provider=new ServiceCollection().AddLogging().AddRouting().BuildServiceProvider();
        var helper=new ScheduledJournalSourceTagHelper(db,service,provider.GetRequiredService<LinkGenerator>())
        {JournalId=generated.JournalId!.Value,ViewContext=new ViewContext {HttpContext=new DefaultHttpContext {User=user}}};
        var context=new TagHelperContext(new TagHelperAttributeList(),new Dictionary<object,object>(),"scheduled-source-test");
        var output=new TagHelperOutput("scheduled-journal-source",new TagHelperAttributeList(),(_,_)=>Task.FromResult<TagHelperContent>(new DefaultTagHelperContent())) {TagMode=TagMode.SelfClosing};
        await helper.ProcessAsync(context,output);
        Assert.Equal("section",output.TagName);Assert.Equal(TagMode.StartTagAndEndTag,output.TagMode);
        Assert.Contains(header.Code,output.Content.GetContent());Assert.Contains("2026-07-10",output.Content.GetContent());Assert.Contains("2026-07-11",output.Content.GetContent());
        Assert.Contains("<a",output.Content.GetContent());Assert.NotNull(output.Attributes["data-scheduled-journal-source"]);
    }
}
