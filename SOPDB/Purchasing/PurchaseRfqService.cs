using System.Security.Claims;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Finance;
using SOPAPPLICATION.Purchasing;
using SOPAPPLICATION.Workflow;
using SOPDB.Finance;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;
using SOPDB.Workflow;
using SOPMODEL.Entities.MasterData;
using SOPMODEL.Entities.Purchasing;
using SOPMODEL.Entities.Workflow;

namespace SOPDB.Purchasing;

public sealed partial class PurchaseRfqService(ApplicationDbContext db, IPermissionChecker permissions, TransactionNumberService numbers,
    AuditService audit, DocumentWorkflowBridge workflows, IWorkflowRuntimeService runtime, IPurchasingService purchasing) : IPurchaseRfqService
{
    private const string Resource = PermissionResources.PurchaseRfq;
    private static Guid Actor(ClaimsPrincipal user) => Guid.TryParse(user.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : Guid.Empty;
    private static string Hash(object value) => SupplierQualificationRules.Hash(value);
    private static string Key(string? value) => SupplierQualificationRules.Key(value);
    private static string? Text(string? value, int max, string name) => SupplierQualificationRules.Text(value, max, name);
    private static PurchaseRfqResult Fail(string message) => PurchaseRfqResult.Failure(message);
    private static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
    private static decimal Amount(decimal value) { Require(value >= 0 && value <= 9999999999999m && decimal.Round(value, 6) == value, "Quantity, price or charge exceeds supported precision.");return value; }
    private static async Task<PurchaseRfqResult> Run(Func<Task<PurchaseRfqResult>> work)
    {
        try { return await work(); }
        catch (InvalidOperationException e) when (!DatabaseFailure.IsRetryable(e) && !DatabaseFailure.IsUniqueViolation(e)) { return Fail(e.Message); }
        catch (OverflowException) { return Fail("RFQ quantity or amount exceeds supported precision."); }
        catch (UnauthorizedAccessException) { return Fail("The selected commercial or tax fields are not permitted for this account."); }
    }
    private Task<bool> CanAsync(ClaimsPrincipal user, string action, bool sensitive, bool editing, CancellationToken token)
        => PurchaseRfqAccess.CanAsync(db, permissions, user, action, sensitive, editing, token);
    private async Task<PurchaseRfqResult?> RetryAsync(Guid actor, string key, string action, string hash, Guid? id, CancellationToken token)
    {
        var previous = await db.PurchaseRfqDecisions.AsNoTracking().SingleOrDefaultAsync(x => x.ActorId == actor && x.IdempotencyKey == key, token);
        if (previous is null) return null;
        if (previous.Action != action || previous.RequestHash != hash || id.HasValue && previous.PurchaseRfqId != id)
            return Fail("IDEMPOTENCY_CONFLICT: this request key belongs to a different RFQ operation.");
        var header = await db.PurchaseRfqs.AsNoTracking().SingleOrDefaultAsync(x => x.Id == previous.PurchaseRfqId, token);
        return header is null ? Fail("The RFQ is unavailable in your current scope.") : PurchaseRfqResult.Success(header.Id, header.Number);
    }
    private static void Touch(PurchaseRfq rfq, Guid actor) { rfq.Version++;rfq.UpdatedAt = DateTime.UtcNow;rfq.UpdatedBy = actor; }
    private async Task RecordAsync(PurchaseRfq rfq, ClaimsPrincipal user, string action, string key, string hash,
        string? reason, CancellationToken token, Guid? workflowId = null)
    {
        var snapshot = JsonSerializer.Serialize(new { rfq.Id, rfq.Status, rfq.Version, rfq.SelectedBidId, rfq.SelectionReason,
            Comparison = JsonSerializer.Deserialize<JsonElement>(rfq.ComparisonSnapshotJson) });
        db.PurchaseRfqDecisions.Add(new() { PurchaseRfqId = rfq.Id, SupplierBidId = rfq.SelectedBidId, WorkflowInstanceId = workflowId,
            ActorId = Actor(user), Action = action, Reason = reason, SnapshotJson = snapshot, IdempotencyKey = key, RequestHash = hash, DocumentVersion = rfq.Version });
        await audit.WriteAsync(user, action, Resource, rfq.Id.ToString(), $"{action} RFQ {rfq.Number}.",
            after: new { rfq.Id, rfq.Number, rfq.Status, rfq.Version, rfq.SelectedBidId }, isSensitive: true, cancellationToken: token);
    }

    public Task<PurchaseRfqResult> CreateAsync(CreatePurchaseRfqCommand command, ClaimsPrincipal user, CancellationToken token = default) => Run(async () =>
    {
        if (!await CanAsync(user, "CREATE", true, true, token)) return Fail("RFQ creation requires unmasked editable purchasing fields.");
        var key = Key(command.IdempotencyKey);var actor = Actor(user);var hash = Hash(command with { IdempotencyKey = key });
        var retry = await RetryAsync(actor, key, "CREATE_RFQ", hash, null, token);if (retry is not null) return retry;
        var title = Text(command.Title, 200, "Title");Require(title is not null, "An RFQ title is required.");
        Require(command.RequestDate != default && command.ResponseDeadline >= command.RequestDate, "The RFQ response deadline must follow its request date.");
        Require(command.Lines.Count is >= 1 and <= 100 && command.Lines.Select(x => x.PurchaseRequestLineId).Distinct().Count() == command.Lines.Count, "Select up to one hundred distinct PR lines.");
        Require(command.SupplierIds.Count is >= 1 and <= 20 && command.SupplierIds.Distinct().Count() == command.SupplierIds.Count, "Select up to twenty distinct suppliers.");
        var ids = command.Lines.Select(x => x.PurchaseRequestLineId).ToArray();
        var lines = await db.PurchaseRequestLines.Where(x => ids.Contains(x.Id)).OrderBy(x => x.PurchaseRequestId).ThenBy(x => x.LineNumber).ToListAsync(token);
        Require(lines.Count == ids.Length, "A PR line is unavailable in your scope.");
        var requestIds = lines.Select(x => x.PurchaseRequestId).Distinct().ToArray();
        var requests = await db.PurchaseRequests.Where(x => requestIds.Contains(x.Id)).ToListAsync(token);var first = requests.First();
        Require(requests.Count == requestIds.Length && requests.Count <= 20 && requests.All(x => x.Status is "Approved" or "PartiallySourced" &&
            x.BranchId == first.BranchId && x.DepartmentId == first.DepartmentId && x.WarehouseId == first.WarehouseId), "RFQ sources must be approved PRs with the same branch, department and warehouse.");
        var baseCurrency = await (from branch in db.Branches.IgnoreQueryFilters() join company in db.Companies.IgnoreQueryFilters() on branch.CompanyId equals company.Id
            where branch.Id == first.BranchId && !company.IsDeleted && company.IsActive select company.BaseCurrencyId).SingleAsync(token);
        var suppliers = await db.BusinessPartners.Where(x => command.SupplierIds.Contains(x.Id) && x.IsActive && !x.IsBlacklisted && (x.PartnerType == "Supplier" || x.PartnerType == "Both")).ToListAsync(token);
        Require(suppliers.Count == command.SupplierIds.Count, "An invited supplier is inactive, blocked or outside your scope.");
        var rfq = new PurchaseRfq { Number = await numbers.NextAsync(Resource, "RFQ", 5), Title = title!, BranchId = first.BranchId,
            DepartmentId = first.DepartmentId, WarehouseId = first.WarehouseId, BaseCurrencyId = baseCurrency, RequestDate = command.RequestDate,
            ResponseDeadline = command.ResponseDeadline, Note = Text(command.Note, 1000, "Note"), CreatedBy = actor, UpdatedBy = actor, IdempotencyKey = key, RequestHash = hash };
        var lineNumber = 0;
        foreach (var line in lines)
        {
            var input = command.Lines.Single(x => x.PurchaseRequestLineId == line.Id);Amount(input.Quantity);
            Require(input.ExpectedLineVersion == line.Version, "VERSION_CONFLICT: a source PR line changed. Reload its remaining quantity.");
            Require(input.Quantity > 0 && input.Quantity <= line.RequestedQuantity - line.SourcedQuantity, "Requested RFQ quantity exceeds the PR remaining quantity.");
            var uom = await UomAsync(line.ProductId, null, line.Uom, command.RequestDate, token);
            db.PurchaseRfqLines.Add(new() { PurchaseRfqId = rfq.Id, LineNumber = ++lineNumber, PurchaseRequestLineId = line.Id,
                ProductId = line.ProductId, NeedType = line.NeedType, Uom = line.Uom, ConversionFactorToBase = uom.Factor,
                RequestedQuantity = input.Quantity, RequiredDate = line.RequiredDate, SourceLineVersion = line.Version });
        }
        db.PurchaseRfqs.Add(rfq);
        foreach (var supplier in suppliers) db.RfqSupplierInvitations.Add(new() { PurchaseRfqId = rfq.Id, SupplierId = supplier.Id, InvitedBy = actor });
        await RecordAsync(rfq, user, "CREATE_RFQ", key, hash, null, token);
        return PurchaseRfqResult.Success(rfq.Id, rfq.Number);
    });

    public Task<PurchaseRfqResult> IssueAsync(IssuePurchaseRfqCommand command, ClaimsPrincipal user, CancellationToken token = default) => Run(async () =>
    {
        if (!await CanAsync(user, "SUBMIT", true, false, token)) return Fail("RFQ issue permission and unmasked assessment access are required.");
        var key = Key(command.IdempotencyKey);var hash = Hash(command with { IdempotencyKey = key });
        var retry = await RetryAsync(Actor(user), key, "ISSUE_RFQ", hash, command.Id, token);if (retry is not null) return retry;
        var rfq = await HeaderAsync(command.Id, command.ExpectedVersion, token);Require(rfq.Status == "Draft", "Only a draft RFQ can be issued.");
        Require(rfq.ResponseDeadline >= await SupplierQualificationRules.TodayAsync(db, rfq.BranchId, token), "The RFQ response deadline has expired.");
        var lines = await db.PurchaseRfqLines.Where(x => x.PurchaseRfqId == rfq.Id).ToListAsync(token);await CheckSourcesAsync(lines, token);
        foreach (var supplier in await db.RfqSupplierInvitations.Where(x => x.PurchaseRfqId == rfq.Id).Select(x => x.SupplierId).ToListAsync(token))
        { var eligibility = await new SupplierEligibilityService(db).CheckAsync(supplier, token: token);Require(eligibility.Eligible, eligibility.Message); }
        rfq.Status = "Issued";Touch(rfq, Actor(user));await RecordAsync(rfq, user, "ISSUE_RFQ", key, hash, null, token);
        return PurchaseRfqResult.Success(rfq.Id, rfq.Number);
    });

    public Task<PurchaseRfqResult> RecordBidAsync(RecordSupplierBidCommand command, ClaimsPrincipal user, CancellationToken token = default) => Run(async () =>
    {
        if (!await CanAsync(user, "EDIT", true, true, token) || !await permissions.HasPermissionAsync(user, PermissionResources.BusinessPartner, "VIEW")) return Fail("Recording supplier responses requires unmasked editable commercial fields.");
        var key = Key(command.IdempotencyKey);var hash = Hash(command with { IdempotencyKey = key });var actor = Actor(user);
        var existing = await db.SupplierBids.SingleOrDefaultAsync(x => x.CreatedBy == actor && x.IdempotencyKey == key, token);
        if (existing is not null) return existing.RequestHash == hash ? PurchaseRfqResult.Success(existing.Id, existing.Number) : Fail("IDEMPOTENCY_CONFLICT: this key belongs to a different supplier response.");
        var rfq = await HeaderAsync(command.RfqId, command.ExpectedRfqVersion, token);
        Require(rfq.Status is "Issued" or "Rejected" or "RevisionRequested", "Supplier responses are locked while selection is pending or awarded.");
        Require(await db.RfqSupplierInvitations.AnyAsync(x => x.PurchaseRfqId == rfq.Id && x.SupplierId == command.SupplierId, token), "The supplier was not invited to this RFQ.");
        var eligibility = await new SupplierEligibilityService(db).CheckAsync(command.SupplierId, command.QuotationDate, token);Require(eligibility.Eligible, eligibility.Message);
        var today = await SupplierQualificationRules.TodayAsync(db, rfq.BranchId, token);
        Require(command.QuotationDate >= rfq.RequestDate && command.QuotationDate <= rfq.ResponseDeadline && command.QuotationDate <= today && command.ValidUntil >= command.QuotationDate,
            "Quotation dates must fall within the issued RFQ response period and have valid expiry.");
        Require(command.LeadTimeDays is >= 0 and <= 36500, "Delivery lead time is invalid.");Amount(command.FreightAmount);
        var currency = await db.Currencies.SingleOrDefaultAsync(x => x.Id == command.CurrencyId && !x.IsDeleted && x.IsActive && x.IsPurchaseEnabled, token);
        Require(currency is not null, "The response currency is unavailable.");
        Require(currency!.RoundingIncrement > 0 && decimal.Round(currency.RoundingIncrement, currency.MinorUnitDigits) == currency.RoundingIncrement,
            "The response currency rounding configuration is invalid.");
        var rate = command.CurrencyId == rfq.BaseCurrencyId ? null : await db.ExchangeRates.AsNoTracking().Where(x => x.CurrencyId == command.CurrencyId && x.BaseCurrencyId == rfq.BaseCurrencyId &&
            x.IsCurrent && x.RateDate <= command.QuotationDate).OrderByDescending(x => x.RateDate).ThenByDescending(x => x.EffectiveAt).FirstOrDefaultAsync(token);
        Require(command.CurrencyId == rfq.BaseCurrencyId || rate?.Rate > 0, "No positive exchange rate covers the quotation date.");
        PaymentTerm? term = command.PaymentTermId.HasValue ? await db.PaymentTerms.SingleOrDefaultAsync(x => x.Id == command.PaymentTermId && x.IsActive && !x.IsDeleted && x.AppliesTo != "Sales", token) : null;
        Require(!command.PaymentTermId.HasValue || term is not null, "The purchase payment term is unavailable.");
        var previous = await db.SupplierBids.Where(x => x.PurchaseRfqId == rfq.Id && x.SupplierId == command.SupplierId).OrderByDescending(x => x.RevisionNumber).FirstOrDefaultAsync(token);
        Require(previous?.Id == command.PreviousBidId, "Quote revision changed. Use the latest supplier response as the previous revision.");
        Require(command.Lines.Count is >= 1 and <= 100 && command.Lines.Select(x => x.RfqLineId).Distinct().Count() == command.Lines.Count, "Enter distinct RFQ response lines.");
        var sources = await db.PurchaseRfqLines.Where(x => x.PurchaseRfqId == rfq.Id).ToListAsync(token);
        var reference = Text(command.SupplierReference, 80, "Supplier reference");Require(reference is not null, "A supplier quotation reference is required.");
        var bid = new SupplierBid { PurchaseRfqId = rfq.Id, SupplierId = command.SupplierId, Number = await numbers.NextAsync("SUPPLIER_BID", "BID", 5),
            SupplierReference = reference!, RevisionNumber = (previous?.RevisionNumber ?? 0) + 1, PreviousBidId = previous?.Id,
            CurrencyId = command.CurrencyId, CurrencyCodeSnapshot = currency!.CurrencyCode, CurrencyDigitsSnapshot = currency.MinorUnitDigits,
            ExchangeRateToBase = rate?.Rate ?? 1, ExchangeRateSourceId = rate?.Id, RateDate = rate?.RateDate ?? command.QuotationDate,
            PaymentTermId = term?.Id, PaymentTermSnapshot = term is null ? "No payment term specified" : term.Code + " - " + term.Name,
            QuotationDate = command.QuotationDate, ValidUntil = command.ValidUntil, LeadTimeDays = command.LeadTimeDays,
            FreightAmount = decimal.Round(decimal.Round(command.FreightAmount / currency.RoundingIncrement, 0, MidpointRounding.AwayFromZero) * currency.RoundingIncrement, currency.MinorUnitDigits, MidpointRounding.AwayFromZero), Status = "Submitted",
            Note = Text(command.Note, 2000, "Note"), CreatedBy = actor, SubmittedBy = actor, SubmittedAt = DateTime.UtcNow, IdempotencyKey = key, RequestHash = hash };
        var lines = new List<SupplierBidLine>();
        foreach (var input in command.Lines)
        {
            var source = sources.SingleOrDefault(x => x.Id == input.RfqLineId);Require(source is not null, "A bid line is outside this RFQ.");
            Amount(input.Quantity);Amount(input.UnitPrice);Amount(input.DiscountAmount);
            Require(input.Quantity > 0 && input.DiscountAmount <= input.Quantity * input.UnitPrice && input.LeadTimeDays is >= 0 and <= 36500, "Bid quantity, discount or lead time is invalid.");
            var uom = await UomAsync(source!.ProductId, input.UnitOfMeasureId, null, command.QuotationDate, token);
            lines.Add(new() { SupplierBidId = bid.Id, PurchaseRfqLineId = source.Id, UnitOfMeasureId = uom.Id, Uom = uom.Code, ConversionFactorToBase = uom.Factor,
                Quantity = input.Quantity, UnitPrice = input.UnitPrice, DiscountAmount = decimal.Round(input.DiscountAmount, currency.MinorUnitDigits, MidpointRounding.AwayFromZero),
                LeadTimeDays = input.LeadTimeDays, Note = Text(input.Note, 500, "Bid line note") });
        }
        var inputs = lines.Select(x => new TaxLineInput(x.Id, x.Quantity * x.UnitPrice - x.DiscountAmount)).ToArray();
        var tax = command.TaxCodeIds.Count == 0 ? TaxMath.Calculate(command.QuotationDate, currency.CurrencyCode, currency.MinorUnitDigits,
            currency.RoundingIncrement, inputs, [], false) : await new TaxCalculationService(db, permissions).CalculateAsync(new(currency.Id, command.QuotationDate, "Purchase", command.TaxCodeIds, inputs), user, token);
        Require(tax.Components.All(x => !x.Rule.Withholding), "Withholding is settled by payment; use additive purchase taxes for the RFQ comparison.");
        foreach (var line in lines) { var calculated = tax.Lines.Single(x => x.LineId == line.Id);line.TaxAmount = calculated.AdditiveTax;line.LineTotal = calculated.Total; }
        bid.NetAmount = tax.NetAmount;bid.TaxAmount = tax.TaxAmount;bid.TotalAmount = tax.TotalAmount + bid.FreightAmount;bid.TaxSnapshotJson = JsonSerializer.Serialize(tax);
        Amount(bid.NetAmount);Amount(bid.TaxAmount);Amount(bid.TotalAmount);
        db.SupplierBids.Add(bid);db.SupplierBidLines.AddRange(lines);Touch(rfq, actor);
        await RecordAsync(rfq, user, "RECORD_BID", key, hash, "Response " + bid.Number, token);
        return PurchaseRfqResult.Success(bid.Id, bid.Number);
    });

    public async Task<RfqComparisonSnapshot> CompareAsync(Guid rfqId, ClaimsPrincipal user, CancellationToken token = default)
    {
        if (!await CanAsync(user, "VIEW", true, false, token)) throw new UnauthorizedAccessException("Commercial comparison fields are hidden or masked for this account.");
        var rfq = await db.PurchaseRfqs.AsNoTracking().SingleOrDefaultAsync(x => x.Id == rfqId, token) ?? throw new InvalidOperationException("RFQ is unavailable in your scope.");
        return await ComparisonAsync(rfq, token);
    }
    private async Task<RfqComparisonSnapshot> ComparisonAsync(PurchaseRfq rfq, CancellationToken token)
    {
        var demand = await db.PurchaseRfqLines.AsNoTracking().Where(x => x.PurchaseRfqId == rfq.Id).Select(x => new RfqDemandSnapshot(x.Id, x.ProductId, x.RequestedQuantity, x.Uom, x.ConversionFactorToBase, x.RequiredDate)).ToListAsync(token);
        var bids = await db.SupplierBids.AsNoTracking().Where(x => x.PurchaseRfqId == rfq.Id && !db.SupplierBids.Any(next => next.PreviousBidId == x.Id)).ToListAsync(token);
        var rows = new List<BidComparisonInput>();
        foreach (var bid in bids)
        {
            var lines = await db.SupplierBidLines.AsNoTracking().Where(x => x.SupplierBidId == bid.Id).Select(x => new BidLineSnapshot(x.PurchaseRfqLineId, x.Quantity, x.Uom, x.ConversionFactorToBase, x.UnitPrice, x.DiscountAmount, x.TaxAmount, x.LeadTimeDays)).ToListAsync(token);
            var tax = JsonSerializer.Deserialize<TaxCalculationSnapshot>(bid.TaxSnapshotJson) ?? throw new InvalidOperationException("Supplier tax snapshot is missing.");
            rows.Add(new(bid.Id, bid.SupplierId, bid.CurrencyCodeSnapshot, bid.CurrencyDigitsSnapshot, bid.ExchangeRateToBase, bid.QuotationDate, bid.ValidUntil, bid.Status, bid.PaymentTermSnapshot, bid.LeadTimeDays, bid.FreightAmount, lines, tax.RoundingIncrement));
        }
        var currency = await db.Currencies.AsNoTracking().SingleAsync(x => x.Id == rfq.BaseCurrencyId, token);
        return PurchaseRfqComparison.Compare(demand, rows, await SupplierQualificationRules.TodayAsync(db, rfq.BranchId, token), currency.CurrencyCode, currency.MinorUnitDigits);
    }

    private async Task<PurchaseRfq> HeaderAsync(Guid id, long version, CancellationToken token)
    {
        var rfq = await db.PurchaseRfqs.SingleOrDefaultAsync(x => x.Id == id, token);Require(rfq is not null, "RFQ is unavailable in your scope.");
        Require(version > 0 && rfq!.Version == version, "VERSION_CONFLICT: reload the RFQ.");return rfq!;
    }
    private async Task CheckSourcesAsync(IReadOnlyList<PurchaseRfqLine> lines, CancellationToken token)
    {
        foreach (var line in lines)
        {
            var source = await db.PurchaseRequestLines.SingleOrDefaultAsync(x => x.Id == line.PurchaseRequestLineId, token);
            Require(source is not null && source.RequestedQuantity - source.SourcedQuantity >= line.RequestedQuantity - line.OrderedQuantity, "A PR remaining quantity changed. Revise the RFQ before committing an order.");
            Require(await db.PurchaseRequests.AnyAsync(x => x.Id == source!.PurchaseRequestId && (x.Status == "Approved" || x.Status == "PartiallySourced"), token), "A source PR is no longer available for purchasing.");
        }
    }
    private async Task<(Guid Id, string Code, decimal Factor)> UomAsync(Guid productId, Guid? uomId, string? code, DateOnly date, CancellationToken token)
    {
        var product = await db.Products.AsNoTracking().SingleOrDefaultAsync(x => x.Id == productId && x.IsActive && x.IsPurchasable, token);
        Require(product is not null, "The RFQ product is not purchasable.");
        var unit = await db.UnitsOfMeasure.AsNoTracking().SingleOrDefaultAsync(x => x.IsActive && (uomId.HasValue ? x.Id == uomId : x.Code.ToLower() == code!.ToLower()), token);
        Require(unit is not null, "Select an active purchasing UOM.");
        var endOfDay = DateTime.SpecifyKind(date.ToDateTime(TimeOnly.MaxValue), DateTimeKind.Utc);
        var config = await db.ProductUoms.AsNoTracking().Where(x => x.ProductId == productId && x.UnitOfMeasureId == unit!.Id && x.IsActive && x.IsCurrent && x.IsPurchaseUom && x.EffectiveFrom <= endOfDay)
            .OrderByDescending(x => x.EffectiveFrom).FirstOrDefaultAsync(token);
        var factor = config?.ConversionFactorToBase ?? (string.Equals(product!.DefaultUom, unit!.Code, StringComparison.OrdinalIgnoreCase) ? 1 : 0);
        Require(factor > 0, "This UOM has no valid product conversion on the quotation date.");return (unit!.Id, unit.Code, factor);
    }
}
