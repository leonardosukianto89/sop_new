using System.ComponentModel.DataAnnotations;
using SOPMODEL.Entities;

namespace SOP.Pages.Users;

public sealed class UserInputModel
{
    public Guid Id { get; set; }

    [Required(ErrorMessage = "Username wajib diisi.")]
    [RegularExpression("^[a-zA-Z0-9._-]+$", ErrorMessage = "Username hanya boleh berisi huruf, angka, titik, garis bawah, dan strip.")]
    [MaxLength(100)]
    public string Username { get; set; } = string.Empty;

    [Required(ErrorMessage = "Email wajib diisi.")]
    [EmailAddress(ErrorMessage = "Format email tidak valid.")]
    [MaxLength(254)]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Nama lengkap wajib diisi.")]
    [MaxLength(200)]
    public string FullName { get; set; } = string.Empty;

    [MaxLength(50)]
    public string? Phone { get; set; }

    public string Status { get; set; } = UserStatuses.Invited;
    public string? PreferredLanguage { get; set; }
    public string? PreferredTimezone { get; set; }
    public Guid? DefaultCompanyId { get; set; }
    public Guid? DefaultBranchId { get; set; }
    public Guid? DefaultWarehouseId { get; set; }
    public bool MustChangePassword { get; set; }

    [MaxLength(500)]
    public string? InternalNote { get; set; }

    public bool IsBuiltinAdmin { get; set; }
    public Guid? PrimaryRoleId { get; set; }
    public List<Guid> SelectedRoleIds { get; set; } = [];
    public string SetupMethod { get; set; } = "Invite";

    [DataType(DataType.Password)]
    public string? InitialPassword { get; set; }
}

public sealed record UserRoleOption(Guid Id, string Code, string Name, bool IsSystem);
public sealed record UserCompanyOption(Guid Id, string Code, string Name);
public sealed record UserBranchOption(Guid Id, Guid CompanyId, string Code, string Name);
public sealed record UserWarehouseOption(Guid Id, Guid BranchId, string Code, string Name);

public sealed class UserFormViewModel
{
    public required UserInputModel Input { get; init; }
    public required IReadOnlyList<UserRoleOption> Roles { get; init; }
    public IReadOnlyList<UserCompanyOption> Companies { get; init; } = [];
    public IReadOnlyList<UserBranchOption> Branches { get; init; } = [];
    public IReadOnlyList<UserWarehouseOption> Warehouses { get; init; } = [];
    public bool IsCreate { get; init; }
}
