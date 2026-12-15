using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using SOPDB.Integration;
using SOPDB.Persistence;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Integration;

namespace SOP.Pages.Integrations;

[Authorize]
public sealed class DemoModel(ApplicationDbContext db, DemoIntegrationPreparationService preparation,
    WebhookDeliveryProcessor processor, IOptions<LocalDemoWebhookOptions> options) : PageModel
{
    public bool Enabled => options.Value.Enabled;
    public bool NeedsPreparation { get; private set; }
    public int QueuedEvents { get; private set; }
    public Guid? DeadLetterEventId { get; private set; }
    public IReadOnlyList<EventRow> Events { get; private set; } = [];
    public IReadOnlyList<ReceiptRow> Receipts { get; private set; } = [];
    public IReadOnlyList<OutboxMessage> Legacy { get; private set; } = [];
    public async Task<IActionResult> OnGetAsync()
    {
        if (!await IsAdministratorAsync()) return Forbid();
        NeedsPreparation = !await db.WebhookSubscriptions.AnyAsync(x => x.Code == "LOCAL-SUCCESS") ||
            await db.OutboxMessages.AnyAsync(x => x.EventId.StartsWith("demo-event-") && x.Status != OutboxMessageStatuses.Superseded);
        QueuedEvents = await db.OutboxMessages.CountAsync(x => x.Status == OutboxMessageStatuses.Pending || x.Status == OutboxMessageStatuses.Processing);
        DeadLetterEventId = await db.OutboxMessages.Where(x => x.Status == OutboxMessageStatuses.DeadLetter)
            .OrderBy(x => x.OccurredAt).Select(x => (Guid?)x.Id).FirstOrDefaultAsync();
        var events = await db.OutboxMessages.AsNoTracking().Where(x => x.Status != OutboxMessageStatuses.Superseded)
            .OrderByDescending(x => x.OccurredAt).Take(50).ToListAsync();
        var rows = new List<EventRow>();
        foreach (var item in events)
        {
            var source = await SourceAsync(item);
            rows.Add(new(item, source.Url, source.Note, DomainIntegrationEvents.ExpectedResource(item.EventType) is not null &&
                await DomainIntegrationEventFacts.IsVerifiedAsync(db, item),
                await db.WebhookDeliveries.CountAsync(x => x.OutboxMessageId == item.Id),
                await db.DemoWebhookReceipts.CountAsync(x => x.OutboxMessageId == item.Id)));
        }
        Events = rows;
        Receipts = await (from receipt in db.DemoWebhookReceipts.AsNoTracking()
            join webhook in db.WebhookSubscriptions.AsNoTracking() on receipt.WebhookSubscriptionId equals webhook.Id
            orderby receipt.ReceivedAt descending
            select new ReceiptRow(receipt, webhook.Code)).Take(50).ToListAsync();
        Legacy = await db.OutboxMessages.AsNoTracking().Where(x => x.EventId.StartsWith("demo-event-"))
            .OrderBy(x => x.EventId).Take(50).ToListAsync();
        return Page();
    }
    public async Task<IActionResult> OnPostPrepareAsync()
    {
        if (!await IsAdministratorAsync()) return Forbid();
        var result = await preparation.PrepareAsync(User, HttpContext.RequestAborted);
        TempData[result.Succeeded ? "Success" : "Error"] = string.Join(" ", result.Messages);
        return RedirectToPage();
    }
    public async Task<IActionResult> OnPostProcessAsync()
    {
        if (!await IsAdministratorAsync()) return Forbid();
        if (!Enabled) return BadRequest("Local demo mode must be enabled by the deployment administrator.");
        TempData["Success"] = $"Processed {await processor.ProcessOnceAsync(HttpContext.RequestAborted)} delivery attempts. Refresh to inspect status and receipts.";
        return RedirectToPage();
    }
    private Task<bool> IsAdministratorAsync() => Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id)
        ? db.Users.AsNoTracking().AnyAsync(x => x.Id == id && x.IsBuiltinAdmin && !x.IsDeleted && x.Status == UserStatuses.Active)
        : Task.FromResult(false);
    private async Task<(string? Url, string Note)> SourceAsync(OutboxMessage item)
    {
        if (!Guid.TryParse(item.AggregateId, out var id)) return (null, "Source identity is unavailable.");
        // Old API events remain valid history after a draft is archived. Do not
        // send visitors to a detail page that correctly rejects archived rows.
        var source = item.AggregateResource switch
        {
            "GENERAL_JOURNAL" => await db.JournalEntries.Where(x => x.Id == id).Select(x => new { IsDeleted = false }).SingleOrDefaultAsync(),
            "QUOTATION" => await db.Quotations.IgnoreQueryFilters().Where(x => x.Id == id).Select(x => new { x.IsDeleted }).SingleOrDefaultAsync(),
            "SALES_ORDER" => await db.SalesOrders.IgnoreQueryFilters().Where(x => x.Id == id).Select(x => new { x.IsDeleted }).SingleOrDefaultAsync(),
            "SALES_INVOICE" => await db.SalesInvoices.Where(x => x.Id == id).Select(x => new { IsDeleted = false }).SingleOrDefaultAsync(),
            "PAYMENT" => await db.Payments.Where(x => x.Id == id).Select(x => new { IsDeleted = false }).SingleOrDefaultAsync(),
            _ => null
        };
        var page = item.AggregateResource switch { "GENERAL_JOURNAL" => "GeneralJournals", "QUOTATION" => "Quotations",
            "SALES_ORDER" => "SalesOrders", "SALES_INVOICE" => "SalesInvoices", "PAYMENT" => "Payments", _ => null };
        if (page is null) return (null, "Transport/API event.");
        if (source is null) return (null, "Historical event; source document is unavailable. Inspect the event history.");
        if (source.IsDeleted) return (null, "Historical event; source document is archived. Its event history is retained.");
        return (page == "Payments" ? "/Payments/Overview/" + id : "/" + page + "/Overview?id=" + id, "API event; source document is available.");
    }
    public sealed record EventRow(OutboxMessage Event, string? SourceUrl, string SourceNote, bool SourceVerified, int Attempts, int Receipts);
    public sealed record ReceiptRow(DemoWebhookReceipt Receipt, string Subscription);
}
