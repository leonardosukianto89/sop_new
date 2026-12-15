using System.Security.Claims;

namespace SOPAPPLICATION.MasterData;

public sealed record CreateCurrencyCommand(
    string? ReferenceCode,
    string CurrencyCode,
    string? IsoCode,
    string? IsoNumericCode,
    string Name,
    string Symbol,
    int MinorUnitDigits,
    decimal RoundingIncrement,
    string SymbolPosition,
    bool IsIsoCurrency,
    bool IsSalesEnabled,
    bool IsPurchaseEnabled,
    string? InternalNote);

public sealed record UpdateCurrencyCommand(
    Guid CurrencyId,
    long ExpectedVersion,
    string? ReferenceCode,
    string CurrencyCode,
    string? IsoCode,
    string? IsoNumericCode,
    string Name,
    string Symbol,
    int MinorUnitDigits,
    decimal RoundingIncrement,
    string SymbolPosition,
    bool IsIsoCurrency,
    bool IsSalesEnabled,
    bool IsPurchaseEnabled,
    bool IsActive,
    string? InternalNote);

public sealed record CreateExchangeRateCommand(
    Guid CurrencyId,
    DateOnly RateDate,
    decimal Rate,
    string? InternalNote);

public sealed record CorrectExchangeRateCommand(
    Guid SupersedesRateId,
    long ExpectedVersion,
    decimal Rate,
    string? InternalNote);

public sealed record MasterMutationResult(
    bool Succeeded,
    Guid? EntityId,
    string? Code,
    long? Version,
    string? Error);

public sealed record ExchangeRateResolution(
    bool Succeeded,
    decimal Rate,
    Guid? SourceExchangeRateId,
    Guid? TargetExchangeRateId,
    DateOnly? SourceRateDate,
    DateOnly? TargetRateDate,
    IReadOnlyList<string> Warnings,
    string? Error);

public interface ICurrencyService
{
    Task<MasterMutationResult> CreateAsync(
        ClaimsPrincipal principal,
        CreateCurrencyCommand command,
        CancellationToken cancellationToken = default);

    Task<MasterMutationResult> UpdateAsync(
        ClaimsPrincipal principal,
        UpdateCurrencyCommand command,
        CancellationToken cancellationToken = default);

    Task<MasterMutationResult> SoftDeleteAsync(
        ClaimsPrincipal principal,
        Guid currencyId,
        long expectedVersion,
        CancellationToken cancellationToken = default);
}

public interface IExchangeRateService
{
    Task<MasterMutationResult> CreateAsync(
        ClaimsPrincipal principal,
        CreateExchangeRateCommand command,
        CancellationToken cancellationToken = default);

    Task<MasterMutationResult> CorrectAsync(
        ClaimsPrincipal principal,
        CorrectExchangeRateCommand command,
        CancellationToken cancellationToken = default);

    Task<ExchangeRateResolution> ResolveAsync(
        Guid sourceCurrencyId,
        Guid targetCurrencyId,
        DateOnly documentDate,
        CancellationToken cancellationToken = default);
}
