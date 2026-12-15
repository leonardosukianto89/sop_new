using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Finance;
using SOPAPPLICATION.Integration;
using SOPAPPLICATION.Purchasing;
using SOPAPPLICATION.Sales;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPMODEL.Entities.Finance;
using SOPMODEL.Entities.Purchasing;
using SOPMODEL.Entities.Sales;

namespace SOPDB.Integration;

public sealed class IntegrationTransactionActionService(
    ApplicationDbContext db,
    IGeneralJournalService journals,
    IQuotationService quotations,
    ISalesOrderService salesOrders,
    ISalesInvoiceService salesInvoices,
    IPaymentService payments,
    IPurchasingService purchasing,
    IIntegrationTransactionReadService reader) : IIntegrationTransactionActionService
{
    public async Task<IntegrationTransactionActionResult> ExecuteAsync(
        IntegrationTransactionActionCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default)
    {
        var definition = Definition(command.DocumentType);
        var action = NormalizeAction(command.Action);
        if (definition is null)
        {
            return IntegrationTransactionActionResult.Failure(
                404,
                null,
                command.Id,
                null,
                action,
                "unsupported_document_type",
                "Document type transaksi tidak didukung.");
        }
        if (action.Length == 0)
        {
            return IntegrationTransactionActionResult.Failure(
                400,
                definition.Resource,
                command.Id,
                null,
                action,
                "missing_action",
                "Action transaksi wajib diisi.");
        }

        var outcome = await ExecuteCoreAsync(
            definition.Key,
            command.Id,
            action,
            command.BaseVersion,
            command.Reason,
            command.ReversalDate,
            command.AcceptedQuantities,
            principal,
            cancellationToken);
        if (!outcome.Succeeded)
        {
            var message = JoinErrors(outcome.Errors);
            var statusCode = FailureStatus(message, outcome.UnsupportedAction);
            var current = statusCode == 409
                ? await CurrentDocumentAsync(definition.Key, command.Id, cancellationToken)
                : null;
            return IntegrationTransactionActionResult.Failure(
                statusCode,
                definition.Resource,
                command.Id,
                current?.Number,
                action,
                ErrorCode(statusCode, outcome.UnsupportedAction),
                message,
                current?.Version);
        }

        var document = await CurrentDocumentAsync(
            definition.Key,
            command.Id,
            cancellationToken);
        var version = document?.Version ?? outcome.Version;
        var number = outcome.Number ?? document?.Number;
        var payload = await BuildPayloadAsync(
            definition,
            command.DocumentType,
            command.Id,
            number,
            action,
            version,
            command.Fields,
            principal,
            cancellationToken);
        return IntegrationTransactionActionResult.Success(
            definition.Resource,
            command.Id,
            number,
            action,
            payload,
            version);
    }

    private async Task<ActionOutcome> ExecuteCoreAsync(
        string documentKey,
        Guid id,
        string action,
        long baseVersion,
        string? reason,
        DateOnly? reversalDate,
        IReadOnlyDictionary<Guid, decimal>? acceptedQuantities,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken) =>
        documentKey switch
        {
            "general-journals" => await ExecuteGeneralJournalAsync(
                id,
                action,
                baseVersion,
                reason,
                reversalDate,
                principal,
                cancellationToken),
            "quotations" => await ExecuteQuotationAsync(
                id,
                action,
                baseVersion,
                reason,
                acceptedQuantities,
                principal,
                cancellationToken),
            "sales-orders" => await ExecuteSalesOrderAsync(
                id,
                action,
                baseVersion,
                reason,
                principal,
                cancellationToken),
            "sales-invoices" => await ExecuteSalesInvoiceAsync(
                id,
                action,
                baseVersion,
                reason,
                principal,
                cancellationToken),
            "payments" => await ExecutePaymentAsync(
                id,
                action,
                baseVersion,
                reason,
                reversalDate,
                principal,
                cancellationToken),
            "purchase-requests" => await ExecutePurchaseRequestAsync(
                id,
                action,
                baseVersion,
                principal,
                cancellationToken),
            "purchase-orders" => await ExecutePurchaseOrderAsync(
                id,
                action,
                baseVersion,
                principal,
                cancellationToken),
            "supplier-invoices" => await ExecuteSupplierInvoiceAsync(
                id,
                action,
                baseVersion,
                principal,
                cancellationToken),
            _ => ActionOutcome.Unsupported(action)
        };

    private async Task<ActionOutcome> ExecuteGeneralJournalAsync(
        Guid id,
        string action,
        long baseVersion,
        string? reason,
        DateOnly? reversalDate,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken)
    {
        var result = action switch
        {
            "submit" => await journals.SubmitAsync(
                id,
                baseVersion,
                principal,
                cancellationToken),
            "approve" => await journals.ApproveAsync(
                id,
                baseVersion,
                principal,
                cancellationToken),
            "post" => await journals.PostAsync(
                id,
                baseVersion,
                principal,
                cancellationToken),
            "cancel" => await journals.CancelAsync(
                id,
                baseVersion,
                principal,
                cancellationToken),
            "reverse" => await journals.ReverseAsync(
                new ReverseJournalEntryCommand(
                    id,
                    baseVersion,
                    reversalDate ?? DateOnly.FromDateTime(DateTime.UtcNow),
                    reason ?? string.Empty),
                principal,
                cancellationToken),
            _ => null
        };
        return result is null
            ? ActionOutcome.Unsupported(action)
            : ActionOutcome.From(result.Succeeded, result.Id, result.Number, null, result.Errors);
    }

    private async Task<ActionOutcome> ExecuteQuotationAsync(
        Guid id,
        string action,
        long baseVersion,
        string? reason,
        IReadOnlyDictionary<Guid, decimal>? acceptedQuantities,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken)
    {
        var result = action switch
        {
            "submit" => await quotations.SubmitAsync(
                new SubmitQuotationCommand(id, baseVersion),
                principal,
                cancellationToken),
            "approve" => await quotations.ApproveAsync(
                new ApproveQuotationCommand(id, baseVersion),
                principal,
                cancellationToken),
            "reject" => await quotations.RejectAsync(
                new RejectQuotationCommand(id, reason ?? string.Empty, baseVersion),
                principal,
                cancellationToken),
            "cancel" => await quotations.CancelAsync(
                new CancelQuotationCommand(id, reason ?? string.Empty, baseVersion),
                principal,
                cancellationToken),
            "accept" => await quotations.AcceptAsync(
                new AcceptQuotationCommand(
                    id,
                    acceptedQuantities ?? new Dictionary<Guid, decimal>(),
                    baseVersion),
                principal,
                cancellationToken),
            _ => null
        };
        return result is null
            ? ActionOutcome.Unsupported(action)
            : ActionOutcome.From(result.Succeeded, result.Id, result.Number, result.Version, result.Errors);
    }

    private async Task<ActionOutcome> ExecuteSalesOrderAsync(
        Guid id,
        string action,
        long baseVersion,
        string? reason,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken)
    {
        var result = action switch
        {
            "submit" => await salesOrders.SubmitAsync(
                new SubmitSalesOrderCommand(id, baseVersion),
                principal,
                cancellationToken),
            "approve" => await salesOrders.ApproveAsync(
                new ApproveSalesOrderCommand(id, baseVersion),
                principal,
                cancellationToken),
            "cancel" => await salesOrders.CancelAsync(
                new CancelSalesOrderCommand(id, reason ?? string.Empty, baseVersion),
                principal,
                cancellationToken),
            "close" => await salesOrders.CloseAsync(
                new CloseSalesOrderCommand(id, reason ?? string.Empty, baseVersion),
                principal,
                cancellationToken),
            _ => null
        };
        return result is null
            ? ActionOutcome.Unsupported(action)
            : ActionOutcome.From(result.Succeeded, result.Id, result.Number, result.Version, result.Errors);
    }

    private async Task<ActionOutcome> ExecuteSalesInvoiceAsync(
        Guid id,
        string action,
        long baseVersion,
        string? reason,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken)
    {
        var result = action switch
        {
            "approve" => await salesInvoices.ApproveAsync(
                new ApproveSalesInvoiceCommand(id, baseVersion),
                principal,
                cancellationToken),
            "cancel" => await salesInvoices.CancelAsync(
                new CancelSalesInvoiceCommand(id, reason ?? string.Empty, baseVersion),
                principal,
                cancellationToken),
            _ => null
        };
        return result is null
            ? ActionOutcome.Unsupported(action)
            : ActionOutcome.From(result.Succeeded, result.Id, result.Number, result.Version, result.Errors);
    }

    private async Task<ActionOutcome> ExecutePaymentAsync(
        Guid id,
        string action,
        long baseVersion,
        string? reason,
        DateOnly? reversalDate,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken)
    {
        var result = action switch
        {
            "submit" => await payments.SubmitAsync(
                id,
                baseVersion,
                principal,
                cancellationToken),
            "approve" => await payments.ApproveAsync(
                id,
                baseVersion,
                principal,
                cancellationToken),
            "post" => await payments.PostAsync(id, baseVersion, principal, cancellationToken),
            "reverse" => await payments.ReverseAsync(new(id, baseVersion, reversalDate ?? DateOnly.MinValue, reason ?? ""), principal, cancellationToken),
            "cancel" => await payments.CancelAsync(
                id,
                baseVersion,
                principal,
                cancellationToken),
            _ => null
        };
        return result is null
            ? ActionOutcome.Unsupported(action)
            : ActionOutcome.From(result.Succeeded, result.Id, result.Number, null, result.Errors);
    }

    private async Task<ActionOutcome> ExecutePurchaseRequestAsync(
        Guid id,
        string action,
        long baseVersion,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken)
    {
        var result = action switch
        {
            "submit" => await purchasing.SubmitPurchaseRequestAsync(
                id,
                baseVersion,
                principal,
                cancellationToken),
            "approve" => await purchasing.ApprovePurchaseRequestAsync(
                id,
                baseVersion,
                principal,
                cancellationToken),
            _ => null
        };
        return result is null
            ? ActionOutcome.Unsupported(action)
            : ActionOutcome.From(result.Succeeded, result.Id, result.Number, null, result.Errors);
    }

    private async Task<ActionOutcome> ExecutePurchaseOrderAsync(
        Guid id,
        string action,
        long baseVersion,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken)
    {
        var result = action switch
        {
            "approve" => await purchasing.ApprovePurchaseOrderAsync(
                id,
                baseVersion,
                principal,
                cancellationToken),
            _ => null
        };
        return result is null
            ? ActionOutcome.Unsupported(action)
            : ActionOutcome.From(result.Succeeded, result.Id, result.Number, null, result.Errors);
    }

    private async Task<ActionOutcome> ExecuteSupplierInvoiceAsync(
        Guid id,
        string action,
        long baseVersion,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken)
    {
        var result = action switch
        {
            "approve" => await purchasing.ApproveSupplierInvoiceAsync(
                id,
                baseVersion,
                principal,
                cancellationToken),
            _ => null
        };
        return result is null
            ? ActionOutcome.Unsupported(action)
            : ActionOutcome.From(result.Succeeded, result.Id, result.Number, null, result.Errors);
    }

    private async Task<IReadOnlyDictionary<string, object?>> BuildPayloadAsync(
        DocumentDefinition definition,
        string requestedDocumentType,
        Guid id,
        string? number,
        string action,
        long? version,
        string? fields,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken)
    {
        IReadOnlyDictionary<string, object?>? data = null;
        if (definition.SupportsGenericRead)
        {
            var read = await reader.GetAsync(
                requestedDocumentType,
                id,
                fields,
                principal,
                cancellationToken);
            if (read.Succeeded)
            {
                data = read.Payload;
                version ??= read.Version;
            }
        }

        var payload = new Dictionary<string, object?>(StringComparer.Ordinal)
        {
            ["action"] = action,
            ["resource"] = definition.Resource,
            ["id"] = id,
            ["number"] = number,
            ["version"] = version
        };
        if (version.HasValue)
        {
            payload["etag"] = EntityTag(version.Value);
        }
        if (data is not null)
        {
            payload["data"] = data;
        }
        return payload;
    }

    private async Task<CurrentDocument?> CurrentDocumentAsync(
        string documentKey,
        Guid id,
        CancellationToken cancellationToken) =>
        documentKey switch
        {
            "general-journals" => await db.JournalEntries.AsNoTracking()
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
            _ => null
        };

    private static DocumentDefinition? Definition(string documentType)
    {
        if (string.IsNullOrWhiteSpace(documentType))
        {
            return null;
        }

        var key = documentType.Trim().ToLowerInvariant();
        return key switch
        {
            "general-journals" or "general-journal" => new(
                "general-journals",
                PermissionResources.GeneralJournal,
                false),
            "quotations" or "quotation" => new(
                "quotations",
                PermissionResources.Quotation,
                true),
            "sales-orders" or "sales-order" => new(
                "sales-orders",
                PermissionResources.SalesOrder,
                true),
            "sales-invoices" or "sales-invoice" => new(
                "sales-invoices",
                PermissionResources.SalesInvoice,
                true),
            "payments" or "payment" => new(
                "payments",
                PermissionResources.Payment,
                true),
            "purchase-requests" or "purchase-request" => new(
                "purchase-requests",
                PermissionResources.Purchasing,
                true),
            "purchase-orders" or "purchase-order" => new(
                "purchase-orders",
                PermissionResources.Purchasing,
                true),
            "purchase-receipts" or "purchase-receipt" => new(
                "purchase-receipts",
                PermissionResources.Purchasing,
                true),
            "supplier-invoices" or "supplier-invoice" => new(
                "supplier-invoices",
                PermissionResources.Purchasing,
                true),
            _ => null
        };
    }

    private static string NormalizeAction(string action)
    {
        var value = action.Trim().ToLowerInvariant();
        return value switch
        {
            "submit-approval" or "submit_for_approval" or "submit-for-approval" => "submit",
            _ => value
        };
    }

    private static string JoinErrors(IReadOnlyList<string>? errors) =>
        errors is { Count: > 0 }
            ? string.Join("; ", errors)
            : "Action transaksi gagal.";

    private static int FailureStatus(string message, bool unsupportedAction)
    {
        if (unsupportedAction)
        {
            return 404;
        }
        if (message.Contains("tidak ditemukan", StringComparison.OrdinalIgnoreCase))
        {
            return 404;
        }
        if (message.Contains("Tidak memiliki akses", StringComparison.OrdinalIgnoreCase))
        {
            return 403;
        }
        if (message.Contains("sudah berubah. Version saat ini", StringComparison.OrdinalIgnoreCase))
        {
            return 409;
        }
        return 422;
    }

    private static string ErrorCode(int statusCode, bool unsupportedAction) =>
        unsupportedAction
            ? "unsupported_action"
            : statusCode switch
            {
                403 => "permission_denied",
                404 => "not_found",
                409 => "stale_update",
                _ => "business_rule_failed"
            };

    private static string EntityTag(long version) =>
        $"W/\"{version}\"";

    private sealed record ActionOutcome(
        bool Succeeded,
        Guid? Id,
        string? Number,
        long? Version,
        IReadOnlyList<string>? Errors,
        bool UnsupportedAction)
    {
        public static ActionOutcome From(
            bool succeeded,
            Guid? id,
            string? number,
            long? version,
            IReadOnlyList<string>? errors) =>
            new(succeeded, id, number, version, errors, false);

        public static ActionOutcome Unsupported(string action) =>
            new(
                false,
                null,
                null,
                null,
                [$"Action '{action}' tidak didukung untuk document type ini."],
                true);
    }

    private sealed record CurrentDocument(
        string Number,
        long Version);

    private sealed record DocumentDefinition(
        string Key,
        string Resource,
        bool SupportsGenericRead);
}
