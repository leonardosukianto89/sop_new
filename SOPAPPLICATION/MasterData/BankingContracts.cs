using System.Security.Claims;

namespace SOPAPPLICATION.MasterData;

public sealed record CreateBankCommand(
    string? ReferenceCode,
    string BankCode,
    string Name,
    string? ShortName,
    string BankType,
    string CountryCode,
    string? SwiftBic,
    string? Website,
    string? InternalNote,
    bool ConfirmSimilarName);

public sealed record MergeBankCommand(
    Guid SourceBankId,
    Guid TargetBankId,
    long ExpectedSourceVersion);

public sealed record CreatePartnerBankAccountCommand(
    Guid BusinessPartnerId,
    string? ReferenceCode,
    Guid BankId,
    string? BankBranchName,
    string AccountNumber,
    string AccountHolderName,
    Guid CurrencyId,
    string? SwiftBic,
    string Purpose,
    string? InternalNote);

public sealed record ReplacePartnerBankAccountNumberCommand(
    Guid PartnerBankAccountId,
    long ExpectedVersion,
    string AccountNumber);

public sealed record SetPartnerBankAccountPrimaryCommand(
    Guid PartnerBankAccountId,
    long ExpectedVersion,
    string Direction);

public sealed record VerifyPartnerBankAccountCommand(
    Guid PartnerBankAccountId,
    long ExpectedVersion,
    string VerificationStatus);

public sealed record DuplicateBankAccountWarning(
    Guid PartnerBankAccountId,
    string PartnerCode,
    string PartnerName,
    string AccountCode,
    string MaskedAccountNumber);

public sealed record BankAccountMutationResult(
    MasterMutationResult Mutation,
    IReadOnlyList<DuplicateBankAccountWarning> DuplicateWarnings);

public sealed record UnmaskedBankAccountResult(
    bool Succeeded,
    string? AccountNumber,
    string? Error);

public interface IBankingService
{
    Task<MasterMutationResult> CreateBankAsync(
        ClaimsPrincipal principal,
        CreateBankCommand command,
        CancellationToken cancellationToken = default);

    Task<MasterMutationResult> SoftDeleteBankAsync(
        ClaimsPrincipal principal,
        Guid bankId,
        long expectedVersion,
        CancellationToken cancellationToken = default);

    Task<MasterMutationResult> MergeBankAsync(
        ClaimsPrincipal principal,
        MergeBankCommand command,
        CancellationToken cancellationToken = default);

    Task<BankAccountMutationResult> CreatePartnerBankAccountAsync(
        ClaimsPrincipal principal,
        CreatePartnerBankAccountCommand command,
        CancellationToken cancellationToken = default);

    Task<BankAccountMutationResult> ReplacePartnerBankAccountNumberAsync(
        ClaimsPrincipal principal,
        ReplacePartnerBankAccountNumberCommand command,
        CancellationToken cancellationToken = default);

    Task<MasterMutationResult> SetPartnerBankAccountPrimaryAsync(
        ClaimsPrincipal principal,
        SetPartnerBankAccountPrimaryCommand command,
        CancellationToken cancellationToken = default);

    Task<MasterMutationResult> VerifyPartnerBankAccountAsync(
        ClaimsPrincipal principal,
        VerifyPartnerBankAccountCommand command,
        CancellationToken cancellationToken = default);

    Task<MasterMutationResult> SoftDeletePartnerBankAccountAsync(
        ClaimsPrincipal principal,
        Guid partnerBankAccountId,
        long expectedVersion,
        CancellationToken cancellationToken = default);

    Task<UnmaskedBankAccountResult> UnmaskPartnerBankAccountAsync(
        ClaimsPrincipal principal,
        Guid partnerBankAccountId,
        CancellationToken cancellationToken = default);
}
