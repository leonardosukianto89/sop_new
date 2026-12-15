using System.Text.Json;
using SOPDB.Integration;

namespace SOP.Tests;

public sealed class IntegrationPayloadProtectionTests
{
    [Fact]
    public void Inspection_masks_values_in_nested_objects_and_arrays_without_renaming_their_keys()
    {
        var masked = IntegrationPayloadProtection.Mask("""
            {"eventId":"example-event","nested":{"password":"private-password-123","access_token":"private-token-456"},
             "items":[{"apiKey":"private-api-789"},{"bank_account_number":"private-account-001"}],"okay":"public"}
            """);
        using var doc = JsonDocument.Parse(masked);
        Assert.Equal("example-event", doc.RootElement.GetProperty("eventId").GetString());
        Assert.Equal("[masked]", doc.RootElement.GetProperty("nested").GetProperty("password").GetString());
        Assert.Equal("[masked]", doc.RootElement.GetProperty("items")[1].GetProperty("bank_account_number").GetString());
        Assert.DoesNotContain("private-", masked); Assert.Contains("public", masked);
    }

    [Theory]
    [InlineData("not-json private-password")]
    [InlineData("{\"password\":\"unterminated")]
    public void Malformed_responses_are_not_exposed_as_an_unprotected_fallback(string raw)
    {
        var masked = IntegrationPayloadProtection.Mask(raw); Assert.DoesNotContain("private-password", masked);
        using var doc = JsonDocument.Parse(masked); Assert.True(doc.RootElement.TryGetProperty("omitted", out _));
    }

    [Fact]
    public void Oversized_response_is_replaced_by_a_valid_inspection_notice()
    {
        var masked = IntegrationPayloadProtection.Mask("{\"password\":\"" + new string('x', 33000) + "\"}");
        using var doc = JsonDocument.Parse(masked); Assert.True(doc.RootElement.TryGetProperty("omitted", out _)); Assert.True(masked.Length < 200);
    }
}
