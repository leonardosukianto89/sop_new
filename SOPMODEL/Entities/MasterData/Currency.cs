using System.ComponentModel.DataAnnotations;

namespace SOPMODEL.Entities.MasterData;

public sealed class Currency
{
    public Guid Id { get; set; } = Guid.NewGuid();

    [MaxLength(50)]
    public string Code { get; set; } = string.Empty;

    [MaxLength(100)]
    public string? ReferenceCode { get; set; }

    [MaxLength(10)]
    public string CurrencyCode { get; set; } = string.Empty;

    [MaxLength(3)]
    public string? IsoCode { get; set; }

    [MaxLength(3)]
    public string? IsoNumericCode { get; set; }

    [MaxLength(100)]
    public string Name { get; set; } = string.Empty;

    [MaxLength(20)]
    public string Symbol { get; set; } = string.Empty;

    public int MinorUnitDigits { get; set; } = 2;
    public decimal RoundingIncrement { get; set; } = 0.01m;

    [MaxLength(10)]
    public string SymbolPosition { get; set; } =
        CurrencySymbolPositions.Before;

    public bool IsIsoCurrency { get; set; } = true;
    public bool IsSalesEnabled { get; set; } = true;
    public bool IsPurchaseEnabled { get; set; } = true;
    public bool IsActive { get; set; } = true;

    [MaxLength(1000)]
    public string? InternalNote { get; set; }

    public string CustomData { get; set; } = "{}";
    public bool IsDeleted { get; set; }
    public DateTime? DeletedAt { get; set; }
    public Guid? DeletedBy { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public Guid? CreatedBy { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public Guid? UpdatedBy { get; set; }
    public long Version { get; set; } = 1;
}

public sealed class ExchangeRate
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid CurrencyId { get; set; }
    public Guid BaseCurrencyId { get; set; }
    public DateOnly RateDate { get; set; }
    public decimal Rate { get; set; }

    [MaxLength(20)]
    public string SourceType { get; set; } =
        ExchangeRateSourceTypes.Manual;

    public int VersionNo { get; set; } = 1;
    public DateTime EffectiveAt { get; set; } = DateTime.UtcNow;
    public bool IsCurrent { get; set; } = true;
    public Guid? SupersedesRateId { get; set; }

    [MaxLength(100)]
    public string? CurrentKey { get; set; }

    [MaxLength(1000)]
    public string? InternalNote { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public Guid? CreatedBy { get; set; }
    public long Version { get; set; } = 1;
}

public static class CurrencySymbolPositions
{
    public const string Before = "Before";
    public const string After = "After";
    public static readonly string[] All = [Before, After];
}

public static class ExchangeRateSourceTypes
{
    public const string Manual = "Manual";
}
