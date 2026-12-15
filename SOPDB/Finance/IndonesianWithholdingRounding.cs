using SOPAPPLICATION.Finance;

namespace SOPDB.Finance;

public static class IndonesianWithholdingRounding
{
    public const string Reference = "PER-11/PJ/2025 Article 129(1),(3),(6)";
    public static readonly DateOnly EffectiveFrom = new(2025, 5, 22);

    public static bool Applies(TaxCalculationSnapshot snapshot) => snapshot.CurrencyCode == "IDR" && snapshot.TaxDate >= EffectiveFrom &&
        snapshot.Components.All(x => x.Rule.Withholding && x.Rule.TaxType == "PPh");

    public static TaxCalculationSnapshot Apply(TaxCalculationSnapshot snapshot)
    {
        if (!Applies(snapshot)) return snapshot;
        var rules = snapshot.Components.Select(x => x.Rule).DistinctBy(x => x.TaxCodeId).Select(rule => rule with
        {
            TaxableBaseRoundingIncrement = 1m, TaxAmountRoundingIncrement = 1m, RoundingReference = Reference
        }).ToArray();
        return TaxMath.Calculate(snapshot.TaxDate, snapshot.CurrencyCode, snapshot.CurrencyDigits, snapshot.RoundingIncrement,
            snapshot.Lines.Select(x => new TaxLineInput(x.LineId, x.NetAmount)).ToArray(), rules, snapshot.PricesIncludeTax);
    }
}
