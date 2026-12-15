using System.Security.Claims;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Purchasing;
using SOPDB.Security;
using SOPMODEL.Entities.Purchasing;
using SOPMODEL.Entities.Workflow;

namespace SOPDB.Purchasing;

public sealed partial class PurchaseRfqService
{
    public Task<PurchaseRfqResult> SelectBidAsync(SelectRfqBidCommand command, ClaimsPrincipal user, CancellationToken token = default) => Run(async () =>
    {
        if (!await CanAsync(user, "SUBMIT", true, true, token)) return Fail("Selecting a supplier requires submit permission and editable commercial fields.");
        var key = Key(command.IdempotencyKey);var hash = Hash(command with { IdempotencyKey = key });
        var retry = await RetryAsync(Actor(user), key, "SELECT_BID", hash, command.RfqId, token);if (retry is not null) return retry;
        var reason = Text(command.Reason, 2000, "Selection reason");Require(reason is not null, "Explain the supplier selection, including price, delivery and payment-term tradeoffs.");
        var rfq = await HeaderAsync(command.RfqId, command.ExpectedVersion, token);
        Require(rfq.Status is "Issued" or "Rejected" or "RevisionRequested", "Selection is locked while approval is pending or an award is active.");
        var comparison = await ComparisonAsync(rfq, token);
        var demand = await db.PurchaseRfqLines.Where(x => x.PurchaseRfqId == rfq.Id).ToListAsync(token);
        var awards = command.Items?.ToArray() ?? demand.Select(x => new RfqItemAward(x.Id, command.BidId, reason!)).ToArray();
        Require(awards.Length == demand.Count && awards.Select(x => x.RfqLineId).Distinct().Count() == demand.Count &&
            awards.All(x => demand.Any(d => d.Id == x.RfqLineId)), "Select one supplier for every RFQ item.");
        decimal approvalAmount = 0;
        foreach (var award in awards)
        {
            Require(Text(award.Reason, 2000, "Item selection reason") is not null, "Explain the supplier selection for every item.");
            var candidate = comparison.Bids.SingleOrDefault(x => x.BidId == award.BidId);
            Require(candidate?.Comparable == true, "Select a current, complete supplier response with quantities matching the RFQ.");
            var eligibility = await new SupplierEligibilityService(db).CheckAsync(candidate!.SupplierId, token: token);
            Require(eligibility.Eligible, eligibility.Message);
        }
        foreach (var group in awards.GroupBy(x => x.BidId))
        {
            var bid = comparison.Bids.Single(x => x.BidId == group.Key);
            var selectedIds = group.Select(x => x.RfqLineId).ToHashSet();
            approvalAmount += Round((bid.Lines.Where(x => selectedIds.Contains(x.RfqLineId)).Sum(x => x.NetAmount + x.TaxAmount) + bid.FreightAmount) * bid.ExchangeRateToBase, comparison.BaseCurrencyDigits);
        }
        await CheckSourcesAsync(demand, token);
        Require(await workflows.HasConfigurationAsync(Resource, token), "Ask the administrator to publish an RFQ selection approval workflow.");
        // Preserve the legacy header pointer; item awards in the frozen snapshot are authoritative.
        rfq.SelectedBidId = awards[0].BidId;rfq.SelectionReason = reason;
        rfq.ComparisonSnapshotJson = JsonSerializer.Serialize(comparison with { Awards = awards });
        rfq.Status = "PendingApproval";rfq.SubmittedAt = DateTime.UtcNow;rfq.SubmittedBy = Actor(user);Touch(rfq, Actor(user));
        var error = await workflows.StartAsync(Resource, rfq.Id, "purchase-rfq", rfq.Version, rfq.Number, approvalAmount, rfq.CreatedBy, user, token);
        Require(error is null, error ?? "Cannot start supplier selection approval.");
        await RecordAsync(rfq, user, "SELECT_BID", key, hash, reason, token);return PurchaseRfqResult.Success(rfq.Id, rfq.Number);
    });

    public Task<PurchaseRfqResult> DecideAsync(DecideRfqCommand command, ClaimsPrincipal user, CancellationToken token = default) => Run(async () =>
    {
        var action = DecisionPermission(command.Action);if (action is null || !await CanAsync(user, action, true, false, token)) return Fail("The RFQ approval decision is not permitted.");
        var key = Key(command.IdempotencyKey);var reason = Text(command.Reason, 2000, "Decision reason");
        Require(command.Action == "Approved" || reason is not null, "A reason is required for this approval decision.");
        var hash = Hash(command with { IdempotencyKey = key, Reason = reason });
        var retry = await RetryAsync(Actor(user), key, "RFQ_" + action, hash, command.RfqId, token);if (retry is not null) return retry;
        var rfq = await HeaderAsync(command.RfqId, command.ExpectedVersion, token);Require(rfq.Status == "PendingApproval", "Only a pending RFQ selection can receive a decision.");
        Require(await CanAccessAwardsAsync(rfq, token),
            "The selected supplier is outside your permitted access.");
        var instance = await db.WorkflowInstances.SingleOrDefaultAsync(x => x.Resource == Resource && x.EntityId == rfq.Id && x.Status == "Running", token);
        Require(instance is not null, "The RFQ approval instance is unavailable.");
        Require(command.ExpectedWorkflowVersion > 0 && command.ExpectedWorkflowVersion == instance!.Version, "VERSION_CONFLICT: the approval step changed. Reload the RFQ.");
        var result = await runtime.ActAsync(user, new(instance!.Id, command.Action, reason, key, instance.Version), token);
        Require(result.Succeeded, result.Error ?? "RFQ approval failed.");
        if (instance.Status == "Running") await RecordAsync(rfq, user, "RFQ_" + action, key, hash, reason, token, instance.Id);
        return PurchaseRfqResult.Success(rfq.Id, rfq.Number);
    });

    internal async Task<string?> ApplyWorkflowDecisionAsync(WorkflowInstance instance, ClaimsPrincipal user, string? comment, CancellationToken token)
    {
        if (!workflows.ApplyingDecision || instance.Resource != Resource) return "A bound RFQ approval workflow is required.";
        var action = DecisionPermission(instance.Status);if (action is null || !await CanAsync(user, action, true, false, token)) return "The RFQ approval decision is not permitted.";
        var rfq = await db.PurchaseRfqs.SingleOrDefaultAsync(x => x.Id == instance.EntityId, token);
        if (rfq?.Status != "PendingApproval") return "The pending RFQ selection changed.";
        if (!await CanAccessAwardsAsync(rfq, token))
            return "The selected supplier is outside your permitted access.";
        var reason = Text(comment, 2000, "Decision reason");if (instance.Status != "Approved" && reason is null) return "A decision reason is required.";
        if (instance.Status == "Approved")
        {
            var current = await ComparisonAsync(rfq, token);
            foreach (var bidId in AwardBidIds(rfq))
            {
                var winner = current.Bids.SingleOrDefault(x => x.BidId == bidId);
                if (winner?.Comparable != true) return "A selected quotation expired or was replaced. Request a revision.";
                var eligibility = await new SupplierEligibilityService(db).CheckAsync(winner.SupplierId, token: token);
                if (!eligibility.Eligible) return eligibility.Message;
            }
            await CheckSourcesAsync(await db.PurchaseRfqLines.Where(x => x.PurchaseRfqId == rfq.Id).ToListAsync(token), token);
        }
        var approval = db.ChangeTracker.Entries<ApprovalAction>().Where(x => x.State == EntityState.Added).Select(x => x.Entity)
            .SingleOrDefault(x => x.WorkflowInstanceId == instance.Id && x.ActedBy == Actor(user) && x.Action == instance.Status);
        if (approval is null) return "The immutable RFQ approval action is missing.";
        var command = new DecideRfqCommand(rfq.Id, rfq.Version, instance.Version, instance.Status, reason, approval.IdempotencyKey);
        rfq.Status = instance.Status == "Approved" ? "Awarded" : instance.Status;
        rfq.DecidedAt = DateTime.UtcNow;rfq.DecidedBy = Actor(user);Touch(rfq, Actor(user));
        await RecordAsync(rfq, user, "RFQ_" + action, command.IdempotencyKey, Hash(command), reason, token, instance.Id);return null;
    }

    public Task<PurchaseRfqResult> CreateOrderAsync(CreateRfqOrderCommand command, ClaimsPrincipal user, CancellationToken token = default) => Run(async () =>
    {
        if (!await CanAsync(user, "CREATE", true, false, token) || !await permissions.HasPermissionAsync(user, PermissionResources.Purchasing, "CREATE")) return Fail("Creating a winning PO requires RFQ and purchasing create access.");
        var key = Key(command.IdempotencyKey);var hash = Hash(command with { IdempotencyKey = key });var actor = Actor(user);
        var existing = await db.RfqPurchaseOrderLinks.SingleOrDefaultAsync(x => x.LinkedBy == actor && x.IdempotencyKey == key, token);
        if (existing is not null)
        {
            if (existing.PurchaseRfqId != command.RfqId || existing.RequestHash != hash) return Fail("IDEMPOTENCY_CONFLICT: this order key belongs to another request.");
            var oldOrder = await db.PurchaseOrders.SingleOrDefaultAsync(x => x.Id == existing.PurchaseOrderId, token);
            return oldOrder is null ? Fail("The source PO is unavailable in your scope.") : PurchaseRfqResult.Success(oldOrder.Id, oldOrder.Number);
        }
        var rfq = await HeaderAsync(command.RfqId, command.ExpectedVersion, token);Require(rfq.Status is "Awarded" or "PartiallyOrdered" && rfq.SelectedBidId.HasValue, "Approve the supplier selection before creating a purchase order.");
        var decision = await (from fact in db.PurchaseRfqDecisions join workflow in db.WorkflowInstances on fact.WorkflowInstanceId equals workflow.Id
            where fact.PurchaseRfqId == rfq.Id && fact.SupplierBidId == rfq.SelectedBidId && fact.Action == "RFQ_APPROVE" && workflow.Status == "Approved" && workflow.Resource == Resource && workflow.EntityId == rfq.Id
            select fact.Id).AnyAsync(token);Require(decision, "The approved award history is incomplete.");
        var awards = JsonSerializer.Deserialize<RfqComparisonSnapshot>(rfq.ComparisonSnapshotJson)?.Awards;
        var sourceIds = command.Lines.Select(x => x.PurchaseRequestLineId).ToArray();
        var selectedLines = await db.PurchaseRfqLines.Where(x => x.PurchaseRfqId == rfq.Id && sourceIds.Contains(x.PurchaseRequestLineId)).ToListAsync(token);
        Require(selectedLines.Count > 0 && selectedLines.Count == command.Lines.Count, "Select valid RFQ source lines.");
        var bidIds = selectedLines.Select(x => awards is null ? rfq.SelectedBidId!.Value : awards.Single(a => a.RfqLineId == x.Id).BidId).Distinct().ToArray();
        Require(bidIds.Length == 1, "Create a separate PO for each awarded supplier response.");
        var selectedBidId = bidIds[0];
        var bid = await db.SupplierBids.SingleOrDefaultAsync(x => x.Id == selectedBidId, token)
            ?? throw new InvalidOperationException("The selected supplier is outside your permitted access.");
        var today = await SupplierQualificationRules.TodayAsync(db, rfq.BranchId, token);
        Require(command.OrderDate >= bid.QuotationDate && command.OrderDate <= bid.ValidUntil && today <= bid.ValidUntil && command.RequiredDate >= command.OrderDate, "The selected quote is not valid for this order date.");
        var eligibility = await new SupplierEligibilityService(db).CheckAsync(bid.SupplierId, command.OrderDate, token);Require(eligibility.Eligible, eligibility.Message);
        Require(command.Lines.Count is >= 1 and <= 100 && command.Lines.Select(x => x.PurchaseRequestLineId).Distinct().Count() == command.Lines.Count, "Select distinct source lines and positive quantities.");
        var allLines = await db.PurchaseRfqLines.Where(x => x.PurchaseRfqId == rfq.Id).ToListAsync(token);
        var quoteLines = await db.SupplierBidLines.Where(x => x.SupplierBidId == bid.Id).ToListAsync(token);
        var taxSnapshot = JsonSerializer.Deserialize<SOPAPPLICATION.Finance.TaxCalculationSnapshot>(bid.TaxSnapshotJson)
            ?? throw new InvalidOperationException("The winning tax snapshot is unavailable.");
        var priorOrderIds = await db.RfqPurchaseOrderLinks.Where(x => x.PurchaseRfqId == rfq.Id && x.SupplierBidId == bid!.Id).Select(x => x.PurchaseOrderId).ToArrayAsync(token);
        var priorLines = await db.PurchaseOrderLines.Where(x => priorOrderIds.Contains(x.PurchaseOrderId)).ToListAsync(token);
        var toOrder = new List<CreatePurchaseOrderLineFromRequestCommand>();var requestIds = new HashSet<Guid>();
        foreach (var input in command.Lines)
        {
            Amount(input.Quantity);var line = allLines.SingleOrDefault(x => x.PurchaseRequestLineId == input.PurchaseRequestLineId);
            Require(line is not null && input.Quantity > 0 && input.Quantity <= line.RequestedQuantity - line.OrderedQuantity, "PO quantity exceeds the remaining RFQ award.");
            var source = await db.PurchaseRequestLines.SingleOrDefaultAsync(x => x.Id == input.PurchaseRequestLineId, token);
            Require(source is not null && source.Version == input.ExpectedLineVersion, "VERSION_CONFLICT: a source PR line changed. Reload before creating the PO.");
            Require(input.Quantity <= source!.RequestedQuantity - source.SourcedQuantity, "Another order consumed the remaining PR quantity.");
            requestIds.Add(source.PurchaseRequestId);var quote = quoteLines.Single(x => x.PurchaseRfqLineId == line!.Id);
            var prior = priorLines.Where(x => x.PurchaseRequestLineId == source.Id).ToArray();
            var final = input.Quantity == line!.RequestedQuantity - line.OrderedQuantity;
            var discount = final ? quote.DiscountAmount - prior.Sum(x => x.DiscountAmount) : Round(quote.DiscountAmount * input.Quantity / line.RequestedQuantity, bid.CurrencyDigitsSnapshot);
            var tax = final ? quote.TaxAmount - prior.Sum(x => x.TaxAmount) : Round(quote.TaxAmount * input.Quantity / line.RequestedQuantity, bid.CurrencyDigitsSnapshot);
            var originalNet = taxSnapshot.Lines.Single(x => x.LineId == quote.Id).NetAmount;
            var targetNet = final ? originalNet - prior.Sum(x => x.LineTotal - x.TaxAmount) : Round(originalNet * input.Quantity / line.RequestedQuantity, bid.CurrencyDigitsSnapshot);
            var price = decimal.Round((targetNet + discount) / input.Quantity, 6, MidpointRounding.AwayFromZero);
            Require(discount >= 0 && tax >= 0 && targetNet >= 0 && Round(price * input.Quantity, bid.CurrencyDigitsSnapshot) - discount == targetNet,
                "This split cannot preserve the quotation amount at the supported unit-price precision. Increase its quantity or quote in the PR unit.");
            toOrder.Add(new(source.Id, input.Quantity, price, discount, tax, $"RFQ {rfq.Number}; response {bid.Number}; {quote.UnitPrice} {bid.CurrencyCodeSnapshot}/{quote.Uom}. Accepted price includes currency rounding."));
        }
        var orderedFreight = priorOrderIds.Length == 0 ? bid.FreightAmount : 0;
        var requests = requestIds.OrderBy(x => x).ToArray();
        var created = await purchasing.CreatePurchaseOrderFromRequestAsync(new(requests[0], bid.SupplierId, bid.PaymentTermId,
            command.OrderDate, command.RequiredDate, bid.ExchangeRateToBase, orderedFreight, "Winning supplier response " + bid.Number,
            "rfq-order:" + Hash(new { Actor = actor, Key = key })[..48], toOrder, requests.Skip(1).ToArray(), bid.CurrencyId), user, token);
        Require(created.Succeeded, string.Join("; ", created.Errors ?? []));
        foreach (var input in command.Lines) { var line = allLines.Single(x => x.PurchaseRequestLineId == input.PurchaseRequestLineId);line.OrderedQuantity += input.Quantity;line.Version++; }
        db.RfqPurchaseOrderLinks.Add(new() { PurchaseRfqId = rfq.Id, SupplierBidId = bid.Id, PurchaseOrderId = created.Id!.Value, LinkedBy = actor, IdempotencyKey = key, RequestHash = hash });
        rfq.Status = allLines.All(x => x.OrderedQuantity == x.RequestedQuantity) ? "Completed" : "PartiallyOrdered";Touch(rfq, actor);
        await RecordAsync(rfq, user, "CREATE_RFQ_ORDER", key, hash, "Created " + created.Number, token);
        return PurchaseRfqResult.Success(created.Id.Value, created.Number!);
    });

    private static Guid[] AwardBidIds(PurchaseRfq rfq) =>
        JsonSerializer.Deserialize<RfqComparisonSnapshot>(rfq.ComparisonSnapshotJson)?.Awards?.Select(x => x.BidId).Distinct().ToArray()
        ?? (rfq.SelectedBidId.HasValue ? [rfq.SelectedBidId.Value] : []);

    private async Task<bool> CanAccessAwardsAsync(PurchaseRfq rfq, CancellationToken token)
    {
        if (!db.HasBusinessPartnerAccessLimits) return true;
        var ids = AwardBidIds(rfq);
        return ids.Length > 0 && await db.SupplierBids.CountAsync(x => ids.Contains(x.Id), token) == ids.Length;
    }

    private static string? DecisionPermission(string action) => action switch { "Approved" => "APPROVE", "Rejected" => "REJECT", "RevisionRequested" => "REQUEST_REVISION", "Cancelled" => "CANCEL", _ => null };
    private static decimal Round(decimal value, int digits) => decimal.Round(value, digits, MidpointRounding.AwayFromZero);
}
