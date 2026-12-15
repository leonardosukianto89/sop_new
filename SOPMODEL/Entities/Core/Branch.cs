using System.ComponentModel.DataAnnotations;

namespace SOPMODEL.Entities.Core;

public sealed class Branch
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid CompanyId { get; set; }

    [MaxLength(30)]
    public string Code { get; set; } = string.Empty;

    [MaxLength(200)]
    public string Name { get; set; } = string.Empty;

    [MaxLength(500)]
    public string Address { get; set; } = string.Empty;

    [MaxLength(50)]
    public string? Phone { get; set; }

    [MaxLength(254)]
    public string? Email { get; set; }

    public double? Latitude { get; set; }
    public double? Longitude { get; set; }

    public static bool ValidCoordinates(double? latitude, double? longitude)
        => latitude is null && longitude is null ||
           latitude is >= -90 and <= 90 && longitude is >= -180 and <= 180;

    public bool IsHeadOffice { get; set; }
    public string CustomData { get; set; } = "{}";
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public long Version { get; set; } = 1;
}
