using System.Security.Claims;
using System.Text.Json.Serialization;

namespace SOPAPPLICATION.Sales;

public sealed record DirectSalesLineCommand(Guid ProductId, Guid? UnitOfMeasureId,
    decimal Quantity, decimal DiscountPercent, decimal TaxPercent,
    IReadOnlyList<Guid>? SerialUnitIds = null, Guid? StockLotSerialId = null);

public sealed record CreateDirectSalesOrderCommand(Guid CustomerId, Guid CurrencyId,
    Guid? SalesPriceListId, Guid? PaymentTermId, Guid? WarehouseId, DateOnly OrderDate,
    decimal ExchangeRate, string? Notes, string? IdempotencyKey, IReadOnlyList<DirectSalesLineCommand> Lines,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] Guid? BranchId = null);

public sealed record CreateDirectSalesInvoiceCommand(Guid BranchId, Guid CustomerId, Guid CurrencyId,
    Guid? SalesPriceListId, Guid? PaymentTermId, Guid? WarehouseId,
    DateOnly InvoiceDate, DateOnly DueDate, decimal ExchangeRate, decimal FreightAmount,
    string? Note, string? IdempotencyKey, IReadOnlyList<DirectSalesLineCommand> Lines,
    IReadOnlyList<Guid>? TaxCodeIds = null);
