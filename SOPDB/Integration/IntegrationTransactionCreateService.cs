using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using SOPAPPLICATION.Finance;
using SOPAPPLICATION.Integration;
using SOPAPPLICATION.Purchasing;
using SOPAPPLICATION.Sales;
using SOPDB.Persistence;
using SOPDB.Security;

namespace SOPDB.Integration;

public sealed class IntegrationTransactionCreateService(
    ApplicationDbContext db,
    IPaymentService payments,
    IPurchasingService purchasing,
    IQuotationService quotations,
    ISalesOrderService salesOrders,
    ISalesInvoiceService salesInvoices,
    IIntegrationTransactionReadService reader,
    ILogger<IntegrationTransactionCreateService>? logger = null) : IIntegrationTransactionCreateService
{
    public async Task<IntegrationTransactionCreateResult> CreateAsync(
        IntegrationTransactionCreateCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default)
    {
        var documentType = NormalizeDocumentType(command.DocumentType);
        try
        {
        return documentType switch
        {
            "payments" => await CreatePaymentAsync(
                command,
                principal,
                cancellationToken),
            "purchase-requests" => await CreatePurchaseRequestAsync(
                command,
                principal,
                cancellationToken),
            "purchase-orders" => await CreatePurchaseOrderAsync(
                command,
                principal,
                cancellationToken),
            "purchase-receipts" => await CreatePurchaseReceiptAsync(
                command,
                principal,
                cancellationToken),
            "supplier-invoices" => await CreateSupplierInvoiceAsync(
                command,
                principal,
                cancellationToken),
            "quotations" => await CreateQuotationAsync(
                command,
                principal,
                cancellationToken),
            "sales-orders" => await CreateSalesOrderAsync(
                command,
                principal,
                cancellationToken),
            "sales-invoices" => await CreateSalesInvoiceAsync(
                command,
                principal,
                cancellationToken),
            "" => IntegrationTransactionCreateResult.Failure(
                400,
                null,
                "missing_document_type",
                "Document type transaksi wajib diisi."),
            _ => IntegrationTransactionCreateResult.Failure(
                404,
                null,
                "unsupported_document_type",
                "Create API untuk document type ini belum didukung.")
        };
        }
        catch (Exception exception) when (exception is not OperationCanceledException && !DatabaseFailure.IsRetryable(exception) &&
            !(DatabaseFailure.IsUniqueViolation(exception) && db.Database.CurrentTransaction is not null))
        {
            logger?.LogError(exception, "Integration transaction creation failed for {DocumentType}", documentType);
            var conflict = DatabaseFailure.IsUniqueViolation(exception);
            return IntegrationTransactionCreateResult.Failure(conflict ? 409 : 500, null,
                conflict ? "transaction_conflict" : "transaction_failed",
                conflict ? "Dokumen atau idempotency key sudah digunakan. Muat ulang lalu coba kembali." : "Transaksi gagal disimpan. Administrator dapat memeriksa log.");
        }
    }

    private async Task<IntegrationTransactionCreateResult> CreatePaymentAsync(
        IntegrationTransactionCreateCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(command.Direction))
        {
            return Invalid(PermissionResources.Payment, "direction wajib diisi.");
        }
        var required = Require(
            PermissionResources.Payment,
            ("branchId", command.BranchId),
            ("currencyId", command.CurrencyId),
            ("paymentMethodId", command.PaymentMethodId));
        if (required is not null)
        {
            return required;
        }
        if (!command.TransactionDate.HasValue)
        {
            return Invalid(PermissionResources.Payment, "transactionDate wajib diisi.");
        }
        if (!command.ValueDate.HasValue)
        {
            return Invalid(PermissionResources.Payment, "valueDate wajib diisi.");
        }
        if (!command.Amount.HasValue)
        {
            return Invalid(PermissionResources.Payment, "amount wajib diisi.");
        }

        var result = await payments.CreateAsync(
            new CreatePaymentCommand(
                command.Direction,
                command.BranchId!.Value,
                command.BusinessPartnerId,
                command.CurrencyId!.Value,
                command.PaymentMethodId!.Value,
                command.CashBankAccountId,
                command.PartnerBankAccountId,
                command.TransactionDate.Value,
                command.ValueDate.Value,
                command.Amount.Value,
                command.ExchangeRateSnapshot ?? 1m,
                command.ReferenceNumber,
                command.Note,
                command.IdempotencyKey),
            principal,
            cancellationToken);
        return await CompleteAsync(
            result.Succeeded,
            PermissionResources.Payment,
            "payments",
            result.Id,
            result.Number,
            result.Errors,
            command.Fields,
            principal,
            cancellationToken);
    }

    private async Task<IntegrationTransactionCreateResult> CreateQuotationAsync(
        IntegrationTransactionCreateCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken)
    {
        var required = Require(
            PermissionResources.Quotation,
            ("opportunityId", command.OpportunityId));
        if (required is not null)
        {
            return required;
        }
        if (!command.QuotationDate.HasValue)
        {
            return Invalid(PermissionResources.Quotation, "quotationDate wajib diisi.");
        }
        if (!command.ValidUntil.HasValue)
        {
            return Invalid(PermissionResources.Quotation, "validUntil wajib diisi.");
        }
        if (!command.ExchangeRate.HasValue || command.ExchangeRate.Value <= 0m)
        {
            return Invalid(PermissionResources.Quotation, "exchangeRate wajib lebih besar dari 0.");
        }

        var result = await quotations.CreateAsync(
            new CreateQuotationCommand(
                command.OpportunityId!.Value,
                command.SalesPriceListId,
                command.PaymentTermId,
                command.QuotationDate.Value,
                command.ValidUntil.Value,
                command.ExchangeRate.Value,
                command.Notes ?? command.Note,
                command.TermsAndConditions,
                command.IdempotencyKey),
            principal,
            cancellationToken);
        return await CompleteAsync(
            result.Succeeded,
            PermissionResources.Quotation,
            "quotations",
            result.Id,
            result.Number,
            result.Errors,
            command.Fields,
            principal,
            cancellationToken);
    }

    private async Task<IntegrationTransactionCreateResult> CreateSalesOrderAsync(
        IntegrationTransactionCreateCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken)
    {
        var required = Require(
            PermissionResources.SalesOrder,
            ("quotationId", command.QuotationId));
        if (required is not null)
        {
            return required;
        }
        if (!command.OrderDate.HasValue)
        {
            return Invalid(PermissionResources.SalesOrder, "orderDate wajib diisi.");
        }
        if (command.Quantities is null || command.Quantities.Count == 0)
        {
            return Invalid(PermissionResources.SalesOrder, "quantities wajib diisi.");
        }

        var result = await salesOrders.CreateFromQuotationAsync(
            new CreateSalesOrderFromQuotationCommand(
                command.QuotationId!.Value,
                command.OrderDate.Value,
                command.WarehouseId,
                command.Quantities,
                command.Notes ?? command.Note,
                command.IdempotencyKey),
            principal,
            cancellationToken);
        return await CompleteAsync(
            result.Succeeded,
            PermissionResources.SalesOrder,
            "sales-orders",
            result.Id,
            result.Number,
            result.Errors,
            command.Fields,
            principal,
            cancellationToken);
    }

    private async Task<IntegrationTransactionCreateResult> CreateSalesInvoiceAsync(
        IntegrationTransactionCreateCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken)
    {
        var required = Require(
            PermissionResources.SalesInvoice,
            ("branchId", command.BranchId));
        if (required is not null)
        {
            return required;
        }
        if (!command.InvoiceDate.HasValue)
        {
            return Invalid(PermissionResources.SalesInvoice, "invoiceDate wajib diisi.");
        }
        if (!command.DueDate.HasValue)
        {
            return Invalid(PermissionResources.SalesInvoice, "dueDate wajib diisi.");
        }
        if (command.FreightAmount is < 0m)
        {
            return Invalid(PermissionResources.SalesInvoice, "freightAmount tidak boleh negatif.");
        }
        if (command.Quantities is null || command.Quantities.Count == 0)
        {
            return Invalid(PermissionResources.SalesInvoice, "quantities wajib diisi.");
        }

        var result = await salesInvoices.CreateAsync(
            new CreateSalesInvoiceCommand(
                command.BranchId!.Value,
                command.InvoiceDate.Value,
                command.DueDate.Value,
                command.FreightAmount ?? 0m,
                command.Notes ?? command.Note,
                command.IdempotencyKey,
                command.Quantities
                    .Select(line => new CreateSalesInvoiceLineCommand(
                        line.Key,
                        line.Value,
                        null))
                    .ToArray()),
            principal,
            cancellationToken);
        return await CompleteAsync(
            result.Succeeded,
            PermissionResources.SalesInvoice,
            "sales-invoices",
            result.Id,
            result.Number,
            result.Errors,
            command.Fields,
            principal,
            cancellationToken);
    }

    private async Task<IntegrationTransactionCreateResult> CreatePurchaseRequestAsync(
        IntegrationTransactionCreateCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken)
    {
        var required = Require(
            PermissionResources.Purchasing,
            ("branchId", command.BranchId),
            ("departmentId", command.DepartmentId),
            ("currencyId", command.CurrencyId));
        if (required is not null)
        {
            return required;
        }
        if (!command.RequestDate.HasValue)
        {
            return Invalid(PermissionResources.Purchasing, "requestDate wajib diisi.");
        }
        if (!command.RequiredDate.HasValue)
        {
            return Invalid(PermissionResources.Purchasing, "requiredDate wajib diisi.");
        }

        var result = await purchasing.CreatePurchaseRequestAsync(
            new CreatePurchaseRequestCommand(
                command.BranchId!.Value,
                command.DepartmentId!.Value,
                command.WarehouseId,
                command.CurrencyId!.Value,
                command.RequesterUserId,
                command.RequestDate.Value,
                command.RequiredDate.Value,
                command.SourceType,
                command.SourceReference,
                command.Note,
                command.IdempotencyKey),
            principal,
            cancellationToken);
        return await CompleteAsync(
            result.Succeeded,
            PermissionResources.Purchasing,
            "purchase-requests",
            result.Id,
            result.Number,
            result.Errors,
            command.Fields,
            principal,
            cancellationToken);
    }

    private async Task<IntegrationTransactionCreateResult> CreatePurchaseOrderAsync(
        IntegrationTransactionCreateCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken)
    {
        var required = Require(
            PermissionResources.Purchasing,
            ("purchaseRequestId", command.PurchaseRequestId),
            ("supplierId", command.SupplierId));
        if (required is not null)
        {
            return required;
        }
        if (!command.PurchaseOrderDate.HasValue)
        {
            return Invalid(PermissionResources.Purchasing, "purchaseOrderDate wajib diisi.");
        }
        if (!command.RequiredDate.HasValue)
        {
            return Invalid(PermissionResources.Purchasing, "requiredDate wajib diisi.");
        }
        if (!command.ExchangeRateSnapshot.HasValue || command.ExchangeRateSnapshot.Value <= 0m)
        {
            return Invalid(PermissionResources.Purchasing, "exchangeRateSnapshot wajib lebih besar dari 0.");
        }
        if (command.FreightAmount is < 0m)
        {
            return Invalid(PermissionResources.Purchasing, "freightAmount tidak boleh negatif.");
        }
        if (command.Quantities is null || command.Quantities.Count == 0)
        {
            return Invalid(PermissionResources.Purchasing, "quantities wajib diisi.");
        }

        var lines = new List<CreatePurchaseOrderLineFromRequestCommand>();
        foreach (var line in command.Quantities)
        {
            if (line.Value <= 0m)
            {
                return Invalid(PermissionResources.Purchasing, "quantities wajib lebih besar dari 0.");
            }
            if (!TryRequiredNonNegative(
                    PermissionResources.Purchasing,
                    command.UnitPrices,
                    line.Key,
                    "unitPrices",
                    out var unitPrice,
                    out var invalid))
            {
                return invalid!;
            }
            var discount = OptionalNonNegative(
                PermissionResources.Purchasing,
                command.DiscountAmounts,
                line.Key,
                "discountAmounts",
                out invalid);
            if (invalid is not null)
            {
                return invalid;
            }
            var tax = OptionalNonNegative(
                PermissionResources.Purchasing,
                command.TaxAmounts,
                line.Key,
                "taxAmounts",
                out invalid);
            if (invalid is not null)
            {
                return invalid;
            }
            lines.Add(new CreatePurchaseOrderLineFromRequestCommand(
                line.Key,
                line.Value,
                unitPrice,
                discount,
                tax,
                null));
        }

        var result = await purchasing.CreatePurchaseOrderFromRequestAsync(
            new CreatePurchaseOrderFromRequestCommand(
                command.PurchaseRequestId!.Value,
                command.SupplierId!.Value,
                command.PaymentTermId,
                command.PurchaseOrderDate.Value,
                command.RequiredDate.Value,
                command.ExchangeRateSnapshot.Value,
                command.FreightAmount ?? 0m,
                command.Notes ?? command.Note,
                command.IdempotencyKey,
                lines),
            principal,
            cancellationToken);
        return await CompleteAsync(
            result.Succeeded,
            PermissionResources.Purchasing,
            "purchase-orders",
            result.Id,
            result.Number,
            result.Errors,
            command.Fields,
            principal,
            cancellationToken);
    }

    private async Task<IntegrationTransactionCreateResult> CreatePurchaseReceiptAsync(
        IntegrationTransactionCreateCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken)
    {
        var required = Require(
            PermissionResources.Purchasing,
            ("purchaseOrderId", command.PurchaseOrderId));
        if (required is not null)
        {
            return required;
        }
        if (string.IsNullOrWhiteSpace(command.ReceiptType))
        {
            return Invalid(PermissionResources.Purchasing, "receiptType wajib diisi.");
        }
        if (!command.ReceiptDate.HasValue)
        {
            return Invalid(PermissionResources.Purchasing, "receiptDate wajib diisi.");
        }
        if (command.Quantities is null || command.Quantities.Count == 0)
        {
            return Invalid(PermissionResources.Purchasing, "quantities wajib diisi.");
        }

        var lines = new List<CreatePurchaseReceiptLineCommand>();
        foreach (var line in command.Quantities)
        {
            if (line.Value <= 0m)
            {
                return Invalid(PermissionResources.Purchasing, "quantities wajib lebih besar dari 0.");
            }
            if (!TryRequiredNonNegative(
                    PermissionResources.Purchasing,
                    command.UnitCosts,
                    line.Key,
                    "unitCosts",
                    out var unitCost,
                    out var invalid))
            {
                return invalid!;
            }
            var rejected = OptionalNonNegative(
                PermissionResources.Purchasing,
                command.RejectedQuantities,
                line.Key,
                "rejectedQuantities",
                out invalid);
            if (invalid is not null)
            {
                return invalid;
            }
            var accepted = command.AcceptedQuantities?.TryGetValue(
                    line.Key,
                    out var acceptedValue) == true
                ? acceptedValue
                : line.Value - rejected;
            if (accepted < 0m || accepted + rejected != line.Value)
            {
                return Invalid(
                    PermissionResources.Purchasing,
                    "acceptedQuantities + rejectedQuantities harus sama dengan quantities.");
            }
            lines.Add(new CreatePurchaseReceiptLineCommand(
                line.Key,
                line.Value,
                accepted,
                rejected,
                unitCost,
                "{}",
                null));
        }

        var result = await purchasing.CreatePurchaseReceiptAsync(
            new CreatePurchaseReceiptCommand(
                command.PurchaseOrderId!.Value,
                command.ReceiptType!,
                command.ReceiptDate.Value,
                command.Notes ?? command.Note,
                command.IdempotencyKey,
                lines),
            principal,
            cancellationToken);
        return await CompleteAsync(
            result.Succeeded,
            PermissionResources.Purchasing,
            "purchase-receipts",
            result.Id,
            result.Number,
            result.Errors,
            command.Fields,
            principal,
            cancellationToken);
    }

    private async Task<IntegrationTransactionCreateResult> CreateSupplierInvoiceAsync(
        IntegrationTransactionCreateCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken)
    {
        var required = Require(
            PermissionResources.Purchasing,
            ("purchaseOrderId", command.PurchaseOrderId));
        if (required is not null)
        {
            return required;
        }
        if (string.IsNullOrWhiteSpace(command.SupplierInvoiceNumber))
        {
            return Invalid(PermissionResources.Purchasing, "supplierInvoiceNumber wajib diisi.");
        }
        if (!command.InvoiceDate.HasValue)
        {
            return Invalid(PermissionResources.Purchasing, "invoiceDate wajib diisi.");
        }
        if (!command.DueDate.HasValue)
        {
            return Invalid(PermissionResources.Purchasing, "dueDate wajib diisi.");
        }
        if (command.FreightAmount is < 0m)
        {
            return Invalid(PermissionResources.Purchasing, "freightAmount tidak boleh negatif.");
        }
        if (command.Quantities is null || command.Quantities.Count == 0)
        {
            return Invalid(PermissionResources.Purchasing, "quantities wajib diisi.");
        }

        var lines = new List<CreateSupplierInvoiceLineCommand>();
        foreach (var line in command.Quantities)
        {
            if (line.Value <= 0m)
            {
                return Invalid(PermissionResources.Purchasing, "quantities wajib lebih besar dari 0.");
            }
            if (!TryRequiredNonNegative(
                    PermissionResources.Purchasing,
                    command.UnitPrices,
                    line.Key,
                    "unitPrices",
                    out var unitPrice,
                    out var invalid))
            {
                return invalid!;
            }
            var tax = OptionalNonNegative(
                PermissionResources.Purchasing,
                command.TaxAmounts,
                line.Key,
                "taxAmounts",
                out invalid);
            if (invalid is not null)
            {
                return invalid;
            }
            var receiptLineId = command.PurchaseReceiptLineIds?.TryGetValue(
                    line.Key,
                    out var receiptLineValue) == true
                ? receiptLineValue
                : (Guid?)null;
            lines.Add(new CreateSupplierInvoiceLineCommand(
                line.Key,
                receiptLineId,
                line.Value,
                unitPrice,
                tax,
                null));
        }

        var result = await purchasing.CreateSupplierInvoiceAsync(
            new CreateSupplierInvoiceCommand(
                command.PurchaseOrderId!.Value,
                command.SupplierInvoiceNumber!,
                command.InvoiceDate.Value,
                command.DueDate.Value,
                command.FreightAmount ?? 0m,
                command.Notes ?? command.Note,
                command.IdempotencyKey,
                lines),
            principal,
            cancellationToken);
        return await CompleteAsync(
            result.Succeeded,
            PermissionResources.Purchasing,
            "supplier-invoices",
            result.Id,
            result.Number,
            result.Errors,
            command.Fields,
            principal,
            cancellationToken);
    }

    private async Task<IntegrationTransactionCreateResult> CompleteAsync(
        bool succeeded,
        string resource,
        string documentType,
        Guid? id,
        string? number,
        IReadOnlyList<string>? errors,
        string? fields,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken)
    {
        if (!succeeded)
        {
            var message = JoinErrors(errors);
            return IntegrationTransactionCreateResult.Failure(
                FailureStatus(message),
                resource,
                ErrorCode(message),
                message);
        }
        if (!id.HasValue)
        {
            return IntegrationTransactionCreateResult.Failure(
                422,
                resource,
                "missing_created_id",
                "Create transaction berhasil tetapi ID dokumen tidak tersedia.");
        }

        var current = await CurrentDocumentAsync(
            documentType,
            id.Value,
            cancellationToken);
        var read = await reader.GetAsync(
            documentType,
            id.Value,
            fields,
            principal,
            cancellationToken);
        var version = current?.Version ?? read.Version;
        var payload = new Dictionary<string, object?>(StringComparer.Ordinal)
        {
            ["resource"] = resource,
            ["id"] = id.Value,
            ["number"] = number ?? current?.Number,
            ["version"] = version
        };
        if (version.HasValue)
        {
            payload["etag"] = EntityTag(version.Value);
        }
        if (read.Succeeded && read.Payload is not null)
        {
            payload["data"] = read.Payload;
        }
        return IntegrationTransactionCreateResult.Success(
            resource,
            id.Value,
            number ?? current?.Number,
            payload,
            version);
    }

    private async Task<CurrentDocument?> CurrentDocumentAsync(
        string documentType,
        Guid id,
        CancellationToken cancellationToken) =>
        documentType switch
        {
            "payments" => await db.Payments.AsNoTracking()
                .Where(x => x.Id == id)
                .Select(x => new CurrentDocument(x.Number, x.Version))
                .SingleOrDefaultAsync(cancellationToken),
            "purchase-requests" => await db.PurchaseRequests.AsNoTracking()
                .Where(x => x.Id == id)
                .Select(x => new CurrentDocument(x.Number, x.Version))
                .SingleOrDefaultAsync(cancellationToken),
            "purchase-orders" => await db.PurchaseOrders.AsNoTracking()
                .Where(x => x.Id == id)
                .Select(x => new CurrentDocument(x.Number, x.Version))
                .SingleOrDefaultAsync(cancellationToken),
            "purchase-receipts" => await db.PurchaseReceipts.AsNoTracking()
                .Where(x => x.Id == id)
                .Select(x => new CurrentDocument(x.Number, x.Version))
                .SingleOrDefaultAsync(cancellationToken),
            "supplier-invoices" => await db.SupplierInvoices.AsNoTracking()
                .Where(x => x.Id == id)
                .Select(x => new CurrentDocument(x.Number, x.Version))
                .SingleOrDefaultAsync(cancellationToken),
            "quotations" => await db.Quotations.AsNoTracking()
                .Where(x => x.Id == id && !x.IsDeleted)
                .Select(x => new CurrentDocument(x.Number, x.Version))
                .SingleOrDefaultAsync(cancellationToken),
            "sales-orders" => await db.SalesOrders.AsNoTracking()
                .Where(x => x.Id == id && !x.IsDeleted)
                .Select(x => new CurrentDocument(x.Number, x.Version))
                .SingleOrDefaultAsync(cancellationToken),
            "sales-invoices" => await db.SalesInvoices.AsNoTracking()
                .Where(x => x.Id == id)
                .Select(x => new CurrentDocument(x.Number, x.Version))
                .SingleOrDefaultAsync(cancellationToken),
            _ => null
        };

    private static IntegrationTransactionCreateResult? Require(
        string resource,
        params (string Label, Guid? Value)[] fields)
    {
        foreach (var field in fields)
        {
            if (!field.Value.HasValue)
            {
                return Invalid(resource, $"{field.Label} wajib diisi.");
            }
        }
        return null;
    }

    private static IntegrationTransactionCreateResult Invalid(
        string resource,
        string message) =>
        IntegrationTransactionCreateResult.Failure(
            400,
            resource,
            "invalid_request",
            message);

    private static bool TryRequiredNonNegative(
        string resource,
        IReadOnlyDictionary<Guid, decimal>? values,
        Guid key,
        string label,
        out decimal value,
        out IntegrationTransactionCreateResult? invalid)
    {
        value = 0m;
        invalid = null;
        if (values is null || !values.TryGetValue(key, out value))
        {
            invalid = Invalid(resource, $"{label} wajib diisi untuk line {key}.");
            return false;
        }
        if (value < 0m)
        {
            invalid = Invalid(resource, $"{label} tidak boleh negatif.");
            return false;
        }
        return true;
    }

    private static decimal OptionalNonNegative(
        string resource,
        IReadOnlyDictionary<Guid, decimal>? values,
        Guid key,
        string label,
        out IntegrationTransactionCreateResult? invalid)
    {
        invalid = null;
        if (values is null || !values.TryGetValue(key, out var value))
        {
            return 0m;
        }
        if (value < 0m)
        {
            invalid = Invalid(resource, $"{label} tidak boleh negatif.");
            return 0m;
        }
        return value;
    }

    private static string NormalizeDocumentType(string documentType) =>
        string.IsNullOrWhiteSpace(documentType)
            ? string.Empty
            : documentType.Trim().ToLowerInvariant() switch
            {
                "payment" => "payments",
                "purchase-request" => "purchase-requests",
                "purchase-order" => "purchase-orders",
                "purchase-receipt" => "purchase-receipts",
                "supplier-invoice" => "supplier-invoices",
                "quotation" => "quotations",
                "sales-order" => "sales-orders",
                "sales-invoice" => "sales-invoices",
                var value => value
            };

    private static string JoinErrors(IReadOnlyList<string>? errors) =>
        errors is { Count: > 0 }
            ? string.Join("; ", errors)
            : "Create transaction gagal.";

    private static int FailureStatus(string message)
    {
        if (message.Contains("Tidak memiliki akses", StringComparison.OrdinalIgnoreCase))
        {
            return 403;
        }
        if (message.Contains("tidak ditemukan", StringComparison.OrdinalIgnoreCase))
        {
            return 404;
        }
        if (message.Contains("idempotency key", StringComparison.OrdinalIgnoreCase) ||
            message.Contains("sudah digunakan", StringComparison.OrdinalIgnoreCase))
        {
            return 409;
        }
        return 422;
    }

    private static string ErrorCode(string message) =>
        FailureStatus(message) switch
        {
            403 => "permission_denied",
            404 => "not_found",
            409 => "conflict",
            _ => "business_rule_failed"
        };

    private static string EntityTag(long version) =>
        $"W/\"{version}\"";

    private sealed record CurrentDocument(
        string Number,
        long Version);
}
