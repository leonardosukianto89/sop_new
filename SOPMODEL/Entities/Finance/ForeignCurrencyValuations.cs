using System.ComponentModel.DataAnnotations;

namespace SOPMODEL.Entities.Finance;

public sealed class FxFinanceConfiguration
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid CompanyId { get; set; }
    public Guid BaseCurrencyId { get; set; }
    public Guid GainAccountId { get; set; }
    public Guid LossAccountId { get; set; }
    public Guid OpeningEquityAccountId { get; set; }
    public Guid LastRequestId { get; set; }
    [MaxLength(64)] public string LastRequestHash { get; set; } = "";
    public Guid UpdatedBy { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public long Version { get; set; } = 1;
}

/// <summary>A source-backed monetary opening, approved and posted through its ordinary journal.</summary>
public sealed class ForeignCurrencyOpening : ICompanyTransaction
{
    public Guid? CompanyId { get; set; }
    public Guid Id { get; set; } = Guid.NewGuid();
    [MaxLength(40)] public string Number { get; set; } = "";
    public Guid BranchId { get; set; }
    public Guid BusinessPartnerId { get; set; }
    public Guid CurrencyId { get; set; }
    public Guid BaseCurrencyId { get; set; }
    [MaxLength(10)] public string Side { get; set; } = "AR";
    public DateOnly DocumentDate { get; set; }
    public DateOnly DueDate { get; set; }
    public decimal ForeignAmount { get; set; }
    public Guid? ExchangeRateId { get; set; }
    public long ExchangeRateVersion { get; set; }
    public decimal RateSnapshot { get; set; }
    public decimal OriginalBaseAmount { get; set; }
    public Guid ControlAccountId { get; set; }
    public Guid EquityAccountId { get; set; }
    public Guid JournalEntryId { get; set; }
    // Reserved on creation; the matching OpenItem is created only at posting.
    public Guid OpenItemId { get; set; } = Guid.NewGuid();
    public Guid RequestId { get; set; }
    [MaxLength(64)] public string RequestHash { get; set; } = "";
    [MaxLength(500)] public string Description { get; set; } = "";
    public Guid? ReversalJournalEntryId { get; set; }
    public DateOnly? ReversalDate { get; set; }
    public Guid? ReversalRequestId { get; set; }
    [MaxLength(64)] public string? ReversalRequestHash { get; set; }
    [MaxLength(500)] public string? ReversalReason { get; set; }
    public Guid CreatedBy { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public long Version { get; set; } = 1;
}

/// <summary>One dated currency/branch preview. Its monetary and rate snapshots are immutable.</summary>
public sealed class FxValuationRun : ICompanyTransaction
{
    public Guid? CompanyId { get; set; }
    public Guid Id { get; set; } = Guid.NewGuid();
    [MaxLength(40)] public string Number { get; set; } = "";
    public Guid BranchId { get; set; }
    public Guid CurrencyId { get; set; }
    public Guid BaseCurrencyId { get; set; }
    public DateOnly ValuationDate { get; set; }
    public Guid ExchangeRateId { get; set; }
    public long ExchangeRateVersion { get; set; }
    public int RateRevisionNo { get; set; }
    public decimal ClosingRate { get; set; }
    public Guid GainAccountId { get; set; }
    public Guid LossAccountId { get; set; }
    public Guid PreviewRequestId { get; set; }
    [MaxLength(64)] public string PreviewRequestHash { get; set; } = "";
    [MaxLength(64)] public string SnapshotHash { get; set; } = "";
    public Guid? JournalEntryId { get; set; }
    public Guid? GenerateRequestId { get; set; }
    [MaxLength(64)] public string? GenerateRequestHash { get; set; }
    public Guid? ReversalJournalEntryId { get; set; }
    public DateOnly? ReversalDate { get; set; }
    public Guid? ReversalRequestId { get; set; }
    [MaxLength(64)] public string? ReversalRequestHash { get; set; }
    [MaxLength(500)] public string? ReversalReason { get; set; }
    public Guid CreatedBy { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public long Version { get; set; } = 1;
}

public sealed class FxValuationLine
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid FxValuationRunId { get; set; }
    public int LineNumber { get; set; }
    public Guid OpenItemId { get; set; }
    public long OpenItemVersion { get; set; }
    public Guid BusinessPartnerId { get; set; }
    public Guid SourceJournalEntryId { get; set; }
    public Guid ControlAccountId { get; set; }
    [MaxLength(10)] public string Side { get; set; } = "AR";
    public int ControlSign { get; set; } = 1;
    public decimal ForeignOutstanding { get; set; }
    public decimal BaseCarryingBefore { get; set; }
    public decimal TranslatedBase { get; set; }
    public decimal BaseDelta { get; set; }
    [MaxLength(64)] public string SettlementHistoryHash { get; set; } = "";
    [MaxLength(64)] public string CarryingHistoryHash { get; set; } = "";
}
