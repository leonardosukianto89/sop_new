using System.Security.Claims;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.MasterData;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;
using SOPMODEL.Entities.MasterData;

namespace SOPDB.MasterData;

public sealed partial class CurrencyService(
    ApplicationDbContext db,
    IPermissionChecker permissionChecker,
    MasterCodeService codeService,
    AuditService audit) : ICurrencyService
{
    public async Task<MasterMutationResult> CreateAsync(
        ClaimsPrincipal principal,
        CreateCurrencyCommand command,
        CancellationToken cancellationToken = default)
    {
        if (!await permissionChecker.HasPermissionAsync(
                principal,
                PermissionResources.Currency,
                PermissionActions.Create))
        {
            return Failure("Tidak memiliki akses membuat Currency.");
        }
        var normalized = Normalize(command);
        var error = await ValidateAsync(
            normalized,
            null,
            cancellationToken);
        if (error is not null)
        {
            return Failure(error);
        }

        var now = DateTime.UtcNow;
        var actorId = ActorId(principal);
        var code = await codeService.NextCodeAsync(
            PermissionResources.Currency,
            "CUR",
            4);
        var currency = new Currency
        {
            Code = code,
            ReferenceCode = normalized.ReferenceCode,
            CurrencyCode = normalized.CurrencyCode,
            IsoCode = normalized.IsoCode,
            IsoNumericCode = normalized.IsoNumericCode,
            Name = normalized.Name,
            Symbol = normalized.Symbol,
            MinorUnitDigits = normalized.MinorUnitDigits,
            RoundingIncrement = normalized.RoundingIncrement,
            SymbolPosition = normalized.SymbolPosition,
            IsIsoCurrency = normalized.IsIsoCurrency,
            IsSalesEnabled = normalized.IsSalesEnabled,
            IsPurchaseEnabled = normalized.IsPurchaseEnabled,
            IsActive = true,
            InternalNote = normalized.InternalNote,
            CreatedAt = now,
            CreatedBy = actorId,
            UpdatedAt = now,
            UpdatedBy = actorId
        };
        db.Currencies.Add(currency);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            return Failure(
                "Currency code, ISO code, atau reference code sudah digunakan.");
        }
        await audit.WriteAsync(
            principal,
            "CREATE",
            PermissionResources.Currency,
            currency.Id.ToString(),
            $"membuat Currency {currency.Code} ({currency.CurrencyCode}).",
            after: Snapshot(currency),
            cancellationToken: cancellationToken);
        return Success(currency.Id, currency.Code, currency.Version);
    }

    public async Task<MasterMutationResult> UpdateAsync(
        ClaimsPrincipal principal,
        UpdateCurrencyCommand command,
        CancellationToken cancellationToken = default)
    {
        if (!await permissionChecker.HasPermissionAsync(
                principal,
                PermissionResources.Currency,
                PermissionActions.Edit))
        {
            return Failure("Tidak memiliki akses mengubah Currency.");
        }
        var currency = await db.Currencies.SingleOrDefaultAsync(
            x => x.Id == command.CurrencyId &&
                 !x.IsDeleted,
            cancellationToken);
        if (currency is null)
        {
            return Failure("Currency tidak ditemukan.");
        }
        if (currency.Version != command.ExpectedVersion)
        {
            return Failure(
                $"Data Currency sudah berubah. Version saat ini {currency.Version}.");
        }
        var normalized = Normalize(command);
        var error = await ValidateAsync(
            normalized,
            currency.Id,
            cancellationToken);
        if (error is not null)
        {
            return Failure(error);
        }
        if (!normalized.IsActive &&
            await IsBaseCurrencyAsync(currency, cancellationToken))
        {
            return Failure(
                "Base Currency Company tidak dapat dinonaktifkan.");
        }

        var locked = await HasUsageAsync(currency.Id, cancellationToken);
        if (locked &&
            (currency.CurrencyCode != normalized.CurrencyCode ||
             currency.IsoCode != normalized.IsoCode ||
             currency.IsoNumericCode != normalized.IsoNumericCode ||
             currency.MinorUnitDigits != normalized.MinorUnitDigits ||
             currency.RoundingIncrement != normalized.RoundingIncrement))
        {
            return Failure(
                "Currency/ISO code, digit, dan rounding terkunci setelah penggunaan pertama.");
        }

        var before = Snapshot(currency);
        currency.ReferenceCode = normalized.ReferenceCode;
        currency.CurrencyCode = normalized.CurrencyCode;
        currency.IsoCode = normalized.IsoCode;
        currency.IsoNumericCode = normalized.IsoNumericCode;
        currency.Name = normalized.Name;
        currency.Symbol = normalized.Symbol;
        currency.MinorUnitDigits = normalized.MinorUnitDigits;
        currency.RoundingIncrement = normalized.RoundingIncrement;
        currency.SymbolPosition = normalized.SymbolPosition;
        currency.IsIsoCurrency = normalized.IsIsoCurrency;
        currency.IsSalesEnabled = normalized.IsSalesEnabled;
        currency.IsPurchaseEnabled = normalized.IsPurchaseEnabled;
        currency.IsActive = normalized.IsActive;
        currency.InternalNote = normalized.InternalNote;
        currency.UpdatedAt = DateTime.UtcNow;
        currency.UpdatedBy = ActorId(principal);
        currency.Version++;
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return Failure("Currency berubah oleh user lain.");
        }
        catch (DbUpdateException)
        {
            return Failure(
                "Currency code, ISO code, atau reference code sudah digunakan.");
        }
        await audit.WriteAsync(
            principal,
            "UPDATE",
            PermissionResources.Currency,
            currency.Id.ToString(),
            $"mengubah Currency {currency.Code} ({currency.CurrencyCode}).",
            before,
            Snapshot(currency),
            cancellationToken: cancellationToken);
        return Success(currency.Id, currency.Code, currency.Version);
    }

    public async Task<MasterMutationResult> SoftDeleteAsync(
        ClaimsPrincipal principal,
        Guid currencyId,
        long expectedVersion,
        CancellationToken cancellationToken = default)
    {
        if (!await permissionChecker.HasPermissionAsync(
                principal,
                PermissionResources.Currency,
                PermissionActions.Delete))
        {
            return Failure("Tidak memiliki akses menghapus Currency.");
        }
        var currency = await db.Currencies.SingleOrDefaultAsync(
            x => x.Id == currencyId &&
                 !x.IsDeleted,
            cancellationToken);
        if (currency is null)
        {
            return Failure("Currency tidak ditemukan.");
        }
        if (currency.Version != expectedVersion)
        {
            return Failure(
                $"Data Currency sudah berubah. Version saat ini {currency.Version}.");
        }
        if (await IsBaseCurrencyAsync(currency, cancellationToken))
        {
            return Failure(
                "Base Currency Company tidak dapat dihapus.");
        }

        var before = Snapshot(currency);
        currency.IsDeleted = true;
        currency.IsActive = false;
        currency.DeletedAt = DateTime.UtcNow;
        currency.DeletedBy = ActorId(principal);
        currency.UpdatedAt = DateTime.UtcNow;
        currency.UpdatedBy = ActorId(principal);
        currency.Version++;
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return Failure("Currency berubah oleh user lain.");
        }
        await audit.WriteAsync(
            principal,
            "DELETE",
            PermissionResources.Currency,
            currency.Id.ToString(),
            $"menghapus Currency {currency.Code} ({currency.CurrencyCode}) secara soft delete.",
            before,
            Snapshot(currency),
            cancellationToken: cancellationToken);
        return Success(currency.Id, currency.Code, currency.Version);
    }

    private async Task<string?> ValidateAsync(
        NormalizedCurrency command,
        Guid? excludingId,
        CancellationToken cancellationToken)
    {
        if (command.CurrencyCode.Length is < 1 or > 10 ||
            !CurrencyCodePattern().IsMatch(command.CurrencyCode))
        {
            return "Currency code harus 1-10 karakter uppercase alfanumerik, dash, atau underscore.";
        }
        if (command.IsIsoCurrency)
        {
            var iso = IsoCurrencyCatalog.Find(command.IsoCode);
            if (command.IsoCode is null ||
                !IsoCodePattern().IsMatch(command.IsoCode) ||
                iso is null)
            {
                return "ISO currency wajib dipilih dari katalog ISO 4217 sistem.";
            }
            if (command.CurrencyCode != iso.Code)
            {
                return "Currency code untuk ISO currency harus sama dengan ISO alpha code.";
            }
            if (command.IsoNumericCode != iso.NumericCode ||
                !IsoNumericPattern().IsMatch(command.IsoNumericCode))
            {
                return "ISO numeric code tidak sesuai katalog ISO 4217 sistem.";
            }
        }
        else if (command.IsoCode is not null ||
                 command.IsoNumericCode is not null)
        {
            return "Custom currency tidak boleh memiliki ISO code.";
        }
        if (command.Name.Length is < 1 or > 100)
        {
            return "Nama Currency wajib diisi dan maksimal 100 karakter.";
        }
        if (command.Symbol.Length is < 1 or > 20)
        {
            return "Simbol Currency wajib diisi dan maksimal 20 karakter.";
        }
        if (command.MinorUnitDigits is < 0 or > 9)
        {
            return "Minor unit digits harus antara 0 dan 9.";
        }
        if (command.RoundingIncrement <= 0 ||
            DecimalScale(command.RoundingIncrement) > 9)
        {
            return "Rounding increment harus positif dengan maksimal 9 decimal.";
        }
        if (!CurrencySymbolPositions.All.Contains(
                command.SymbolPosition,
                StringComparer.Ordinal))
        {
            return "Symbol position harus Before atau After.";
        }
        if (command.ReferenceCode?.Length > 100 ||
            command.InternalNote?.Length > 1000)
        {
            return "Reference code atau catatan melebihi batas karakter.";
        }
        if (await db.Currencies.AsNoTracking().AnyAsync(
                x => x.Id != excludingId &&
                     (x.CurrencyCode == command.CurrencyCode ||
                      (command.IsoCode != null &&
                       x.IsoCode == command.IsoCode) ||
                      (command.ReferenceCode != null &&
                       x.ReferenceCode == command.ReferenceCode)),
                cancellationToken))
        {
            return "Currency code, ISO code, atau reference code sudah digunakan.";
        }
        return null;
    }

    private async Task<bool> HasUsageAsync(
        Guid currencyId,
        CancellationToken cancellationToken) =>
        await db.Opportunities.AsNoTracking()
            .AnyAsync(x => x.CurrencyId == currencyId, cancellationToken) ||
        await db.Quotations.AsNoTracking()
            .AnyAsync(x => x.CurrencyId == currencyId, cancellationToken) ||
        await db.SalesOrders.AsNoTracking()
            .AnyAsync(x => x.CurrencyId == currencyId, cancellationToken) ||
        await db.ExchangeRates.AsNoTracking()
            .AnyAsync(
                x => x.CurrencyId == currencyId ||
                     x.BaseCurrencyId == currencyId,
                cancellationToken) ||
        await db.SalesPriceLists.AsNoTracking()
            .AnyAsync(x => x.CurrencyId == currencyId, cancellationToken) ||
        await db.PurchasePriceLists.AsNoTracking()
            .AnyAsync(x => x.CurrencyId == currencyId, cancellationToken) ||
        await db.PartnerBankAccounts.AsNoTracking()
            .AnyAsync(x => x.CurrencyId == currencyId, cancellationToken);

    private async Task<bool> IsBaseCurrencyAsync(
        Currency currency,
        CancellationToken cancellationToken) =>
        await db.Companies.AsNoTracking().AnyAsync(
            x => !x.IsDeleted &&
                 x.BaseCurrencyId == currency.Id,
            cancellationToken);

    private static NormalizedCurrency Normalize(
        CreateCurrencyCommand command) =>
        new(
            TrimOrNull(command.ReferenceCode),
            command.CurrencyCode.Trim().ToUpperInvariant(),
            TrimOrNull(command.IsoCode)?.ToUpperInvariant(),
            TrimOrNull(command.IsoNumericCode),
            command.Name.Trim(),
            command.Symbol.Trim(),
            command.MinorUnitDigits,
            command.RoundingIncrement,
            command.SymbolPosition.Trim(),
            command.IsIsoCurrency,
            command.IsSalesEnabled,
            command.IsPurchaseEnabled,
            true,
            TrimOrNull(command.InternalNote));

    private static NormalizedCurrency Normalize(
        UpdateCurrencyCommand command) =>
        new(
            TrimOrNull(command.ReferenceCode),
            command.CurrencyCode.Trim().ToUpperInvariant(),
            TrimOrNull(command.IsoCode)?.ToUpperInvariant(),
            TrimOrNull(command.IsoNumericCode),
            command.Name.Trim(),
            command.Symbol.Trim(),
            command.MinorUnitDigits,
            command.RoundingIncrement,
            command.SymbolPosition.Trim(),
            command.IsIsoCurrency,
            command.IsSalesEnabled,
            command.IsPurchaseEnabled,
            command.IsActive,
            TrimOrNull(command.InternalNote));

    private static object Snapshot(Currency currency) => new
    {
        currency.Code,
        currency.ReferenceCode,
        currency.CurrencyCode,
        currency.IsoCode,
        currency.IsoNumericCode,
        currency.Name,
        currency.Symbol,
        currency.MinorUnitDigits,
        currency.RoundingIncrement,
        currency.SymbolPosition,
        currency.IsIsoCurrency,
        currency.IsSalesEnabled,
        currency.IsPurchaseEnabled,
        currency.IsActive,
        currency.IsDeleted,
        currency.Version
    };

    private static Guid? ActorId(ClaimsPrincipal principal) =>
        Guid.TryParse(
            principal.FindFirstValue(
                System.Security.Claims.ClaimTypes.NameIdentifier),
            out var actorId)
            ? actorId
            : null;

    private static string? TrimOrNull(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static int DecimalScale(decimal value) =>
        (decimal.GetBits(value)[3] >> 16) & 0x7F;

    private static MasterMutationResult Success(
        Guid id,
        string code,
        long version) =>
        new(true, id, code, version, null);

    private static MasterMutationResult Failure(string error) =>
        new(false, null, null, null, error);

    [GeneratedRegex("^[A-Z0-9][A-Z0-9_-]{0,9}$")]
    private static partial Regex CurrencyCodePattern();

    [GeneratedRegex("^[A-Z]{3}$")]
    private static partial Regex IsoCodePattern();

    [GeneratedRegex("^[0-9]{3}$")]
    private static partial Regex IsoNumericPattern();

    private sealed record NormalizedCurrency(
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
}
