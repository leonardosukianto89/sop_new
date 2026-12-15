using System.Security.Claims;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.MasterData;
using SOPAPPLICATION.Security;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;
using SOPMODEL.Entities.MasterData;

namespace SOPDB.MasterData;

public sealed partial class BankingService(
    ApplicationDbContext db,
    IPermissionChecker permissionChecker,
    IFieldAccessService fieldAccessService,
    MasterCodeService codeService,
    AuditService audit,
    IPartnerBankAccountProtector protector) : IBankingService
{
    public async Task<MasterMutationResult> CreateBankAsync(
        ClaimsPrincipal principal,
        CreateBankCommand command,
        CancellationToken cancellationToken = default)
    {
        if (!await HasAsync(
                principal,
                PermissionResources.Bank,
                PermissionActions.Create))
        {
            return Failure("Tidak memiliki akses membuat Bank.");
        }

        NormalizedBank normalized;
        try
        {
            normalized = Normalize(command);
        }
        catch (InvalidOperationException exception)
        {
            return Failure(exception.Message);
        }
        var validation = await ValidateBankAsync(
            normalized,
            null,
            cancellationToken);
        if (validation is not null)
        {
            return Failure(validation);
        }
        var similarName = await db.Banks.AsNoTracking().AnyAsync(
            x => !x.IsDeleted &&
                 x.Name.ToUpper() == normalized.Name.ToUpper(),
            cancellationToken);
        if (similarName && !command.ConfirmSimilarName)
        {
            return Failure(
                "Nama Bank serupa sudah ada. Centang konfirmasi untuk tetap membuat Bank dengan kode berbeda.");
        }

        var actorId = ActorId(principal);
        var now = DateTime.UtcNow;
        var bank = new Bank
        {
            Code = await codeService.NextCodeAsync(
                PermissionResources.Bank,
                "BNK",
                4),
            ReferenceCode = normalized.ReferenceCode,
            BankCode = normalized.BankCode,
            Name = normalized.Name,
            ShortName = normalized.ShortName,
            BankType = normalized.BankType,
            CountryCode = normalized.CountryCode,
            SwiftBic = normalized.SwiftBic,
            Website = normalized.Website,
            IsActive = true,
            InternalNote = normalized.InternalNote,
            CreatedAt = now,
            CreatedBy = actorId,
            UpdatedAt = now,
            UpdatedBy = actorId
        };
        db.Banks.Add(bank);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            return Failure(
                "Kombinasi negara dan kode Bank atau reference code sudah digunakan.");
        }

        await audit.WriteAsync(
            principal,
            "CREATE",
            PermissionResources.Bank,
            bank.Id.ToString(),
            $"membuat Bank {bank.Code} ({bank.BankCode}).",
            after: BankSnapshot(bank),
            cancellationToken: cancellationToken);
        return Success(bank.Id, bank.Code, bank.Version);
    }

    public async Task<MasterMutationResult> SoftDeleteBankAsync(
        ClaimsPrincipal principal,
        Guid bankId,
        long expectedVersion,
        CancellationToken cancellationToken = default)
    {
        if (!await HasAsync(
                principal,
                PermissionResources.Bank,
                PermissionActions.Delete))
        {
            return Failure("Tidak memiliki akses menghapus Bank.");
        }

        var bank = await db.Banks.SingleOrDefaultAsync(
            x => x.Id == bankId && !x.IsDeleted,
            cancellationToken);
        if (bank is null)
        {
            return Failure("Bank tidak ditemukan.");
        }
        if (bank.Version != expectedVersion)
        {
            return Failure(
                $"Bank sudah berubah. Version saat ini {bank.Version}.");
        }

        var before = BankSnapshot(bank);
        var now = DateTime.UtcNow;
        bank.IsActive = false;
        bank.IsDeleted = true;
        bank.DeletedAt = now;
        bank.DeletedBy = ActorId(principal);
        bank.UpdatedAt = now;
        bank.UpdatedBy = ActorId(principal);
        bank.Version++;
        await db.SaveChangesAsync(cancellationToken);
        await audit.WriteAsync(
            principal,
            "DELETE",
            PermissionResources.Bank,
            bank.Id.ToString(),
            $"mengarsipkan Bank {bank.Code}; rekening existing tetap mereferensikannya.",
            before,
            BankSnapshot(bank),
            cancellationToken: cancellationToken);
        return Success(bank.Id, bank.Code, bank.Version);
    }

    public async Task<MasterMutationResult> MergeBankAsync(
        ClaimsPrincipal principal,
        MergeBankCommand command,
        CancellationToken cancellationToken = default)
    {
        if (!await HasAsync(
                principal,
                PermissionResources.Bank,
                PermissionActions.Edit) ||
            !await HasAsync(
                principal,
                PermissionResources.Bank,
                PermissionActions.Delete))
        {
            return Failure(
                "Permission Edit dan Delete Bank diperlukan untuk merge.");
        }
        if (command.SourceBankId == command.TargetBankId)
        {
            return Failure("Source dan target Bank harus berbeda.");
        }

        var source = await db.Banks.SingleOrDefaultAsync(
            x => x.Id == command.SourceBankId && !x.IsDeleted,
            cancellationToken);
        var target = await db.Banks.SingleOrDefaultAsync(
            x => x.Id == command.TargetBankId &&
                 x.IsActive &&
                 !x.IsDeleted,
            cancellationToken);
        if (source is null || target is null)
        {
            return Failure("Source atau target Bank aktif tidak ditemukan.");
        }
        if (source.Version != command.ExpectedSourceVersion)
        {
            return Failure(
                $"Source Bank sudah berubah. Version saat ini {source.Version}.");
        }

        await using var transaction = db.Database.IsRelational()
            ? await db.Database.BeginTransactionAsync(cancellationToken)
            : null;
        var before = BankSnapshot(source);
        var accounts = await db.PartnerBankAccounts
            .Where(x => x.BankId == source.Id)
            .ToListAsync(cancellationToken);
        foreach (var account in accounts)
        {
            account.BankId = target.Id;
            account.UpdatedAt = DateTime.UtcNow;
            account.UpdatedBy = ActorId(principal) ?? account.UpdatedBy;
            account.Version++;
        }

        var now = DateTime.UtcNow;
        source.MergedIntoBankId = target.Id;
        source.IsActive = false;
        source.IsDeleted = true;
        source.DeletedAt = now;
        source.DeletedBy = ActorId(principal);
        source.UpdatedAt = now;
        source.UpdatedBy = ActorId(principal);
        source.Version++;
        await db.SaveChangesAsync(cancellationToken);
        await audit.WriteAsync(
            principal,
            "MERGE",
            PermissionResources.Bank,
            source.Id.ToString(),
            $"merge Bank {source.Code} ke {target.Code}; {accounts.Count} rekening dipindahkan.",
            before,
            new
            {
                Source = BankSnapshot(source),
                TargetBankId = target.Id,
                TargetCode = target.Code,
                MovedAccountCount = accounts.Count
            },
            cancellationToken: cancellationToken);
        if (transaction is not null)
        {
            await transaction.CommitAsync(cancellationToken);
        }
        return Success(source.Id, source.Code, source.Version);
    }

    public async Task<BankAccountMutationResult>
        CreatePartnerBankAccountAsync(
            ClaimsPrincipal principal,
            CreatePartnerBankAccountCommand command,
            CancellationToken cancellationToken = default)
    {
        if (!await HasAsync(
                principal,
                PermissionResources.PartnerBankAccount,
                PermissionActions.Create))
        {
            return AccountFailure(
                "Tidak memiliki akses membuat rekening Business Partner.");
        }
        var actorId = ActorId(principal);
        if (!actorId.HasValue)
        {
            return AccountFailure("Identitas actor tidak valid.");
        }

        NormalizedAccount normalized;
        try
        {
            normalized = Normalize(command);
        }
        catch (InvalidOperationException exception)
        {
            return AccountFailure(exception.Message);
        }
        var relationError = await ValidateAccountRelationsAsync(
            normalized.BusinessPartnerId,
            normalized.BankId,
            normalized.CurrencyId,
            cancellationToken);
        if (relationError is not null)
        {
            return AccountFailure(relationError);
        }
        if (!BankAccountPurposes.All.Contains(normalized.Purpose))
        {
            return AccountFailure("Purpose rekening tidak valid.");
        }

        ProtectedBankAccountNumber protectedNumber;
        try
        {
            protectedNumber = protector.Protect(normalized.AccountNumber);
        }
        catch (InvalidOperationException exception)
        {
            return AccountFailure(exception.Message);
        }
        var warnings = await DuplicateWarningsAsync(
            protectedNumber.Hash,
            null,
            cancellationToken);
        var now = DateTime.UtcNow;
        var account = new PartnerBankAccount
        {
            BusinessPartnerId = normalized.BusinessPartnerId,
            Code = await codeService.NextCodeAsync(
                PermissionResources.PartnerBankAccount,
                "PBA",
                5),
            ReferenceCode = normalized.ReferenceCode,
            BankId = normalized.BankId,
            BankBranchName = normalized.BankBranchName,
            AccountNumberEncrypted = protectedNumber.Ciphertext,
            EncryptionKeyReference =
                protectedNumber.EncryptionKeyReference,
            AccountNumberHash = protectedNumber.Hash,
            AccountNumberLast4 = protectedNumber.Last4,
            AccountHolderName = normalized.AccountHolderName,
            CurrencyId = normalized.CurrencyId,
            SwiftBic = normalized.SwiftBic,
            Purpose = normalized.Purpose,
            VerificationStatus =
                BankAccountVerificationStatuses.Unverified,
            IsActive = true,
            InternalNote = normalized.InternalNote,
            CreatedAt = now,
            CreatedBy = actorId.Value,
            UpdatedAt = now,
            UpdatedBy = actorId.Value
        };
        db.PartnerBankAccounts.Add(account);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            return AccountFailure(
                "Kode atau reference code rekening sudah digunakan.");
        }

        await audit.WriteAsync(
            principal,
            "CREATE",
            PermissionResources.PartnerBankAccount,
            account.Id.ToString(),
            $"membuat rekening {account.Code} dengan nomor {protector.Mask(account.AccountNumberLast4)}.",
            after: AccountSnapshot(account),
            isSensitive: true,
            cancellationToken: cancellationToken);
        return new BankAccountMutationResult(
            Success(account.Id, account.Code, account.Version),
            warnings);
    }

    public async Task<BankAccountMutationResult>
        ReplacePartnerBankAccountNumberAsync(
            ClaimsPrincipal principal,
            ReplacePartnerBankAccountNumberCommand command,
            CancellationToken cancellationToken = default)
    {
        if (!await HasAsync(
                principal,
                PermissionResources.PartnerBankAccount,
                PermissionActions.Edit))
        {
            return AccountFailure(
                "Tidak memiliki akses mengganti nomor rekening.");
        }
        var account = await ActiveAccountAsync(
            command.PartnerBankAccountId,
            cancellationToken);
        if (account is null)
        {
            return AccountFailure("Rekening tidak ditemukan.");
        }
        if (account.Version != command.ExpectedVersion)
        {
            return AccountFailure(
                $"Rekening sudah berubah. Version saat ini {account.Version}.");
        }

        ProtectedBankAccountNumber protectedNumber;
        try
        {
            protectedNumber = protector.Protect(command.AccountNumber);
        }
        catch (InvalidOperationException exception)
        {
            return AccountFailure(exception.Message);
        }
        var warnings = await DuplicateWarningsAsync(
            protectedNumber.Hash,
            account.Id,
            cancellationToken);
        var before = AccountSnapshot(account);
        account.AccountNumberEncrypted = protectedNumber.Ciphertext;
        account.EncryptionKeyReference =
            protectedNumber.EncryptionKeyReference;
        account.AccountNumberHash = protectedNumber.Hash;
        account.AccountNumberLast4 = protectedNumber.Last4;
        account.VerificationStatus =
            BankAccountVerificationStatuses.Unverified;
        account.VerifiedAt = null;
        account.VerifiedBy = null;
        Touch(account, principal);
        await db.SaveChangesAsync(cancellationToken);
        await audit.WriteAsync(
            principal,
            "ACCOUNT_NUMBER_REPLACE",
            PermissionResources.PartnerBankAccount,
            account.Id.ToString(),
            $"mengganti nomor rekening {account.Code} menjadi {protector.Mask(account.AccountNumberLast4)}; status verifikasi direset.",
            before,
            AccountSnapshot(account),
            isSensitive: true,
            cancellationToken: cancellationToken);
        return new BankAccountMutationResult(
            Success(account.Id, account.Code, account.Version),
            warnings);
    }

    public async Task<MasterMutationResult>
        SetPartnerBankAccountPrimaryAsync(
            ClaimsPrincipal principal,
            SetPartnerBankAccountPrimaryCommand command,
            CancellationToken cancellationToken = default)
    {
        if (!await HasAsync(
                principal,
                PermissionResources.PartnerBankAccount,
                PermissionActions.Edit))
        {
            return Failure(
                "Tidak memiliki akses mengatur rekening primary.");
        }
        if (!BankAccountDirections.All.Contains(command.Direction))
        {
            return Failure("Direction primary tidak valid.");
        }

        var account = await ActiveAccountAsync(
            command.PartnerBankAccountId,
            cancellationToken);
        if (account is null)
        {
            return Failure("Rekening aktif tidak ditemukan.");
        }
        if (account.Version != command.ExpectedVersion)
        {
            return Failure(
                $"Rekening sudah berubah. Version saat ini {account.Version}.");
        }
        if (!BankAccountPurposes.Supports(
                account.Purpose,
                command.Direction))
        {
            return Failure(
                $"Purpose {account.Purpose} tidak mendukung direction {command.Direction}.");
        }
        var actorId = ActorId(principal);
        if (!actorId.HasValue)
        {
            return Failure("Identitas actor tidak valid.");
        }

        var primary = await db.PartnerBankAccountPrimaries
            .SingleOrDefaultAsync(
                x => x.BusinessPartnerId == account.BusinessPartnerId &&
                     x.CurrencyId == account.CurrencyId &&
                     x.Direction == command.Direction,
                cancellationToken);
        var now = DateTime.UtcNow;
        if (primary is null)
        {
            primary = new PartnerBankAccountPrimary
            {
                BusinessPartnerId = account.BusinessPartnerId,
                CurrencyId = account.CurrencyId,
                Direction = command.Direction,
                PartnerBankAccountId = account.Id,
                CreatedAt = now,
                CreatedBy = actorId.Value,
                UpdatedAt = now,
                UpdatedBy = actorId.Value
            };
            db.PartnerBankAccountPrimaries.Add(primary);
        }
        else
        {
            primary.PartnerBankAccountId = account.Id;
            primary.UpdatedAt = now;
            primary.UpdatedBy = actorId.Value;
            primary.Version++;
        }
        Touch(account, principal);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            return Failure(
                "Primary mapping berubah atau kombinasi partner/currency/direction sudah digunakan.");
        }
        await audit.WriteAsync(
            principal,
            "SET_PRIMARY",
            PermissionResources.PartnerBankAccount,
            account.Id.ToString(),
            $"menetapkan {account.Code} sebagai primary {command.Direction}.",
            after: new
            {
                account.BusinessPartnerId,
                account.CurrencyId,
                command.Direction,
                account.Id,
                account.Code
            },
            isSensitive: true,
            cancellationToken: cancellationToken);
        return Success(account.Id, account.Code, account.Version);
    }

    public async Task<MasterMutationResult> VerifyPartnerBankAccountAsync(
        ClaimsPrincipal principal,
        VerifyPartnerBankAccountCommand command,
        CancellationToken cancellationToken = default)
    {
        if (!await HasAsync(
                principal,
                PermissionResources.PartnerBankAccount,
                PermissionActions.Approve))
        {
            return Failure(
                "Permission Approve rekening diperlukan untuk verifikasi.");
        }
        if (!BankAccountVerificationStatuses.All.Contains(
                command.VerificationStatus))
        {
            return Failure("Status verifikasi tidak valid.");
        }
        var account = await ActiveAccountAsync(
            command.PartnerBankAccountId,
            cancellationToken);
        if (account is null)
        {
            return Failure("Rekening aktif tidak ditemukan.");
        }
        if (account.Version != command.ExpectedVersion)
        {
            return Failure(
                $"Rekening sudah berubah. Version saat ini {account.Version}.");
        }

        var before = AccountSnapshot(account);
        account.VerificationStatus = command.VerificationStatus;
        account.VerifiedAt =
            command.VerificationStatus ==
            BankAccountVerificationStatuses.Verified
                ? DateTime.UtcNow
                : null;
        account.VerifiedBy =
            command.VerificationStatus ==
            BankAccountVerificationStatuses.Verified
                ? ActorId(principal)
                : null;
        Touch(account, principal);
        await db.SaveChangesAsync(cancellationToken);
        await audit.WriteAsync(
            principal,
            "VERIFY",
            PermissionResources.PartnerBankAccount,
            account.Id.ToString(),
            $"mengubah status verifikasi {account.Code} menjadi {account.VerificationStatus}.",
            before,
            AccountSnapshot(account),
            isSensitive: true,
            cancellationToken: cancellationToken);
        return Success(account.Id, account.Code, account.Version);
    }

    public async Task<MasterMutationResult>
        SoftDeletePartnerBankAccountAsync(
            ClaimsPrincipal principal,
            Guid partnerBankAccountId,
            long expectedVersion,
            CancellationToken cancellationToken = default)
    {
        if (!await HasAsync(
                principal,
                PermissionResources.PartnerBankAccount,
                PermissionActions.Delete))
        {
            return Failure(
                "Tidak memiliki akses menghapus rekening.");
        }
        var account = await ActiveAccountAsync(
            partnerBankAccountId,
            cancellationToken);
        if (account is null)
        {
            return Failure("Rekening aktif tidak ditemukan.");
        }
        if (account.Version != expectedVersion)
        {
            return Failure(
                $"Rekening sudah berubah. Version saat ini {account.Version}.");
        }

        var before = AccountSnapshot(account);
        var primaries = await db.PartnerBankAccountPrimaries
            .Where(x => x.PartnerBankAccountId == account.Id)
            .ToListAsync(cancellationToken);
        db.PartnerBankAccountPrimaries.RemoveRange(primaries);
        account.IsActive = false;
        account.IsDeleted = true;
        account.DeletedAt = DateTime.UtcNow;
        account.DeletedBy = ActorId(principal);
        Touch(account, principal);
        await db.SaveChangesAsync(cancellationToken);
        await audit.WriteAsync(
            principal,
            "DELETE",
            PermissionResources.PartnerBankAccount,
            account.Id.ToString(),
            $"mengarsipkan rekening {account.Code}; {primaries.Count} primary mapping dihapus.",
            before,
            AccountSnapshot(account),
            isSensitive: true,
            cancellationToken: cancellationToken);
        return Success(account.Id, account.Code, account.Version);
    }

    public async Task<UnmaskedBankAccountResult>
        UnmaskPartnerBankAccountAsync(
            ClaimsPrincipal principal,
            Guid partnerBankAccountId,
            CancellationToken cancellationToken = default)
    {
        if (!await HasAsync(
                principal,
                PermissionResources.PartnerBankAccount,
                PermissionActions.View))
        {
            return new(
                false,
                null,
                "Tidak memiliki akses melihat rekening.");
        }
        var fieldPolicy = await fieldAccessService.GetPolicyAsync(
            principal,
            PermissionResources.PartnerBankAccount,
            auditUnmasked: true,
            contextEntityId: partnerBankAccountId.ToString(),
            cancellationToken);
        if (!fieldPolicy.Rules.TryGetValue(
                "accountNumber",
                out var rule) ||
            !rule.FormVisible ||
            !rule.CanViewUnmasked)
        {
            return new(
                false,
                null,
                "Field Access View Unmasked diperlukan.");
        }

        var account = await db.PartnerBankAccounts.AsNoTracking()
            .SingleOrDefaultAsync(
                x => x.Id == partnerBankAccountId &&
                     !x.IsDeleted,
                cancellationToken);
        if (account is null)
        {
            return new(false, null, "Rekening tidak ditemukan.");
        }
        try
        {
            var value = protector.Unprotect(
                account.AccountNumberEncrypted,
                account.AccountNumberHash,
                account.EncryptionKeyReference);
            await audit.WriteAsync(
                principal,
                "UNMASK",
                PermissionResources.PartnerBankAccount,
                account.Id.ToString(),
                $"membuka nomor lengkap rekening {account.Code}.",
                isSensitive: true,
                cancellationToken: cancellationToken);
            return new(true, value, null);
        }
        catch (InvalidOperationException exception)
        {
            return new(false, null, exception.Message);
        }
    }

    private async Task<string?> ValidateBankAsync(
        NormalizedBank command,
        Guid? excludedId,
        CancellationToken cancellationToken)
    {
        if (command.BankCode.Length == 0 ||
            command.Name.Length == 0)
        {
            return "Kode Bank dan nama wajib diisi.";
        }
        if (!CountryCodePattern().IsMatch(command.CountryCode))
        {
            return "Country code wajib dua huruf ISO.";
        }
        if (!BankTypes.All.Contains(command.BankType))
        {
            return "Tipe Bank tidak valid.";
        }
        if (command.SwiftBic is not null &&
            !SwiftPattern().IsMatch(command.SwiftBic))
        {
            return "SWIFT/BIC wajib 8 atau 11 karakter alfanumerik.";
        }
        if (command.Website is not null &&
            (!Uri.TryCreate(
                 command.Website,
                 UriKind.Absolute,
                 out var website) ||
             website.Scheme is not ("http" or "https")))
        {
            return "Website Bank harus URL HTTP/HTTPS absolut.";
        }
        if (await db.Banks.AsNoTracking().AnyAsync(
                x => !x.IsDeleted &&
                     x.Id != excludedId &&
                     x.CountryCode == command.CountryCode &&
                     x.BankCode == command.BankCode,
                cancellationToken))
        {
            return "Kombinasi country dan kode Bank sudah digunakan.";
        }
        if (command.ReferenceCode is not null &&
            await db.Banks.AsNoTracking().AnyAsync(
                x => !x.IsDeleted &&
                     x.Id != excludedId &&
                     x.ReferenceCode == command.ReferenceCode,
                cancellationToken))
        {
            return "Reference code Bank sudah digunakan.";
        }
        return null;
    }

    private async Task<string?> ValidateAccountRelationsAsync(
        Guid partnerId,
        Guid bankId,
        Guid currencyId,
        CancellationToken cancellationToken)
    {
        if (!await db.BusinessPartners.AsNoTracking().AnyAsync(
                x => x.Id == partnerId && x.IsActive,
                cancellationToken))
        {
            return "Business Partner aktif tidak ditemukan.";
        }
        if (!await db.Banks.AsNoTracking().AnyAsync(
                x => x.Id == bankId &&
                     x.IsActive &&
                     !x.IsDeleted,
                cancellationToken))
        {
            return "Bank aktif tidak ditemukan.";
        }
        if (!await db.Currencies.AsNoTracking().AnyAsync(
                x => x.Id == currencyId &&
                     x.IsActive &&
                     !x.IsDeleted,
                cancellationToken))
        {
            return "Currency aktif tidak ditemukan.";
        }
        return null;
    }

    private async Task<IReadOnlyList<DuplicateBankAccountWarning>>
        DuplicateWarningsAsync(
            string accountNumberHash,
            Guid? excludedId,
            CancellationToken cancellationToken)
    {
        var rows = await (
            from account in db.PartnerBankAccounts.AsNoTracking()
            join partner in db.BusinessPartners.AsNoTracking()
                on account.BusinessPartnerId equals partner.Id
            where !account.IsDeleted &&
                  account.Id != excludedId &&
                  account.AccountNumberHash == accountNumberHash
            orderby partner.Code, account.Code
            select new DuplicateBankAccountWarning(
                account.Id,
                partner.Code,
                partner.Name,
                account.Code,
                "•••• •••• •••• " + account.AccountNumberLast4))
            .ToListAsync(cancellationToken);
        return rows;
    }

    private Task<PartnerBankAccount?> ActiveAccountAsync(
        Guid id,
        CancellationToken cancellationToken) =>
        db.PartnerBankAccounts.SingleOrDefaultAsync(
            x => x.Id == id &&
                 x.IsActive &&
                 !x.IsDeleted,
            cancellationToken);

    private Task<bool> HasAsync(
        ClaimsPrincipal principal,
        string resource,
        string action) =>
        permissionChecker.HasPermissionAsync(
            principal,
            resource,
            action);

    private static void Touch(
        PartnerBankAccount account,
        ClaimsPrincipal principal)
    {
        account.UpdatedAt = DateTime.UtcNow;
        account.UpdatedBy =
            ActorId(principal) ?? account.UpdatedBy;
        account.Version++;
    }

    private static Guid? ActorId(ClaimsPrincipal principal) =>
        Guid.TryParse(
            principal.FindFirstValue(ClaimTypes.NameIdentifier),
            out var actorId)
            ? actorId
            : null;

    private static NormalizedBank Normalize(CreateBankCommand command) =>
        new(
            Limit(command.ReferenceCode, 100),
            Required(command.BankCode, "Kode Bank", 30)
                .ToUpperInvariant(),
            Required(command.Name, "Nama Bank", 200),
            Limit(command.ShortName, 100),
            Required(command.BankType, "Tipe Bank", 30),
            Required(command.CountryCode, "Country code", 2)
                .ToUpperInvariant(),
            Limit(command.SwiftBic, 20)?.ToUpperInvariant(),
            Limit(command.Website, 255),
            Limit(command.InternalNote, 2000));

    private static NormalizedAccount Normalize(
        CreatePartnerBankAccountCommand command) =>
        new(
            command.BusinessPartnerId,
            Limit(command.ReferenceCode, 100),
            command.BankId,
            Limit(command.BankBranchName, 150),
            command.AccountNumber,
            Required(
                command.AccountHolderName,
                "Nama pemilik rekening",
                200),
            command.CurrencyId,
            Limit(command.SwiftBic, 20)?.ToUpperInvariant(),
            Required(command.Purpose, "Purpose", 20),
            Limit(command.InternalNote, 2000));

    private static string Required(
        string? value,
        string label,
        int maximumLength)
    {
        var normalized = value?.Trim() ?? string.Empty;
        if (normalized.Length == 0)
        {
            throw new InvalidOperationException($"{label} wajib diisi.");
        }
        return normalized.Length > maximumLength
            ? throw new InvalidOperationException(
                $"{label} maksimum {maximumLength} karakter.")
            : normalized;
    }

    private static string? Limit(string? value, int maximumLength)
    {
        var normalized = value?.Trim();
        if (string.IsNullOrWhiteSpace(normalized))
        {
            return null;
        }
        return normalized.Length > maximumLength
            ? throw new InvalidOperationException(
                $"Nilai maksimum {maximumLength} karakter.")
            : normalized;
    }

    private static object BankSnapshot(Bank bank) => new
    {
        bank.Id,
        bank.Code,
        bank.ReferenceCode,
        bank.BankCode,
        bank.Name,
        bank.ShortName,
        bank.BankType,
        bank.CountryCode,
        bank.SwiftBic,
        bank.Website,
        bank.LogoAttachmentId,
        bank.MergedIntoBankId,
        bank.IsActive,
        bank.InternalNote,
        bank.IsDeleted,
        bank.Version
    };

    private static object AccountSnapshot(
        PartnerBankAccount account) => new
    {
        account.Id,
        account.Code,
        account.BusinessPartnerId,
        account.ReferenceCode,
        account.BankId,
        account.BankBranchName,
        MaskedAccountNumber =
            "•••• •••• •••• " + account.AccountNumberLast4,
        account.EncryptionKeyReference,
        account.AccountHolderName,
        account.CurrencyId,
        account.SwiftBic,
        account.Purpose,
        account.VerificationStatus,
        account.VerifiedAt,
        account.VerifiedBy,
        account.IsActive,
        account.InternalNote,
        account.IsDeleted,
        account.Version
    };

    private static MasterMutationResult Success(
        Guid id,
        string code,
        long version) =>
        new(true, id, code, version, null);

    private static MasterMutationResult Failure(string error) =>
        new(false, null, null, null, error);

    private static BankAccountMutationResult AccountFailure(
        string error) =>
        new(Failure(error), []);

    private sealed record NormalizedBank(
        string? ReferenceCode,
        string BankCode,
        string Name,
        string? ShortName,
        string BankType,
        string CountryCode,
        string? SwiftBic,
        string? Website,
        string? InternalNote);

    private sealed record NormalizedAccount(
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

    [GeneratedRegex("^[A-Z]{2}$")]
    private static partial Regex CountryCodePattern();

    [GeneratedRegex("^[A-Z0-9]{8}([A-Z0-9]{3})?$")]
    private static partial Regex SwiftPattern();
}
