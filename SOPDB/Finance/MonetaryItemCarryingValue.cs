namespace SOPDB.Finance;

public sealed record MonetarySettlementFact(DateOnly Date, decimal ForeignAmount, decimal? BaseAmount);
public sealed record MonetaryValuationFact(DateOnly Date, decimal BaseDelta);
public sealed record MonetaryItemBalance(decimal ForeignOutstanding, decimal BaseCarrying,
    decimal ForeignSettled, decimal BaseSettled, decimal ValuationDelta);

/// <summary>
/// Magnitudes in the item's currency and company base currency. AR/AP determines
/// the journal sign elsewhere; foreign nominal amounts are never added to base.
/// </summary>
public static class MonetaryItemCarryingValue
{
    public static MonetaryItemBalance Calculate(decimal originalForeign, decimal originalBase, DateOnly documentDate,
        decimal settledControl, IReadOnlyCollection<MonetarySettlementFact> settlements,
        IReadOnlyCollection<MonetaryValuationFact> valuations, DateOnly asOf, bool isBaseCurrency = false)
    {
        if (originalForeign <= 0 || originalBase <= 0 || settledControl < 0 || settledControl > originalForeign ||
            documentDate == default || asOf < documentDate || isBaseCurrency && originalForeign != originalBase)
            throw new InvalidOperationException("The monetary item's original amount, source carrying value or cutoff date is invalid.");
        if (settlements.Any(x => x.Date < documentDate || x.Date == default || x.ForeignAmount == 0 ||
                !x.BaseAmount.HasValue && !isBaseCurrency || x.BaseAmount.HasValue &&
                (x.ForeignAmount > 0 && x.BaseAmount < 0 || x.ForeignAmount < 0 && x.BaseAmount > 0) ||
                isBaseCurrency && x.BaseAmount.HasValue && x.BaseAmount != x.ForeignAmount) ||
            valuations.Any(x => x.Date < documentDate || x.Date == default || x.BaseDelta == 0) ||
            isBaseCurrency && valuations.Count != 0)
            throw new InvalidOperationException("Monetary history requires dated, consistent base amounts. Reconcile unexplained foreign settlements before valuation.");
        if (settlements.Sum(x => x.ForeignAmount) != settledControl)
            throw new InvalidOperationException("Monetary settlement history does not reconcile to the item's settled amount.");

        decimal foreign = originalForeign, carrying = originalBase;
        foreach (var date in settlements.Select(x => x.Date).Concat(valuations.Select(x => x.Date)).Distinct().Order())
        {
            foreign -= settlements.Where(x => x.Date == date).Sum(x => x.ForeignAmount);
            carrying -= settlements.Where(x => x.Date == date).Sum(x => x.BaseAmount ?? x.ForeignAmount);
            carrying += valuations.Where(x => x.Date == date).Sum(x => x.BaseDelta);
            if (foreign < 0 || foreign > originalForeign || carrying < 0 || foreign == 0 && carrying != 0 || foreign > 0 && carrying == 0)
                throw new InvalidOperationException("Dated monetary history has an invalid exposure or residual carrying value. Reconcile it before posting.");
        }
        var foreignSettled = settlements.Where(x => x.Date <= asOf).Sum(x => x.ForeignAmount);
        var baseSettled = settlements.Where(x => x.Date <= asOf).Sum(x => x.BaseAmount ?? x.ForeignAmount);
        var adjustment = valuations.Where(x => x.Date <= asOf).Sum(x => x.BaseDelta);
        return new(originalForeign - foreignSettled, originalBase - baseSettled + adjustment, foreignSettled, baseSettled, adjustment);
    }

    public static decimal SettlementBase(decimal foreignOutstanding, decimal baseCarrying, decimal foreignSettlement)
    {
        if (foreignOutstanding <= 0 || baseCarrying <= 0 || foreignSettlement <= 0 || foreignSettlement > foreignOutstanding)
            throw new InvalidOperationException("Settlement must use a positive amount within the verified remaining monetary exposure.");
        // The final settlement consumes the exact residual, including prior rounding.
        return foreignSettlement == foreignOutstanding ? baseCarrying : Money(baseCarrying * foreignSettlement / foreignOutstanding);
    }

    public static (decimal TranslatedBase, decimal BaseDelta) Revalue(MonetaryItemBalance balance, decimal closingRate)
    {
        if (balance.ForeignOutstanding <= 0 || balance.BaseCarrying <= 0 || closingRate <= 0)
            throw new InvalidOperationException("Revaluation requires a positive closing rate and verified open monetary exposure.");
        var translated = Money(balance.ForeignOutstanding * closingRate);
        if (translated <= 0 || translated > 999999999999999m) throw new InvalidOperationException("The translated carrying value is outside the supported positive monetary range.");
        return (translated, translated - balance.BaseCarrying);
    }

    public static decimal RealizedGain(decimal carriedSettlement, decimal paymentRateBase, bool cashInbound)
    {
        if (carriedSettlement < 0 || paymentRateBase < 0) throw new ArgumentOutOfRangeException(nameof(carriedSettlement));
        return cashInbound ? paymentRateBase - carriedSettlement : carriedSettlement - paymentRateBase;
    }

    public static decimal Money(decimal amount) => decimal.Round(amount, 2, MidpointRounding.AwayFromZero);
}
