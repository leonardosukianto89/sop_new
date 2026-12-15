using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Sales;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;
using SOPDB.Finance;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Core;
using SOPMODEL.Entities.Finance;
using SOPMODEL.Entities.MasterData;
using SOPMODEL.Entities.Sales;

namespace SOPDB.Sales;

public sealed partial class SalesInvoiceService(
    ApplicationDbContext db,
    IPermissionChecker permissionChecker,
    TransactionNumberService numberService,
    AuditService audit) : ISalesInvoiceService
{
    public const string SalesInvoiceDocumentType = "SALES_INVOICE";
    public const string SalesInvoiceOpenItemDocumentType =
        "SALES_INVOICE_OPEN_ITEM";
    public const string SalesInvoiceOpenItemSourceType = "SalesInvoice";

    public async Task<SalesInvoiceResult> CreateAsync(
        CreateSalesInvoiceCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default)
    {
        if (!await CanAsync(principal, PermissionActions.Create))
        {
            return SalesInvoiceResult.Failure(
                "Tidak memiliki akses membuat Sales Invoice.");
        }
        var actorId = ActorId(principal);
        if (!actorId.HasValue)
        {
            return SalesInvoiceResult.Failure("Identitas actor tidak valid.");
        }
        if (command.Lines.Count == 0)
        {
            return SalesInvoiceResult.Failure(
                "Sales Invoice wajib memiliki minimal satu line.");
        }
        if (command.DueDate < command.InvoiceDate)
        {
            return SalesInvoiceResult.Failure(
                "Due date invoice tidak boleh lebih awal dari invoice date.");
        }
        if (command.FreightAmount < 0m)
        {
            return SalesInvoiceResult.Failure(
                "Freight amount tidak boleh negatif.");
        }
        var idempotencyKey = Clean(command.IdempotencyKey, 120);
        if (!string.IsNullOrWhiteSpace(idempotencyKey))
        {
            var existing = await db.SalesInvoices.AsNoTracking()
                .Where(x => x.IdempotencyKey == idempotencyKey)
                .Select(x => new { x.Id, x.Number, x.Version })
                .SingleOrDefaultAsync(cancellationToken);
            if (existing is not null)
            {
                return SalesInvoiceResult.Success(
                    existing.Id,
                    existing.Number,
                    existing.Version);
            }
        }
        var branchActive = await db.Branches.AsNoTracking()
            .AnyAsync(
                x => x.Id == command.BranchId &&
                     x.IsActive,
                cancellationToken);
        if (!branchActive)
        {
            return SalesInvoiceResult.Failure(
                "Branch invoice wajib aktif.");
        }

        var commandLineIds = command.Lines
            .Select(x => x.SalesOrderLineId)
            .ToArray();
        if (commandLineIds.Length != commandLineIds.Distinct().Count())
        {
            return SalesInvoiceResult.Failure(
                "Line Sales Order tidak boleh diinvoicing ganda pada invoice yang sama.");
        }

        var sourceRows = await (
            from line in db.SalesOrderLines
            join order in db.SalesOrders
                on line.SalesOrderId equals order.Id
            where commandLineIds.Contains(line.Id) &&
                  !order.IsDeleted
            select new SourceSalesOrderLine(line, order))
            .ToListAsync(cancellationToken);
        if (sourceRows.Count != command.Lines.Count)
        {
            return SalesInvoiceResult.Failure(
                "Line Sales Order invoice tidak valid.");
        }
        if (sourceRows.Any(x =>
                x.Order.Status is not SalesOrderStatuses.Confirmed and
                    not SalesOrderStatuses.Processing and
                    not SalesOrderStatuses.PartiallyFulfilled and
                    not SalesOrderStatuses.Completed))
        {
            return SalesInvoiceResult.Failure(
                "Sales Invoice hanya dapat dibuat dari Sales Order Confirmed/Processing/PartiallyFulfilled/Completed.");
        }

        var customerIds = sourceRows.Select(x => x.Order.CustomerId)
            .Distinct()
            .ToArray();
        var currencyIds = sourceRows.Select(x => x.Order.CurrencyId)
            .Distinct()
            .ToArray();
        if (customerIds.Length != 1 || currencyIds.Length != 1)
        {
            return SalesInvoiceResult.Failure(
                "Satu Sales Invoice hanya dapat menggabungkan Sales Order dengan customer dan currency yang sama.");
        }
        if (sourceRows.Any(x => x.Order.BranchId.HasValue && x.Order.BranchId != command.BranchId))
            return SalesInvoiceResult.Failure("Cabang Sales Invoice harus sama dengan cabang Sales Order.");

        var customerActive = await db.BusinessPartners.AsNoTracking()
            .AnyAsync(
                x => x.Id == customerIds[0] &&
                     x.IsActive &&
                     (x.PartnerType == "Customer" ||
                      x.PartnerType == "Both"),
                cancellationToken);
        if (!customerActive)
        {
            return SalesInvoiceResult.Failure(
                "Customer invoice wajib aktif.");
        }
        var currencyActive = await db.Currencies.AsNoTracking()
            .AnyAsync(
                x => x.Id == currencyIds[0] &&
                     x.IsActive,
                cancellationToken);
        if (!currencyActive)
        {
            return SalesInvoiceResult.Failure(
                "Currency invoice wajib aktif.");
        }

        var sourceLineById = sourceRows.ToDictionary(x => x.Line.Id);
        var serialPlans = new Dictionary<Guid, List<SOPMODEL.Entities.Distribution.StockUnitSale>>();
        var selectedUnitIds = new HashSet<Guid>();
        foreach (var input in command.Lines)
        {
            var source = sourceLineById[input.SalesOrderLineId];
            var tracking = await db.Products.Where(x => x.Id == source.Line.ProductId).Select(x => x.TrackingType).SingleAsync(cancellationToken);
            var ids = input.SerialUnitIds ?? [];
            if (tracking != "Serial") { if (ids.Count > 0) return SalesInvoiceResult.Failure("Unit serial tidak sesuai produk."); continue; }
            if (input.Quantity != ids.Count || ids.Any(id => !selectedUnitIds.Add(id))) return SalesInvoiceResult.Failure("Pilih unit terjual unik sesuai quantity invoice.");
            var sales = await db.StockUnitSales.Where(x => x.SalesOrderLineId == source.Line.Id && x.SalesInvoiceLineId == null && !x.IsReturned && ids.Contains(x.StockLotSerialId)).ToListAsync(cancellationToken);
            if (sales.Count != ids.Count) return SalesInvoiceResult.Failure("Unit belum dikeluarkan atau sudah ditagihkan. Buat Goods Issue dan pilih unit yang sesuai.");
            serialPlans[source.Line.Id] = sales;
        }

        var now = DateTime.UtcNow;
        var invoice = new SalesInvoice
        {
            Number = await numberService.NextAsync(
                SalesInvoiceDocumentType,
                "SI",
                5),
            BranchId = command.BranchId,
            CustomerId = customerIds[0],
            CurrencyId = currencyIds[0],
            PaymentTermId = EffectivePaymentTermId(sourceRows),
            InvoiceDate = command.InvoiceDate,
            DueDate = command.DueDate,
            ExchangeRateSnapshot = EffectiveExchangeRate(sourceRows),
            FreightAmount = command.FreightAmount,
            Status = SalesInvoiceStatuses.Draft,
            IdempotencyKey = idempotencyKey,
            Note = Clean(command.Note, 1000),
            CreatedAt = now,
            CreatedBy = actorId.Value,
            UpdatedAt = now,
            UpdatedBy = actorId.Value
        };
        db.SalesInvoices.Add(invoice);

        var lineNo = 0;
        foreach (var commandLine in command.Lines)
        {
            var source = sourceLineById[commandLine.SalesOrderLineId];
            if (commandLine.Quantity <= 0m)
            {
                return SalesInvoiceResult.Failure(
                    $"Quantity invoice line Sales Order {source.Order.Number}-{source.Line.LineNumber} wajib lebih dari nol.");
            }
            var remaining =
                source.Line.Quantity -
                source.Line.CancelledQuantity -
                source.Line.InvoicedQuantity;
            if (commandLine.Quantity > remaining)
            {
                return SalesInvoiceResult.Failure(
                    $"Quantity invoice melebihi sisa Sales Order {source.Order.Number} line {source.Line.LineNumber}. Sisa {remaining:N4}.");
            }

            var gross = commandLine.Quantity * source.Line.UnitPrice;
            var discount = Math.Round(
                gross * source.Line.DiscountPercent / 100m,
                2);
            var net = gross - discount;
            var tax = Math.Round(
                net * source.Line.TaxPercent / 100m,
                2);
            var lineTotal = net + tax;
            if (lineTotal < 0m)
            {
                return SalesInvoiceResult.Failure(
                    $"Line Sales Order {source.Order.Number}-{source.Line.LineNumber} menghasilkan nilai invoice nol.");
            }

            invoice.SubtotalAmount += gross;
            invoice.DiscountAmount += discount;
            invoice.TaxAmount += tax;
            source.Line.InvoicedQuantity += commandLine.Quantity;
            source.Line.Version++;
            var invoiceLine = new SalesInvoiceLine
            {
                SalesInvoiceId = invoice.Id,
                LineNumber = ++lineNo,
                SalesOrderId = source.Order.Id,
                SalesOrderLineId = source.Line.Id,
                ProductId = source.Line.ProductId,
                UnitOfMeasureId = source.Line.UnitOfMeasureId,
                WarehouseId = source.Line.WarehouseId,
                Description = source.Line.Description,
                Quantity = commandLine.Quantity,
                UnitPrice = source.Line.UnitPrice,
                DiscountPercent = source.Line.DiscountPercent,
                DiscountAmount = discount,
                TaxPercent = source.Line.TaxPercent,
                TaxAmount = tax,
                LineTotal = lineTotal,
                Note = Clean(commandLine.Note, 500),
                CreatedAt = now,
                CreatedBy = actorId.Value
            };
            db.SalesInvoiceLines.Add(invoiceLine);
            if (serialPlans.TryGetValue(source.Line.Id, out var soldUnits))
                foreach (var sold in soldUnits)
                {
                    sold.SalesInvoiceLineId = invoiceLine.Id;
                    db.StockUnitEvents.Add(new SOPMODEL.Entities.Distribution.StockUnitEvent { StockLotSerialId = sold.StockLotSerialId, ProductId = source.Line.ProductId, BranchId = command.BranchId, EventType = "Invoice", SourceType = "SalesInvoice", SourceId = invoice.Id, SourceLineId = invoiceLine.Id, SourceNumber = invoice.Number, BusinessPartnerId = invoice.CustomerId, Condition = sold.Condition, EffectiveAt = invoice.InvoiceDate.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc), CreatedBy = actorId.Value });
                }
        }
        if (command.TaxCodeIds is not null)
        {
            try { await new InvoiceTaxSnapshotService(db, permissionChecker).ApplyAsync(invoice,
                db.SalesInvoiceLines.Local.Where(x => x.SalesInvoiceId == invoice.Id).ToArray(), command.TaxCodeIds, principal, cancellationToken); }
            catch (InvalidOperationException exception) { return SalesInvoiceResult.Failure(exception.Message); }
            catch (UnauthorizedAccessException) { return SalesInvoiceResult.Failure("Tax calculation is not permitted for this account."); }
        }
        invoice.TotalAmount =
            invoice.SubtotalAmount -
            invoice.DiscountAmount +
            invoice.TaxAmount +
            invoice.FreightAmount;
        if (invoice.TotalAmount <= 0m)
        {
            return SalesInvoiceResult.Failure(
                "Total Sales Invoice wajib lebih dari nol.");
        }

        var affectedOrderIds = sourceRows.Select(x => x.Order.Id)
            .Distinct()
            .ToArray();
        var affectedOrderLines = await db.SalesOrderLines
            .Where(x => affectedOrderIds.Contains(x.SalesOrderId))
            .ToListAsync(cancellationToken);
        foreach (var order in sourceRows.Select(x => x.Order).DistinctBy(x => x.Id))
        {
            var orderLines = affectedOrderLines
                .Where(x => x.SalesOrderId == order.Id)
                .ToList();
            order.Status = await EffectiveSalesOrderStatusAsync(order, orderLines, cancellationToken);
            Touch(order, actorId.Value);
        }

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (!DatabaseFailure.IsRetryable(exception))
        {
            return SalesInvoiceResult.Failure(
                "Nomor Sales Invoice atau idempotency key sudah digunakan.");
        }

        await audit.WriteAsync(
            principal,
            "CREATE_FROM_SALES_ORDER",
            PermissionResources.SalesInvoice,
            invoice.Id.ToString(),
            $"membuat Sales Invoice {invoice.Number} dari Sales Order.",
            after: Snapshot(invoice),
            cancellationToken: cancellationToken);
        return SalesInvoiceResult.Success(
            invoice.Id,
            invoice.Number,
            invoice.Version);
    }

    public async Task<SalesInvoiceResult> UpdateDetailsAsync(
        UpdateSalesInvoiceDetailsCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default)
    {
        if (!await CanAsync(principal, PermissionActions.Edit))
        {
            return SalesInvoiceResult.Failure(
                "Tidak memiliki akses mengubah Sales Invoice.");
        }
        var actorId = ActorId(principal);
        if (!actorId.HasValue)
        {
            return SalesInvoiceResult.Failure("Identitas actor tidak valid.");
        }
        var invoice = await db.SalesInvoices.SingleOrDefaultAsync(
            x => x.Id == command.SalesInvoiceId,
            cancellationToken);
        if (invoice is null)
        {
            return SalesInvoiceResult.Failure("Sales Invoice tidak ditemukan.");
        }
        if (invoice.Version != command.BaseVersion)
        {
            return VersionConflict(invoice);
        }
        if (invoice.Status != SalesInvoiceStatuses.Draft)
        {
            return SalesInvoiceResult.Failure(
                "Detail hanya dapat diedit saat Sales Invoice Draft.");
        }
        if (command.DueDate < command.InvoiceDate)
        {
            return SalesInvoiceResult.Failure(
                "Due date invoice tidak boleh lebih awal dari invoice date.");
        }
        if (command.FreightAmount < 0m)
        {
            return SalesInvoiceResult.Failure(
                "Freight amount tidak boleh negatif.");
        }

        var before = Snapshot(invoice);
        var taxSnapshot = InvoiceTaxSnapshotService.Read(invoice.TaxCalculationSnapshotJson);
        if (taxSnapshot is not null && invoice.InvoiceDate != command.InvoiceDate)
        {
            var originalDate = invoice.InvoiceDate;
            invoice.InvoiceDate = command.InvoiceDate;
            try { await new InvoiceTaxSnapshotService(db, permissionChecker).ApplyAsync(invoice,
                await db.SalesInvoiceLines.Where(x => x.SalesInvoiceId == invoice.Id).ToArrayAsync(cancellationToken), InvoiceTaxSnapshotService.CodeIds(taxSnapshot), principal, cancellationToken); }
            catch (InvalidOperationException exception) { invoice.InvoiceDate = originalDate; return SalesInvoiceResult.Failure(exception.Message); }
            catch (UnauthorizedAccessException) { invoice.InvoiceDate = originalDate; return SalesInvoiceResult.Failure("Tax calculation is not permitted for this account."); }
        }
        invoice.InvoiceDate = command.InvoiceDate;
        invoice.DueDate = command.DueDate;
        invoice.FreightAmount = command.FreightAmount;
        invoice.Note = Clean(command.Note, 1000);
        invoice.TotalAmount =
            invoice.SubtotalAmount -
            invoice.DiscountAmount +
            invoice.TaxAmount +
            invoice.FreightAmount;
        if (invoice.TotalAmount <= 0m)
        {
            return SalesInvoiceResult.Failure(
                "Total Sales Invoice wajib lebih dari nol.");
        }
        Touch(invoice, actorId.Value);
        await db.SaveChangesAsync(cancellationToken);

        await audit.WriteAsync(
            principal,
            "UPDATE",
            PermissionResources.SalesInvoice,
            invoice.Id.ToString(),
            $"mengubah detail Sales Invoice {invoice.Number}.",
            before,
            Snapshot(invoice),
            cancellationToken: cancellationToken);
        return SalesInvoiceResult.Success(
            invoice.Id,
            invoice.Number,
            invoice.Version);
    }

    public async Task<SalesInvoiceResult> ApproveAsync(
        ApproveSalesInvoiceCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default)
    {
        if (!await CanAsync(principal, PermissionActions.Approve))
        {
            return SalesInvoiceResult.Failure(
                "Tidak memiliki akses approve Sales Invoice.");
        }
        var actorId = ActorId(principal);
        if (!actorId.HasValue)
        {
            return SalesInvoiceResult.Failure("Identitas actor tidak valid.");
        }
        var invoice = await db.SalesInvoices.SingleOrDefaultAsync(
            x => x.Id == command.SalesInvoiceId,
            cancellationToken);
        if (invoice is null)
        {
            return SalesInvoiceResult.Failure("Sales Invoice tidak ditemukan.");
        }
        if (invoice.Version != command.BaseVersion)
        {
            return VersionConflict(invoice);
        }
        if (invoice.Status is not SalesInvoiceStatuses.Draft and
            not SalesInvoiceStatuses.PendingApproval)
        {
            return SalesInvoiceResult.Failure(
                "Sales Invoice harus Draft/PendingApproval sebelum approve.");
        }
        if (invoice.OpenItemId.HasValue)
        {
            return SalesInvoiceResult.Failure(
                "Sales Invoice sudah memiliki Open Item AR.");
        }
        var hasLine = await db.SalesInvoiceLines.AnyAsync(
            x => x.SalesInvoiceId == invoice.Id,
            cancellationToken);
        if (!hasLine)
        {
            return SalesInvoiceResult.Failure(
                "Sales Invoice wajib memiliki line sebelum approve.");
        }

        var credit = await new CustomerCreditService(db).CheckAsync(invoice.CustomerId, invoice.CurrencyId, invoice.TotalAmount, cancellationToken);
        if (!credit.Allowed) return SalesInvoiceResult.Failure(credit.Error!);
        var prices = await (from line in db.SalesInvoiceLines.AsNoTracking() join product in db.Products.AsNoTracking() on line.ProductId equals product.Id
            where line.SalesInvoiceId == invoice.Id && product.MinimumSellingPrice > 0
            select new { line.Quantity, line.UnitPrice, line.DiscountAmount, product.MinimumSellingPrice }).ToListAsync(cancellationToken);
        if (prices.Any(x => (x.Quantity * x.UnitPrice - x.DiscountAmount) / x.Quantity * invoice.ExchangeRateSnapshot < x.MinimumSellingPrice))
            return SalesInvoiceResult.Failure("Harga bersih produk di bawah harga jual minimum dalam mata uang dasar.");
        if (invoice.IsDirectSale)
        {
            var stockError = await IssueDirectInvoiceStockAsync(invoice, principal, actorId.Value, cancellationToken);
            if (stockError is not null) return SalesInvoiceResult.Failure(stockError);
        }
        var openItemNumber = await numberService.NextAsync(
            SalesInvoiceOpenItemDocumentType,
            "OIAR",
            5);

        var before = Snapshot(invoice);
        invoice.Status = SalesInvoiceStatuses.Approved;
        invoice.ApprovedAt = DateTime.UtcNow;
        invoice.ApprovedBy = actorId.Value;
        Touch(invoice, actorId.Value);

        invoice.CreditLimitSnapshot = credit.Limit;
        invoice.CreditExposureBeforeSnapshot = credit.ExposureBefore;
        invoice.CreditExposureAfterSnapshot = credit.ExposureAfter;
        var openItem = new OpenItem
        {
            Number = openItemNumber,
            ItemType = OpenItemTypes.Receivable,
            BranchId = invoice.BranchId,
            BusinessPartnerId = invoice.CustomerId,
            CurrencyId = invoice.CurrencyId,
            SourceType = SalesInvoiceOpenItemSourceType,
            SourceId = invoice.Id,
            SourceNumber = invoice.Number,
            DocumentDate = invoice.InvoiceDate,
            DueDate = invoice.DueDate,
            OriginalAmount = invoice.TotalAmount,
            SettledAmount = 0m,
            Status = OpenItemStatuses.Open,
            Note = "Open Item AR otomatis dari Sales Invoice approved.",
            CreatedAt = DateTime.UtcNow,
            CreatedBy = actorId.Value,
            UpdatedAt = DateTime.UtcNow,
            UpdatedBy = actorId.Value
        };
        invoice.OpenItemId = openItem.Id;
        db.OpenItems.Add(openItem);
        await db.SaveChangesAsync(cancellationToken);

        await audit.WriteAsync(
            principal,
            "APPROVE",
            PermissionResources.SalesInvoice,
            invoice.Id.ToString(),
            $"approve Sales Invoice {invoice.Number} dan membuat Open Item AR.",
            before,
            new
            {
                SalesInvoice = Snapshot(invoice),
                OpenItem = new { openItem.Id, openItem.Number }
            },
            cancellationToken: cancellationToken);
        return SalesInvoiceResult.Success(
            invoice.Id,
            invoice.Number,
            invoice.Version);
    }

    public async Task<SalesInvoiceResult> CancelAsync(
        CancelSalesInvoiceCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default)
    {
        if (!await CanAsync(principal, PermissionActions.Cancel))
        {
            return SalesInvoiceResult.Failure(
                "Tidak memiliki akses cancel Sales Invoice.");
        }
        var actorId = ActorId(principal);
        if (!actorId.HasValue)
        {
            return SalesInvoiceResult.Failure("Identitas actor tidak valid.");
        }
        var invoice = await db.SalesInvoices.SingleOrDefaultAsync(
            x => x.Id == command.SalesInvoiceId,
            cancellationToken);
        if (invoice is null)
        {
            return SalesInvoiceResult.Failure("Sales Invoice tidak ditemukan.");
        }
        if (invoice.Version != command.BaseVersion)
        {
            return VersionConflict(invoice);
        }
        if (invoice.Status is not SalesInvoiceStatuses.Draft and
            not SalesInvoiceStatuses.PendingApproval)
        {
            return SalesInvoiceResult.Failure(
                "Hanya Sales Invoice Draft/PendingApproval yang dapat dicancel; invoice approved gunakan credit note/reversal.");
        }
        var reason = Clean(command.Reason, 500);
        if (string.IsNullOrWhiteSpace(reason))
        {
            return SalesInvoiceResult.Failure("Reason wajib diisi.");
        }

        var before = Snapshot(invoice);
        var invoiceLines = await db.SalesInvoiceLines
            .Where(x => x.SalesInvoiceId == invoice.Id)
            .ToListAsync(cancellationToken);
        var salesOrderLineIds = invoiceLines
            .Select(x => x.SalesOrderLineId)
            .Distinct()
            .ToArray();
        var orderLines = await db.SalesOrderLines
            .Where(x => salesOrderLineIds.Contains(x.Id))
            .ToListAsync(cancellationToken);
        foreach (var invoiceLine in invoiceLines.Where(x => x.SalesOrderLineId.HasValue))
        {
            var orderLine = orderLines.Single(
                x => x.Id == invoiceLine.SalesOrderLineId);
            orderLine.InvoicedQuantity =
                Math.Max(0m, orderLine.InvoicedQuantity - invoiceLine.Quantity);
            orderLine.Version++;
        }

        var orderIds = invoiceLines.Select(x => x.SalesOrderId)
            .Distinct()
            .ToArray();
        var orders = await db.SalesOrders
            .Where(x => orderIds.Contains(x.Id))
            .ToListAsync(cancellationToken);
        var allAffectedOrderLines = await db.SalesOrderLines
            .Where(x => orderIds.Contains(x.SalesOrderId))
            .ToListAsync(cancellationToken);
        foreach (var order in orders)
        {
            order.Status = await EffectiveSalesOrderStatusAsync(
                order,
                allAffectedOrderLines.Where(x => x.SalesOrderId == order.Id), cancellationToken);
            Touch(order, actorId.Value);
        }

        invoice.Status = SalesInvoiceStatuses.Cancelled;
          var cancelledLineIds = invoiceLines.Select(x => x.Id).ToArray();
          foreach (var sale in await db.StockUnitSales.Where(x => x.SalesInvoiceLineId.HasValue && cancelledLineIds.Contains(x.SalesInvoiceLineId.Value)).ToListAsync(cancellationToken))
          {
              var cancelledLine = invoiceLines.Single(x => x.Id == sale.SalesInvoiceLineId);
              sale.SalesInvoiceLineId = null;
              db.StockUnitEvents.Add(new SOPMODEL.Entities.Distribution.StockUnitEvent { StockLotSerialId = sale.StockLotSerialId, ProductId = cancelledLine.ProductId, BranchId = invoice.BranchId, FromWarehouseId = cancelledLine.WarehouseId, EventType = "CancelInvoice", SourceType = "SalesInvoice", SourceId = invoice.Id, SourceLineId = cancelledLine.Id, SourceNumber = invoice.Number, BusinessPartnerId = invoice.CustomerId, Condition = sale.Condition, Note = reason, EffectiveAt = DateTime.UtcNow, CreatedBy = actorId.Value });
          }
        invoice.CancelledAt = DateTime.UtcNow;
        invoice.CancelledBy = actorId.Value;
        invoice.CancellationReason = reason;
        Touch(invoice, actorId.Value);
        await db.SaveChangesAsync(cancellationToken);

        await audit.WriteAsync(
            principal,
            "CANCEL",
            PermissionResources.SalesInvoice,
            invoice.Id.ToString(),
            $"cancel Sales Invoice {invoice.Number}.",
            before,
            new
            {
                SalesInvoice = Snapshot(invoice),
                Lines = invoiceLines.Select(Snapshot).ToArray()
            },
            cancellationToken: cancellationToken);
        return SalesInvoiceResult.Success(
            invoice.Id,
            invoice.Number,
            invoice.Version);
    }

    private async Task<bool> CanAsync(
        ClaimsPrincipal principal,
        string action) =>
        await permissionChecker.HasPermissionAsync(
            principal,
            PermissionResources.SalesInvoice,
            action);

    private static Guid? ActorId(ClaimsPrincipal principal)
    {
        var value = principal.FindFirstValue(ClaimTypes.NameIdentifier);
        return Guid.TryParse(value, out var id) ? id : null;
    }

    private static Guid? EffectivePaymentTermId(
        IReadOnlyList<SourceSalesOrderLine> sourceRows)
    {
        var paymentTermIds = sourceRows.Select(x => x.Order.PaymentTermId)
            .Distinct()
            .ToArray();
        return paymentTermIds.Length == 1 ? paymentTermIds[0] : null;
    }

    private static decimal EffectiveExchangeRate(
        IReadOnlyList<SourceSalesOrderLine> sourceRows)
    {
        var exchangeRates = sourceRows.Select(x => x.Order.ExchangeRate)
            .Distinct()
            .ToArray();
        return exchangeRates.Length == 1 ? exchangeRates[0] : 1m;
    }

    private async Task<string> EffectiveSalesOrderStatusAsync(
        SalesOrder order,
        IEnumerable<SalesOrderLine> lines,
        CancellationToken cancellationToken)
    {
        if (order.Status is SalesOrderStatuses.Draft or
            SalesOrderStatuses.PendingApproval or
            SalesOrderStatuses.Cancelled or
            SalesOrderStatuses.Closed)
        {
            return order.Status;
        }
        var activeLines = lines
            .Where(x => x.Quantity - x.CancelledQuantity > 0m)
            .ToList();
        if (activeLines.Count == 0)
        {
            return order.Status;
        }
        var productIds = activeLines.Select(line => line.ProductId).Distinct().ToArray();
        var nonInventoryIds = (await db.Products.AsNoTracking()
            .Where(product => productIds.Contains(product.Id) && !product.IsInventoryItem)
            .Select(product => product.Id).ToListAsync(cancellationToken)).ToHashSet();

        decimal FulfilledQuantity(SalesOrderLine line) => nonInventoryIds.Contains(line.ProductId)
            ? Math.Max(line.InvoicedQuantity, line.DeliveredQuantity)
            : line.DeliveredQuantity;

        if (activeLines.All(line => FulfilledQuantity(line) >= line.Quantity - line.CancelledQuantity))
        {
            return SalesOrderStatuses.Completed;
        }
        if (activeLines.Any(line => FulfilledQuantity(line) > 0m))
        {
            return SalesOrderStatuses.PartiallyFulfilled;
        }
        return order.Status == SalesOrderStatuses.Processing
            ? SalesOrderStatuses.Processing
            : SalesOrderStatuses.Confirmed;
    }

    private static void Touch(SalesInvoice invoice, Guid actorId)
    {
        invoice.UpdatedAt = DateTime.UtcNow;
        invoice.UpdatedBy = actorId;
        invoice.Version++;
    }

    private static void Touch(SalesOrder order, Guid actorId)
    {
        order.UpdatedAt = DateTime.UtcNow;
        order.UpdatedBy = actorId;
        order.Version++;
    }

    private static SalesInvoiceResult VersionConflict(SalesInvoice invoice) =>
        SalesInvoiceResult.Failure(
            $"VERSION_CONFLICT: Sales Invoice sudah berubah. Version saat ini {invoice.Version}.");

    private static string? Clean(string? value, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }
        var trimmed = value.Trim();
        return trimmed.Length <= maxLength ? trimmed : trimmed[..maxLength];
    }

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
        invoice.TaxCalculationSnapshotJson,
        invoice.FreightAmount,
        invoice.TotalAmount,
        invoice.OpenItemId,
        invoice.Status,
        invoice.CancellationReason,
        invoice.Version
    };

    private static object Snapshot(SalesInvoiceLine line) => new
    {
        line.Id,
        line.SalesInvoiceId,
        line.LineNumber,
        line.SalesOrderId,
        line.SalesOrderLineId,
        line.ProductId,
        line.UnitOfMeasureId,
        line.WarehouseId,
        line.Quantity,
        line.UnitPrice,
        line.DiscountPercent,
        line.DiscountAmount,
        line.TaxPercent,
        line.TaxAmount,
        line.LineTotal
    };

    private sealed record SourceSalesOrderLine(
        SalesOrderLine Line,
        SalesOrder Order);
}
