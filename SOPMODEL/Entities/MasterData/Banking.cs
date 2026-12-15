using System.ComponentModel.DataAnnotations;

namespace SOPMODEL.Entities.MasterData;

public static class BankTypes
{
    public const string Commercial = "Commercial";
    public const string Rural = "Rural";
    public const string Digital = "Digital";
    public const string Central = "Central";
    public const string Other = "Other";

    public static readonly string[] All =
    [
        Commercial,
        Rural,
        Digital,
        Central,
        Other
    ];
}

public static class BankAccountPurposes
{
    public const string Receipt = "Receipt";
    public const string Payment = "Payment";
    public const string Both = "Both";

    public static readonly string[] All = [Receipt, Payment, Both];

    public static bool Supports(string purpose, string direction) =>
        purpose == Both || purpose == direction;
}

public static class BankAccountDirections
{
    public const string Receipt = "Receipt";
    public const string Payment = "Payment";

    public static readonly string[] All = [Receipt, Payment];
}

public static class BankAccountVerificationStatuses
{
    public const string Unverified = "Unverified";
    public const string Pending = "Pending";
    public const string Verified = "Verified";
    public const string Rejected = "Rejected";

    public static readonly string[] All =
    [
        Unverified,
        Pending,
        Verified,
        Rejected
    ];
}

public sealed class Bank
{
    public Guid Id { get; set; } = Guid.NewGuid();

    [MaxLength(50)]
    public string Code { get; set; } = string.Empty;

    [MaxLength(100)]
    public string? ReferenceCode { get; set; }

    [MaxLength(30)]
    public string BankCode { get; set; } = string.Empty;

    [MaxLength(200)]
    public string Name { get; set; } = string.Empty;

    [MaxLength(100)]
    public string? ShortName { get; set; }

    [MaxLength(30)]
    public string BankType { get; set; } = BankTypes.Commercial;

    [MaxLength(2)]
    public string CountryCode { get; set; } = "ID";

    [MaxLength(20)]
    public string? SwiftBic { get; set; }

    [MaxLength(255)]
    public string? Website { get; set; }

    public Guid? LogoAttachmentId { get; set; }
    public Guid? MergedIntoBankId { get; set; }
    public bool IsActive { get; set; } = true;

    [MaxLength(2000)]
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

public sealed class PartnerBankAccount
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid BusinessPartnerId { get; set; }

    [MaxLength(50)]
    public string Code { get; set; } = string.Empty;

    [MaxLength(100)]
    public string? ReferenceCode { get; set; }

    public Guid BankId { get; set; }

    [MaxLength(150)]
    public string? BankBranchName { get; set; }

    public byte[] AccountNumberEncrypted { get; set; } = [];

    [MaxLength(100)]
    public string EncryptionKeyReference { get; set; } = string.Empty;

    [MaxLength(64)]
    public string AccountNumberHash { get; set; } = string.Empty;

    [MaxLength(4)]
    public string AccountNumberLast4 { get; set; } = string.Empty;

    [MaxLength(200)]
    public string AccountHolderName { get; set; } = string.Empty;

    public Guid CurrencyId { get; set; }

    [MaxLength(20)]
    public string? SwiftBic { get; set; }

    [MaxLength(20)]
    public string Purpose { get; set; } = BankAccountPurposes.Both;

    [MaxLength(20)]
    public string VerificationStatus { get; set; } =
        BankAccountVerificationStatuses.Unverified;

    public DateTime? VerifiedAt { get; set; }
    public Guid? VerifiedBy { get; set; }
    public bool IsActive { get; set; } = true;

    [MaxLength(2000)]
    public string? InternalNote { get; set; }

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

public sealed class PartnerBankAccountPrimary
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid BusinessPartnerId { get; set; }
    public Guid CurrencyId { get; set; }

    [MaxLength(20)]
    public string Direction { get; set; } = BankAccountDirections.Payment;

    public Guid PartnerBankAccountId { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public Guid CreatedBy { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public Guid UpdatedBy { get; set; }
    public long Version { get; set; } = 1;
}
