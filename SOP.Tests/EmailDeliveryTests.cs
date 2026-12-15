using Microsoft.Extensions.Options;
using SOPAPPLICATION.Communication;
using SOPDB.Communication;

namespace SOP.Tests;

public sealed class EmailDeliveryTests
{
    [Fact]
    public async Task Missing_smtp_configuration_fails_closed_without_network_call()
    {
        var delivery = new SmtpEmailDelivery(
            Options.Create(new EmailDeliveryOptions()));

        var result = await delivery.SendAsync(new EmailMessage(
            "user@example.test",
            "Subject",
            "Body"));

        Assert.False(delivery.IsConfigured);
        Assert.False(result.Succeeded);
        Assert.Equal("EMAIL_NOT_CONFIGURED", result.ErrorCode);
        Assert.False(await delivery.CheckHealthAsync());
    }
}
