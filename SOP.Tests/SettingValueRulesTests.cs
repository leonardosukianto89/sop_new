using SOPDB.Services;
namespace SOP.Tests;
public sealed class SettingValueRulesTests
{
    [Theory]
    [InlineData("Integer", "not-an-integer")]
    [InlineData("Integer", "2147483648")]
    [InlineData("Boolean", "not-a-boolean")]
    [InlineData("Decimal", "abc")]
    [InlineData("Date", "2026-02-30")]
    [InlineData("Date", "31/10/2026")]
    [InlineData("Unknown", "value")]
    [InlineData("Text", "   ")]
    public void Invalid_typed_values_are_rejected(string type, string value)
    {
        Assert.False(SettingValueRules.Validate(type, value, out var error));
        Assert.False(string.IsNullOrWhiteSpace(error));
    }
    [Theory]
    [InlineData("Integer", "42")]
    [InlineData("Decimal", "12.75")]
    [InlineData("Boolean", "false")]
    [InlineData("Date", "2026-10-31")]
    public void Valid_values_are_accepted(string type, string value)
    {
        Assert.True(SettingValueRules.Validate(type, value, out var error));
        Assert.Null(error);
    }
}