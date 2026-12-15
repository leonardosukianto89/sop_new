using SOPAPPLICATION.Common;

namespace SOP.Tests;

public sealed class ApplicationCommandResultTests
{
    [Fact]
    public void Success_exposes_value_without_errors()
    {
        var result = ApplicationCommandResult<string>.Success("posted");

        Assert.True(result.Succeeded);
        Assert.Equal("posted", result.Value);
        Assert.Empty(result.Errors);
    }

    [Fact]
    public void Failure_exposes_structured_errors()
    {
        var result = ApplicationCommandResult<string>.Failure(
            "VERSION_CONFLICT", "Versi tidak lagi aktif.");

        Assert.False(result.Succeeded);
        Assert.Null(result.Value);
        var error = Assert.Single(result.Errors);
        Assert.Equal("VERSION_CONFLICT", error.Code);
    }
}
