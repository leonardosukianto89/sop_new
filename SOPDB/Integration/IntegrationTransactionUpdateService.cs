using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Integration;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;
using SOPDB.Finance;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Crm;
using SOPMODEL.Entities.Finance;
using SOPMODEL.Entities.MasterData;
using SOPMODEL.Entities.Purchasing;
using SOPMODEL.Entities.Sales;

namespace SOPDB.Integration;

public sealed class IntegrationTransactionUpdateService(
    ApplicationDbContext db,
    IPermissionChecker permissionChecker,
    AuditService audit,
    IIntegrationTransactionReadService reader) : IIntegrationTransactionUpdateService
{
    public async Task<IntegrationTransactionUpdateResult> UpdateAsync(
        IntegrationTransactionUpdateCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default)
    {
        var documentType = NormalizeDocumentType(command.DocumentType);
        return documentType switch
        {
            "quotations" => await UpdateQuotationAsync(
                command,
                principal,
                cancellationToken),
            "sales-orders" => await UpdateSalesOrderAsync(
                command,
                principal,
                cancellationToken),
            "payments" => await UpdatePaymentAsync(
                command,
                principal,
                cancellationToken),
            "purchase-requests" => await UpdatePurchaseRequestAsync(
                command,
                principal,
                cancellationToken),
            "purchase-orders" => await UpdatePurchaseOrderAsync(
                command,
                principal,
                cancellationToken),
            "supplier-invoices" => await UpdateSupplierInvoiceAsync(
                command,
                principal,
                cancellationToken),
            "sales-invoices" => await UpdateSalesInvoiceAsync(
                command,
                principal,
                cancellationToken),
            "" => IntegrationTransactionUpdateResult.Failure(
                400,
                null,
                command.Id,
                null,
                "missing_document_type",
                "Document type transaksi wajib diisi."),
            _ => IntegrationTransactionUpdateResult.Failure(
                404,
                null,
                command.Id,
                null,
                "unsupported_document_type",
                "Update API untuk document type ini belum didukung.")
        };
    }

    private async Task<IntegrationTransactionUpdateResult> UpdateQuotationAsync(
        IntegrationTransactionUpdateCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken)
    {
        if (!await permissionChecker.HasPermissionAsync(
                principal,
                PermissionResources.Quotation,
                PermissionActions.Edit))
        {
            return Failure(
                403,
                PermissionResources.Quotation,
                command.Id,
                null,
                "permission_denied",
                "Tidak memiliki akses mengubah Quotation.");
        }
        var actorId = ActorId(principal);
        if (!actorId.HasValue)
        {
            return Failure(
                403,
                PermissionResources.Quotation,
                command.Id,
                null,
                "invalid_actor",
                "Identitas actor tidak valid.");
        }

        var quotation = await db.Quotations.SingleOrDefaultAsync(
            x => x.Id == command.Id && !x.IsDeleted,
            cancellationToken);
        if (quotation is null)
        {
            return Failure(
                404,
                PermissionResources.Quotation,
                command.Id,
                null,
                "not_found",
                "Quotation tidak ditemukan.");
        }
        if (quotation.Version != command.BaseVersion)
        {
            return Failure(
                409,
                PermissionResources.Quotation,
                quotation.Id,
                quotation.Number,
                "stale_update",
                $"Quotation sudah berubah. Version saat ini {quotation.Version}.",
                quotation.Version);
        }
        if (quotation.Status != QuotationStatuses.Draft)
        {
            return Failure(
                422,
                PermissionResources.Quotation,
                quotation.Id,
                quotation.Number,
                "business_rule_failed",
                "Quotation hanya dapat diupdate saat Draft.",
                quotation.Version);
        }

        var validation = await ValidateQuotationAsync(
            command,
            quotation,
            cancellationToken);
        if (validation is not null)
        {
            return validation with
            {
                Id = quotation.Id,
                Number = quotation.Number,
                Version = quotation.Version
            };
        }

        var opportunity = await db.Opportunities.AsNoTracking()
            .SingleAsync(x => x.Id == command.OpportunityId, cancellationToken);
        var before = Snapshot(quotation);
        quotation.OpportunityId = opportunity.Id;
        quotation.CustomerId = opportunity.BusinessPartnerId;
        quotation.CurrencyId = opportunity.CurrencyId;
        quotation.SalesPriceListId = command.SalesPriceListId;
        quotation.PaymentTermId = command.PaymentTermId;
        quotation.QuotationDate = command.QuotationDate!.Value;
        quotation.ValidUntil = command.ValidUntil!.Value;
        quotation.ExchangeRate = command.ExchangeRate!.Value;
        quotation.Notes = Clean(command.Notes ?? command.Note, 2000);
        quotation.TermsAndConditions = Clean(command.TermsAndConditions, 4000);
        quotation.UpdatedAt = DateTime.UtcNow;
        quotation.UpdatedBy = actorId.Value;
        quotation.Version++;
        await db.SaveChangesAsync(cancellationToken);

        await audit.WriteAsync(
            principal,
            "UPDATE",
            PermissionResources.Quotation,
            quotation.Id.ToString(),
            $"update Quotation {quotation.Number}.",
            before,
            Snapshot(quotation),
            cancellationToken: cancellationToken);
        return await SuccessAsync(
            PermissionResources.Quotation,
            "quotations",
            quotation.Id,
            quotation.Number,
            command.Fields,
            principal,
            cancellationToken);
    }

    private async Task<IntegrationTransactionUpdateResult> UpdateSalesOrderAsync(
        IntegrationTransactionUpdateCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken)
    {
        if (!await permissionChecker.HasPermissionAsync(
                principal,
                PermissionResources.SalesOrder,
                PermissionActions.Edit))
        {
            return Failure(
                403,
                PermissionResources.SalesOrder,
                command.Id,
                null,
                "permission_denied",
                "Tidak memiliki akses mengubah Sales Order.");
        }
        var actorId = ActorId(principal);
        if (!actorId.HasValue)
        {
            return Failure(
                403,
                PermissionResources.SalesOrder,
                command.Id,
                null,
                "invalid_actor",
                "Identitas actor tidak valid.");
        }

        var order = await db.SalesOrders.SingleOrDefaultAsync(
            x => x.Id == command.Id && !x.IsDeleted,
            cancellationToken);
        if (order is null)
        {
            return Failure(
                404,
                PermissionResources.SalesOrder,
                command.Id,
                null,
                "not_found",
                "Sales Order tidak ditemukan.");
        }
        if (order.Version != command.BaseVersion)
        {
            return Failure(
                409,
                PermissionResources.SalesOrder,
                order.Id,
                order.Number,
                "stale_update",
                $"Sales Order sudah berubah. Version saat ini {order.Version}.",
                order.Version);
        }
        if (order.Status != SalesOrderStatuses.Draft)
        {
            return Failure(
                422,
                PermissionResources.SalesOrder,
                order.Id,
                order.Number,
                "business_rule_failed",
                "Sales Order hanya dapat diupdate saat Draft.",
                order.Version);
        }

        var validation = await ValidateSalesOrderAsync(
            command,
            order,
            cancellationToken);
        if (validation is not null)
        {
            return validation with
            {
                Id = order.Id,
                Number = order.Number,
                Version = order.Version
            };
        }

        var quotation = await db.Quotations.AsNoTracking()
            .SingleAsync(x => x.Id == command.QuotationId, cancellationToken);
        var before = Snapshot(order);
        order.QuotationId = quotation.Id;
        order.CustomerId = quotation.CustomerId;
        order.CurrencyId = quotation.CurrencyId;
        order.SalesPriceListId = quotation.SalesPriceListId;
        order.PaymentTermId = command.PaymentTermId ?? quotation.PaymentTermId;
        order.OrderDate = command.OrderDate!.Value;
        order.ExchangeRate = command.ExchangeRate!.Value;
        order.Notes = Clean(command.Notes ?? command.Note, 2000);
        order.UpdatedAt = DateTime.UtcNow;
        order.UpdatedBy = actorId.Value;
        order.Version++;
        await db.SaveChangesAsync(cancellationToken);

        await audit.WriteAsync(
            principal,
            "UPDATE",
            PermissionResources.SalesOrder,
            order.Id.ToString(),
            $"update Sales Order {order.Number}.",
            before,
            Snapshot(order),
            cancellationToken: cancellationToken);
        return await SuccessAsync(
            PermissionResources.SalesOrder,
            "sales-orders",
            order.Id,
            order.Number,
            command.Fields,
            principal,
            cancellationToken);
    }

    private async Task<IntegrationTransactionUpdateResult> UpdatePaymentAsync(
        IntegrationTransactionUpdateCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken)
    {
        if (!await permissionChecker.HasPermissionAsync(
                principal,
                PermissionResources.Payment,
                PermissionActions.Edit))
        {
            return Failure(
                403,
                PermissionResources.Payment,
                command.Id,
                null,
                "permission_denied",
                "Tidak memiliki akses mengubah Payment.");
        }
        var actorId = ActorId(principal);
        if (!actorId.HasValue)
        {
            return Failure(
                403,
                PermissionResources.Payment,
                command.Id,
                null,
                "invalid_actor",
                "Identitas actor tidak valid.");
        }

        var payment = await db.Payments.SingleOrDefaultAsync(
            x => x.Id == command.Id,
            cancellationToken);
        if (payment is null)
        {
            return Failure(
                404,
                PermissionResources.Payment,
                command.Id,
                null,
                "not_found",
                "Payment tidak ditemukan.");
        }
        if (payment.Version != command.BaseVersion)
        {
            return Failure(
                409,
                PermissionResources.Payment,
                payment.Id,
                payment.Number,
                "stale_update",
                $"Payment sudah berubah. Version saat ini {payment.Version}.",
                payment.Version);
        }
        if (payment.Status != PaymentStatuses.Draft)
        {
            return Failure(
                422,
                PermissionResources.Payment,
                payment.Id,
                payment.Number,
                "business_rule_failed",
                "Payment hanya dapat diupdate saat Draft.",
                payment.Version);
        }

        var validation = await ValidatePaymentAsync(command, cancellationToken);
        if (validation is not null)
        {
            return validation with
            {
                Id = payment.Id,
                Number = payment.Number,
                Version = payment.Version
            };
        }
        if (payment.AppliedAmount > 0m &&
            (payment.Direction != command.Direction ||
             payment.BusinessPartnerId != command.BusinessPartnerId ||
             payment.CurrencyId != command.CurrencyId))
        {
            return Failure(
                422,
                PermissionResources.Payment,
                payment.Id,
                payment.Number,
                "business_rule_failed",
                "Payment yang sudah memiliki allocation tidak boleh mengubah direction, partner, atau currency.");
        }
        if (payment.AppliedAmount > command.Amount!.Value)
        {
            return Failure(
                422,
                PermissionResources.Payment,
                payment.Id,
                payment.Number,
                "business_rule_failed",
                "Amount Payment tidak boleh lebih kecil dari applied amount.",
                payment.Version);
        }

        var before = Snapshot(payment);
        payment.Direction = command.Direction!;
        payment.BranchId = command.BranchId!.Value;
        payment.BusinessPartnerId = command.BusinessPartnerId;
        payment.CurrencyId = command.CurrencyId!.Value;
        payment.PaymentMethodId = command.PaymentMethodId!.Value;
        payment.CashBankAccountId = command.CashBankAccountId;
        payment.PartnerBankAccountId = command.PartnerBankAccountId;
        payment.TransactionDate = command.TransactionDate!.Value;
        payment.ValueDate = command.ValueDate!.Value;
        payment.Amount = command.Amount.Value;
        payment.ExchangeRateSnapshot = command.ExchangeRateSnapshot ?? 1m;
        payment.ReferenceNumber = Clean(command.ReferenceNumber, 70);
        payment.Note = Clean(command.Note, 1000);
        payment.UpdatedAt = DateTime.UtcNow;
        payment.UpdatedBy = actorId.Value;
        payment.Version++;
        await db.SaveChangesAsync(cancellationToken);

        await audit.WriteAsync(
            principal,
            "UPDATE",
            PermissionResources.Payment,
            payment.Id.ToString(),
            $"update Payment {payment.Number}.",
            before,
            Snapshot(payment),
            cancellationToken: cancellationToken);
        return await SuccessAsync(
            PermissionResources.Payment,
            "payments",
            payment.Id,
            payment.Number,
            command.Fields,
            principal,
            cancellationToken);
    }

    private async Task<IntegrationTransactionUpdateResult> UpdatePurchaseRequestAsync(
        IntegrationTransactionUpdateCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken)
    {
        if (!await permissionChecker.HasPermissionAsync(
                principal,
                PermissionResources.Purchasing,
                PermissionActions.Edit))
        {
            return Failure(
                403,
                PermissionResources.Purchasing,
                command.Id,
                null,
                "permission_denied",
                "Tidak memiliki akses mengubah Purchase Request.");
        }
        var actorId = ActorId(principal);
        if (!actorId.HasValue)
        {
            return Failure(
                403,
                PermissionResources.Purchasing,
                command.Id,
                null,
                "invalid_actor",
                "Identitas actor tidak valid.");
        }

        var request = await db.PurchaseRequests.SingleOrDefaultAsync(
            x => x.Id == command.Id,
            cancellationToken);
        if (request is null)
        {
            return Failure(
                404,
                PermissionResources.Purchasing,
                command.Id,
                null,
                "not_found",
                "Purchase Request tidak ditemukan.");
        }
        if (request.Version != command.BaseVersion)
        {
            return Failure(
                409,
                PermissionResources.Purchasing,
                request.Id,
                request.Number,
                "stale_update",
                $"Purchase Request sudah berubah. Version saat ini {request.Version}.",
                request.Version);
        }
        if (request.Status != PurchaseRequestStatuses.Draft)
        {
            return Failure(
                422,
                PermissionResources.Purchasing,
                request.Id,
                request.Number,
                "business_rule_failed",
                "Purchase Request hanya dapat diupdate saat Draft.",
                request.Version);
        }

        var validation = await ValidatePurchaseRequestAsync(command, cancellationToken);
        if (validation is not null)
        {
            return validation with
            {
                Id = request.Id,
                Number = request.Number,
                Version = request.Version
            };
        }

        var before = Snapshot(request);
        request.BranchId = command.BranchId!.Value;
        request.DepartmentId = command.DepartmentId!.Value;
        request.WarehouseId = command.WarehouseId;
        request.CurrencyId = command.CurrencyId!.Value;
        request.RequesterUserId = command.RequesterUserId ?? actorId.Value;
        request.RequestDate = command.RequestDate!.Value;
        request.RequiredDate = command.RequiredDate!.Value;
        request.SourceType = Clean(command.SourceType, 30) ?? "Manual";
        request.SourceReference = Clean(command.SourceReference, 100);
        request.Note = Clean(command.Note, 1000);
        request.UpdatedAt = DateTime.UtcNow;
        request.UpdatedBy = actorId.Value;
        request.Version++;
        await db.SaveChangesAsync(cancellationToken);

        await audit.WriteAsync(
            principal,
            "UPDATE",
            PermissionResources.Purchasing,
            request.Id.ToString(),
            $"update Purchase Request {request.Number}.",
            before,
            Snapshot(request),
            cancellationToken: cancellationToken);
        return await SuccessAsync(
            PermissionResources.Purchasing,
            "purchase-requests",
            request.Id,
            request.Number,
            command.Fields,
            principal,
            cancellationToken);
    }

    private async Task<IntegrationTransactionUpdateResult> UpdatePurchaseOrderAsync(
        IntegrationTransactionUpdateCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken)
    {
        if (!await permissionChecker.HasPermissionAsync(
                principal,
                PermissionResources.Purchasing,
                PermissionActions.Edit))
        {
            return Failure(
                403,
                PermissionResources.Purchasing,
                command.Id,
                null,
                "permission_denied",
                "Tidak memiliki akses mengubah Purchase Order.");
        }
        var actorId = ActorId(principal);
        if (!actorId.HasValue)
        {
            return Failure(
                403,
                PermissionResources.Purchasing,
                command.Id,
                null,
                "invalid_actor",
                "Identitas actor tidak valid.");
        }

        var order = await db.PurchaseOrders.SingleOrDefaultAsync(
            x => x.Id == command.Id,
            cancellationToken);
        if (order is null)
        {
            return Failure(
                404,
                PermissionResources.Purchasing,
                command.Id,
                null,
                "not_found",
                "Purchase Order tidak ditemukan.");
        }
        if (order.Version != command.BaseVersion)
        {
            return Failure(
                409,
                PermissionResources.Purchasing,
                order.Id,
                order.Number,
                "stale_update",
                $"Purchase Order sudah berubah. Version saat ini {order.Version}.",
                order.Version);
        }
        if (order.Status != PurchaseOrderStatuses.Draft)
        {
            return Failure(
                422,
                PermissionResources.Purchasing,
                order.Id,
                order.Number,
                "business_rule_failed",
                "Purchase Order hanya dapat diupdate saat Draft.",
                order.Version);
        }

        var validation = await ValidatePurchaseOrderAsync(command, cancellationToken);
        if (validation is not null)
        {
            return validation with
            {
                Id = order.Id,
                Number = order.Number,
                Version = order.Version
            };
        }

        var before = Snapshot(order);
        order.SupplierId = command.SupplierId!.Value;
        order.BranchId = command.BranchId!.Value;
        order.DepartmentId = command.DepartmentId!.Value;
        order.WarehouseId = command.WarehouseId;
        order.CurrencyId = command.CurrencyId!.Value;
        order.PaymentTermId = command.PaymentTermId;
        order.OrderDate = command.PurchaseOrderDate!.Value;
        order.RequiredDate = command.RequiredDate!.Value;
        order.ExchangeRateSnapshot = command.ExchangeRateSnapshot!.Value;
        order.FreightAmount = command.FreightAmount ?? 0m;
        order.TotalAmount =
            order.SubtotalAmount +
            order.TaxAmount +
            order.FreightAmount;
        order.Note = Clean(command.Note, 1000);
        order.UpdatedAt = DateTime.UtcNow;
        order.UpdatedBy = actorId.Value;
        order.Version++;
        await db.SaveChangesAsync(cancellationToken);

        await audit.WriteAsync(
            principal,
            "UPDATE",
            PermissionResources.Purchasing,
            order.Id.ToString(),
            $"update Purchase Order {order.Number}.",
            before,
            Snapshot(order),
            cancellationToken: cancellationToken);
        return await SuccessAsync(
            PermissionResources.Purchasing,
            "purchase-orders",
            order.Id,
            order.Number,
            command.Fields,
            principal,
            cancellationToken);
    }

    private async Task<IntegrationTransactionUpdateResult> UpdateSupplierInvoiceAsync(
        IntegrationTransactionUpdateCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken)
    {
        if (!await permissionChecker.HasPermissionAsync(
                principal,
                PermissionResources.Purchasing,
                PermissionActions.Edit))
        {
            return Failure(
                403,
                PermissionResources.Purchasing,
                command.Id,
                null,
                "permission_denied",
                "Tidak memiliki akses mengubah Supplier Invoice.");
        }
        var actorId = ActorId(principal);
        if (!actorId.HasValue)
        {
            return Failure(
                403,
                PermissionResources.Purchasing,
                command.Id,
                null,
                "invalid_actor",
                "Identitas actor tidak valid.");
        }

        var invoice = await db.SupplierInvoices.SingleOrDefaultAsync(
            x => x.Id == command.Id,
            cancellationToken);
        if (invoice is null)
        {
            return Failure(
                404,
                PermissionResources.Purchasing,
                command.Id,
                null,
                "not_found",
                "Supplier Invoice tidak ditemukan.");
        }
        if (invoice.Version != command.BaseVersion)
        {
            return Failure(
                409,
                PermissionResources.Purchasing,
                invoice.Id,
                invoice.Number,
                "stale_update",
                $"Supplier Invoice sudah berubah. Version saat ini {invoice.Version}.",
                invoice.Version);
        }
        if (invoice.Status != SupplierInvoiceStatuses.Draft)
        {
            return Failure(
                422,
                PermissionResources.Purchasing,
                invoice.Id,
                invoice.Number,
                "business_rule_failed",
                "Supplier Invoice hanya dapat diupdate saat Draft.",
                invoice.Version);
        }

        var validation = await ValidateSupplierInvoiceAsync(
            command,
            invoice,
            cancellationToken);
        if (validation is not null)
        {
            return validation with
            {
                Id = invoice.Id,
                Number = invoice.Number,
                Version = invoice.Version
            };
        }

        var before = Snapshot(invoice);
        invoice.SupplierInvoiceNumber = Clean(command.SupplierInvoiceNumber, 80)!;
        var tax = InvoiceTaxSnapshotService.Read(invoice.TaxCalculationSnapshotJson);
        if (tax is not null && invoice.InvoiceDate != command.InvoiceDate!.Value)
        {
            var date = invoice.InvoiceDate;
            invoice.InvoiceDate = command.InvoiceDate.Value;
            try { await new InvoiceTaxSnapshotService(db, permissionChecker).ApplyAsync(invoice,
                await db.SupplierInvoiceLines.Where(x => x.SupplierInvoiceId == invoice.Id).ToArrayAsync(cancellationToken), InvoiceTaxSnapshotService.CodeIds(tax), principal, cancellationToken); }
            catch (Exception exception) when (exception is InvalidOperationException or UnauthorizedAccessException)
            { invoice.InvoiceDate = date; return Failure(422, PermissionResources.Purchasing, invoice.Id, invoice.Number, "tax_calculation_failed", exception.Message, invoice.Version); }
        }
        invoice.InvoiceDate = command.InvoiceDate!.Value;
        invoice.DueDate = command.DueDate!.Value;
        invoice.FreightAmount = command.FreightAmount ?? 0m;
        invoice.TotalAmount =
            invoice.SubtotalAmount +
            invoice.TaxAmount +
            invoice.FreightAmount;
        invoice.Note = Clean(command.Note, 1000);
        invoice.UpdatedAt = DateTime.UtcNow;
        invoice.UpdatedBy = actorId.Value;
        invoice.Version++;
        await db.SaveChangesAsync(cancellationToken);

        await audit.WriteAsync(
            principal,
            "UPDATE",
            PermissionResources.Purchasing,
            invoice.Id.ToString(),
            $"update Supplier Invoice {invoice.Number}.",
            before,
            Snapshot(invoice),
            cancellationToken: cancellationToken);
        return await SuccessAsync(
            PermissionResources.Purchasing,
            "supplier-invoices",
            invoice.Id,
            invoice.Number,
            command.Fields,
            principal,
            cancellationToken);
    }

    private async Task<IntegrationTransactionUpdateResult> UpdateSalesInvoiceAsync(
        IntegrationTransactionUpdateCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken)
    {
        if (!await permissionChecker.HasPermissionAsync(
                principal,
                PermissionResources.SalesInvoice,
                PermissionActions.Edit))
        {
            return Failure(
                403,
                PermissionResources.SalesInvoice,
                command.Id,
                null,
                "permission_denied",
                "Tidak memiliki akses mengubah Sales Invoice.");
        }
        var actorId = ActorId(principal);
        if (!actorId.HasValue)
        {
            return Failure(
                403,
                PermissionResources.SalesInvoice,
                command.Id,
                null,
                "invalid_actor",
                "Identitas actor tidak valid.");
        }

        var invoice = await db.SalesInvoices.SingleOrDefaultAsync(
            x => x.Id == command.Id,
            cancellationToken);
        if (invoice is null)
        {
            return Failure(
                404,
                PermissionResources.SalesInvoice,
                command.Id,
                null,
                "not_found",
                "Sales Invoice tidak ditemukan.");
        }
        if (invoice.Version != command.BaseVersion)
        {
            return Failure(
                409,
                PermissionResources.SalesInvoice,
                invoice.Id,
                invoice.Number,
                "stale_update",
                $"Sales Invoice sudah berubah. Version saat ini {invoice.Version}.",
                invoice.Version);
        }
        if (invoice.Status != SalesInvoiceStatuses.Draft)
        {
            return Failure(
                422,
                PermissionResources.SalesInvoice,
                invoice.Id,
                invoice.Number,
                "business_rule_failed",
                "Sales Invoice hanya dapat diupdate saat Draft.",
                invoice.Version);
        }

        var validation = await ValidateSalesInvoiceAsync(command, cancellationToken);
        if (validation is not null)
        {
            return validation with
            {
                Id = invoice.Id,
                Number = invoice.Number,
                Version = invoice.Version
            };
        }

        var before = Snapshot(invoice);
        invoice.BranchId = command.BranchId!.Value;
        var tax = InvoiceTaxSnapshotService.Read(invoice.TaxCalculationSnapshotJson);
        if (tax is not null && invoice.InvoiceDate != command.InvoiceDate!.Value)
        {
            var date = invoice.InvoiceDate;
            invoice.InvoiceDate = command.InvoiceDate.Value;
            try { await new InvoiceTaxSnapshotService(db, permissionChecker).ApplyAsync(invoice,
                await db.SalesInvoiceLines.Where(x => x.SalesInvoiceId == invoice.Id).ToArrayAsync(cancellationToken), InvoiceTaxSnapshotService.CodeIds(tax), principal, cancellationToken); }
            catch (Exception exception) when (exception is InvalidOperationException or UnauthorizedAccessException)
            { invoice.InvoiceDate = date; return Failure(422, PermissionResources.SalesInvoice, invoice.Id, invoice.Number, "tax_calculation_failed", exception.Message, invoice.Version); }
        }
        invoice.InvoiceDate = command.InvoiceDate!.Value;
        invoice.DueDate = command.DueDate!.Value;
        invoice.FreightAmount = command.FreightAmount ?? 0m;
        invoice.TotalAmount =
            invoice.SubtotalAmount -
            invoice.DiscountAmount +
            invoice.TaxAmount +
            invoice.FreightAmount;
        invoice.Note = Clean(command.Note, 1000);
        invoice.UpdatedAt = DateTime.UtcNow;
        invoice.UpdatedBy = actorId.Value;
        invoice.Version++;
        await db.SaveChangesAsync(cancellationToken);

        await audit.WriteAsync(
            principal,
            "UPDATE",
            PermissionResources.SalesInvoice,
            invoice.Id.ToString(),
            $"update Sales Invoice {invoice.Number}.",
            before,
            Snapshot(invoice),
            cancellationToken: cancellationToken);
        return await SuccessAsync(
            PermissionResources.SalesInvoice,
            "sales-invoices",
            invoice.Id,
            invoice.Number,
            command.Fields,
            principal,
            cancellationToken);
    }

    private async Task<IntegrationTransactionUpdateResult?> ValidateQuotationAsync(
        IntegrationTransactionUpdateCommand command,
        Quotation quotation,
        CancellationToken cancellationToken)
    {
        var required = Require(
            PermissionResources.Quotation,
            ("opportunityId", command.OpportunityId),
            ("businessPartnerId", command.BusinessPartnerId),
            ("currencyId", command.CurrencyId));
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
        if (command.ValidUntil.Value.Date < command.QuotationDate.Value.Date)
        {
            return Invalid(PermissionResources.Quotation, "validUntil tidak boleh lebih awal dari quotationDate.");
        }
        if (!command.ExchangeRate.HasValue ||
            command.ExchangeRate.Value <= 0m)
        {
            return Invalid(PermissionResources.Quotation, "exchangeRate wajib lebih besar dari 0.");
        }

        var opportunity = await db.Opportunities.AsNoTracking()
            .SingleOrDefaultAsync(
                x => x.Id == command.OpportunityId &&
                     !x.IsDeleted,
                cancellationToken);
        if (opportunity is null ||
            opportunity.Status != OpportunityStatuses.Open ||
            opportunity.Stage == OpportunityStages.New)
        {
            return Invalid(PermissionResources.Quotation, "opportunityId tidak valid untuk Quotation.");
        }
        if (command.BusinessPartnerId != opportunity.BusinessPartnerId)
        {
            return Invalid(PermissionResources.Quotation, "businessPartnerId harus sama dengan customer Opportunity.");
        }
        if (command.CurrencyId != opportunity.CurrencyId)
        {
            return Invalid(PermissionResources.Quotation, "currencyId harus sama dengan currency Opportunity.");
        }
        if (!await db.BusinessPartners.AsNoTracking().AnyAsync(
                x => x.Id == opportunity.BusinessPartnerId &&
                     x.IsActive &&
                     (x.PartnerType == "Customer" || x.PartnerType == "Both"),
                cancellationToken))
        {
            return Invalid(PermissionResources.Quotation, "customer Opportunity tidak valid.");
        }
        if (command.SalesPriceListId.HasValue &&
            !await db.SalesPriceLists.AsNoTracking().AnyAsync(
                x => x.Id == command.SalesPriceListId &&
                     x.CurrencyId == opportunity.CurrencyId &&
                     x.IsActive &&
                     !x.IsDeleted,
                cancellationToken))
        {
            return Invalid(PermissionResources.Quotation, "salesPriceListId tidak valid untuk currency Opportunity.");
        }
        if (command.PaymentTermId.HasValue &&
            !await db.PaymentTerms.AsNoTracking().AnyAsync(
                x => x.Id == command.PaymentTermId &&
                     x.IsActive &&
                     !x.IsDeleted &&
                     (x.AppliesTo == PaymentTermAppliesTo.Sales ||
                      x.AppliesTo == PaymentTermAppliesTo.Both),
                cancellationToken))
        {
            return Invalid(PermissionResources.Quotation, "paymentTermId tidak valid untuk Sales.");
        }

        var hasLines = await db.QuotationLines.AsNoTracking().AnyAsync(
            x => x.QuotationId == quotation.Id,
            cancellationToken);
        if (hasLines &&
            (quotation.OpportunityId != opportunity.Id ||
             quotation.CustomerId != opportunity.BusinessPartnerId ||
             quotation.CurrencyId != opportunity.CurrencyId ||
             quotation.SalesPriceListId != command.SalesPriceListId))
        {
            return Failure(
                422,
                PermissionResources.Quotation,
                quotation.Id,
                quotation.Number,
                "business_rule_failed",
                "Quotation yang sudah memiliki line tidak boleh mengubah opportunity, customer, currency, atau sales price list.",
                quotation.Version);
        }
        return null;
    }

    private async Task<IntegrationTransactionUpdateResult?> ValidateSalesOrderAsync(
        IntegrationTransactionUpdateCommand command,
        SalesOrder order,
        CancellationToken cancellationToken)
    {
        var required = Require(
            PermissionResources.SalesOrder,
            ("quotationId", command.QuotationId),
            ("businessPartnerId", command.BusinessPartnerId),
            ("currencyId", command.CurrencyId));
        if (required is not null)
        {
            return required;
        }
        if (!command.OrderDate.HasValue)
        {
            return Invalid(PermissionResources.SalesOrder, "orderDate wajib diisi.");
        }
        if (!command.ExchangeRate.HasValue ||
            command.ExchangeRate.Value <= 0m)
        {
            return Invalid(PermissionResources.SalesOrder, "exchangeRate wajib lebih besar dari 0.");
        }

        var quotation = await db.Quotations.AsNoTracking()
            .SingleOrDefaultAsync(
                x => x.Id == command.QuotationId &&
                     !x.IsDeleted,
                cancellationToken);
        if (quotation is null ||
            quotation.Status != QuotationStatuses.Accepted)
        {
            return Invalid(PermissionResources.SalesOrder, "quotationId harus Quotation Accepted.");
        }
        if (DateTime.UtcNow.Date > quotation.ValidUntil.Date)
        {
            return Invalid(PermissionResources.SalesOrder, "Quotation sudah expired.");
        }
        if (command.OrderDate.Value.Date < quotation.QuotationDate.Date)
        {
            return Invalid(PermissionResources.SalesOrder, "orderDate tidak boleh lebih awal dari quotationDate.");
        }
        if (command.BusinessPartnerId != quotation.CustomerId)
        {
            return Invalid(PermissionResources.SalesOrder, "businessPartnerId harus sama dengan customer Quotation.");
        }
        if (command.CurrencyId != quotation.CurrencyId)
        {
            return Invalid(PermissionResources.SalesOrder, "currencyId harus sama dengan currency Quotation.");
        }
        if (command.SalesPriceListId.HasValue &&
            command.SalesPriceListId != quotation.SalesPriceListId)
        {
            return Invalid(PermissionResources.SalesOrder, "salesPriceListId harus sama dengan Sales Price List Quotation.");
        }
        if (command.PaymentTermId.HasValue &&
            !await db.PaymentTerms.AsNoTracking().AnyAsync(
                x => x.Id == command.PaymentTermId &&
                     x.IsActive &&
                     !x.IsDeleted &&
                     (x.AppliesTo == PaymentTermAppliesTo.Sales ||
                      x.AppliesTo == PaymentTermAppliesTo.Both),
                cancellationToken))
        {
            return Invalid(PermissionResources.SalesOrder, "paymentTermId tidak valid untuk Sales.");
        }

        var hasLines = await db.SalesOrderLines.AsNoTracking().AnyAsync(
            x => x.SalesOrderId == order.Id,
            cancellationToken);
        if (hasLines &&
            (order.QuotationId != quotation.Id ||
             order.CustomerId != quotation.CustomerId ||
             order.CurrencyId != quotation.CurrencyId ||
             order.SalesPriceListId != quotation.SalesPriceListId))
        {
            return Failure(
                422,
                PermissionResources.SalesOrder,
                order.Id,
                order.Number,
                "business_rule_failed",
                "Sales Order yang sudah memiliki line tidak boleh mengubah quotation, customer, currency, atau sales price list.",
                order.Version);
        }
        return null;
    }

    private async Task<IntegrationTransactionUpdateResult?> ValidatePaymentAsync(
        IntegrationTransactionUpdateCommand command,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(command.Direction) ||
            !PaymentDirections.All.Contains(command.Direction))
        {
            return Invalid(PermissionResources.Payment, "direction tidak valid.");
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
        if (command.ValueDate.Value < command.TransactionDate.Value)
        {
            return Invalid(PermissionResources.Payment, "valueDate tidak boleh lebih awal dari transactionDate.");
        }
        if (!command.Amount.HasValue || command.Amount.Value <= 0m)
        {
            return Invalid(PermissionResources.Payment, "amount wajib lebih besar dari 0.");
        }
        if (command.ExchangeRateSnapshot.HasValue &&
            command.ExchangeRateSnapshot.Value <= 0m)
        {
            return Invalid(PermissionResources.Payment, "exchangeRateSnapshot tidak valid.");
        }
        if (!await db.Branches.AsNoTracking().AnyAsync(
                x => x.Id == command.BranchId && x.IsActive,
                cancellationToken))
        {
            return Invalid(PermissionResources.Payment, "branchId tidak valid.");
        }
        if (!await db.Currencies.AsNoTracking().AnyAsync(
                x => x.Id == command.CurrencyId && x.IsActive,
                cancellationToken))
        {
            return Invalid(PermissionResources.Payment, "currencyId tidak valid.");
        }
        if (command.BusinessPartnerId.HasValue &&
            !await db.BusinessPartners.AsNoTracking().AnyAsync(
                x => x.Id == command.BusinessPartnerId && x.IsActive,
                cancellationToken))
        {
            return Invalid(PermissionResources.Payment, "businessPartnerId tidak valid.");
        }

        var method = await db.PaymentMethods.AsNoTracking()
            .SingleOrDefaultAsync(
                x => x.Id == command.PaymentMethodId &&
                     x.IsActive &&
                     !x.IsDeleted,
                cancellationToken);
        if (method is null)
        {
            return Invalid(PermissionResources.Payment, "paymentMethodId tidak valid.");
        }
        if (command.Direction == PaymentDirections.Inbound && !method.SupportsInbound)
        {
            return Invalid(PermissionResources.Payment, "Payment Method tidak mendukung inbound payment.");
        }
        if (command.Direction == PaymentDirections.Outbound && !method.SupportsOutbound)
        {
            return Invalid(PermissionResources.Payment, "Payment Method tidak mendukung outbound payment.");
        }
        if (method.RequiresBankAccount && !command.CashBankAccountId.HasValue)
        {
            return Invalid(PermissionResources.Payment, "cashBankAccountId wajib untuk Payment Method ini.");
        }
        var cashAccountError = await SOPDB.Finance.CashBankAccountPolicy.ValidateAsync(db, command.CashBankAccountId, command.CurrencyId!.Value, cancellationToken);
        if (cashAccountError is not null) return Invalid(PermissionResources.Payment, cashAccountError);
        if (command.PartnerBankAccountId.HasValue)
        {
            if (!command.BusinessPartnerId.HasValue)
            {
                return Invalid(PermissionResources.Payment, "partnerBankAccountId membutuhkan businessPartnerId.");
            }
            if (!await db.PartnerBankAccounts.AsNoTracking().AnyAsync(
                    x => x.Id == command.PartnerBankAccountId &&
                         x.BusinessPartnerId == command.BusinessPartnerId &&
                         x.CurrencyId == command.CurrencyId &&
                         x.IsActive &&
                         !x.IsDeleted,
                    cancellationToken))
            {
                return Invalid(PermissionResources.Payment, "partnerBankAccountId tidak valid untuk partner/currency Payment.");
            }
        }
        return null;
    }

    private async Task<IntegrationTransactionUpdateResult?> ValidatePurchaseRequestAsync(
        IntegrationTransactionUpdateCommand command,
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
        if (command.RequiredDate.Value < command.RequestDate.Value)
        {
            return Invalid(PermissionResources.Purchasing, "requiredDate tidak boleh lebih awal dari requestDate.");
        }
        if (!await db.Branches.AsNoTracking().AnyAsync(
                x => x.Id == command.BranchId && x.IsActive,
                cancellationToken))
        {
            return Invalid(PermissionResources.Purchasing, "branchId tidak valid.");
        }
        if (!await db.Departments.AsNoTracking().AnyAsync(
                x => x.Id == command.DepartmentId && x.IsActive,
                cancellationToken))
        {
            return Invalid(PermissionResources.Purchasing, "departmentId tidak valid.");
        }
        if (command.WarehouseId.HasValue &&
            !await db.Warehouses.AsNoTracking().AnyAsync(
                x => x.Id == command.WarehouseId && x.IsActive,
                cancellationToken))
        {
            return Invalid(PermissionResources.Purchasing, "warehouseId tidak valid.");
        }
        if (!await db.Currencies.AsNoTracking().AnyAsync(
                x => x.Id == command.CurrencyId && x.IsActive,
                cancellationToken))
        {
            return Invalid(PermissionResources.Purchasing, "currencyId tidak valid.");
        }
        if (command.RequesterUserId.HasValue &&
            !await db.Users.AsNoTracking().AnyAsync(
                x => x.Id == command.RequesterUserId,
                cancellationToken))
        {
            return Invalid(PermissionResources.Purchasing, "requesterUserId tidak valid.");
        }
        return null;
    }

    private async Task<IntegrationTransactionUpdateResult?> ValidatePurchaseOrderAsync(
        IntegrationTransactionUpdateCommand command,
        CancellationToken cancellationToken)
    {
        var required = Require(
            PermissionResources.Purchasing,
            ("supplierId", command.SupplierId),
            ("branchId", command.BranchId),
            ("departmentId", command.DepartmentId),
            ("currencyId", command.CurrencyId));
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
        if (command.RequiredDate.Value < command.PurchaseOrderDate.Value)
        {
            return Invalid(PermissionResources.Purchasing, "requiredDate tidak boleh lebih awal dari purchaseOrderDate.");
        }
        if (!command.ExchangeRateSnapshot.HasValue ||
            command.ExchangeRateSnapshot.Value <= 0m)
        {
            return Invalid(PermissionResources.Purchasing, "exchangeRateSnapshot wajib lebih besar dari 0.");
        }
        if (command.FreightAmount is < 0m)
        {
            return Invalid(PermissionResources.Purchasing, "freightAmount tidak boleh negatif.");
        }
        if (!await db.BusinessPartners.AsNoTracking().AnyAsync(
                x => x.Id == command.SupplierId &&
                     x.IsActive &&
                     (x.PartnerType == "Supplier" || x.PartnerType == "Both"),
                cancellationToken))
        {
            return Invalid(PermissionResources.Purchasing, "supplierId tidak valid.");
        }
        if (!await db.Branches.AsNoTracking().AnyAsync(
                x => x.Id == command.BranchId && x.IsActive,
                cancellationToken))
        {
            return Invalid(PermissionResources.Purchasing, "branchId tidak valid.");
        }
        if (!await db.Departments.AsNoTracking().AnyAsync(
                x => x.Id == command.DepartmentId && x.IsActive,
                cancellationToken))
        {
            return Invalid(PermissionResources.Purchasing, "departmentId tidak valid.");
        }
        if (command.WarehouseId.HasValue &&
            !await db.Warehouses.AsNoTracking().AnyAsync(
                x => x.Id == command.WarehouseId && x.IsActive,
                cancellationToken))
        {
            return Invalid(PermissionResources.Purchasing, "warehouseId tidak valid.");
        }
        if (!await db.Currencies.AsNoTracking().AnyAsync(
                x => x.Id == command.CurrencyId && x.IsActive,
                cancellationToken))
        {
            return Invalid(PermissionResources.Purchasing, "currencyId tidak valid.");
        }
        if (command.PaymentTermId.HasValue &&
            !await db.PaymentTerms.AsNoTracking().AnyAsync(
                x => x.Id == command.PaymentTermId &&
                     x.IsActive &&
                     !x.IsDeleted,
                cancellationToken))
        {
            return Invalid(PermissionResources.Purchasing, "paymentTermId tidak valid.");
        }
        return null;
    }

    private async Task<IntegrationTransactionUpdateResult?> ValidateSupplierInvoiceAsync(
        IntegrationTransactionUpdateCommand command,
        SupplierInvoice invoice,
        CancellationToken cancellationToken)
    {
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
        if (command.DueDate.Value < command.InvoiceDate.Value)
        {
            return Invalid(PermissionResources.Purchasing, "dueDate tidak boleh lebih awal dari invoiceDate.");
        }
        if (command.FreightAmount is < 0m)
        {
            return Invalid(PermissionResources.Purchasing, "freightAmount tidak boleh negatif.");
        }
        var supplierInvoiceNumber = Clean(command.SupplierInvoiceNumber, 80)!;
        if (await db.SupplierInvoices.AsNoTracking().AnyAsync(
                x => x.Id != invoice.Id &&
                     x.SupplierId == invoice.SupplierId &&
                     x.SupplierInvoiceNumber == supplierInvoiceNumber,
                cancellationToken))
        {
            return Failure(
                409,
                PermissionResources.Purchasing,
                invoice.Id,
                invoice.Number,
                "conflict",
                "Supplier Invoice Number sudah digunakan supplier ini.",
                invoice.Version);
        }
        return null;
    }

    private async Task<IntegrationTransactionUpdateResult?> ValidateSalesInvoiceAsync(
        IntegrationTransactionUpdateCommand command,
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
        if (command.DueDate.Value < command.InvoiceDate.Value)
        {
            return Invalid(PermissionResources.SalesInvoice, "dueDate tidak boleh lebih awal dari invoiceDate.");
        }
        if (command.FreightAmount is < 0m)
        {
            return Invalid(PermissionResources.SalesInvoice, "freightAmount tidak boleh negatif.");
        }
        if (!await db.Branches.AsNoTracking().AnyAsync(
                x => x.Id == command.BranchId && x.IsActive,
                cancellationToken))
        {
            return Invalid(PermissionResources.SalesInvoice, "branchId tidak valid.");
        }
        return null;
    }

    private async Task<IntegrationTransactionUpdateResult> SuccessAsync(
        string resource,
        string documentType,
        Guid id,
        string number,
        string? fields,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken)
    {
        var read = await reader.GetAsync(
            documentType,
            id,
            fields,
            principal,
            cancellationToken);
        var version = read.Version ?? await CurrentVersionAsync(
            documentType,
            id,
            cancellationToken);
        var payload = new Dictionary<string, object?>(StringComparer.Ordinal)
        {
            ["resource"] = resource,
            ["id"] = id,
            ["number"] = number,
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
        return IntegrationTransactionUpdateResult.Success(
            resource,
            id,
            number,
            payload,
            version);
    }

    private async Task<long?> CurrentVersionAsync(
        string documentType,
        Guid id,
        CancellationToken cancellationToken) =>
        documentType switch
        {
            "quotations" => await db.Quotations.AsNoTracking()
                .Where(x => x.Id == id && !x.IsDeleted)
                .Select(x => (long?)x.Version)
                .SingleOrDefaultAsync(cancellationToken),
            "sales-orders" => await db.SalesOrders.AsNoTracking()
                .Where(x => x.Id == id && !x.IsDeleted)
                .Select(x => (long?)x.Version)
                .SingleOrDefaultAsync(cancellationToken),
            "payments" => await db.Payments.AsNoTracking()
                .Where(x => x.Id == id)
                .Select(x => (long?)x.Version)
                .SingleOrDefaultAsync(cancellationToken),
            "purchase-requests" => await db.PurchaseRequests.AsNoTracking()
                .Where(x => x.Id == id)
                .Select(x => (long?)x.Version)
                .SingleOrDefaultAsync(cancellationToken),
            "purchase-orders" => await db.PurchaseOrders.AsNoTracking()
                .Where(x => x.Id == id)
                .Select(x => (long?)x.Version)
                .SingleOrDefaultAsync(cancellationToken),
            "supplier-invoices" => await db.SupplierInvoices.AsNoTracking()
                .Where(x => x.Id == id)
                .Select(x => (long?)x.Version)
                .SingleOrDefaultAsync(cancellationToken),
            "sales-invoices" => await db.SalesInvoices.AsNoTracking()
                .Where(x => x.Id == id)
                .Select(x => (long?)x.Version)
                .SingleOrDefaultAsync(cancellationToken),
            _ => null
        };

    private static IntegrationTransactionUpdateResult? Require(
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

    private static IntegrationTransactionUpdateResult Invalid(
        string resource,
        string message) =>
        Failure(
            400,
            resource,
            null,
            null,
            "invalid_request",
            message);

    private static IntegrationTransactionUpdateResult Failure(
        int statusCode,
        string? resource,
        Guid? id,
        string? number,
        string errorCode,
        string message,
        long? version = null) =>
        IntegrationTransactionUpdateResult.Failure(
            statusCode,
            resource,
            id,
            number,
            errorCode,
            message,
            version);

    private static string NormalizeDocumentType(string documentType) =>
        string.IsNullOrWhiteSpace(documentType)
            ? string.Empty
            : documentType.Trim().ToLowerInvariant() switch
            {
                "quotation" => "quotations",
                "sales-order" => "sales-orders",
                "payment" => "payments",
                "purchase-request" => "purchase-requests",
                "purchase-order" => "purchase-orders",
                "supplier-invoice" => "supplier-invoices",
                "sales-invoice" => "sales-invoices",
                var value => value
            };

    private static Guid? ActorId(ClaimsPrincipal principal)
    {
        var value = principal.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        return Guid.TryParse(value, out var actorId) ? actorId : null;
    }

    private static string? Clean(string? value, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }
        var trimmed = value.Trim();
        return trimmed.Length <= maxLength
            ? trimmed
            : trimmed[..maxLength];
    }

    private static object Snapshot(Payment payment) => new
    {
        payment.Id,
        payment.Number,
        payment.Direction,
        payment.BranchId,
        payment.BusinessPartnerId,
        payment.CurrencyId,
        payment.PaymentMethodId,
        payment.CashBankAccountId,
        payment.PartnerBankAccountId,
        payment.TransactionDate,
        payment.ValueDate,
        payment.Amount,
        payment.ExchangeRateSnapshot,
        payment.ReferenceNumber,
        payment.Status,
        payment.Note,
        payment.Version
    };

    private static object Snapshot(Quotation quotation) => new
    {
        quotation.Id,
        quotation.Number,
        quotation.OpportunityId,
        quotation.CustomerId,
        quotation.CurrencyId,
        quotation.SalesPriceListId,
        quotation.PaymentTermId,
        quotation.Status,
        quotation.RevisionNumber,
        quotation.QuotationDate,
        quotation.ValidUntil,
        quotation.ExchangeRate,
        quotation.Subtotal,
        quotation.HeaderDiscountAmount,
        quotation.TaxAmount,
        quotation.GrandTotal,
        quotation.Notes,
        quotation.TermsAndConditions,
        quotation.Version
    };

    private static object Snapshot(SalesOrder order) => new
    {
        order.Id,
        order.Number,
        order.QuotationId,
        order.CustomerId,
        order.CurrencyId,
        order.SalesPriceListId,
        order.PaymentTermId,
        order.Status,
        order.OrderDate,
        order.ExchangeRate,
        order.Subtotal,
        order.HeaderDiscountAmount,
        order.TaxAmount,
        order.GrandTotal,
        order.Notes,
        order.Version
    };

    private static object Snapshot(PurchaseRequest request) => new
    {
        request.Id,
        request.Number,
        request.RequestDate,
        request.RequiredDate,
        request.RequesterUserId,
        request.BranchId,
        request.DepartmentId,
        request.WarehouseId,
        request.CurrencyId,
        request.Status,
        request.SourceType,
        request.SourceReference,
        request.Note,
        request.Version
    };

    private static object Snapshot(PurchaseOrder order) => new
    {
        order.Id,
        order.Number,
        order.OrderDate,
        order.RequiredDate,
        order.SupplierId,
        order.BranchId,
        order.DepartmentId,
        order.WarehouseId,
        order.CurrencyId,
        order.PaymentTermId,
        order.ExchangeRateSnapshot,
        order.SubtotalAmount,
        order.DiscountAmount,
        order.TaxAmount,
        order.FreightAmount,
        order.TotalAmount,
        order.Status,
        order.Note,
        order.Version
    };

    private static object Snapshot(SupplierInvoice invoice) => new
    {
        invoice.Id,
        invoice.Number,
        invoice.SupplierInvoiceNumber,
        invoice.SupplierId,
        invoice.BranchId,
        invoice.PurchaseOrderId,
        invoice.CurrencyId,
        invoice.InvoiceDate,
        invoice.DueDate,
        invoice.SubtotalAmount,
        invoice.TaxAmount,
        invoice.FreightAmount,
        invoice.TotalAmount,
        invoice.Status,
        invoice.Note,
        invoice.Version
    };

    private static object Snapshot(SalesInvoice invoice) => new
    {
        invoice.Id,
        invoice.Number,
        invoice.BranchId,
        invoice.CustomerId,
        invoice.CurrencyId,
        invoice.PaymentTermId,
        invoice.InvoiceDate,
        invoice.DueDate,
        invoice.ExchangeRateSnapshot,
        invoice.SubtotalAmount,
        invoice.DiscountAmount,
        invoice.TaxAmount,
        invoice.FreightAmount,
        invoice.TotalAmount,
        invoice.Status,
        invoice.Note,
        invoice.Version
    };

    private static string EntityTag(long version) =>
        $"W/\"{version}\"";
}
