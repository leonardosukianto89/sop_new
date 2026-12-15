using System.Security.Claims;

namespace SOPAPPLICATION.Purchasing;

public sealed record CreatePurchaseRequestCommand(
    Guid BranchId,
    Guid DepartmentId,
    Guid? WarehouseId,
    Guid CurrencyId,
    Guid? RequesterUserId,
    DateOnly RequestDate,
    DateOnly RequiredDate,
    string? SourceType,
    string? SourceReference,
    string? Note,
    string? IdempotencyKey,
    IReadOnlyCollection<Guid>? SalesOrderIds = null);

public sealed record AddPurchaseRequestLineCommand(
    Guid PurchaseRequestId,
    Guid ProductId,
    string NeedType,
    string Uom,
    decimal RequestedQuantity,
    DateOnly? RequiredDate,
    Guid? SuggestedSupplierId,
    decimal EstimatedUnitPrice,
    string? Note);

public sealed record CreatePurchaseOrderFromRequestCommand(
    Guid PurchaseRequestId,
    Guid SupplierId,
    Guid? PaymentTermId,
    DateOnly OrderDate,
    DateOnly RequiredDate,
    decimal ExchangeRateSnapshot,
    decimal FreightAmount,
    string? Note,
    string? IdempotencyKey,
    IReadOnlyList<CreatePurchaseOrderLineFromRequestCommand> Lines,
    IReadOnlyList<Guid>? AdditionalPurchaseRequestIds = null,
    Guid? CurrencyId = null);

public sealed record CreatePurchaseOrderLineFromRequestCommand(
    Guid PurchaseRequestLineId,
    decimal Quantity,
    decimal UnitPrice,
    decimal DiscountAmount,
    decimal TaxAmount,
    string? Note);

public sealed record CreateDirectPurchaseOrderCommand(
    Guid SupplierId, Guid BranchId, Guid DepartmentId, Guid? WarehouseId,
    Guid CurrencyId, Guid? PaymentTermId, DateOnly OrderDate, DateOnly RequiredDate,
    decimal ExchangeRateSnapshot, decimal FreightAmount, string? Note,
    string? IdempotencyKey, IReadOnlyList<DirectPurchaseOrderLineCommand> Lines);

public sealed record AddDirectPurchaseOrderLineCommand(Guid PurchaseOrderId, long ExpectedVersion, DirectPurchaseOrderLineCommand Line);

public sealed record DirectPurchaseOrderLineCommand(
    Guid ProductId, decimal Quantity, decimal UnitPrice,
    decimal DiscountAmount, decimal TaxAmount, string? Note = null);

public sealed record CreatePurchaseReceiptCommand(
    Guid PurchaseOrderId,
    string ReceiptType,
    DateOnly ReceiptDate,
    string? Note,
    string? IdempotencyKey,
    IReadOnlyList<CreatePurchaseReceiptLineCommand> Lines)
{
    public bool SaveAsDraft { get; init; }
    public Guid? DraftId { get; init; }
    public long DraftVersion { get; init; }
}

public sealed record CreatePurchaseReceiptLineCommand(
    Guid PurchaseOrderLineId,
    decimal ReceivedQuantity,
    decimal AcceptedQuantity,
    decimal RejectedQuantity,
    decimal UnitCost,
    string? TrackingSnapshotJson,
    string? Note,
    string? Shelf = null,
    IReadOnlyList<SOPAPPLICATION.Inventory.ReceivedSerialUnit>? SerialUnits = null)
{
    public SOPAPPLICATION.Inventory.SerialEntryFormat DraftSerialFormat { get; init; }
    public string? DraftSerialText { get; init; }
}

public sealed record PurchaseReceiptDraftData(IReadOnlyList<CreatePurchaseReceiptLineCommand> Lines);

public sealed record CreateSupplierInvoiceCommand(
    Guid PurchaseOrderId,
    string SupplierInvoiceNumber,
    DateOnly InvoiceDate,
    DateOnly DueDate,
    decimal FreightAmount,
    string? Note,
    string? IdempotencyKey,
    IReadOnlyList<CreateSupplierInvoiceLineCommand> Lines,
    IReadOnlyList<Guid>? TaxCodeIds = null);

public sealed record CreateSupplierInvoiceLineCommand(
    Guid PurchaseOrderLineId,
    Guid? PurchaseReceiptLineId,
    decimal Quantity,
    decimal UnitPrice,
    decimal TaxAmount,
    string? Note,
    IReadOnlyList<Guid>? SerialUnitIds = null);

public sealed record PurchasingResult(
    bool Succeeded,
    Guid? Id = null,
    string? Number = null,
    IReadOnlyList<string>? Errors = null)
{
    public static PurchasingResult Success(Guid id, string number) =>
        new(true, id, number);

    public static PurchasingResult Failure(params string[] errors) =>
        new(false, null, null, errors);
}

public interface IPurchasingService
{
    Task<PurchasingResult> AddDirectPurchaseOrderLineAsync(AddDirectPurchaseOrderLineCommand command, ClaimsPrincipal principal, CancellationToken cancellationToken = default);

    Task<PurchasingResult> CreateDirectPurchaseOrderAsync(
        CreateDirectPurchaseOrderCommand command, ClaimsPrincipal principal,
        CancellationToken cancellationToken = default);

    Task<PurchasingResult> CreatePurchaseRequestAsync(
        CreatePurchaseRequestCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default);

    Task<PurchasingResult> AddPurchaseRequestLineAsync(
        AddPurchaseRequestLineCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default);

    Task<PurchasingResult> SubmitPurchaseRequestAsync(
        Guid purchaseRequestId,
        long baseVersion,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default);

    Task<PurchasingResult> ApprovePurchaseRequestAsync(
        Guid purchaseRequestId,
        long baseVersion,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default);

    Task<PurchasingResult> CreatePurchaseOrderFromRequestAsync(
        CreatePurchaseOrderFromRequestCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default);

    Task<PurchasingResult> ApprovePurchaseOrderAsync(
        Guid purchaseOrderId,
        long baseVersion,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default);

    Task<PurchasingResult> CreatePurchaseReceiptAsync(
        CreatePurchaseReceiptCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default);

    Task<PurchasingResult> CreateSupplierInvoiceAsync(
        CreateSupplierInvoiceCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default);

    Task<PurchasingResult> ApproveSupplierInvoiceAsync(
        Guid supplierInvoiceId,
        long baseVersion,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default);
}
