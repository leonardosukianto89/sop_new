using System.Security.Claims;

namespace SOPAPPLICATION.Sales;

public sealed record CreateSalesInvoiceCommand(
    Guid BranchId,
    DateOnly InvoiceDate,
    DateOnly DueDate,
    decimal FreightAmount,
    string? Note,
    string? IdempotencyKey,
    IReadOnlyList<CreateSalesInvoiceLineCommand> Lines,
    IReadOnlyList<Guid>? TaxCodeIds = null);

public sealed record CreateSalesInvoiceLineCommand(
    Guid SalesOrderLineId,
    decimal Quantity,
    string? Note,
    IReadOnlyList<Guid>? SerialUnitIds = null);

public sealed record UpdateSalesInvoiceDetailsCommand(
    Guid SalesInvoiceId,
    DateOnly InvoiceDate,
    DateOnly DueDate,
    decimal FreightAmount,
    string? Note,
    long BaseVersion);

public sealed record ApproveSalesInvoiceCommand(
    Guid SalesInvoiceId,
    long BaseVersion);

public sealed record CancelSalesInvoiceCommand(
    Guid SalesInvoiceId,
    string Reason,
    long BaseVersion);

public sealed record SalesInvoiceResult(
    bool Succeeded,
    Guid? Id = null,
    string? Number = null,
    long? Version = null,
    IReadOnlyList<string>? Errors = null)
{
    public static SalesInvoiceResult Success(
        Guid id,
        string number,
        long version) =>
        new(true, id, number, version);

    public static SalesInvoiceResult Failure(params string[] errors) =>
        new(false, null, null, null, errors);
}

public interface ISalesInvoiceService
{
    Task<SalesInvoiceResult> CreateDirectAsync(CreateDirectSalesInvoiceCommand command,
        ClaimsPrincipal principal, CancellationToken cancellationToken = default);

    Task<SalesInvoiceResult> CreateAsync(
        CreateSalesInvoiceCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default);

    Task<SalesInvoiceResult> UpdateDetailsAsync(
        UpdateSalesInvoiceDetailsCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default);

    Task<SalesInvoiceResult> ApproveAsync(
        ApproveSalesInvoiceCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default);

    Task<SalesInvoiceResult> CancelAsync(
        CancelSalesInvoiceCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default);
}
