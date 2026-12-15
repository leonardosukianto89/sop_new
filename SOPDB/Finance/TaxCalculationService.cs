using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Finance;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPMODEL.Entities.MasterData;

namespace SOPDB.Finance;

public sealed class TaxCalculationService(ApplicationDbContext db, IPermissionChecker permissions) : ITaxCalculationService
{
    public async Task<TaxCalculationSnapshot> CalculateAsync(TaxCalculationRequest request, ClaimsPrincipal user, CancellationToken token = default)
    {
        if (!await permissions.HasPermissionAsync(user, PermissionResources.TaxCode, PermissionActions.View)) throw new UnauthorizedAccessException();
        if (await db.FieldDefinitions.AnyAsync(x => x.Resource == PermissionResources.TaxCode && x.IsActive, token))
        {
            var policy = await new FieldAccessService(db).GetPolicyAsync(user, PermissionResources.TaxCode, cancellationToken: token);
            foreach (var key in new[] { "code", "taxType", "calculationMethod", "roundingLevel", "calculationSequence", "isWithholding", "ratePercentage", "fixedAmount",
                "taxableBaseNumerator", "taxableBaseDenominator", "compoundOnPrevious", "validFrom", "validTo", "inputTaxAccountId", "outputTaxAccountId", "payableAccountId", "receivableAccountId" })
                if (!policy.Rules.TryGetValue(key, out var rule) || !rule.FormVisible || rule.IsSensitive && !rule.CanViewUnmasked)
                    throw new UnauthorizedAccessException("Tax calculation requires access to the versioned rate and its account mappings.");
        }
        if (request.Direction is not "Sales" and not "Purchase") throw new InvalidOperationException("Tax direction must be Sales or Purchase.");
        if (request.TaxCodeIds.Count > 20 || request.TaxCodeIds.Distinct().Count() != request.TaxCodeIds.Count) throw new InvalidOperationException("Select at most 20 distinct tax codes.");
        var currency = await db.Currencies.AsNoTracking().SingleOrDefaultAsync(x => x.Id == request.CurrencyId && !x.IsDeleted && x.IsActive, token)
            ?? throw new InvalidOperationException("Currency is not active.");
        var codes = await db.TaxCodes.AsNoTracking().Where(x => request.TaxCodeIds.Contains(x.Id) && x.IsActive && !x.IsDeleted &&
            (x.AppliesTo == "Both" || x.AppliesTo == request.Direction)).OrderBy(x => x.CalculationSequence).ThenBy(x => x.Code).ToListAsync(token);
        if (codes.Count != request.TaxCodeIds.Count) throw new InvalidOperationException("A selected tax code is inactive or not applicable.");
        var rates = await db.TaxRateVersions.AsNoTracking().Where(x => request.TaxCodeIds.Contains(x.TaxCodeId) &&
            (x.Status == TaxRateStatuses.Published || x.Status == TaxRateStatuses.Superseded) && x.ValidFrom <= request.TaxDate && x.ValidTo >= request.TaxDate)
            .OrderByDescending(x => x.ValidFrom).ThenByDescending(x => x.VersionNo).ToListAsync(token);
        var rules = new List<TaxRuleSnapshot>();
        foreach (var code in codes)
        {
            var rate = rates.FirstOrDefault(x => x.TaxCodeId == code.Id) ?? throw new InvalidOperationException("No approved rate covers the tax date for " + code.Code);
            rules.Add(new(code.Id, rate.Id, code.Code, code.TaxType, code.RoundingLevel,
                code.CalculationMethod == TaxCalculationMethods.Percentage ? rate.RatePercentage ?? 0 : 0,
                code.CalculationMethod == TaxCalculationMethods.FixedAmount ? rate.FixedAmount ?? 0 : 0,
                rate.TaxableBaseNumerator, rate.TaxableBaseDenominator, code.IsWithholding, rate.CompoundOnPrevious,
                code.InputTaxAccountId, code.OutputTaxAccountId, code.PayableAccountId, code.ReceivableAccountId));
        }
        return TaxMath.Calculate(request.TaxDate, currency.CurrencyCode, currency.MinorUnitDigits,
            currency.RoundingIncrement, request.Lines, rules, request.PricesIncludeTax);
    }
}

public static class TaxMath
{
    public static TaxCalculationSnapshot Calculate(DateOnly date, string currency, int digits, decimal increment,
        IReadOnlyList<TaxLineInput> inputs, IReadOnlyList<TaxRuleSnapshot> rules, bool inclusive)
    {
        try { return CalculateCore(date, currency, digits, increment, inputs, rules, inclusive); }
        catch (OverflowException exception) { throw new InvalidOperationException("Tax amount exceeds supported decimal precision.", exception); }
    }
    private static TaxCalculationSnapshot CalculateCore(DateOnly date, string currency, int digits, decimal increment,
        IReadOnlyList<TaxLineInput> inputs, IReadOnlyList<TaxRuleSnapshot> rules, bool inclusive)
    {
        if (digits is < 0 or > 6 || increment <= 0 || rules.Count > 20 || inputs.Count is < 1 or > 1000 ||
            inputs.Any(x => x.Amount < 0 || x.LineId == Guid.Empty) || inputs.Select(x => x.LineId).Distinct().Count() != inputs.Count)
            throw new InvalidOperationException("Invalid tax lines or currency precision.");
        if (decimal.Round(increment, digits) != increment) throw new InvalidOperationException("Currency rounding increment exceeds its minor-unit precision.");
        foreach (var rule in rules)
            if (rule.BaseNumerator < 0 || rule.BaseNumerator > 1000000 || rule.BaseDenominator <= 0 || rule.BaseDenominator > 1000000 ||
                rule.RatePercentage < 0 || rule.RatePercentage > 100 || rule.FixedAmount < 0 || rule.RoundingLevel is not "Line" and not "Document" ||
                rule.TaxableBaseRoundingIncrement is { } basisIncrement && (basisIncrement <= 0 || decimal.Round(basisIncrement, digits) != basisIncrement) ||
                rule.TaxAmountRoundingIncrement is { } taxIncrement && (taxIncrement <= 0 || decimal.Round(taxIncrement, digits) != taxIncrement))
                throw new InvalidOperationException("Invalid versioned tax rule.");
        decimal Round(decimal amount) => decimal.Round(decimal.Round(amount / increment, 0, MidpointRounding.AwayFromZero) * increment, digits, MidpointRounding.AwayFromZero);
        decimal RoundUnit(decimal amount, decimal unit) => decimal.Round(decimal.Round(amount / unit, 0, MidpointRounding.AwayFromZero) * unit, digits, MidpointRounding.AwayFromZero);
        List<TaxComponentSnapshot> Raw(Guid lineId, decimal net)
        {
            var components = new List<TaxComponentSnapshot>();
            var previous = 0m;
            foreach (var rule in rules)
            {
                var basis = (net + (rule.CompoundOnPrevious ? previous : 0)) * rule.BaseNumerator / rule.BaseDenominator;
                if (rule.TaxableBaseRoundingIncrement.HasValue) basis = RoundUnit(basis, rule.TaxableBaseRoundingIncrement.Value);
                var tax = basis * rule.RatePercentage / 100m + rule.FixedAmount;
                components.Add(new(lineId, rule, basis, tax, RoundUnit(tax, rule.TaxAmountRoundingIncrement ?? increment)));
                if (!rule.Withholding) previous += tax;
            }
            return components;
        }
        var all = new List<TaxComponentSnapshot>();
        var nets = new Dictionary<Guid, decimal>();
        foreach (var input in inputs)
        {
            var net = input.Amount;
            if (inclusive)
            {
                var constant = Raw(input.LineId, 0).Where(x => !x.Rule.Withholding).Sum(x => x.RawAmount);
                var atOne = Raw(input.LineId, 1).Where(x => !x.Rule.Withholding).Sum(x => x.RawAmount);
                net = (input.Amount - constant) / (1 + atOne - constant);
                if (net < 0) throw new InvalidOperationException("Inclusive amount is less than the fixed tax.");
            }
            nets[input.LineId] = Round(net);
            all.AddRange(Raw(input.LineId, net));
        }
        foreach (var group in all.Where(x => x.Rule.RoundingLevel == "Document").GroupBy(x => x.Rule.RateVersionId).ToArray())
        {
            var unit = group.First().Rule.TaxAmountRoundingIncrement ?? increment;
            // Allocate minor units by largest remainder. Putting the entire document
            // difference on the last line can make its tax negative on large documents.
            var parts = group.Select(component => new { Component = component, Index = all.IndexOf(component),
                Floor = decimal.Round(decimal.Floor(component.RawAmount / unit) * unit, digits) }).ToArray();
            var units = decimal.ToInt32((RoundUnit(group.Sum(x => x.RawAmount), unit) - parts.Sum(x => x.Floor)) / unit);
            foreach (var part in parts) all[part.Index] = part.Component with { Amount = part.Floor };
            foreach (var part in parts.OrderByDescending(x => x.Component.RawAmount - x.Floor).ThenBy(x => x.Index).Take(units))
            {
                all[part.Index] = all[part.Index] with { Amount = part.Floor + unit };
            }
        }
        var lines = inputs.Select(input =>
        {
            var tax = all.Where(x => x.LineId == input.LineId && !x.Rule.Withholding).Sum(x => x.Amount);
            var withholding = all.Where(x => x.LineId == input.LineId && x.Rule.Withholding).Sum(x => x.Amount);
            var net = inclusive ? Round(input.Amount) - tax : nets[input.LineId];
            if (net < 0) throw new InvalidOperationException("Rounded taxes exceed a line amount. Use document rounding or combine small-value lines.");
            return new CalculatedTaxLine(input.LineId, net, tax, withholding, net + tax);
        }).ToArray();
        return new(date, currency, digits, increment, inclusive, lines, all);
    }
}
