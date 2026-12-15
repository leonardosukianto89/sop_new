using System.Security.Claims;
using SOPAPPLICATION.Integration;
using SOPAPPLICATION.Security;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPMODEL.Entities.Finance;
using SOPMODEL.Entities.Purchasing;
using SOPMODEL.Entities.Sales;
using Microsoft.EntityFrameworkCore;

namespace SOPDB.Integration;

public sealed class IntegrationTransactionReadService(
    ApplicationDbContext db,
    IPermissionChecker permissionChecker,
    IFieldAccessService fieldAccessService) : IIntegrationTransactionReadService
{
    private const int DefaultPageSize = 20;
    private const int MaxPageSize = 200;

    public async Task<IntegrationTransactionReadResult> GetAsync(
        string documentType,
        Guid id,
        string? fields,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default)
    {
        var definition = Definition(documentType);
        if (definition is null)
        {
            return IntegrationTransactionReadResult.Failure(
                404,
                null,
                "unsupported_document_type",
                "Document type transaksi tidak didukung.");
        }

        if (!await permissionChecker.HasPermissionAsync(
                principal,
                definition.Resource,
                PermissionActions.View))
        {
            return IntegrationTransactionReadResult.Failure(
                403,
                definition.Resource,
                "permission_denied",
                $"Tidak memiliki akses melihat {definition.Label}.");
        }

        return definition.Key switch
        {
            "quotations" => await ReadQuotationAsync(
                id,
                fields,
                principal,
                cancellationToken),
            "sales-orders" => await ReadSalesOrderAsync(
                id,
                fields,
                principal,
                cancellationToken),
            "sales-invoices" => await ReadSalesInvoiceAsync(
                id,
                fields,
                principal,
                cancellationToken),
            "payments" => await ReadPaymentAsync(
                id,
                fields,
                principal,
                cancellationToken),
            "purchase-requests" => await ReadPurchaseRequestAsync(
                id,
                fields,
                principal,
                cancellationToken),
            "purchase-orders" => await ReadPurchaseOrderAsync(
                id,
                fields,
                principal,
                cancellationToken),
            "purchase-receipts" => await ReadPurchaseReceiptAsync(
                id,
                fields,
                principal,
                cancellationToken),
            "supplier-invoices" => await ReadSupplierInvoiceAsync(
                id,
                fields,
                principal,
                cancellationToken),
            _ => IntegrationTransactionReadResult.Failure(
                404,
                definition.Resource,
                "unsupported_document_type",
                "Document type transaksi tidak didukung.")
        };
    }

    public async Task<IntegrationTransactionListResult> ListAsync(
        string documentType,
        int? page,
        int? pageSize,
        string? fields,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default)
    {
        var definition = Definition(documentType);
        if (definition is null)
        {
            return IntegrationTransactionListResult.Failure(
                404,
                null,
                "unsupported_document_type",
                "Document type transaksi tidak didukung.");
        }

        if (!await permissionChecker.HasPermissionAsync(
                principal,
                definition.Resource,
                PermissionActions.View))
        {
            return IntegrationTransactionListResult.Failure(
                403,
                definition.Resource,
                "permission_denied",
                $"Tidak memiliki akses melihat {definition.Label}.");
        }

        var paging = NormalizePaging(page, pageSize);
        return definition.Key switch
        {
            "quotations" => await ListQuotationsAsync(
                paging,
                fields,
                principal,
                cancellationToken),
            "sales-orders" => await ListSalesOrdersAsync(
                paging,
                fields,
                principal,
                cancellationToken),
            "sales-invoices" => await ListSalesInvoicesAsync(
                paging,
                fields,
                principal,
                cancellationToken),
            "payments" => await ListPaymentsAsync(
                paging,
                fields,
                principal,
                cancellationToken),
            "purchase-requests" => await ListPurchaseRequestsAsync(
                paging,
                fields,
                principal,
                cancellationToken),
            "purchase-orders" => await ListPurchaseOrdersAsync(
                paging,
                fields,
                principal,
                cancellationToken),
            "purchase-receipts" => await ListPurchaseReceiptsAsync(
                paging,
                fields,
                principal,
                cancellationToken),
            "supplier-invoices" => await ListSupplierInvoicesAsync(
                paging,
                fields,
                principal,
                cancellationToken),
            _ => IntegrationTransactionListResult.Failure(
                404,
                definition.Resource,
                "unsupported_document_type",
                "Document type transaksi tidak didukung.")
        };
    }

    private async Task<IntegrationTransactionReadResult> ReadQuotationAsync(
        Guid id,
        string? fields,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken)
    {
        var header = await db.Quotations.AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == id && !x.IsDeleted, cancellationToken);
        if (header is null)
        {
            return NotFound(PermissionResources.Quotation, "Quotation");
        }

        var lines = await db.QuotationLines.AsNoTracking()
            .Where(x => x.QuotationId == header.Id)
            .OrderBy(x => x.LineNumber)
            .ToListAsync(cancellationToken);
        var builder = await BuilderAsync(
            PermissionResources.Quotation,
            header.Id,
            fields,
            principal,
            cancellationToken);
        builder.AddTechnical("resource", PermissionResources.Quotation);
        builder.AddTechnical("id", header.Id);
        builder.AddTechnical("etag", EntityTag(header.Version));
        builder.AddTechnical("version", header.Version);
        builder.Add("number", header.Number);
        builder.Add("opportunityId", header.OpportunityId);
        builder.Add("customerId", header.CustomerId);
        builder.Add("currencyId", header.CurrencyId);
        builder.Add("salesPriceListId", header.SalesPriceListId);
        builder.Add("paymentTermId", header.PaymentTermId);
        builder.Add("status", header.Status);
        builder.Add("revisionNumber", header.RevisionNumber);
        builder.Add("quotationDate", header.QuotationDate);
        builder.Add("validUntil", header.ValidUntil);
        builder.Add("exchangeRate", header.ExchangeRate);
        builder.Add("subtotal", header.Subtotal);
        builder.Add("headerDiscountAmount", header.HeaderDiscountAmount);
        builder.Add("taxAmount", header.TaxAmount);
        builder.Add("grandTotal", header.GrandTotal);
        builder.Add("requiresApproval", header.RequiresApproval);
        builder.Add("approvalReason", header.ApprovalReason);
        builder.Add("notes", header.Notes);
        builder.Add("termsAndConditions", header.TermsAndConditions);
        builder.AddRows(
            "lines",
            "line",
            lines.Select(line => new[]
            {
                Field("id", "line.id", line.Id, technical: true),
                Field("lineNumber", "line.lineNumber", line.LineNumber),
                Field("productId", "line.productId", line.ProductId),
                Field("unitOfMeasureId", "line.unitOfMeasureId", line.UnitOfMeasureId),
                Field("quantity", "line.quantity", line.Quantity),
                Field("baseUnitPrice", "line.baseUnitPrice", line.BaseUnitPrice),
                Field("discountPercent", "line.discountPercent", line.DiscountPercent),
                Field("taxPercent", "line.taxPercent", line.TaxPercent),
                Field("acceptedQuantity", "line.acceptedQuantity", line.AcceptedQuantity),
                Field("isAlternative", "line.isAlternative", line.IsAlternative)
            }));
        return IntegrationTransactionReadResult.Success(
            PermissionResources.Quotation,
            builder.Payload,
            header.Version);
    }

    private async Task<IntegrationTransactionReadResult> ReadSalesOrderAsync(
        Guid id,
        string? fields,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken)
    {
        var header = await db.SalesOrders.AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == id && !x.IsDeleted, cancellationToken);
        if (header is null)
        {
            return NotFound(PermissionResources.SalesOrder, "Sales Order");
        }

        var lines = await db.SalesOrderLines.AsNoTracking()
            .Where(x => x.SalesOrderId == header.Id)
            .OrderBy(x => x.LineNumber)
            .ToListAsync(cancellationToken);
        var builder = await BuilderAsync(
            PermissionResources.SalesOrder,
            header.Id,
            fields,
            principal,
            cancellationToken);
        builder.AddTechnical("resource", PermissionResources.SalesOrder);
        builder.AddTechnical("id", header.Id);
        builder.AddTechnical("etag", EntityTag(header.Version));
        builder.AddTechnical("version", header.Version);
        builder.Add("number", header.Number);
        builder.Add("quotationId", header.QuotationId);
        builder.Add("customerId", header.CustomerId);
        builder.Add("currencyId", header.CurrencyId);
        builder.Add("salesPriceListId", header.SalesPriceListId);
        builder.Add("paymentTermId", header.PaymentTermId);
        builder.Add("status", header.Status);
        builder.Add("orderDate", header.OrderDate);
        builder.Add("exchangeRate", header.ExchangeRate);
        builder.Add("subtotal", header.Subtotal);
        builder.Add("headerDiscountAmount", header.HeaderDiscountAmount);
        builder.Add("taxAmount", header.TaxAmount);
        builder.Add("grandTotal", header.GrandTotal);
        builder.Add("requiresApproval", header.RequiresApproval);
        builder.Add("approvalReason", header.ApprovalReason);
        builder.Add("notes", header.Notes);
        builder.Add("submittedAt", header.SubmittedAt);
        builder.Add("confirmedAt", header.ConfirmedAt);
        builder.Add("cancelledAt", header.CancelledAt);
        builder.Add("closedAt", header.ClosedAt);
        builder.AddRows(
            "lines",
            "line",
            lines.Select(line => new[]
            {
                Field("id", "line.id", line.Id, technical: true),
                Field("lineNumber", "line.lineNumber", line.LineNumber),
                Field("quotationLineId", "line.quotationLineId", line.QuotationLineId),
                Field("productId", "line.productId", line.ProductId),
                Field("unitOfMeasureId", "line.unitOfMeasureId", line.UnitOfMeasureId),
                Field("warehouseId", "line.warehouseId", line.WarehouseId),
                Field("quantity", "line.quantity", line.Quantity),
                Field("baseUnitPrice", "line.baseUnitPrice", line.BaseUnitPrice),
                Field("discountPercent", "line.discountPercent", line.DiscountPercent),
                Field("taxPercent", "line.taxPercent", line.TaxPercent),
                Field("fulfillmentStatus", "line.fulfillmentStatus", line.FulfillmentStatus)
            }));
        return IntegrationTransactionReadResult.Success(
            PermissionResources.SalesOrder,
            builder.Payload,
            header.Version);
    }

    private async Task<IntegrationTransactionReadResult> ReadSalesInvoiceAsync(
        Guid id,
        string? fields,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken)
    {
        var header = await db.SalesInvoices.AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == id, cancellationToken);
        if (header is null)
        {
            return NotFound(PermissionResources.SalesInvoice, "Sales Invoice");
        }

        var lines = await db.SalesInvoiceLines.AsNoTracking()
            .Where(x => x.SalesInvoiceId == header.Id)
            .OrderBy(x => x.LineNumber)
            .ToListAsync(cancellationToken);
        var builder = await BuilderAsync(
            PermissionResources.SalesInvoice,
            header.Id,
            fields,
            principal,
            cancellationToken);
        builder.AddTechnical("resource", PermissionResources.SalesInvoice);
        builder.AddTechnical("id", header.Id);
        builder.AddTechnical("etag", EntityTag(header.Version));
        builder.AddTechnical("version", header.Version);
        builder.Add("number", header.Number);
        builder.Add("branchId", header.BranchId);
        builder.Add("customerId", header.CustomerId);
        builder.Add("currencyId", header.CurrencyId);
        builder.Add("paymentTermId", header.PaymentTermId);
        builder.Add("invoiceDate", header.InvoiceDate);
        builder.Add("dueDate", header.DueDate);
        builder.Add("exchangeRateSnapshot", header.ExchangeRateSnapshot);
        builder.Add("subtotalAmount", header.SubtotalAmount);
        builder.Add("discountAmount", header.DiscountAmount);
        builder.Add("taxAmount", header.TaxAmount);
        builder.Add("freightAmount", header.FreightAmount);
        builder.Add("totalAmount", header.TotalAmount);
        builder.Add("openItemId", header.OpenItemId);
        builder.Add("status", header.Status);
        builder.Add("note", header.Note);
        builder.Add("cancellationReason", header.CancellationReason);
        builder.Add("approvedAt", header.ApprovedAt);
        builder.Add("postedAt", header.PostedAt);
        builder.Add("cancelledAt", header.CancelledAt);
        builder.AddRows(
            "lines",
            "line",
            lines.Select(line => new[]
            {
                Field("id", "line.id", line.Id, technical: true),
                Field("lineNumber", "line.lineNumber", line.LineNumber),
                Field("salesOrderId", "line.salesOrderId", line.SalesOrderId),
                Field("salesOrderLineId", "line.salesOrderLineId", line.SalesOrderLineId),
                Field("productId", "line.productId", line.ProductId),
                Field("unitOfMeasureId", "line.unitOfMeasureId", line.UnitOfMeasureId),
                Field("warehouseId", "line.warehouseId", line.WarehouseId),
                Field("quantity", "line.quantity", line.Quantity),
                Field("unitPrice", "line.unitPrice", line.UnitPrice),
                Field("discountPercent", "line.discountPercent", line.DiscountPercent),
                Field("taxPercent", "line.taxPercent", line.TaxPercent),
                Field("lineTotal", "line.lineTotal", line.LineTotal)
            }));
        return IntegrationTransactionReadResult.Success(
            PermissionResources.SalesInvoice,
            builder.Payload,
            header.Version);
    }

    private async Task<IntegrationTransactionReadResult> ReadPaymentAsync(
        Guid id,
        string? fields,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken)
    {
        var header = await db.Payments.AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == id, cancellationToken);
        if (header is null)
        {
            return NotFound(PermissionResources.Payment, "Payment");
        }

        var allocations = await db.PaymentAllocations.AsNoTracking()
            .Where(x => x.PaymentId == header.Id)
            .OrderBy(x => x.LineNumber)
            .ToListAsync(cancellationToken);
        var instruments = await db.PaymentInstruments.AsNoTracking()
            .Where(x => x.PaymentId == header.Id)
            .OrderBy(x => x.InstrumentNumber)
            .ToListAsync(cancellationToken);
        var builder = await BuilderAsync(
            PermissionResources.Payment,
            header.Id,
            fields,
            principal,
            cancellationToken);
        builder.AddTechnical("resource", PermissionResources.Payment);
        builder.AddTechnical("id", header.Id);
        builder.AddTechnical("etag", EntityTag(header.Version));
        builder.AddTechnical("version", header.Version);
        builder.Add("number", header.Number);
        builder.Add("direction", header.Direction);
        builder.Add("branchId", header.BranchId);
        builder.Add("businessPartnerId", header.BusinessPartnerId);
        builder.Add("currencyId", header.CurrencyId);
        builder.Add("paymentMethodId", header.PaymentMethodId);
        builder.Add("cashBankAccountId", header.CashBankAccountId);
        builder.Add("partnerBankAccountId", header.PartnerBankAccountId);
        builder.Add("transactionDate", header.TransactionDate);
        builder.Add("valueDate", header.ValueDate);
        builder.Add("amount", header.Amount);
        builder.Add("appliedAmount", header.AppliedAmount);
        builder.Add("exchangeRateSnapshot", header.ExchangeRateSnapshot);
        builder.Add("referenceNumber", header.ReferenceNumber);
        builder.Add("status", header.Status);
        builder.AddRows(
            "allocations",
            "allocation",
            allocations.Select(line => new[]
            {
                Field("id", "allocation.id", line.Id, technical: true),
                Field("lineNumber", "allocation.lineNumber", line.LineNumber),
                Field("openItemId", "allocation.openItemId", line.OpenItemId),
                Field("amount", "allocation.amount", line.Amount),
                Field("discountAmount", "allocation.discountAmount", line.DiscountAmount),
                Field("writeOffAmount", "allocation.writeOffAmount", line.WriteOffAmount),
                Field("realizedFxGainLoss", "allocation.realizedFxGainLoss", line.RealizedFxGainLoss)
            }));
        builder.AddRows(
            "instruments",
            "instrument",
            instruments.Select(line => new[]
            {
                Field("id", "instrument.id", line.Id, technical: true),
                Field("instrumentType", "instrument.instrumentType", line.InstrumentType),
                Field("instrumentNumber", "instrument.instrumentNumber", line.InstrumentNumber),
                Field("bankId", "instrument.bankId", line.BankId),
                Field("issueDate", "instrument.issueDate", line.IssueDate),
                Field("dueDate", "instrument.dueDate", line.DueDate),
                Field("amount", "instrument.amount", line.Amount),
                Field("status", "instrument.status", line.Status)
            }));
        return IntegrationTransactionReadResult.Success(
            PermissionResources.Payment,
            builder.Payload,
            header.Version);
    }

    private async Task<IntegrationTransactionReadResult> ReadPurchaseRequestAsync(
        Guid id,
        string? fields,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken)
    {
        var header = await db.PurchaseRequests.AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == id, cancellationToken);
        if (header is null)
        {
            return NotFound(PermissionResources.Purchasing, "Purchase Request");
        }

        var lines = await db.PurchaseRequestLines.AsNoTracking()
            .Where(x => x.PurchaseRequestId == header.Id)
            .OrderBy(x => x.LineNumber)
            .ToListAsync(cancellationToken);
        var builder = await PurchasingBuilderAsync(
            header.Id,
            fields,
            principal,
            cancellationToken);
        builder.AddTechnical("resource", PermissionResources.Purchasing);
        builder.AddTechnical("id", header.Id);
        builder.AddTechnical("etag", EntityTag(header.Version));
        builder.AddTechnical("version", header.Version);
        builder.Add("documentKind", "PurchaseRequest");
        builder.Add("number", header.Number);
        builder.Add("status", header.Status);
        builder.Add("revisionNo", header.RevisionNo);
        builder.Add("branchId", header.BranchId);
        builder.Add("departmentId", header.DepartmentId);
        builder.Add("warehouseId", header.WarehouseId);
        builder.Add("requesterUserId", header.RequesterUserId);
        builder.Add("currencyId", header.CurrencyId);
        builder.Add("requestDate", header.RequestDate);
        builder.Add("requiredDate", header.RequiredDate);
        builder.Add("totalAmount", header.EstimatedTotal);
        builder.AddRows(
            "lines",
            "line",
            lines.Select(line => new[]
            {
                Field("id", "line.id", line.Id, technical: true),
                Field("lineNumber", "line.lineNumber", line.LineNumber),
                Field("productId", "productId", line.ProductId),
                Field("needType", "needType", line.NeedType),
                Field("uom", "uom", line.Uom),
                Field("requestedQuantity", "requestedQuantity", line.RequestedQuantity),
                Field("sourcedQuantity", "sourcedQuantity", line.SourcedQuantity),
                Field("estimatedUnitPrice", "estimatedUnitPrice", line.EstimatedUnitPrice)
            }));
        return IntegrationTransactionReadResult.Success(
            PermissionResources.Purchasing,
            builder.Payload,
            header.Version);
    }

    private async Task<IntegrationTransactionReadResult> ReadPurchaseOrderAsync(
        Guid id,
        string? fields,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken)
    {
        var header = await db.PurchaseOrders.AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == id, cancellationToken);
        if (header is null)
        {
            return NotFound(PermissionResources.Purchasing, "Purchase Order");
        }

        var lines = await db.PurchaseOrderLines.AsNoTracking()
            .Where(x => x.PurchaseOrderId == header.Id)
            .OrderBy(x => x.LineNumber)
            .ToListAsync(cancellationToken);
        var builder = await PurchasingBuilderAsync(
            header.Id,
            fields,
            principal,
            cancellationToken);
        builder.AddTechnical("resource", PermissionResources.Purchasing);
        builder.AddTechnical("id", header.Id);
        builder.AddTechnical("etag", EntityTag(header.Version));
        builder.AddTechnical("version", header.Version);
        builder.Add("documentKind", "PurchaseOrder");
        builder.Add("number", header.Number);
        builder.Add("status", header.Status);
        builder.Add("revisionNo", header.RevisionNo);
        builder.Add("supplierId", header.SupplierId);
        builder.Add("branchId", header.BranchId);
        builder.Add("departmentId", header.DepartmentId);
        builder.Add("warehouseId", header.WarehouseId);
        builder.Add("currencyId", header.CurrencyId);
        builder.Add("paymentTermId", header.PaymentTermId);
        builder.Add("orderDate", header.OrderDate);
        builder.Add("requiredDate", header.RequiredDate);
        builder.Add("subtotalAmount", header.SubtotalAmount);
        builder.Add("discountAmount", header.DiscountAmount);
        builder.Add("taxAmount", header.TaxAmount);
        builder.Add("freightAmount", header.FreightAmount);
        builder.Add("totalAmount", header.TotalAmount);
        builder.AddRows(
            "lines",
            "line",
            lines.Select(line => new[]
            {
                Field("id", "line.id", line.Id, technical: true),
                Field("lineNumber", "line.lineNumber", line.LineNumber),
                Field("productId", "productId", line.ProductId),
                Field("needType", "needType", line.NeedType),
                Field("uom", "uom", line.Uom),
                Field("orderedQuantity", "orderedQuantity", line.OrderedQuantity),
                Field("receivedQuantity", "receivedQuantity", line.ReceivedQuantity),
                Field("invoicedQuantity", "invoicedQuantity", line.InvoicedQuantity),
                Field("unitPrice", "unitPrice", line.UnitPrice),
                Field("discountAmount", "discountAmount", line.DiscountAmount),
                Field("taxAmount", "taxAmount", line.TaxAmount)
            }));
        return IntegrationTransactionReadResult.Success(
            PermissionResources.Purchasing,
            builder.Payload,
            header.Version);
    }

    private async Task<IntegrationTransactionReadResult> ReadPurchaseReceiptAsync(
        Guid id,
        string? fields,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken)
    {
        var header = await db.PurchaseReceipts.AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == id, cancellationToken);
        if (header is null)
        {
            return NotFound(PermissionResources.Purchasing, "Purchase Receipt");
        }

        var lines = await db.PurchaseReceiptLines.AsNoTracking()
            .Where(x => x.PurchaseReceiptId == header.Id)
            .OrderBy(x => x.LineNumber)
            .ToListAsync(cancellationToken);
        var builder = await PurchasingBuilderAsync(
            header.Id,
            fields,
            principal,
            cancellationToken);
        builder.AddTechnical("resource", PermissionResources.Purchasing);
        builder.AddTechnical("id", header.Id);
        builder.AddTechnical("etag", EntityTag(header.Version));
        builder.AddTechnical("version", header.Version);
        builder.Add("documentKind", "PurchaseReceipt");
        builder.Add("number", header.Number);
        builder.Add("status", header.Status);
        builder.Add("supplierId", header.SupplierId);
        builder.Add("branchId", header.BranchId);
        builder.Add("warehouseId", header.WarehouseId);
        builder.Add("currencyId", header.CurrencyId);
        builder.Add("receiptDate", header.ReceiptDate);
        builder.Add("totalAmount", header.AcceptedAmount);
        builder.AddRows(
            "lines",
            "line",
            lines.Select(line => new[]
            {
                Field("id", "line.id", line.Id, technical: true),
                Field("lineNumber", "line.lineNumber", line.LineNumber),
                Field("productId", "productId", line.ProductId),
                Field("uom", "uom", line.Uom),
                Field("receivedQuantity", "receivedQuantity", line.ReceivedQuantity),
                Field("acceptedQuantity", "acceptedQuantity", line.AcceptedQuantity),
                Field("rejectedQuantity", "rejectedQuantity", line.RejectedQuantity),
                Field("unitPrice", "unitPrice", line.UnitCost)
            }));
        return IntegrationTransactionReadResult.Success(
            PermissionResources.Purchasing,
            builder.Payload,
            header.Version);
    }

    private async Task<IntegrationTransactionReadResult> ReadSupplierInvoiceAsync(
        Guid id,
        string? fields,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken)
    {
        var header = await db.SupplierInvoices.AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == id, cancellationToken);
        if (header is null)
        {
            return NotFound(PermissionResources.Purchasing, "Supplier Invoice");
        }

        var lines = await db.SupplierInvoiceLines.AsNoTracking()
            .Where(x => x.SupplierInvoiceId == header.Id)
            .OrderBy(x => x.LineNumber)
            .ToListAsync(cancellationToken);
        var builder = await PurchasingBuilderAsync(
            header.Id,
            fields,
            principal,
            cancellationToken);
        builder.AddTechnical("resource", PermissionResources.Purchasing);
        builder.AddTechnical("id", header.Id);
        builder.AddTechnical("etag", EntityTag(header.Version));
        builder.AddTechnical("version", header.Version);
        builder.Add("documentKind", "SupplierInvoice");
        builder.Add("number", header.Number);
        builder.Add("status", header.Status);
        builder.Add("supplierId", header.SupplierId);
        builder.Add("branchId", header.BranchId);
        builder.Add("currencyId", header.CurrencyId);
        builder.Add("invoiceDate", header.InvoiceDate);
        builder.Add("dueDate", header.DueDate);
        builder.Add("supplierInvoiceNumber", header.SupplierInvoiceNumber);
        builder.Add("subtotalAmount", header.SubtotalAmount);
        builder.Add("taxAmount", header.TaxAmount);
        builder.Add("freightAmount", header.FreightAmount);
        builder.Add("totalAmount", header.TotalAmount);
        builder.Add("openItemId", header.OpenItemId);
        builder.AddRows(
            "lines",
            "line",
            lines.Select(line => new[]
            {
                Field("id", "line.id", line.Id, technical: true),
                Field("lineNumber", "line.lineNumber", line.LineNumber),
                Field("productId", "productId", line.ProductId),
                Field("uom", "uom", line.Uom),
                Field("invoicedQuantity", "invoicedQuantity", line.Quantity),
                Field("unitPrice", "unitPrice", line.UnitPrice),
                Field("taxAmount", "taxAmount", line.TaxAmount),
                Field("lineTotal", "lineTotal", line.LineTotal)
            }));
        return IntegrationTransactionReadResult.Success(
            PermissionResources.Purchasing,
            builder.Payload,
            header.Version);
    }

    private async Task<IntegrationTransactionListResult> ListQuotationsAsync(
        Paging paging,
        string? fields,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken)
    {
        var query = db.Quotations.AsNoTracking()
            .Where(x => !x.IsDeleted)
            .OrderByDescending(x => x.QuotationDate)
            .ThenBy(x => x.Number);
        var total = await query.CountAsync(cancellationToken);
        var headers = await query
            .Skip(paging.Skip)
            .Take(paging.PageSize)
            .ToListAsync(cancellationToken);
        var items = await ListItemsAsync(
            PermissionResources.Quotation,
            fields,
            principal,
            headers,
            AddQuotationListHeader,
            cancellationToken);
        return IntegrationTransactionListResult.Success(
            PermissionResources.Quotation,
            items,
            paging.Page,
            paging.PageSize,
            total);
    }

    private async Task<IntegrationTransactionListResult> ListSalesOrdersAsync(
        Paging paging,
        string? fields,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken)
    {
        var query = db.SalesOrders.AsNoTracking()
            .Where(x => !x.IsDeleted)
            .OrderByDescending(x => x.OrderDate)
            .ThenBy(x => x.Number);
        var total = await query.CountAsync(cancellationToken);
        var headers = await query
            .Skip(paging.Skip)
            .Take(paging.PageSize)
            .ToListAsync(cancellationToken);
        var items = await ListItemsAsync(
            PermissionResources.SalesOrder,
            fields,
            principal,
            headers,
            AddSalesOrderListHeader,
            cancellationToken);
        return IntegrationTransactionListResult.Success(
            PermissionResources.SalesOrder,
            items,
            paging.Page,
            paging.PageSize,
            total);
    }

    private async Task<IntegrationTransactionListResult> ListSalesInvoicesAsync(
        Paging paging,
        string? fields,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken)
    {
        var query = db.SalesInvoices.AsNoTracking()
            .OrderByDescending(x => x.InvoiceDate)
            .ThenBy(x => x.Number);
        var total = await query.CountAsync(cancellationToken);
        var headers = await query
            .Skip(paging.Skip)
            .Take(paging.PageSize)
            .ToListAsync(cancellationToken);
        var items = await ListItemsAsync(
            PermissionResources.SalesInvoice,
            fields,
            principal,
            headers,
            AddSalesInvoiceListHeader,
            cancellationToken);
        return IntegrationTransactionListResult.Success(
            PermissionResources.SalesInvoice,
            items,
            paging.Page,
            paging.PageSize,
            total);
    }

    private async Task<IntegrationTransactionListResult> ListPaymentsAsync(
        Paging paging,
        string? fields,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken)
    {
        var query = db.Payments.AsNoTracking()
            .OrderByDescending(x => x.TransactionDate)
            .ThenBy(x => x.Number);
        var total = await query.CountAsync(cancellationToken);
        var headers = await query
            .Skip(paging.Skip)
            .Take(paging.PageSize)
            .ToListAsync(cancellationToken);
        var items = await ListItemsAsync(
            PermissionResources.Payment,
            fields,
            principal,
            headers,
            AddPaymentListHeader,
            cancellationToken);
        return IntegrationTransactionListResult.Success(
            PermissionResources.Payment,
            items,
            paging.Page,
            paging.PageSize,
            total);
    }

    private async Task<IntegrationTransactionListResult> ListPurchaseRequestsAsync(
        Paging paging,
        string? fields,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken)
    {
        var query = db.PurchaseRequests.AsNoTracking()
            .OrderByDescending(x => x.RequestDate)
            .ThenBy(x => x.Number);
        var total = await query.CountAsync(cancellationToken);
        var headers = await query
            .Skip(paging.Skip)
            .Take(paging.PageSize)
            .ToListAsync(cancellationToken);
        var items = await ListItemsAsync(
            PermissionResources.Purchasing,
            fields,
            principal,
            headers,
            AddPurchaseRequestListHeader,
            cancellationToken);
        return IntegrationTransactionListResult.Success(
            PermissionResources.Purchasing,
            items,
            paging.Page,
            paging.PageSize,
            total);
    }

    private async Task<IntegrationTransactionListResult> ListPurchaseOrdersAsync(
        Paging paging,
        string? fields,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken)
    {
        var query = db.PurchaseOrders.AsNoTracking()
            .OrderByDescending(x => x.OrderDate)
            .ThenBy(x => x.Number);
        var total = await query.CountAsync(cancellationToken);
        var headers = await query
            .Skip(paging.Skip)
            .Take(paging.PageSize)
            .ToListAsync(cancellationToken);
        var items = await ListItemsAsync(
            PermissionResources.Purchasing,
            fields,
            principal,
            headers,
            AddPurchaseOrderListHeader,
            cancellationToken);
        return IntegrationTransactionListResult.Success(
            PermissionResources.Purchasing,
            items,
            paging.Page,
            paging.PageSize,
            total);
    }

    private async Task<IntegrationTransactionListResult> ListPurchaseReceiptsAsync(
        Paging paging,
        string? fields,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken)
    {
        var query = db.PurchaseReceipts.AsNoTracking()
            .OrderByDescending(x => x.ReceiptDate)
            .ThenBy(x => x.Number);
        var total = await query.CountAsync(cancellationToken);
        var headers = await query
            .Skip(paging.Skip)
            .Take(paging.PageSize)
            .ToListAsync(cancellationToken);
        var items = await ListItemsAsync(
            PermissionResources.Purchasing,
            fields,
            principal,
            headers,
            AddPurchaseReceiptListHeader,
            cancellationToken);
        return IntegrationTransactionListResult.Success(
            PermissionResources.Purchasing,
            items,
            paging.Page,
            paging.PageSize,
            total);
    }

    private async Task<IntegrationTransactionListResult> ListSupplierInvoicesAsync(
        Paging paging,
        string? fields,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken)
    {
        var query = db.SupplierInvoices.AsNoTracking()
            .OrderByDescending(x => x.InvoiceDate)
            .ThenBy(x => x.Number);
        var total = await query.CountAsync(cancellationToken);
        var headers = await query
            .Skip(paging.Skip)
            .Take(paging.PageSize)
            .ToListAsync(cancellationToken);
        var items = await ListItemsAsync(
            PermissionResources.Purchasing,
            fields,
            principal,
            headers,
            AddSupplierInvoiceListHeader,
            cancellationToken);
        return IntegrationTransactionListResult.Success(
            PermissionResources.Purchasing,
            items,
            paging.Page,
            paging.PageSize,
            total);
    }

    private async Task<IReadOnlyList<IReadOnlyDictionary<string, object?>>>
        ListItemsAsync<T>(
            string resource,
            string? fields,
            ClaimsPrincipal principal,
            IReadOnlyList<T> headers,
            Action<PayloadBuilder, T> addHeader,
            CancellationToken cancellationToken)
    {
        var policy = await fieldAccessService.GetPolicyAsync(
            principal,
            resource,
            cancellationToken: cancellationToken);
        var requested = ParseFields(fields);
        return headers
            .Select(header =>
            {
                var builder = new PayloadBuilder(policy, requested);
                addHeader(builder, header);
                return (IReadOnlyDictionary<string, object?>)builder.Payload;
            })
            .ToList();
    }

    private static void AddQuotationListHeader(PayloadBuilder builder, Quotation header)
    {
        builder.AddTechnical("resource", PermissionResources.Quotation);
        builder.AddTechnical("id", header.Id);
        builder.AddTechnical("etag", EntityTag(header.Version));
        builder.AddTechnical("version", header.Version);
        builder.Add("number", header.Number);
        builder.Add("opportunityId", header.OpportunityId);
        builder.Add("customerId", header.CustomerId);
        builder.Add("currencyId", header.CurrencyId);
        builder.Add("status", header.Status);
        builder.Add("revisionNumber", header.RevisionNumber);
        builder.Add("quotationDate", header.QuotationDate);
        builder.Add("validUntil", header.ValidUntil);
        builder.Add("subtotal", header.Subtotal);
        builder.Add("taxAmount", header.TaxAmount);
        builder.Add("grandTotal", header.GrandTotal);
        builder.Add("requiresApproval", header.RequiresApproval);
    }

    private static void AddSalesOrderListHeader(PayloadBuilder builder, SalesOrder header)
    {
        builder.AddTechnical("resource", PermissionResources.SalesOrder);
        builder.AddTechnical("id", header.Id);
        builder.AddTechnical("etag", EntityTag(header.Version));
        builder.AddTechnical("version", header.Version);
        builder.Add("number", header.Number);
        builder.Add("quotationId", header.QuotationId);
        builder.Add("customerId", header.CustomerId);
        builder.Add("currencyId", header.CurrencyId);
        builder.Add("status", header.Status);
        builder.Add("orderDate", header.OrderDate);
        builder.Add("subtotal", header.Subtotal);
        builder.Add("taxAmount", header.TaxAmount);
        builder.Add("grandTotal", header.GrandTotal);
        builder.Add("requiresApproval", header.RequiresApproval);
        builder.Add("submittedAt", header.SubmittedAt);
        builder.Add("confirmedAt", header.ConfirmedAt);
    }

    private static void AddSalesInvoiceListHeader(PayloadBuilder builder, SalesInvoice header)
    {
        builder.AddTechnical("resource", PermissionResources.SalesInvoice);
        builder.AddTechnical("id", header.Id);
        builder.AddTechnical("etag", EntityTag(header.Version));
        builder.AddTechnical("version", header.Version);
        builder.Add("number", header.Number);
        builder.Add("branchId", header.BranchId);
        builder.Add("customerId", header.CustomerId);
        builder.Add("currencyId", header.CurrencyId);
        builder.Add("invoiceDate", header.InvoiceDate);
        builder.Add("dueDate", header.DueDate);
        builder.Add("subtotalAmount", header.SubtotalAmount);
        builder.Add("taxAmount", header.TaxAmount);
        builder.Add("totalAmount", header.TotalAmount);
        builder.Add("status", header.Status);
        builder.Add("postedAt", header.PostedAt);
    }

    private static void AddPaymentListHeader(PayloadBuilder builder, Payment header)
    {
        builder.AddTechnical("resource", PermissionResources.Payment);
        builder.AddTechnical("id", header.Id);
        builder.AddTechnical("etag", EntityTag(header.Version));
        builder.AddTechnical("version", header.Version);
        builder.Add("number", header.Number);
        builder.Add("direction", header.Direction);
        builder.Add("branchId", header.BranchId);
        builder.Add("businessPartnerId", header.BusinessPartnerId);
        builder.Add("currencyId", header.CurrencyId);
        builder.Add("paymentMethodId", header.PaymentMethodId);
        builder.Add("transactionDate", header.TransactionDate);
        builder.Add("valueDate", header.ValueDate);
        builder.Add("amount", header.Amount);
        builder.Add("appliedAmount", header.AppliedAmount);
        builder.Add("status", header.Status);
    }

    private static void AddPurchaseRequestListHeader(PayloadBuilder builder, PurchaseRequest header)
    {
        builder.AddTechnical("resource", PermissionResources.Purchasing);
        builder.AddTechnical("id", header.Id);
        builder.AddTechnical("etag", EntityTag(header.Version));
        builder.AddTechnical("version", header.Version);
        builder.Add("documentKind", "PurchaseRequest");
        builder.Add("number", header.Number);
        builder.Add("status", header.Status);
        builder.Add("revisionNo", header.RevisionNo);
        builder.Add("branchId", header.BranchId);
        builder.Add("departmentId", header.DepartmentId);
        builder.Add("warehouseId", header.WarehouseId);
        builder.Add("requesterUserId", header.RequesterUserId);
        builder.Add("currencyId", header.CurrencyId);
        builder.Add("requestDate", header.RequestDate);
        builder.Add("requiredDate", header.RequiredDate);
        builder.Add("totalAmount", header.EstimatedTotal);
    }

    private static void AddPurchaseOrderListHeader(PayloadBuilder builder, PurchaseOrder header)
    {
        builder.AddTechnical("resource", PermissionResources.Purchasing);
        builder.AddTechnical("id", header.Id);
        builder.AddTechnical("etag", EntityTag(header.Version));
        builder.AddTechnical("version", header.Version);
        builder.Add("documentKind", "PurchaseOrder");
        builder.Add("number", header.Number);
        builder.Add("status", header.Status);
        builder.Add("revisionNo", header.RevisionNo);
        builder.Add("supplierId", header.SupplierId);
        builder.Add("branchId", header.BranchId);
        builder.Add("departmentId", header.DepartmentId);
        builder.Add("warehouseId", header.WarehouseId);
        builder.Add("currencyId", header.CurrencyId);
        builder.Add("orderDate", header.OrderDate);
        builder.Add("requiredDate", header.RequiredDate);
        builder.Add("subtotalAmount", header.SubtotalAmount);
        builder.Add("taxAmount", header.TaxAmount);
        builder.Add("totalAmount", header.TotalAmount);
    }

    private static void AddPurchaseReceiptListHeader(PayloadBuilder builder, PurchaseReceipt header)
    {
        builder.AddTechnical("resource", PermissionResources.Purchasing);
        builder.AddTechnical("id", header.Id);
        builder.AddTechnical("etag", EntityTag(header.Version));
        builder.AddTechnical("version", header.Version);
        builder.Add("documentKind", "PurchaseReceipt");
        builder.Add("number", header.Number);
        builder.Add("status", header.Status);
        builder.Add("supplierId", header.SupplierId);
        builder.Add("branchId", header.BranchId);
        builder.Add("warehouseId", header.WarehouseId);
        builder.Add("currencyId", header.CurrencyId);
        builder.Add("receiptDate", header.ReceiptDate);
        builder.Add("totalAmount", header.AcceptedAmount);
    }

    private static void AddSupplierInvoiceListHeader(PayloadBuilder builder, SupplierInvoice header)
    {
        builder.AddTechnical("resource", PermissionResources.Purchasing);
        builder.AddTechnical("id", header.Id);
        builder.AddTechnical("etag", EntityTag(header.Version));
        builder.AddTechnical("version", header.Version);
        builder.Add("documentKind", "SupplierInvoice");
        builder.Add("number", header.Number);
        builder.Add("status", header.Status);
        builder.Add("supplierId", header.SupplierId);
        builder.Add("branchId", header.BranchId);
        builder.Add("currencyId", header.CurrencyId);
        builder.Add("invoiceDate", header.InvoiceDate);
        builder.Add("dueDate", header.DueDate);
        builder.Add("supplierInvoiceNumber", header.SupplierInvoiceNumber);
        builder.Add("subtotalAmount", header.SubtotalAmount);
        builder.Add("taxAmount", header.TaxAmount);
        builder.Add("totalAmount", header.TotalAmount);
    }

    private async Task<PayloadBuilder> BuilderAsync(
        string resource,
        Guid id,
        string? fields,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken) =>
        new(
            await fieldAccessService.GetPolicyAsync(
                principal,
                resource,
                contextEntityId: id.ToString(),
                cancellationToken: cancellationToken),
            ParseFields(fields));

    private Task<PayloadBuilder> PurchasingBuilderAsync(
        Guid id,
        string? fields,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken) =>
        BuilderAsync(
            PermissionResources.Purchasing,
            id,
            fields,
            principal,
            cancellationToken);

    private static IntegrationTransactionReadResult NotFound(
        string resource,
        string label) =>
        IntegrationTransactionReadResult.Failure(
            404,
            resource,
            "not_found",
            $"{label} tidak ditemukan.");

    private static Paging NormalizePaging(int? page, int? pageSize)
    {
        var normalizedPageSize = Math.Clamp(
            pageSize ?? DefaultPageSize,
            1,
            MaxPageSize);
        var requestedPage = Math.Max(1, page ?? 1);
        var normalizedPage = Math.Min(
            requestedPage,
            int.MaxValue / normalizedPageSize);
        var skip = (normalizedPage - 1) * normalizedPageSize;
        return new Paging(normalizedPage, normalizedPageSize, skip);
    }

    private static DocumentDefinition? Definition(string documentType)
    {
        if (string.IsNullOrWhiteSpace(documentType))
        {
            return null;
        }

        var key = documentType.Trim().ToLowerInvariant();
        return key switch
        {
            "quotations" or "quotation" => new("quotations", PermissionResources.Quotation, "Quotation"),
            "sales-orders" or "sales-order" => new("sales-orders", PermissionResources.SalesOrder, "Sales Order"),
            "sales-invoices" or "sales-invoice" => new("sales-invoices", PermissionResources.SalesInvoice, "Sales Invoice"),
            "payments" or "payment" => new("payments", PermissionResources.Payment, "Payment"),
            "purchase-requests" or "purchase-request" => new("purchase-requests", PermissionResources.Purchasing, "Purchase Request"),
            "purchase-orders" or "purchase-order" => new("purchase-orders", PermissionResources.Purchasing, "Purchase Order"),
            "purchase-receipts" or "purchase-receipt" => new("purchase-receipts", PermissionResources.Purchasing, "Purchase Receipt"),
            "supplier-invoices" or "supplier-invoice" => new("supplier-invoices", PermissionResources.Purchasing, "Supplier Invoice"),
            _ => null
        };
    }

    private static TransactionField Field(
        string responseKey,
        string fieldKey,
        object? value,
        bool technical = false) =>
        new(responseKey, fieldKey, value, technical);

    private static string EntityTag(long version) =>
        $"W/\"{version}\"";

    private static ISet<string>? ParseFields(string? fields)
    {
        if (string.IsNullOrWhiteSpace(fields))
        {
            return null;
        }

        var result = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var part in fields.Split(',', StringSplitOptions.RemoveEmptyEntries))
        {
            var field = part.Trim();
            if (field.Length == 0)
            {
                continue;
            }
            if (field.Equals("line", StringComparison.OrdinalIgnoreCase))
            {
                result.Add("lines");
                continue;
            }
            if (field.StartsWith("lines.", StringComparison.OrdinalIgnoreCase))
            {
                field = "line." + field["lines.".Length..];
            }
            if (field.StartsWith("allocations.", StringComparison.OrdinalIgnoreCase))
            {
                field = "allocation." + field["allocations.".Length..];
            }
            if (field.StartsWith("instruments.", StringComparison.OrdinalIgnoreCase))
            {
                field = "instrument." + field["instruments.".Length..];
            }
            result.Add(field);
        }

        return result.Count == 0 ? null : result;
    }

    private sealed class PayloadBuilder(
        FieldAccessPolicy policy,
        ISet<string>? requested)
    {
        public Dictionary<string, object?> Payload { get; } =
            new(StringComparer.Ordinal);

        public void Add(string fieldKey, object? value) =>
            Add(fieldKey, fieldKey, value);

        public void Add(string responseKey, string fieldKey, object? value) =>
            AddCore(responseKey, fieldKey, value, technical: false);

        public void AddTechnical(string responseKey, object? value) =>
            AddCore(responseKey, responseKey, value, technical: true);

        public void AddRows(
            string responseKey,
            string prefix,
            IEnumerable<IEnumerable<TransactionField>> rows)
        {
            if (!ShouldIncludeRelation(responseKey, prefix))
            {
                return;
            }

            var rowPayloads = rows
                .Select(fields =>
                {
                    var payload = new Dictionary<string, object?>(StringComparer.Ordinal);
                    foreach (var field in fields)
                    {
                        if (ShouldIncludeChildField(
                                responseKey,
                                prefix,
                                field.ResponseKey,
                                field.FieldKey,
                                field.Technical))
                        {
                            payload[field.ResponseKey] = Protect(
                                field.FieldKey,
                                field.Value,
                                field.Technical);
                        }
                    }
                    return payload;
                })
                .Where(x => x.Count > 0)
                .ToList();
            Payload[responseKey] = rowPayloads;
        }

        private void AddCore(
            string responseKey,
            string fieldKey,
            object? value,
            bool technical)
        {
            if (!ShouldIncludeHeaderField(responseKey, fieldKey, technical))
            {
                return;
            }
            Payload[responseKey] = Protect(fieldKey, value, technical);
        }

        private bool ShouldIncludeHeaderField(
            string responseKey,
            string fieldKey,
            bool technical)
        {
            if (requested is not null &&
                !requested.Contains(responseKey) &&
                !requested.Contains(fieldKey))
            {
                return false;
            }

            return technical ||
                   policy.Rules.Count == 0 ||
                   policy.IsFormVisible(fieldKey) ||
                   policy.IsTableVisible(fieldKey);
        }

        private bool ShouldIncludeRelation(string responseKey, string prefix) =>
            requested is null ||
            requested.Contains(responseKey) ||
            requested.Any(x => x.StartsWith(prefix + ".", StringComparison.OrdinalIgnoreCase));

        private bool ShouldIncludeChildField(
            string relationKey,
            string prefix,
            string responseKey,
            string fieldKey,
            bool technical)
        {
            if (requested is not null &&
                !requested.Contains(relationKey) &&
                !requested.Contains(responseKey) &&
                !requested.Contains(fieldKey) &&
                !requested.Contains(prefix + "." + responseKey))
            {
                return false;
            }

            return technical ||
                   policy.Rules.Count == 0 ||
                   policy.IsFormVisible(fieldKey) ||
                   policy.IsTableVisible(fieldKey);
        }

        private object? Protect(
            string fieldKey,
            object? value,
            bool technical)
        {
            if (technical ||
                value is not string text ||
                policy.Rules.Count == 0 ||
                !policy.Rules.TryGetValue(fieldKey, out var rule) ||
                !rule.IsSensitive ||
                rule.CanViewUnmasked)
            {
                return value;
            }

            return FieldMasker.Mask(fieldKey, text);
        }
    }

    private sealed record TransactionField(
        string ResponseKey,
        string FieldKey,
        object? Value,
        bool Technical);

    private sealed record DocumentDefinition(
        string Key,
        string Resource,
        string Label);

    private sealed record Paging(
        int Page,
        int PageSize,
        int Skip);
}
