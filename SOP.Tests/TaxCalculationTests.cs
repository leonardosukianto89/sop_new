using System.Text.Json;
using SOPAPPLICATION.Finance;
using SOPDB.Finance;

namespace SOP.Tests;

public sealed class TaxCalculationTests
{
    private static TaxRuleSnapshot Rule(decimal rate, decimal numerator = 1m, decimal denominator = 1m, bool withholding = false,
        string rounding = "Line", decimal fixedAmount = 0m, bool compound = false) => new(Guid.NewGuid(), Guid.NewGuid(), withholding ? "WHT" : "VAT", withholding ? "PPh" : "PPN",
            rounding, rate, fixedAmount, numerator, denominator, withholding, compound, null, null, null, null);

    [Theory]
    [InlineData(false, 1000000)]
    [InlineData(true, 1110000)]
    public void Non_luxury_vat_and_withholding_have_separate_bases_and_settlement(bool inclusive, decimal amount)
    {
        var result = TaxMath.Calculate(new(2026, 10, 29), "IDR", 2, 0.01m, [new(Guid.NewGuid(), amount)], [Rule(12, 11, 12), Rule(2, withholding: true)], inclusive);
        Assert.Equal(1000000m, result.NetAmount);
        Assert.Equal(110000m, result.TaxAmount);
        Assert.Equal(20000m, result.WithholdingAmount);
        Assert.Equal(1110000m, result.TotalAmount);
        Assert.Equal(1090000m, result.NetSettlement);
    }

    [Fact]
    public void Document_rounding_reconciles_once_across_multiple_lines_and_currency_precision()
    {
        TaxLineInput[] lines = [new(Guid.NewGuid(), .05m), new(Guid.NewGuid(), .05m), new(Guid.NewGuid(), .05m)];
        var line = TaxMath.Calculate(new(2026, 10, 29), "USD", 2, .01m, lines, [Rule(10)], false);
        var document = TaxMath.Calculate(new(2026, 10, 29), "USD", 2, .01m, lines, [Rule(10, rounding: "Document")], false);
        Assert.Equal(.03m, line.TaxAmount);
        Assert.Equal(.02m, document.TaxAmount);
        Assert.Equal(document.TotalAmount, document.NetAmount + document.TaxAmount);
        var yen = TaxMath.Calculate(new(2026, 10, 29), "JPY", 0, 1m, [new(Guid.NewGuid(), 101m)], [Rule(10)], false);
        Assert.Equal(10m, yen.TaxAmount);
    }

    [Fact]
    public void Inclusive_compound_fixed_tax_and_stored_snapshot_remain_consistent()
    {
        var first = Rule(0, fixedAmount: 10);
        var second = Rule(10, compound: true);
        var old = TaxMath.Calculate(new(2026, 10, 29), "USD", 2, .01m, [new(Guid.NewGuid(), 121)], [first, second], true);
        var snapshot = JsonSerializer.Serialize(old);
        Assert.Equal(100m, old.NetAmount);
        Assert.Equal(21m, old.TaxAmount);
        var newer = TaxMath.Calculate(new(2026, 11, 1), "USD", 2, .01m, [new(Guid.NewGuid(), 100)], [second with { RateVersionId = Guid.NewGuid(), RatePercentage = 15 }], false);
        Assert.Equal(15m, newer.TaxAmount);
        Assert.Equal(21m, JsonSerializer.Deserialize<TaxCalculationSnapshot>(snapshot)!.TaxAmount);
        Assert.Throws<InvalidOperationException>(() => TaxMath.Calculate(new(2026, 10, 29), "USD", 2, .01m, [new(Guid.NewGuid(), 100)], [Rule(12, denominator: 0)], false));
    }

    [Theory]
    [InlineData(false, 5)]
    [InlineData(true, 4.55)]
    public void Thousand_small_lines_allocate_document_rounding_without_negative_tax(bool inclusive, decimal expectedTax)
    {
        var lines = Enumerable.Range(0, 1000).Select(_ => new TaxLineInput(Guid.NewGuid(), .05m)).ToArray();
        var result = TaxMath.Calculate(new(2026, 10, 29), "USD", 2, .01m, lines, [Rule(10, rounding: "Document")], inclusive);
        Assert.Equal(expectedTax, result.TaxAmount);
        Assert.All(result.Components, component => Assert.InRange(component.Amount, 0m, .01m));
        Assert.All(result.Lines, line => Assert.True(line.NetAmount >= 0 && line.Total == line.NetAmount + line.AdditiveTax));
        Assert.Equal(inclusive ? 50m : 55m, result.TotalAmount);
    }
}
