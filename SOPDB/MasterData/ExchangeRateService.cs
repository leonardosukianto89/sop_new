using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.MasterData;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;
using SOPMODEL.Entities.MasterData;

namespace SOPDB.MasterData;

public sealed class ExchangeRateService(
    ApplicationDbContext db,
    IPermissionChecker permissionChecker,
    AuditService audit) : IExchangeRateService
{
    public async Task<MasterMutationResult> CreateAsync(
        ClaimsPrincipal principal,
        CreateExchangeRateCommand command,
        CancellationToken cancellationToken = default)
    {
        if (!await permissionChecker.HasPermissionAsync(
                principal,
                PermissionResources.ExchangeRate,
                PermissionActions.Create))
        {
            return Failure("Tidak memiliki akses membuat Exchange Rate.");
        }
        var validation = await ValidateInputAsync(
            command.CurrencyId,
            command.RateDate,
            command.Rate,
            null,
            cancellationToken);
        if (validation.Error is not null)
        {
            return Failure(validation.Error);
        }

        var rate = new ExchangeRate
        {
            CurrencyId = command.CurrencyId,
            BaseCurrencyId = validation.BaseCurrency!.Id,
            RateDate = command.RateDate,
            Rate = NormalizeRate(command.Rate),
            SourceType = ExchangeRateSourceTypes.Manual,
            VersionNo = 1,
            EffectiveAt = DateTime.UtcNow,
            IsCurrent = true,
            CurrentKey = CurrentKey(
                command.CurrencyId,
                validation.BaseCurrency.Id,
                command.RateDate),
            InternalNote = TrimOrNull(command.InternalNote),
            CreatedBy = ActorId(principal)
        };
        db.ExchangeRates.Add(rate);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            db.Entry(rate).State = EntityState.Detached;
            return Failure(
                "Current Exchange Rate untuk Currency dan tanggal tersebut sudah tersedia.");
        }
        await audit.WriteAsync(
            principal,
            "CREATE",
            PermissionResources.ExchangeRate,
            rate.Id.ToString(),
            $"membuat Exchange Rate {validation.Currency!.CurrencyCode}/{validation.BaseCurrency.CurrencyCode} tanggal {rate.RateDate:yyyy-MM-dd} v1.",
            after: Snapshot(rate),
            cancellationToken: cancellationToken);
        return Success(rate);
    }

    public async Task<MasterMutationResult> CorrectAsync(
        ClaimsPrincipal principal,
        CorrectExchangeRateCommand command,
        CancellationToken cancellationToken = default)
    {
        if (!await permissionChecker.HasPermissionAsync(
                principal,
                PermissionResources.ExchangeRate,
                PermissionActions.Edit))
        {
            return Failure("Tidak memiliki akses mengoreksi Exchange Rate.");
        }
        var previous = await db.ExchangeRates.SingleOrDefaultAsync(
            x => x.Id == command.SupersedesRateId,
            cancellationToken);
        if (previous is null)
        {
            return Failure("Exchange Rate tidak ditemukan.");
        }
        if (!previous.IsCurrent)
        {
            return Failure(
                "Hanya current Exchange Rate yang dapat dikoreksi.");
        }
        if (previous.Version != command.ExpectedVersion)
        {
            return Failure(
                $"Exchange Rate sudah berubah. Version saat ini {previous.Version}.");
        }
        var validation = await ValidateInputAsync(
            previous.CurrencyId,
            previous.RateDate,
            command.Rate,
            previous.Id,
            cancellationToken);
        if (validation.Error is not null)
        {
            return Failure(validation.Error);
        }

        var previousCurrentKey = previous.CurrentKey;
        var previousVersion = previous.Version;
        previous.IsCurrent = false;
        previous.CurrentKey = null;
        previous.Version++;
        var correction = new ExchangeRate
        {
            CurrencyId = previous.CurrencyId,
            BaseCurrencyId = previous.BaseCurrencyId,
            RateDate = previous.RateDate,
            Rate = NormalizeRate(command.Rate),
            SourceType = ExchangeRateSourceTypes.Manual,
            VersionNo = previous.VersionNo + 1,
            EffectiveAt = DateTime.UtcNow,
            IsCurrent = true,
            SupersedesRateId = previous.Id,
            CurrentKey = CurrentKey(
                previous.CurrencyId,
                previous.BaseCurrencyId,
                previous.RateDate),
            InternalNote = TrimOrNull(command.InternalNote),
            CreatedBy = ActorId(principal)
        };
        db.ExchangeRates.Add(correction);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            ResetCorrection(previous, correction, previousCurrentKey, previousVersion);
            return Failure("Exchange Rate berubah oleh user lain.");
        }
        catch (DbUpdateException)
        {
            ResetCorrection(previous, correction, previousCurrentKey, previousVersion);
            return Failure(
                "Koreksi bertabrakan dengan current Exchange Rate lain.");
        }
        await audit.WriteAsync(
            principal,
            "CORRECT",
            PermissionResources.ExchangeRate,
            correction.Id.ToString(),
            $"mengoreksi Exchange Rate {validation.Currency!.CurrencyCode}/{validation.BaseCurrency!.CurrencyCode} tanggal {correction.RateDate:yyyy-MM-dd} menjadi v{correction.VersionNo}.",
            Snapshot(previous, wasCurrent: true),
            Snapshot(correction),
            cancellationToken: cancellationToken);
        return Success(correction);
    }

    public async Task<ExchangeRateResolution> ResolveAsync(
        Guid sourceCurrencyId,
        Guid targetCurrencyId,
        DateOnly documentDate,
        CancellationToken cancellationToken = default)
    {
        var currencies = await db.Currencies.AsNoTracking()
            .Where(x =>
                (x.Id == sourceCurrencyId ||
                 x.Id == targetCurrencyId) &&
                !x.IsDeleted)
            .ToDictionaryAsync(x => x.Id, cancellationToken);
        if (!currencies.TryGetValue(sourceCurrencyId, out var source) ||
            !currencies.TryGetValue(targetCurrencyId, out var target))
        {
            return ResolutionFailure(
                "Source atau target Currency tidak ditemukan.");
        }
        if (!source.IsActive || !target.IsActive)
        {
            return ResolutionFailure(
                "Source dan target Currency harus aktif untuk transaksi baru.");
        }
        if (sourceCurrencyId == targetCurrencyId)
        {
            return new(
                true,
                1m,
                null,
                null,
                documentDate,
                documentDate,
                [],
                null);
        }
        var baseCurrency = await LoadBaseCurrencyAsync(cancellationToken);
        if (baseCurrency is null)
        {
            return ResolutionFailure(
                "Base Currency Company belum terkonfigurasi atau tidak aktif.");
        }
        var sourceRate = sourceCurrencyId == baseCurrency.Id
            ? null
            : await LatestAsync(
                sourceCurrencyId,
                baseCurrency.Id,
                documentDate,
                cancellationToken);
        var targetRate = targetCurrencyId == baseCurrency.Id
            ? null
            : await LatestAsync(
                targetCurrencyId,
                baseCurrency.Id,
                documentDate,
                cancellationToken);
        if (sourceCurrencyId != baseCurrency.Id && sourceRate is null)
        {
            return ResolutionFailure(
                $"Exchange Rate {source.CurrencyCode}/{baseCurrency.CurrencyCode} sampai {documentDate:yyyy-MM-dd} tidak tersedia.");
        }
        if (targetCurrencyId != baseCurrency.Id && targetRate is null)
        {
            return ResolutionFailure(
                $"Exchange Rate {target.CurrencyCode}/{baseCurrency.CurrencyCode} sampai {documentDate:yyyy-MM-dd} tidak tersedia.");
        }

        var warnings = new List<string>();
        AddStaleWarning(source, sourceRate, documentDate, warnings);
        AddStaleWarning(target, targetRate, documentDate, warnings);
        var sourceFactor = sourceRate?.Rate ?? 1m;
        var targetFactor = targetRate?.Rate ?? 1m;
        return new(
            true,
            NormalizeRate(sourceFactor / targetFactor),
            sourceRate?.Id,
            targetRate?.Id,
            sourceRate?.RateDate ?? documentDate,
            targetRate?.RateDate ?? documentDate,
            warnings,
            null);
    }

    private async Task<ValidationResult> ValidateInputAsync(
        Guid currencyId,
        DateOnly rateDate,
        decimal rate,
        Guid? excludingRateId,
        CancellationToken cancellationToken)
    {
        if (rateDate == default)
        {
            return ValidationResult.Fail("Rate date wajib diisi.");
        }
        if (rate <= 0 || DecimalScale(rate) > 12)
        {
            return ValidationResult.Fail(
                "Rate harus positif dengan maksimal 12 decimal.");
        }
        var currency = await db.Currencies.AsNoTracking()
            .SingleOrDefaultAsync(
                x => x.Id == currencyId &&
                     x.IsActive &&
                     !x.IsDeleted,
                cancellationToken);
        if (currency is null)
        {
            return ValidationResult.Fail(
                "Foreign Currency tidak ditemukan atau tidak aktif.");
        }
        var baseCurrency = await LoadBaseCurrencyAsync(cancellationToken);
        if (baseCurrency is null)
        {
            return ValidationResult.Fail(
                "Base Currency Company belum terkonfigurasi atau tidak aktif.");
        }
        if (currency.Id == baseCurrency.Id)
        {
            return ValidationResult.Fail(
                "Same-currency rate bernilai 1 secara implicit dan tidak disimpan.");
        }
        if (await db.ExchangeRates.AsNoTracking().AnyAsync(
                x => x.Id != excludingRateId &&
                     x.CurrencyId == currency.Id &&
                     x.BaseCurrencyId == baseCurrency.Id &&
                     x.RateDate == rateDate &&
                     x.IsCurrent,
                cancellationToken))
        {
            return ValidationResult.Fail(
                "Current Exchange Rate untuk Currency dan tanggal tersebut sudah tersedia.");
        }
        return new(currency, baseCurrency, null);
    }

    private async Task<Currency?> LoadBaseCurrencyAsync(
        CancellationToken cancellationToken)
    {
        var baseCurrencyIds = await db.Companies.AsNoTracking()
            .Where(x => !x.IsDeleted)
            .Select(x => x.BaseCurrencyId).Distinct().Take(2).ToListAsync(cancellationToken);
        var baseCurrencyId = baseCurrencyIds.Count == 1 ? baseCurrencyIds[0] : (Guid?)null;
        if (!baseCurrencyId.HasValue)
        {
            return null;
        }
        return await db.Currencies.AsNoTracking()
            .SingleOrDefaultAsync(
                x => x.Id == baseCurrencyId.Value &&
                     x.IsActive &&
                     !x.IsDeleted,
                cancellationToken);
    }

    private Task<ExchangeRate?> LatestAsync(
        Guid currencyId,
        Guid baseCurrencyId,
        DateOnly documentDate,
        CancellationToken cancellationToken) =>
        db.ExchangeRates.AsNoTracking()
            .Where(x =>
                x.CurrencyId == currencyId &&
                x.BaseCurrencyId == baseCurrencyId &&
                x.RateDate <= documentDate &&
                x.IsCurrent)
            .OrderByDescending(x => x.RateDate)
            .ThenByDescending(x => x.EffectiveAt)
            .FirstOrDefaultAsync(cancellationToken);

    private static void AddStaleWarning(
        Currency currency,
        ExchangeRate? rate,
        DateOnly documentDate,
        ICollection<string> warnings)
    {
        if (rate is not null && rate.RateDate < documentDate)
        {
            warnings.Add(
                $"Menggunakan rate {currency.CurrencyCode} tanggal {rate.RateDate:yyyy-MM-dd} untuk dokumen {documentDate:yyyy-MM-dd}.");
        }
    }

    private static decimal NormalizeRate(decimal rate) =>
        decimal.Round(rate, 12, MidpointRounding.AwayFromZero);

    private static int DecimalScale(decimal value) =>
        (decimal.GetBits(value)[3] >> 16) & 0x7F;

    private static string CurrentKey(
        Guid currencyId,
        Guid baseCurrencyId,
        DateOnly rateDate) =>
        $"{currencyId:N}:{baseCurrencyId:N}:{rateDate:yyyyMMdd}";

    private static Guid? ActorId(ClaimsPrincipal principal) =>
        Guid.TryParse(
            principal.FindFirstValue(
                System.Security.Claims.ClaimTypes.NameIdentifier),
            out var actorId)
            ? actorId
            : null;

    private static string? TrimOrNull(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static object Snapshot(
        ExchangeRate rate,
        bool? wasCurrent = null) => new
        {
            rate.CurrencyId,
            rate.BaseCurrencyId,
            rate.RateDate,
            rate.Rate,
            rate.SourceType,
            rate.VersionNo,
            rate.EffectiveAt,
            IsCurrent = wasCurrent ?? rate.IsCurrent,
            rate.SupersedesRateId,
            rate.Version
        };

    private static MasterMutationResult Success(ExchangeRate rate) =>
        new(
            true,
            rate.Id,
            $"{rate.RateDate:yyyyMMdd}-V{rate.VersionNo}",
            rate.Version,
            null);

    private static MasterMutationResult Failure(string error) =>
        new(false, null, null, null, error);

    private void ResetCorrection(
        ExchangeRate previous,
        ExchangeRate correction,
        string? previousCurrentKey,
        long previousVersion)
    {
        db.Entry(correction).State = EntityState.Detached;
        previous.IsCurrent = true;
        previous.CurrentKey = previousCurrentKey;
        previous.Version = previousVersion;
        db.Entry(previous).State = EntityState.Unchanged;
    }

    private static ExchangeRateResolution ResolutionFailure(
        string error) =>
        new(false, 0m, null, null, null, null, [], error);

    private sealed record ValidationResult(
        Currency? Currency,
        Currency? BaseCurrency,
        string? Error)
    {
        public static ValidationResult Fail(string error) =>
            new(null, null, error);
    }
}
