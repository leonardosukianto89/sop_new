using System.ComponentModel.DataAnnotations;

namespace SOPMODEL.Entities.Finance;

public static class PaymentMethodTypes
{
    public const string Cash = "Cash";
    public const string BankTransfer = "BankTransfer";
    public const string Card = "Card";
    public const string VirtualAccount = "VirtualAccount";
    public const string ChequeGiro = "ChequeGiro";
    public const string PaymentGateway = "PaymentGateway";
    public const string Clearing = "Clearing";
    public const string WriteOff = "WriteOff";
    public const string Refund = "Refund";
    public const string Other = "Other";

    public static readonly string[] All =
    [
        Cash, BankTransfer, Card, VirtualAccount, ChequeGiro,
        PaymentGateway, Clearing, WriteOff, Refund, Other
    ];
}

public static class OpenItemTypes
{
    public const string Receivable = "Receivable";
    public const string Payable = "Payable";
    public const string CustomerAdvance = "CustomerAdvance";
    public const string SupplierAdvance = "SupplierAdvance";
    public const string CreditNote = "CreditNote";
    public const string DebitNote = "DebitNote";
    public const string WriteOffCounterpart = "WriteOffCounterpart";

    public static readonly string[] All =
    [
        Receivable, Payable, CustomerAdvance, SupplierAdvance,
        CreditNote, DebitNote, WriteOffCounterpart
    ];
}

public static class OpenItemStatuses
{
    public const string Open = "Open";
    public const string PartiallySettled = "PartiallySettled";
    public const string Settled = "Settled";
    public const string OnHold = "OnHold";
    public const string Cancelled = "Cancelled";

    public static readonly string[] All =
    [
        Open, PartiallySettled, Settled, OnHold, Cancelled
    ];
}

public static class PaymentDirections
{
    public const string Inbound = "Inbound";
    public const string Outbound = "Outbound";
    public const string Transfer = "Transfer";
    public const string Refund = "Refund";
    public const string Advance = "Advance";

    public static readonly string[] All =
    [
        Inbound, Outbound, Transfer, Refund, Advance
    ];
}

public static class PaymentStatuses
{
    public const string Draft = "Draft";
    public const string PendingApproval = "PendingApproval";
    public const string Approved = "Approved";
    public const string Posted = "Posted";
    public const string Cancelled = "Cancelled";
    public const string Reversed = "Reversed";

    public static readonly string[] All =
    [
        Draft, PendingApproval, Approved, Posted, Cancelled, Reversed
    ];
}

public static class PaymentInstrumentStatuses
{
    public const string Received = "Received";
    public const string Deposited = "Deposited";
    public const string Cleared = "Cleared";
    public const string Bounced = "Bounced";
    public const string Cancelled = "Cancelled";

    public static readonly string[] All =
    [
        Received, Deposited, Cleared, Bounced, Cancelled
    ];
}

public sealed class PaymentMethod
{
    public Guid Id { get; set; } = Guid.NewGuid();

    [MaxLength(30)]
    public string Code { get; set; } = string.Empty;

    [MaxLength(50)]
    public string? ReferenceCode { get; set; }

    [MaxLength(200)]
    public string Name { get; set; } = string.Empty;

    [MaxLength(30)]
    public string MethodType { get; set; } = PaymentMethodTypes.BankTransfer;

    public bool SupportsInbound { get; set; } = true;
    public bool SupportsOutbound { get; set; } = true;
    public bool RequiresBankAccount { get; set; }
    public bool RequiresInstrument { get; set; }
    public bool SupportsGateway { get; set; }
    public int ClearingDays { get; set; }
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

public sealed class OpenItem : ICompanyTransaction
{
    public Guid? CompanyId { get; set; }
    public Guid Id { get; set; } = Guid.NewGuid();

    [MaxLength(40)]
    public string Number { get; set; } = string.Empty;

    [MaxLength(30)]
    public string ItemType { get; set; } = OpenItemTypes.Receivable;

    public Guid BranchId { get; set; }
    public Guid BusinessPartnerId { get; set; }
    public Guid CurrencyId { get; set; }

    [MaxLength(50)]
    public string SourceType { get; set; } = "DemoInvoice";

    public Guid? SourceId { get; set; }

    [MaxLength(70)]
    public string SourceNumber { get; set; } = string.Empty;

    public DateOnly DocumentDate { get; set; } = DateOnly.FromDateTime(DateTime.UtcNow);
    public DateOnly DueDate { get; set; } = DateOnly.FromDateTime(DateTime.UtcNow);
    public decimal OriginalAmount { get; set; }
    public decimal SettledAmount { get; set; }
    public decimal NonCashSettledAmount { get; set; }
    public decimal OutstandingAmount => OriginalAmount - SettledAmount;

    [MaxLength(30)]
    public string Status { get; set; } = OpenItemStatuses.Open;

    [MaxLength(1000)]
    public string? Note { get; set; }

    public string CustomData { get; set; } = "{}";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public Guid? CreatedBy { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public Guid? UpdatedBy { get; set; }
    public long Version { get; set; } = 1;
}

public sealed class Payment : ICompanyTransaction
{
    public Guid? CompanyId { get; set; }
    public Guid Id { get; set; } = Guid.NewGuid();

    [MaxLength(40)]
    public string Number { get; set; } = string.Empty;

    [MaxLength(30)]
    public string Direction { get; set; } = PaymentDirections.Inbound;

    [MaxLength(10)] public string? BalanceSide { get; set; }
    public bool IsCashInbound => Direction == PaymentDirections.Inbound || Direction == PaymentDirections.Advance && BalanceSide == "Customer" || Direction == PaymentDirections.Refund && BalanceSide == "Supplier";

    public Guid BranchId { get; set; }
    public Guid? BusinessPartnerId { get; set; }
    public Guid CurrencyId { get; set; }
    public Guid PaymentMethodId { get; set; }
    public Guid? CashBankAccountId { get; set; }
    public Guid? PartnerBankAccountId { get; set; }
    public DateOnly TransactionDate { get; set; } = DateOnly.FromDateTime(DateTime.UtcNow);
    public DateOnly ValueDate { get; set; } = DateOnly.FromDateTime(DateTime.UtcNow);
    public decimal Amount { get; set; }
    public decimal AppliedAmount { get; set; }
    public decimal FeeAmount { get; set; }
    public decimal WithholdingAmount { get; set; }
    public decimal NetPaymentAmount => Amount - WithholdingAmount;
    public decimal CashAmount => IsCashInbound ? NetPaymentAmount - FeeAmount : NetPaymentAmount + FeeAmount;
    [MaxLength(80)] public string? SequenceReference { get; set; }
    public decimal UnappliedAmount => Amount - AppliedAmount;
    public decimal ExchangeRateSnapshot { get; set; } = 1m;

    [MaxLength(70)]
    public string? ReferenceNumber { get; set; }

    [MaxLength(30)]
    public string Status { get; set; } = PaymentStatuses.Draft;

    [MaxLength(120)]
    public string? IdempotencyKey { get; set; }

    [MaxLength(1000)]
    public string? Note { get; set; }

    public string CustomData { get; set; } = "{}";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public Guid? CreatedBy { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public Guid? UpdatedBy { get; set; }
    public DateTime? SubmittedAt { get; set; }
    public Guid? SubmittedBy { get; set; }
    public DateTime? ApprovedAt { get; set; }
    public Guid? ApprovedBy { get; set; }
    public DateTime? CancelledAt { get; set; }
    public Guid? CancelledBy { get; set; }
    public DateTime? PostedAt { get; set; }
    public Guid? PostedBy { get; set; }
    public Guid? ReversalOfPaymentId { get; set; }
    public Guid? ReversalPaymentId { get; set; }
    public Guid? ReversalJournalEntryId { get; set; }
    public DateOnly? ReversalDate { get; set; }
    [MaxLength(500)] public string? ReversalReason { get; set; }
    public DateTime? ReversedAt { get; set; }
    public Guid? ReversedBy { get; set; }
    public long Version { get; set; } = 1;
}

public sealed class PaymentAllocation
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid PaymentId { get; set; }
    public int LineNumber { get; set; }
    public Guid OpenItemId { get; set; }
    public decimal Amount { get; set; }
    public decimal WithholdingAmount { get; set; }
    public decimal NetCashAllocationAmount => Amount - WithholdingAmount;
    public decimal FeeAmount { get; set; }
    [MaxLength(80)] public string? SequenceReference { get; set; }
    [MaxLength(80)] public string? MethodReference { get; set; }
    [MaxLength(100)] public string? ReferenceNumber { get; set; }
    public decimal DiscountAmount { get; set; }
    public decimal WriteOffAmount { get; set; }
    public decimal RealizedFxGainLoss { get; set; }
    public decimal ExchangeRateSnapshot { get; set; } = 1m;

    [MaxLength(500)]
    public string? Note { get; set; }

    public bool IsDeleted { get; set; }
    public DateTime? DeletedAt { get; set; }
    public Guid? DeletedBy { get; set; }
    public Guid ArchiveKey { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public Guid? CreatedBy { get; set; }
    public long Version { get; set; } = 1;
}

public sealed class PaymentInstrument : ICompanyTransaction
{
    public Guid? CompanyId { get; set; }
    public Guid? BranchId { get; set; }
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid PaymentId { get; set; }

    [MaxLength(30)]
    public string InstrumentType { get; set; } = PaymentMethodTypes.ChequeGiro;

    [MaxLength(100)]
    public string InstrumentNumber { get; set; } = string.Empty;

    public Guid? BankId { get; set; }
    public DateOnly IssueDate { get; set; } = DateOnly.FromDateTime(DateTime.UtcNow);
    public DateOnly DueDate { get; set; } = DateOnly.FromDateTime(DateTime.UtcNow);
    public decimal Amount { get; set; }

    [MaxLength(30)]
    public string Status { get; set; } = PaymentInstrumentStatuses.Received;
    public DateOnly? DepositedDate { get; set; }
    public DateOnly? ClearedDate { get; set; }
    public DateOnly? BouncedDate { get; set; }

    [MaxLength(500)]
    public string? Note { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public Guid? CreatedBy { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public Guid? UpdatedBy { get; set; }
    public long Version { get; set; } = 1;
}
