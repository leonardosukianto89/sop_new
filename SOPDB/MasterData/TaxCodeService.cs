using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.MasterData;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;
using SOPMODEL.Entities.MasterData;

namespace SOPDB.MasterData;

public sealed class TaxCodeService(
    ApplicationDbContext db,
    IPermissionChecker permissions,
    MasterCodeService codes,
    AuditService audit) : ITaxCodeService
{
    internal static void ValidateTaxableBase(decimal numerator, decimal denominator)
    {
        if (numerator < 0 || numerator > 1000000 || denominator <= 0 || denominator > 1000000)
            throw new InvalidOperationException("DPP numerator must be nonnegative and denominator positive, at most 1,000,000.");
    }
    public async Task<MasterMutationResult> CreateAsync(
        ClaimsPrincipal principal,
        CreateTaxCodeCommand command,
        CancellationToken cancellationToken = default)
    {
        if (!await CanAsync(principal, PermissionActions.Create))
            return Failure("Tidak memiliki akses membuat Tax Code.");
        var actor = ActorId(principal);
        if (!actor.HasValue) return Failure("Identitas actor tidak valid.");

        string name;
        string? referenceCode;
        string? governmentCode;
        try
        {
            name = Required(command.Name, 150, "Nama");
            referenceCode = Optional(command.ReferenceCode, 100);
            governmentCode = Optional(command.GovernmentCode, 50);
            ValidateHeader(command);
            ValidateTaxableBase(command.TaxableBaseNumerator, command.TaxableBaseDenominator);
            ValidateRate(
                command.CalculationMethod,
                command.InitialRatePercentage,
                command.InitialFixedAmount,
                command.InitialValidFrom,
                command.InitialValidTo);
            await ValidateAccountsAsync(command, cancellationToken);
        }
        catch (InvalidOperationException exception)
        {
            return Failure(exception.Message);
        }

        if (await db.TaxCodes.AnyAsync(x =>
                !x.IsDeleted &&
                ((referenceCode != null && x.ReferenceCode == referenceCode) ||
                 (governmentCode != null && x.GovernmentCode == governmentCode)),
                cancellationToken))
            return Failure("Reference Code atau Government Code sudah digunakan.");

        var now = DateTime.UtcNow;
        var taxCode = new TaxCode
        {
            Code = await codes.NextCodeAsync(PermissionResources.TaxCode, "TAX", 4),
            ReferenceCode = referenceCode,
            GovernmentCode = governmentCode,
            Name = name,
            TaxType = command.TaxType,
            AppliesTo = command.AppliesTo,
            CalculationMethod = command.CalculationMethod,
            RoundingLevel = command.RoundingLevel,
            CalculationSequence = command.CalculationSequence,
            IsWithholding = command.IsWithholding,
            IsRecoverable = command.IsRecoverable,
            InputTaxAccountId = command.InputTaxAccountId,
            OutputTaxAccountId = command.OutputTaxAccountId,
            PayableAccountId = command.PayableAccountId,
            ReceivableAccountId = command.ReceivableAccountId,
            InternalNote = Optional(command.InternalNote, 2000),
            CreatedAt = now,
            CreatedBy = actor.Value,
            UpdatedAt = now,
            UpdatedBy = actor.Value
        };
        var rate = NewRate(
            taxCode.Id,
            1,
            command.InitialRatePercentage,
            command.InitialFixedAmount,
            command.InitialValidFrom,
            command.InitialValidTo,
            actor.Value,
            now);
        rate.TaxableBaseNumerator = command.TaxableBaseNumerator;
        rate.TaxableBaseDenominator = command.TaxableBaseDenominator;
        rate.CompoundOnPrevious = command.CompoundOnPrevious;

        await using var transaction = db.Database.IsRelational()
            ? await db.Database.BeginTransactionAsync(cancellationToken)
            : null;
        db.Add(taxCode);
        db.Add(rate);
        try { await db.SaveChangesAsync(cancellationToken); }
        catch (DbUpdateException)
        {
            return Failure("Kode atau identitas Tax Code sudah digunakan.");
        }
        await audit.WriteAsync(
            principal, "CREATE", PermissionResources.TaxCode,
            taxCode.Id.ToString(), $"membuat Tax Code {taxCode.Code} dan rate Draft v1.",
            after: Snapshot(taxCode, rate), cancellationToken: cancellationToken);
        if (transaction is not null) await transaction.CommitAsync(cancellationToken);
        return Success(taxCode.Id, taxCode.Code, taxCode.Version);
    }

    public async Task<MasterMutationResult> CreateRateVersionAsync(
        ClaimsPrincipal principal,
        CreateTaxRateVersionCommand command,
        CancellationToken cancellationToken = default)
    {
        if (!await CanAsync(principal, PermissionActions.Edit))
            return Failure("Tidak memiliki akses mengubah Tax Code.");
        var actor = ActorId(principal);
        if (!actor.HasValue) return Failure("Identitas actor tidak valid.");
        var taxCode = await db.TaxCodes.SingleOrDefaultAsync(
            x => x.Id == command.TaxCodeId && !x.IsDeleted, cancellationToken);
        if (taxCode is null) return Failure("Tax Code tidak ditemukan.");
        if (taxCode.Version != command.ExpectedTaxCodeVersion)
            return Failure($"Tax Code sudah berubah. Version saat ini {taxCode.Version}.");
        if (await db.TaxRateVersions.AnyAsync(
                x => x.TaxCodeId == taxCode.Id &&
                     (x.Status == TaxRateStatuses.Draft ||
                      x.Status == TaxRateStatuses.PendingApproval),
                cancellationToken))
            return Failure("Masih ada Draft/Pending rate yang harus diselesaikan.");
        try
        {
            ValidateTaxableBase(command.TaxableBaseNumerator, command.TaxableBaseDenominator);
            ValidateRate(taxCode.CalculationMethod, command.RatePercentage,
                command.FixedAmount, command.ValidFrom, command.ValidTo);
        }
        catch (InvalidOperationException exception) { return Failure(exception.Message); }
        var number = (await db.TaxRateVersions
            .Where(x => x.TaxCodeId == taxCode.Id)
            .MaxAsync(x => (int?)x.VersionNo, cancellationToken) ?? 0) + 1;
        var now = DateTime.UtcNow;
        var rate = NewRate(taxCode.Id, number, command.RatePercentage,
            command.FixedAmount, command.ValidFrom, command.ValidTo, actor.Value, now);
        rate.TaxableBaseNumerator = command.TaxableBaseNumerator;
        rate.TaxableBaseDenominator = command.TaxableBaseDenominator;
        rate.CompoundOnPrevious = command.CompoundOnPrevious;
        taxCode.Version++;
        taxCode.UpdatedAt = now;
        taxCode.UpdatedBy = actor.Value;
        db.Add(rate);
        await db.SaveChangesAsync(cancellationToken);
        await audit.WriteAsync(principal, "CREATE_RATE", PermissionResources.TaxCode,
            taxCode.Id.ToString(), $"membuat Draft rate v{number} untuk {taxCode.Code}.",
            after: Snapshot(rate), cancellationToken: cancellationToken);
        return Success(rate.Id, $"{taxCode.Code}-V{number}", rate.Version);
    }

    public Task<MasterMutationResult> SubmitRateAsync(
        ClaimsPrincipal principal, Guid rateVersionId, long expectedVersion,
        CancellationToken cancellationToken = default) =>
        TransitionAsync(principal, rateVersionId, expectedVersion,
            PermissionActions.Submit, TaxRateStatuses.Draft,
            TaxRateStatuses.PendingApproval, null, cancellationToken);

    public async Task<MasterMutationResult> ApproveRateAsync(
        ClaimsPrincipal principal, Guid rateVersionId, long expectedVersion,
        CancellationToken cancellationToken = default)
    {
        if (!await CanAsync(principal, PermissionActions.Approve))
            return Failure("Tidak memiliki akses menyetujui Tax Rate.");
        var actor = ActorId(principal);
        if (!actor.HasValue) return Failure("Identitas actor tidak valid.");
        var rate = await db.TaxRateVersions.SingleOrDefaultAsync(
            x => x.Id == rateVersionId, cancellationToken);
        if (rate is null) return Failure("Tax Rate tidak ditemukan.");
        if (rate.Version != expectedVersion)
            return Failure($"Tax Rate sudah berubah. Version saat ini {rate.Version}.");
        if (rate.Status != TaxRateStatuses.PendingApproval)
            return Failure("Hanya rate Pending Approval yang dapat disetujui.");
        var existing = await db.TaxRateVersions.Where(x =>
                x.TaxCodeId == rate.TaxCodeId &&
                x.Status == TaxRateStatuses.Published)
            .ToListAsync(cancellationToken);
        if (existing.Any(x =>
                x.Id != rate.Id &&
                x.ValidFrom >= rate.ValidFrom &&
                x.ValidFrom <= rate.ValidTo))
            return Failure(
                "Valid From harus setelah awal Published rate yang digantikan.");
        foreach (var item in existing)
        {
            if (item.ValidFrom < rate.ValidFrom)
            {
                if (item.ValidTo >= rate.ValidFrom)
                    item.ValidTo = rate.ValidFrom.AddDays(-1);
                item.Status = TaxRateStatuses.Superseded;
                item.UpdatedAt = DateTime.UtcNow;
                item.UpdatedBy = actor.Value;
                item.Version++;
            }
        }
        rate.Status = TaxRateStatuses.Published;
        rate.PublishedAt = DateTime.UtcNow;
        rate.PublishedBy = actor.Value;
        rate.UpdatedAt = DateTime.UtcNow;
        rate.UpdatedBy = actor.Value;
        rate.Version++;
        await db.SaveChangesAsync(cancellationToken);
        await audit.WriteAsync(principal, "APPROVE_RATE", PermissionResources.TaxCode,
            rate.TaxCodeId.ToString(), $"menyetujui dan publish Tax Rate v{rate.VersionNo}.",
            after: Snapshot(rate), cancellationToken: cancellationToken);
        return Success(rate.Id, $"V{rate.VersionNo}", rate.Version);
    }

    public async Task<MasterMutationResult> RejectRateAsync(
        ClaimsPrincipal principal, Guid rateVersionId, long expectedVersion,
        string reason, CancellationToken cancellationToken = default)
    {
        string normalizedReason;
        try
        {
            normalizedReason = Required(
                reason, 1000, "Alasan penolakan");
        }
        catch (InvalidOperationException exception)
        {
            return Failure(exception.Message);
        }
        return await TransitionAsync(
            principal, rateVersionId, expectedVersion,
            PermissionActions.Reject, TaxRateStatuses.PendingApproval,
            TaxRateStatuses.Rejected, normalizedReason, cancellationToken);
    }

    public async Task<MasterMutationResult> SoftDeleteAsync(
        ClaimsPrincipal principal, Guid taxCodeId, long expectedVersion,
        CancellationToken cancellationToken = default)
    {
        if (!await CanAsync(principal, PermissionActions.Delete))
            return Failure("Tidak memiliki akses menghapus Tax Code.");
        var actor = ActorId(principal);
        if (!actor.HasValue) return Failure("Identitas actor tidak valid.");
        var taxCode = await db.TaxCodes.SingleOrDefaultAsync(
            x => x.Id == taxCodeId && !x.IsDeleted, cancellationToken);
        if (taxCode is null) return Failure("Tax Code tidak ditemukan.");
        if (taxCode.Version != expectedVersion)
            return Failure($"Tax Code sudah berubah. Version saat ini {taxCode.Version}.");
        var blockReason = await MasterArchiveRules.BlockReasonAsync(db, taxCode, cancellationToken);
        if (blockReason is not null) return Failure(blockReason);
        taxCode.IsDeleted = true;
        taxCode.IsActive = false;
        taxCode.DeletedAt = DateTime.UtcNow;
        taxCode.DeletedBy = actor.Value;
        taxCode.UpdatedAt = DateTime.UtcNow;
        taxCode.UpdatedBy = actor.Value;
        taxCode.Version++;
        await db.SaveChangesAsync(cancellationToken);
        await audit.WriteAsync(principal, "DELETE", PermissionResources.TaxCode,
            taxCode.Id.ToString(), $"soft-delete Tax Code {taxCode.Code}.",
            cancellationToken: cancellationToken);
        return Success(taxCode.Id, taxCode.Code, taxCode.Version);
    }

    private async Task<MasterMutationResult> TransitionAsync(
        ClaimsPrincipal principal, Guid id, long expectedVersion, string action,
        string from, string to, string? reason, CancellationToken cancellationToken)
    {
        if (!await CanAsync(principal, action))
            return Failure($"Tidak memiliki akses {action.ToLowerInvariant()} Tax Rate.");
        var actor = ActorId(principal);
        if (!actor.HasValue) return Failure("Identitas actor tidak valid.");
        var rate = await db.TaxRateVersions.SingleOrDefaultAsync(x => x.Id == id, cancellationToken);
        if (rate is null) return Failure("Tax Rate tidak ditemukan.");
        if (rate.Version != expectedVersion)
            return Failure($"Tax Rate sudah berubah. Version saat ini {rate.Version}.");
        if (rate.Status != from) return Failure($"Status Tax Rate harus {from}.");
        var now = DateTime.UtcNow;
        rate.Status = to;
        rate.UpdatedAt = now;
        rate.UpdatedBy = actor.Value;
        rate.Version++;
        if (to == TaxRateStatuses.PendingApproval)
        {
            rate.SubmittedAt = now;
            rate.SubmittedBy = actor.Value;
        }
        else
        {
            rate.RejectedAt = now;
            rate.RejectedBy = actor.Value;
            rate.RejectionReason = reason;
        }
        await db.SaveChangesAsync(cancellationToken);
        await audit.WriteAsync(principal, action, PermissionResources.TaxCode,
            rate.TaxCodeId.ToString(), $"{action} Tax Rate v{rate.VersionNo}.",
            after: Snapshot(rate), cancellationToken: cancellationToken);
        return Success(rate.Id, $"V{rate.VersionNo}", rate.Version);
    }

    private async Task ValidateAccountsAsync(
        CreateTaxCodeCommand command, CancellationToken cancellationToken)
    {
        var ids = new[]
        {
            command.InputTaxAccountId, command.OutputTaxAccountId,
            command.PayableAccountId, command.ReceivableAccountId
        }.Where(x => x.HasValue).Select(x => x!.Value).Distinct().ToArray();
        if (ids.Length == 0) return;
        var count = await db.FinanceAccounts.CountAsync(x =>
            ids.Contains(x.Id) && !x.IsDeleted &&
            x.Status == FinanceAccountStatuses.Active &&
            x.IsPostable, cancellationToken);
        if (count != ids.Length)
            throw new InvalidOperationException(
                "Account mapping harus menunjuk posting account aktif.");
    }

    private static void ValidateHeader(CreateTaxCodeCommand command)
    {
        if (!TaxTypes.All.Contains(command.TaxType)) throw new InvalidOperationException("Tax Type tidak valid.");
        if (!TaxAppliesTo.All.Contains(command.AppliesTo)) throw new InvalidOperationException("Applies To tidak valid.");
        if (!TaxCalculationMethods.All.Contains(command.CalculationMethod)) throw new InvalidOperationException("Calculation Method tidak valid.");
        if (!TaxRoundingLevels.All.Contains(command.RoundingLevel)) throw new InvalidOperationException("Rounding Level tidak valid.");
        if (command.CalculationSequence < 1) throw new InvalidOperationException("Calculation Sequence minimal 1.");
        if (command.IsRecoverable && command.AppliesTo == TaxAppliesTo.Sales)
            throw new InvalidOperationException("Recoverable tax harus berlaku untuk Purchase/Both.");
        if (command.AppliesTo != TaxAppliesTo.Purchase && !command.IsWithholding &&
            !command.OutputTaxAccountId.HasValue)
            throw new InvalidOperationException("Output Tax Account wajib untuk pajak Sales.");
        if (command.AppliesTo != TaxAppliesTo.Sales && command.IsRecoverable &&
            !command.InputTaxAccountId.HasValue)
            throw new InvalidOperationException("Input Tax Account wajib untuk recoverable Purchase tax.");
        if (command.IsWithholding && !command.PayableAccountId.HasValue &&
            !command.ReceivableAccountId.HasValue)
            throw new InvalidOperationException("Withholding membutuhkan Payable atau Receivable Account.");
    }

    internal static void ValidateRate(
        string method, decimal? percentage, decimal? fixedAmount,
        DateOnly from, DateOnly to)
    {
        if (to < from) throw new InvalidOperationException("Valid To tidak boleh sebelum Valid From.");
        if (method == TaxCalculationMethods.Percentage)
        {
            if (!percentage.HasValue || percentage < 0 || percentage > 100)
                throw new InvalidOperationException("Rate Percentage wajib 0 sampai 100.");
            if (fixedAmount.HasValue) throw new InvalidOperationException("Fixed Amount harus kosong untuk Percentage.");
        }
        else
        {
            if (!fixedAmount.HasValue || fixedAmount < 0)
                throw new InvalidOperationException("Fixed Amount wajib bernilai nol atau positif.");
            if (percentage.HasValue) throw new InvalidOperationException("Rate Percentage harus kosong untuk Fixed Amount.");
        }
    }

    private static TaxRateVersion NewRate(
        Guid taxCodeId, int versionNo, decimal? percentage, decimal? fixedAmount,
        DateOnly from, DateOnly to, Guid actor, DateTime now) => new()
    {
        TaxCodeId = taxCodeId, VersionNo = versionNo,
        RatePercentage = percentage, FixedAmount = fixedAmount,
        ValidFrom = from, ValidTo = to, Status = TaxRateStatuses.Draft,
        CreatedAt = now, CreatedBy = actor, UpdatedAt = now, UpdatedBy = actor
    };

    private Task<bool> CanAsync(ClaimsPrincipal principal, string action) =>
        permissions.HasPermissionAsync(principal, PermissionResources.TaxCode, action);
    private static Guid? ActorId(ClaimsPrincipal principal) =>
        Guid.TryParse(principal.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;
    private static string Required(string? value, int length, string label)
    {
        var result = value?.Trim();
        if (string.IsNullOrWhiteSpace(result)) throw new InvalidOperationException($"{label} wajib diisi.");
        if (result.Length > length) throw new InvalidOperationException($"{label} maksimum {length} karakter.");
        return result;
    }
    private static string? Optional(string? value, int length)
    {
        var result = value?.Trim();
        if (string.IsNullOrWhiteSpace(result)) return null;
        if (result.Length > length) throw new InvalidOperationException($"Nilai maksimum {length} karakter.");
        return result;
    }
    private static object Snapshot(TaxCode code, TaxRateVersion rate) => new { Code = Snapshot(code), Rate = Snapshot(rate) };
    private static object Snapshot(TaxCode code) => new { code.Id, code.Code, code.Name, code.TaxType, code.AppliesTo, code.CalculationMethod, code.IsActive, code.Version };
    private static object Snapshot(TaxRateVersion rate) => new { rate.Id, rate.TaxCodeId, rate.VersionNo, rate.RatePercentage, rate.FixedAmount, rate.TaxableBaseNumerator, rate.TaxableBaseDenominator, rate.CompoundOnPrevious, rate.ValidFrom, rate.ValidTo, rate.Status, rate.Version };
    private static MasterMutationResult Success(Guid id, string code, long version) => new(true, id, code, version, null);
    private static MasterMutationResult Failure(string error) => new(false, null, null, null, error);
}
