using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace SOP.Pages.Help;

[Authorize]
public sealed class FlowModel : PageModel
{
    public HelpFlow Flow { get; private set; } = null!;

    public IActionResult OnGet(string id)
    {
        var flow = FlowCatalog.All.SingleOrDefault(item => item.Id == id);
        if (flow is null) return NotFound();
        Flow = flow;
        return Page();
    }
}

public sealed record HelpFlow(string Id, string Group, string Title, string Description, IReadOnlyList<FlowStage> Stages);

public sealed record FlowStage(string Title, string Role, string Outcome, string Instruction, string? GuideId = null);
