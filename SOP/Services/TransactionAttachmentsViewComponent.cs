using Microsoft.AspNetCore.Mvc;

namespace SOP.Services;

public sealed class TransactionAttachmentsViewComponent(TransactionAttachments attachments) : ViewComponent
{
    public async Task<IViewComponentResult> InvokeAsync(string kind, Guid recordId)
    {
        var panel = await attachments.ReadAsync(HttpContext.User, kind, recordId, HttpContext.RequestAborted);
        return panel is null ? Content("") : View(panel);
    }
}
