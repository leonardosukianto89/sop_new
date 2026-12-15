using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.Razor.TagHelpers;
using Microsoft.EntityFrameworkCore;
using SOP.TagHelpers;
using SOPDB.Persistence;

namespace SOP.Tests;

public sealed class BusinessDateTimeTagHelperTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Utc_schedule_renders_company_wall_time_without_overwriting_invalid_posted_input(bool posted)
    {
        await using var db=new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        var metadata=new EmptyModelMetadataProvider();
        var data=new ViewDataDictionary(metadata,new ModelStateDictionary());
        if(posted)data.ModelState.SetModelValue("Schedule","2026-11-11T10:00","2026-11-11T10:00");
        var helper=new BusinessDateTimeTagHelper(db)
        {
            For=new ModelExpression("Schedule",metadata.GetModelExplorerForType(typeof(DateTime),new DateTime(2026,11,10,2,30,12,DateTimeKind.Utc))),
            ViewContext=new ViewContext {ViewData=data}
        };
        var output=new TagHelperOutput("input",new TagHelperAttributeList {new("type","datetime-local"),new("value",posted?"2026-11-11T10:00":"old")},
            (_,_)=>Task.FromResult<TagHelperContent>(new DefaultTagHelperContent()));
        await helper.ProcessAsync(new TagHelperContext(new TagHelperAttributeList(),new Dictionary<object,object>(),"test"),output);
        Assert.Equal(posted?"2026-11-11T10:00":"2026-11-10T09:30:12",output.Attributes["value"].Value);
        Assert.Equal("Asia/Jakarta",output.Attributes["data-company-timezone"].Value);
        Assert.Equal("1",output.Attributes["step"].Value);
    }
}
