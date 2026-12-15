using SOPAPPLICATION.Purchasing;

namespace SOPDB.Purchasing;

public static class PurchaseRfqComparison
{
    public static RfqComparisonSnapshot Compare(IReadOnlyList<RfqDemandSnapshot> demand, IReadOnlyList<BidComparisonInput> bids,
        DateOnly asOf, string baseCurrency, int baseDigits)
    {
        try { return CompareCore(demand, bids, asOf, baseCurrency, baseDigits); }
        catch (OverflowException e) { throw new InvalidOperationException("RFQ comparison exceeds supported amount or date precision.", e); }
        catch (ArgumentOutOfRangeException e) { throw new InvalidOperationException("RFQ comparison exceeds supported amount or date precision.", e); }
    }

    private static RfqComparisonSnapshot CompareCore(IReadOnlyList<RfqDemandSnapshot> demand, IReadOnlyList<BidComparisonInput> bids,
        DateOnly asOf, string baseCurrency, int baseDigits)
    {
        if (demand.Count is < 1 or > 100 || bids.Count > 50 || demand.Select(x => x.LineId).Distinct().Count() != demand.Count ||
            bids.Select(x => x.BidId).Distinct().Count() != bids.Count || asOf == default || string.IsNullOrWhiteSpace(baseCurrency) || baseDigits is < 0 or > 6 ||
            demand.Any(x => x.LineId == Guid.Empty || x.ProductId == Guid.Empty || x.Quantity <= 0 || x.ConversionFactorToBase <= 0 || string.IsNullOrWhiteSpace(x.Uom)))
            throw new InvalidOperationException("RFQ demand, currency or comparison identifiers are invalid.");
        var byId = demand.ToDictionary(x => x.LineId);
        var output = new List<ComparedSupplierBid>();
        foreach (var bid in bids.OrderBy(x => x.BidId))
        {
            if (bid.BidId == Guid.Empty || bid.SupplierId == Guid.Empty || string.IsNullOrWhiteSpace(bid.CurrencyCode) ||
                bid.CurrencyDigits is < 0 or > 6 || bid.ExchangeRateToBase <= 0 || bid.FreightAmount < 0 || bid.LeadTimeDays < 0 ||
                bid.QuotationDate == default || bid.ValidUntil < bid.QuotationDate || bid.Lines.Count > 100 ||
                bid.Lines.Select(x => x.RfqLineId).Distinct().Count() != bid.Lines.Count)
                throw new InvalidOperationException("A bid has an invalid currency, rate, validity, charge or duplicate line.");
            var increment = bid.CurrencyRoundingIncrement == 0 ? 1m / (decimal)Math.Pow(10, bid.CurrencyDigits) : bid.CurrencyRoundingIncrement;
            if (increment <= 0 || decimal.Round(increment, bid.CurrencyDigits) != increment)
                throw new InvalidOperationException("The supplier currency rounding increment is invalid.");
            decimal QuoteRound(decimal amount) => Round(decimal.Round(amount / increment, 0, MidpointRounding.AwayFromZero) * increment, bid.CurrencyDigits);
            var issues = new List<string>();
            if (bid.Status != "Submitted") issues.Add("Only a submitted supplier response can be selected.");
            if (bid.QuotationDate > asOf) issues.Add("The quotation is not yet valid on the comparison date.");
            if (bid.ValidUntil < asOf) issues.Add("The supplier quotation has expired.");
            var lines = new List<ComparedBidLine>();var timely = true;
            foreach (var input in bid.Lines)
            {
                if (!byId.TryGetValue(input.RfqLineId, out var source)) throw new InvalidOperationException("The supplier response contains a line outside this RFQ.");
                if (input.Quantity <= 0 || input.ConversionFactorToBase <= 0 || string.IsNullOrWhiteSpace(input.Uom) || input.UnitPrice < 0 || input.DiscountAmount < 0 || input.TaxAmount < 0 || input.LeadTimeDays < 0 || input.DiscountAmount > input.Quantity * input.UnitPrice)
                    throw new InvalidOperationException("The supplier response has invalid quantity, UOM, price, discount, tax or lead time.");
                var requestedBase = source.Quantity * source.ConversionFactorToBase;
                var offeredBase = input.Quantity * input.ConversionFactorToBase;
                var exact = requestedBase == offeredBase;
                if (!exact) issues.Add($"Line {input.RfqLineId}: quoted quantity does not match the requested base quantity.");
                var lead = Math.Max(input.LeadTimeDays, bid.LeadTimeDays);
                if (asOf.AddDays(lead) > source.RequiredDate) timely = false;
                var net = QuoteRound(input.Quantity * input.UnitPrice - input.DiscountAmount);
                var tax = Round(input.TaxAmount, bid.CurrencyDigits);
                lines.Add(new(input.RfqLineId, requestedBase, offeredBase, input.Uom, input.UnitPrice,
                    decimal.Round((net / offeredBase) * bid.ExchangeRateToBase, 6, MidpointRounding.AwayFromZero), net, tax,
                    Round((net + tax) * bid.ExchangeRateToBase, baseDigits), lead, exact));
            }
            if (lines.Count != demand.Count) issues.Add("The supplier response does not cover every requested RFQ line.");
            var netAmount = lines.Sum(x => x.NetAmount);var taxAmount = lines.Sum(x => x.TaxAmount);
            var freight = QuoteRound(bid.FreightAmount);var total = netAmount + taxAmount + freight;
            // Convert the payable total once. Rounded per-line base values are
            // explanatory; they are not added again to manufacture a new total.
            output.Add(new(bid.BidId, bid.SupplierId, bid.CurrencyCode, bid.ExchangeRateToBase, bid.ValidUntil, bid.PaymentTerms,
                netAmount, taxAmount, freight, total, Round(total * bid.ExchangeRateToBase, baseDigits), issues.Count == 0,
                timely, issues, lines));
        }
        var lowest = output.Where(x => x.Comparable).OrderBy(x => x.TotalBaseAmount).ThenBy(x => x.BidId).Select(x => (Guid?)x.BidId).FirstOrDefault();
        return new(asOf, baseCurrency, baseDigits, output, lowest);
    }

    private static decimal Round(decimal value, int digits) => decimal.Round(value, digits, MidpointRounding.AwayFromZero);
}
