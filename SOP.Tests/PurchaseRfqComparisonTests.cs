using SOPAPPLICATION.Purchasing;
using SOPDB.Purchasing;

namespace SOP.Tests;

public sealed class PurchaseRfqComparisonTests
{
    private static readonly DateOnly Today=new(2026,11,3);
    [Fact]
    public void Cash_rounding_snapshot_preserves_quoted_net_and_freight_before_base_conversion()
    {
        var d=Demand(quantity:1);
        var bid=Bid(d, currency:"CHF", rate:18000, quantity:1, price:1.03m) with {CurrencyRoundingIncrement=.05m,FreightAmount=.03m};
        var comparison=PurchaseRfqComparison.Compare([d],[bid],Today,"IDR",0).Bids.Single();
        Assert.Equal(1.05m,comparison.NetAmount);Assert.Equal(.05m,comparison.FreightAmount);Assert.Equal(1.10m,comparison.TotalAmount);Assert.Equal(19800,comparison.TotalBaseAmount);
        Assert.Throws<InvalidOperationException>(()=>PurchaseRfqComparison.Compare([d],[bid with {CurrencyRoundingIncrement=.005m}],Today,"IDR",0));
    }
    private static RfqDemandSnapshot Demand(decimal quantity=10,decimal factor=1)=>new(Guid.NewGuid(),Guid.NewGuid(),quantity,"PCS",factor,Today.AddDays(7));
    private static BidComparisonInput Bid(RfqDemandSnapshot demand,string currency="IDR",decimal rate=1,decimal quantity=10,decimal factor=1,decimal price=15000)=>
        new(Guid.NewGuid(),Guid.NewGuid(),currency,2,rate,Today,Today.AddDays(30),"Submitted","Net 30",3,0,
            [new(demand.LineId,quantity,factor==1?"PCS":"BOX",factor,price,0,0,3)]);

    [Fact]
    public void Comparison_normalizes_box_and_piece_prices_currency_tax_freight_and_payment_terms()
    {
        var demand=Demand();var rupiah=Bid(demand) with {FreightAmount=5000,Lines=[new(demand.LineId,10,"PCS",1,15000,0,16500,3)]};
        var dollar=Bid(demand,"USD",16000,1,10,10) with {PaymentTerms="Cash on delivery",FreightAmount=.1m,Lines=[new(demand.LineId,1,"BOX",10,10,0,1.1m,5)]};
        var result=PurchaseRfqComparison.Compare([demand],[rupiah,dollar],Today,"IDR",0);
        Assert.Equal(rupiah.BidId,result.LowestComparableBidId);
        var a=result.Bids.Single(x=>x.BidId==rupiah.BidId);var b=result.Bids.Single(x=>x.BidId==dollar.BidId);
        Assert.Equal(171500,a.TotalBaseAmount);Assert.Equal(179200,b.TotalBaseAmount);
        Assert.Equal(15000,a.Lines[0].BaseUnitPrice);Assert.Equal(16000,b.Lines[0].BaseUnitPrice);
        Assert.Equal(10,b.Lines[0].OfferedBaseQuantity);Assert.True(a.Comparable&&b.Comparable);
        Assert.Equal("Cash on delivery",b.PaymentTerms);Assert.Equal(16000,b.ExchangeRateToBase);Assert.Equal(5,b.Lines[0].LeadTimeDays);
        Assert.True(a.MeetsRequiredDates&&b.MeetsRequiredDates);
    }

    [Fact]
    public void Incomplete_overquoted_unsubmitted_and_expired_responses_remain_visible_and_cannot_win()
    {
        var a=Demand();var b=Demand();var valid=Bid(a) with {Lines=[new(a.LineId,10,"PCS",1,100,0,0,3),new(b.LineId,10,"PCS",1,100,0,0,3)]};
        var missing=Bid(a,price:1);var excessive=valid with {BidId=Guid.NewGuid(),Lines=[valid.Lines[0] with {Quantity=11},valid.Lines[1]]};
        var expired=valid with {BidId=Guid.NewGuid(),QuotationDate=Today.AddDays(-10),ValidUntil=Today.AddDays(-1)};
        var draft=valid with {BidId=Guid.NewGuid(),Status="Draft"};var future=valid with {BidId=Guid.NewGuid(),QuotationDate=Today.AddDays(1)};
        var result=PurchaseRfqComparison.Compare([a,b],[missing,excessive,expired,draft,future,valid],Today,"IDR",0);
        Assert.Equal(6,result.Bids.Count);Assert.Single(result.Bids.Where(x=>x.Comparable));Assert.Equal(valid.BidId,result.LowestComparableBidId);
        Assert.All(result.Bids.Where(x=>!x.Comparable),x=>Assert.NotEmpty(x.Issues));
        Assert.Null(PurchaseRfqComparison.Compare([a,b],[missing],Today,"IDR",0).LowestComparableBidId);
    }

    [Fact]
    public void Fx_conversion_uses_full_quote_total_once_and_keeps_line_rounding_separate()
    {
        var a=Demand(1);var b=Demand(1);var bid=Bid(a,"USD",1.4m,1,1,.01m) with {Lines=[new(a.LineId,1,"PCS",1,.01m,0,0,1),new(b.LineId,1,"PCS",1,.01m,0,0,1)]};
        var row=Assert.Single(PurchaseRfqComparison.Compare([a,b],[bid],Today,"IDR",2).Bids);
        Assert.Equal(.03m,row.TotalBaseAmount);Assert.Equal(.02m,row.Lines.Sum(x=>x.TotalBaseAmount));
        Assert.Equal(.02m,row.TotalAmount);
    }

    [Fact]
    public void Discounts_and_late_delivery_are_compared_without_hiding_the_commercial_tradeoff()
    {
        var demand=Demand();var normal=Bid(demand,price:100);var late=Bid(demand,price:90) with {LeadTimeDays=9,Lines=[new(demand.LineId,10,"PCS",1,100,100,50,9)]};
        var snapshot=PurchaseRfqComparison.Compare([demand],[normal,late],Today,"IDR",0);var row=snapshot.Bids.Single(x=>x.BidId==late.BidId);
        Assert.Equal(900,row.NetAmount);Assert.Equal(50,row.TaxAmount);Assert.Equal(950,row.TotalBaseAmount);
        Assert.True(row.Comparable);Assert.False(row.MeetsRequiredDates);Assert.Equal(late.BidId,snapshot.LowestComparableBidId);
    }

    [Fact]
    public void Invalid_rates_duplicates_foreign_lines_discounts_and_overflow_are_rejected()
    {
        var d=Demand();var bid=Bid(d);
        Assert.Throws<InvalidOperationException>(()=>PurchaseRfqComparison.Compare([d,d],[bid],Today,"IDR",0));
        Assert.Throws<InvalidOperationException>(()=>PurchaseRfqComparison.Compare([d],[bid,bid],Today,"IDR",0));
        Assert.Throws<InvalidOperationException>(()=>PurchaseRfqComparison.Compare([d],[bid with {ExchangeRateToBase=0}],Today,"IDR",0));
        Assert.Throws<InvalidOperationException>(()=>PurchaseRfqComparison.Compare([d],[bid with {Lines=[bid.Lines[0],bid.Lines[0]]}],Today,"IDR",0));
        Assert.Throws<InvalidOperationException>(()=>PurchaseRfqComparison.Compare([d],[bid with {Lines=[bid.Lines[0] with {RfqLineId=Guid.NewGuid()}]}],Today,"IDR",0));
        Assert.Throws<InvalidOperationException>(()=>PurchaseRfqComparison.Compare([d],[bid with {Lines=[bid.Lines[0] with {DiscountAmount=150001}]}],Today,"IDR",0));
        Assert.Throws<InvalidOperationException>(()=>PurchaseRfqComparison.Compare([d],[bid with {ExchangeRateToBase=decimal.MaxValue}],Today,"IDR",0));
    }

    [Fact]
    public void Comparison_uses_snapshot_validity_at_boundary_and_does_not_mutate_inputs()
    {
        var d=Demand();var bid=Bid(d) with {ValidUntil=Today};
        var result=PurchaseRfqComparison.Compare([d],[bid],Today,"IDR",2);Assert.True(result.Bids[0].Comparable);
        Assert.False(PurchaseRfqComparison.Compare([d],[bid],Today.AddDays(1),"IDR",2).Bids[0].Comparable);
        Assert.Equal(Today,bid.ValidUntil);Assert.Equal(15000,bid.Lines[0].UnitPrice);Assert.Equal(10,d.Quantity);
    }
}
