using System.ComponentModel.DataAnnotations;

namespace SOPMODEL.Entities.Core;

public static class HolidayCalendarEventTypes
{
    public const string PublicHoliday = "PublicHoliday";
    public const string CompanyHoliday = "CompanyHoliday";
    public const string BranchHoliday = "BranchHoliday";
    public const string CutOff = "CutOff";
    public const string Other = "Other";

    public static readonly string[] All =
    [
        PublicHoliday,
        CompanyHoliday,
        BranchHoliday,
        CutOff,
        Other
    ];
}

public sealed class HolidayCalendarEvent
{
    public Guid Id { get; set; } = Guid.NewGuid();

    [MaxLength(50)]
    public string Code { get; set; } = string.Empty;

    [MaxLength(100)]
    public string? ReferenceCode { get; set; }

    [MaxLength(150)]
    public string Name { get; set; } = string.Empty;

    public Guid CompanyId { get; set; }
    public Guid? BranchId { get; set; }
    public DateOnly HolidayDate { get; set; }

    [MaxLength(30)]
    public string HolidayType { get; set; } =
        HolidayCalendarEventTypes.PublicHoliday;

    public bool IsRecurringAnnual { get; set; }
    public bool IsActive { get; set; } = true;

    [MaxLength(2000)]
    public string? Description { get; set; }

    public string CustomData { get; set; } = "{}";
    public bool IsDeleted { get; set; }
    public DateTime? DeletedAt { get; set; }
    public Guid? DeletedBy { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public Guid CreatedBy { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public Guid UpdatedBy { get; set; }
    public long Version { get; set; } = 1;
}
