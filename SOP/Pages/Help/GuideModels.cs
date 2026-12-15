using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace SOP.Pages.Help;

[Authorize]
public sealed class IndexModel : PageModel
{
    [BindProperty(SupportsGet = true)] public string? Tab { get; set; }
    public bool IsFlow => string.Equals(Tab, "flow", StringComparison.OrdinalIgnoreCase);
    public IReadOnlyList<ProductGuide> Guides => HelpGuides.All;
    public IReadOnlyList<HelpFlow> Flows => FlowCatalog.All;
}

[Authorize]
public sealed class GuideModel : PageModel
{
    public ProductGuide Guide { get; private set; } = null!;

    public IActionResult OnGet(string id)
    {
        var guide = HelpGuides.All.SingleOrDefault(item => item.Id == id);
        if (guide is null) return NotFound();
        Guide = guide;
        return Page();
    }
}

public sealed record GuideScreenshot(string File, string Caption, string? Folder = null);

public sealed record GuideField(string Name, string Meaning, string Criteria, string Example);

public sealed record ProductGuide(string Id, string Title, string Description, string ModuleUrl,
    IReadOnlyList<GuideScreenshot> Screenshots, IReadOnlyList<string> Steps, string Group = "Product", IReadOnlyList<GuideField>? GuideFields = null, string? ImageFolder = null)
{
    public IReadOnlyList<GuideField> Fields => GuideFields ?? (Group == "Product" ? ProductGuideFields.For(Id) : PartnerGuides.Fields);
    public string ScreenshotFolder => ImageFolder ?? (Group == "Product" ? "product" : "partner");
}

internal static class HelpGuides
{
    public static IReadOnlyList<ProductGuide> All { get; } = [.. ProductGuides.All, .. PartnerGuides.All, .. MasterGuides.All, .. ReferenceGuides.All, .. LeadGuides.All, .. SalesGuides.All, .. PurchasingGuides.All, .. ServiceFinanceGuides.All, .. FinanceScenarioGuides.All, .. OperationsGuides.All, .. LogisticsGuides.All, .. StandaloneGuides.All, .. ReportBuilderGuides.All, .. PresenceGuides.All];
}










