using Microsoft.AspNetCore.Razor.TagHelpers;
using SOP.TagHelpers;

namespace SOP.Tests;

public sealed class FormControlTagHelperTests
{
    [Theory]
    [InlineData("input", "number")]
    [InlineData("input", "date")]
    [InlineData("select", null)]
    [InlineData("textarea", null)]
    public void Adds_form_control_to_data_entry_controls(string tagName, string? type)
    {
        var output = Output(tagName, type, "table-input");

        new FormControlTagHelper().Process(Context(), output);

        Assert.Contains("form-control", output.Attributes["class"].Value.ToString());
        Assert.Contains("table-input", output.Attributes["class"].Value.ToString());
    }

    [Theory]
    [InlineData("hidden")]
    [InlineData("checkbox")]
    [InlineData("radio")]
    [InlineData("submit")]
    public void Leaves_structural_input_types_unchanged(string type)
    {
        var output = Output("input", type, null);

        new FormControlTagHelper().Process(Context(), output);

        Assert.Null(output.Attributes["class"]);
    }

    [Fact]
    public void Does_not_duplicate_existing_form_control()
    {
        var output = Output("input", "text", "form-control");

        new FormControlTagHelper().Process(Context(), output);

        Assert.Equal("form-control", output.Attributes["class"].Value.ToString());
    }

    private static TagHelperContext Context() => new(
        new TagHelperAttributeList(),
        new Dictionary<object, object>(),
        Guid.NewGuid().ToString());

    private static TagHelperOutput Output(
        string tagName,
        string? type,
        string? classes)
    {
        var attributes = new TagHelperAttributeList();
        if (type is not null) attributes.Add("type", type);
        if (classes is not null) attributes.Add("class", classes);
        return new TagHelperOutput(
            tagName,
            attributes,
            (_, _) => Task.FromResult<TagHelperContent>(new DefaultTagHelperContent()));
    }
}
