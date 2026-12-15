using System.Security.Claims;

namespace SOPAPPLICATION.Finance;

public sealed record TaxLineInput(Guid LineId, decimal Amount);
public sealed record TaxCalculationRequest(Guid CurrencyId, DateOnly TaxDate, string Direction, IReadOnlyList<Guid> TaxCodeIds,
    IReadOnlyList<TaxLineInput> Lines, bool PricesIncludeTax = false);
public sealed record TaxRuleSnapshot(Guid TaxCodeId, Guid RateVersionId, string Code, string TaxType, string RoundingLevel,
    decimal RatePercentage, decimal FixedAmount, decimal BaseNumerator, decimal BaseDenominator, bool Withholding,
    bool CompoundOnPrevious, Guid? InputAccountId, Guid? OutputAccountId, Guid? PayableAccountId, Guid? ReceivableAccountId,
    decimal? TaxableBaseRoundingIncrement = null, decimal? TaxAmountRoundingIncrement = null, string? RoundingReference = null);
public sealed record TaxComponentSnapshot(Guid LineId, TaxRuleSnapshot Rule, decimal TaxableBase, decimal RawAmount, decimal Amount);
public sealed record CalculatedTaxLine(Guid LineId, decimal NetAmount, decimal AdditiveTax, decimal Withholding, decimal Total);
public sealed record TaxCalculationSnapshot(DateOnly TaxDate, string CurrencyCode, int CurrencyDigits, decimal RoundingIncrement,
    bool PricesIncludeTax, IReadOnlyList<CalculatedTaxLine> Lines, IReadOnlyList<TaxComponentSnapshot> Components)
{
    public decimal NetAmount => Lines.Sum(x => x.NetAmount);
    public decimal TaxAmount => Lines.Sum(x => x.AdditiveTax);
    public decimal WithholdingAmount => Lines.Sum(x => x.Withholding);
    public decimal TotalAmount => Lines.Sum(x => x.Total);
    public decimal NetSettlement => TotalAmount - WithholdingAmount;
}
public interface ITaxCalculationService
{
    Task<TaxCalculationSnapshot> CalculateAsync(TaxCalculationRequest request, ClaimsPrincipal user, CancellationToken token = default);
}
