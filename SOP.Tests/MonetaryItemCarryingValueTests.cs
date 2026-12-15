using SOPDB.Finance;

namespace SOP.Tests;

public sealed class MonetaryItemCarryingValueTests
{
    private static readonly DateOnly Origin = new(2026, 11, 1);

    [Fact]
    public void Foreign_nominal_and_original_base_remain_separate_through_revaluation_and_partial_settlement()
    {
        var events = new[] { new MonetarySettlementFact(Origin.AddDays(3), 40, 660000) };
        var valuation = new[] { new MonetaryValuationFact(Origin.AddDays(2), 50000) };
        var original = MonetaryItemCarryingValue.Calculate(100, 1600000, Origin, 40, events, valuation, Origin);
        Assert.Equal(new MonetaryItemBalance(100, 1600000, 0, 0, 0), original);
        var atClosing = MonetaryItemCarryingValue.Calculate(100, 1600000, Origin, 40, events, valuation, Origin.AddDays(2));
        Assert.Equal(new MonetaryItemBalance(100, 1650000, 0, 0, 50000), atClosing);
        Assert.Equal(660000, MonetaryItemCarryingValue.SettlementBase(atClosing.ForeignOutstanding, atClosing.BaseCarrying, 40));
        var afterPayment = MonetaryItemCarryingValue.Calculate(100, 1600000, Origin, 40, events, valuation, Origin.AddDays(3));
        Assert.Equal(new MonetaryItemBalance(60, 990000, 40, 660000, 50000), afterPayment);
        Assert.Equal((1020000m, 30000m), MonetaryItemCarryingValue.Revalue(afterPayment, 17000));
        Assert.Equal(20000, MonetaryItemCarryingValue.RealizedGain(660000, 680000, true));
        Assert.Equal(-20000, MonetaryItemCarryingValue.RealizedGain(660000, 680000, false));
    }

    [Fact]
    public void Final_settlement_consumes_the_exact_rounded_residual()
    {
        var first = MonetaryItemCarryingValue.SettlementBase(3, 1, 1);
        var second = MonetaryItemCarryingValue.SettlementBase(2, 1 - first, 1);
        var final = MonetaryItemCarryingValue.SettlementBase(1, 1 - first - second, 1);
        Assert.Equal(.33m, first); Assert.Equal(.34m, second); Assert.Equal(.33m, final);
        Assert.Equal(1m, first + second + final);
    }

    [Fact]
    public void Payment_and_valuation_reversals_preserve_their_original_base_amounts_and_dated_balances()
    {
        var events = new[] { new MonetarySettlementFact(Origin.AddDays(2), 40, 660000), new MonetarySettlementFact(Origin.AddDays(3), -40, -660000) };
        var valuations = new[] { new MonetaryValuationFact(Origin.AddDays(1), 50000), new MonetaryValuationFact(Origin.AddDays(4), -50000) };
        Assert.Equal(990000, MonetaryItemCarryingValue.Calculate(100, 1600000, Origin, 0, events, valuations, Origin.AddDays(2)).BaseCarrying);
        Assert.Equal(1650000, MonetaryItemCarryingValue.Calculate(100, 1600000, Origin, 0, events, valuations, Origin.AddDays(3)).BaseCarrying);
        Assert.Equal(1600000, MonetaryItemCarryingValue.Calculate(100, 1600000, Origin, 0, events, valuations, Origin.AddDays(4)).BaseCarrying);
    }

    [Fact]
    public void Legacy_base_currency_events_retain_their_exact_nominal_fallback()
    {
        var balance = MonetaryItemCarryingValue.Calculate(1000, 1000, Origin, 400,
            [new(Origin.AddDays(1), 400, null)], [], Origin.AddDays(2), isBaseCurrency: true);
        Assert.Equal(new MonetaryItemBalance(600, 600, 400, 400, 0), balance);
    }

    [Fact]
    public void Foreign_settlements_with_no_base_evidence_are_not_invented_from_a_current_rate()
    {
        var error = Assert.Throws<InvalidOperationException>(() => MonetaryItemCarryingValue.Calculate(100, 1600000, Origin, 40,
            [new(Origin.AddDays(1), 40, null)], [], Origin.AddDays(2)));
        Assert.Contains("Reconcile unexplained foreign settlements", error.Message);
    }

    [Fact]
    public void A_later_reversal_cannot_hide_an_over_settlement_on_an_earlier_date()
    {
        Assert.Throws<InvalidOperationException>(() => MonetaryItemCarryingValue.Calculate(100, 1600000, Origin, 0,
            [new(Origin.AddDays(1), 101, 1616000), new(Origin.AddDays(2), -101, -1616000)], [], Origin.AddDays(2)));
    }

    [Fact]
    public void Fully_settled_foreign_exposure_cannot_keep_a_base_residual()
    {
        Assert.Throws<InvalidOperationException>(() => MonetaryItemCarryingValue.Calculate(100, 1600000, Origin, 100,
            [new(Origin.AddDays(1), 100, 1599999)], [], Origin.AddDays(2)));
    }

    [Fact]
    public void The_control_total_and_dated_events_must_reconcile_even_for_a_historical_cutoff()
    {
        Assert.Throws<InvalidOperationException>(() => MonetaryItemCarryingValue.Calculate(100, 1600000, Origin, 41,
            [new(Origin.AddDays(1), 40, 640000)], [], Origin));
    }

    [Theory]
    [InlineData(0)] [InlineData(-1)] [InlineData(101)]
    public void Settlement_cannot_exceed_or_invent_remaining_exposure(decimal amount)
    {
        Assert.Throws<InvalidOperationException>(() => MonetaryItemCarryingValue.SettlementBase(100, 1600000, amount));
    }
}
