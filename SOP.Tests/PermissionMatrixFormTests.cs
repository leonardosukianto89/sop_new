using Microsoft.AspNetCore.WebUtilities;
using SOP.Pages.Roles;
using System.Text;
namespace SOP.Tests;
public sealed class PermissionMatrixFormTests
{
    [Fact]
    public async Task Full_permission_matrix_fits_the_role_form_request_limit()
    {
        var values = new List<KeyValuePair<string, string>> { new("Input.Name", "QA matrix") };
        var index = 0;
        foreach (var permission in RoleInputModel.BuildPermissions())
        {
            values.Add(new($"Input.Permissions[{index}].Resource", permission.Resource));
            values.Add(new($"Input.Permissions[{index}].Action", permission.Action));
            values.Add(new($"Input.Permissions[{index}].IsAllowed", "false"));
            index++;
        }
        using var content = new FormUrlEncodedContent(values);
        await using var stream = new MemoryStream(await content.ReadAsByteArrayAsync());
        using var reader = new FormReader(stream, Encoding.UTF8) { ValueCountLimit = PermissionFormLimits.ValueCount };
        var parsed = await reader.ReadFormAsync();
        Assert.Equal(values.Count, parsed.Count);
        Assert.True(values.Count > 1024);
        Assert.Equal("QA matrix", parsed["Input.Name"].ToString());
    }
}