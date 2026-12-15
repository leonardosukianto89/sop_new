using Microsoft.AspNetCore.Razor.TagHelpers;
using Microsoft.EntityFrameworkCore;
using SOP.TagHelpers;
using SOPDB.Persistence;
using SOPMODEL.Entities;

namespace SOP.Tests;

public sealed class RecordAuditTagHelperTests
{
    [Fact]
    public async Task Tab_counts_only_audit_for_the_selected_record()
    {
        await using var db = CreateDatabase();
        var selectedId = Guid.NewGuid();
        db.AuditLogs.AddRange(
            Audit("PRODUCT", selectedId, "CREATE"),
            Audit("PRODUCT", selectedId, "UPDATE"),
            Audit("PRODUCT", Guid.NewGuid(), "UPDATE"),
            Audit("BRANCH", selectedId, "UPDATE"));
        await db.SaveChangesAsync();

        var output = Output("record-audit-tab");
        await new RecordAuditTabTagHelper(db)
        {
            Resource = "PRODUCT",
            EntityId = selectedId
        }.ProcessAsync(Context(), output);

        Assert.Equal("button", output.TagName);
        Assert.Equal("audit-trail", output.Attributes["data-tab-target"].Value);
        Assert.Contains("Audit Trail", output.Content.GetContent(), StringComparison.OrdinalIgnoreCase);
        Assert.Contains(">2<", output.Content.GetContent());
    }

    [Fact]
    public async Task Panel_shows_field_diff_and_hides_secret_fields()
    {
        await using var db = CreateDatabase();
        var selectedId = Guid.NewGuid();
        db.AuditLogs.Add(new AuditLog
        {
            ActorName = "Auditor",
            Action = "UPDATE",
            Resource = "PRODUCT",
            EntityId = selectedId.ToString(),
            Summary = "mengubah product.",
            BeforeJson = "{\"name\":\"Lama\",\"password\":\"secret-old\"}",
            AfterJson = "{\"name\":\"Baru\",\"password\":\"secret-new\"}"
        });
        await db.SaveChangesAsync();

        var output = Output("record-audit-panel");
        await new RecordAuditPanelTagHelper(db)
        {
            Resource = "PRODUCT",
            EntityId = selectedId
        }.ProcessAsync(Context(), output);
        var html = output.Content.GetContent();

        Assert.Equal("section", output.TagName);
        Assert.Contains("Audit Trail Record", html);
        Assert.Contains("Lama", html);
        Assert.Contains("Baru", html);
        Assert.DoesNotContain("secret-old", html);
        Assert.DoesNotContain("secret-new", html);
    }

    private static AuditLog Audit(
        string resource,
        Guid entityId,
        string action) => new()
    {
        ActorName = "Tester",
        Action = action,
        Resource = resource,
        EntityId = entityId.ToString(),
        Summary = action
    };

    private static TagHelperContext Context() => new(
        new TagHelperAttributeList(),
        new Dictionary<object, object>(),
        Guid.NewGuid().ToString());

    private static TagHelperOutput Output(string tagName) => new(
        tagName,
        new TagHelperAttributeList(),
        (_, _) => Task.FromResult<TagHelperContent>(
            new DefaultTagHelperContent()));

    private static ApplicationDbContext CreateDatabase() => new(
        new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options);
}
