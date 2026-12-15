using System.Security.Claims;

namespace SOPAPPLICATION.MasterData;

public sealed record CreateTaxCodeCommand(
    string? ReferenceCode,
    string? GovernmentCode,
    string Name,
    string TaxType,
    string AppliesTo,
    string CalculationMethod,
    string RoundingLevel,
    int CalculationSequence,
    bool IsWithholding,
    bool IsRecoverable,
    Guid? InputTaxAccountId,
    Guid? OutputTaxAccountId,
    Guid? PayableAccountId,
    Guid? ReceivableAccountId,
    string? InternalNote,
    decimal? InitialRatePercentage,
    decimal? InitialFixedAmount,
    DateOnly InitialValidFrom,
    DateOnly InitialValidTo,
    decimal TaxableBaseNumerator = 1m,
    decimal TaxableBaseDenominator = 1m,
    bool CompoundOnPrevious = false);

public sealed record CreateTaxRateVersionCommand(
    Guid TaxCodeId,
    long ExpectedTaxCodeVersion,
    decimal? RatePercentage,
    decimal? FixedAmount,
    DateOnly ValidFrom,
    DateOnly ValidTo,
    decimal TaxableBaseNumerator = 1m,
    decimal TaxableBaseDenominator = 1m,
    bool CompoundOnPrevious = false);

public interface ITaxCodeService
{
    Task<MasterMutationResult> CreateAsync(
        ClaimsPrincipal principal,
        CreateTaxCodeCommand command,
        CancellationToken cancellationToken = default);

    Task<MasterMutationResult> CreateRateVersionAsync(
        ClaimsPrincipal principal,
        CreateTaxRateVersionCommand command,
        CancellationToken cancellationToken = default);

    Task<MasterMutationResult> SubmitRateAsync(
        ClaimsPrincipal principal,
        Guid rateVersionId,
        long expectedVersion,
        CancellationToken cancellationToken = default);

    Task<MasterMutationResult> ApproveRateAsync(
        ClaimsPrincipal principal,
        Guid rateVersionId,
        long expectedVersion,
        CancellationToken cancellationToken = default);

    Task<MasterMutationResult> RejectRateAsync(
        ClaimsPrincipal principal,
        Guid rateVersionId,
        long expectedVersion,
        string reason,
        CancellationToken cancellationToken = default);

    Task<MasterMutationResult> SoftDeleteAsync(
        ClaimsPrincipal principal,
        Guid taxCodeId,
        long expectedVersion,
        CancellationToken cancellationToken = default);
}
