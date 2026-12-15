using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Sales;
using SOPDB.Security;
using SOPMODEL.Entities.Sales;

namespace SOPDB.Sales;

public sealed partial class SalesOrderService
{
    public async Task<SalesOrderResult> CreateDirectAsync(CreateDirectSalesOrderCommand command,
        ClaimsPrincipal principal, CancellationToken cancellationToken = default)
    {
        if (!await CanAsync(principal, PermissionActions.Create)) return SalesOrderResult.Failure("Tidak memiliki akses membuat Sales Order.");
        var actor = ActorId(principal);
        if (!actor.HasValue) return SalesOrderResult.Failure("Identitas actor tidak valid.");
        using var entry = db.BeginTransactionEntry();
        if (command.IdempotencyKey?.Length > 100 || command.Notes?.Length > 2000)
            return SalesOrderResult.Failure("The order reference or note is too long.");
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(command with { IdempotencyKey = null }))));
        var key = Clean(command.IdempotencyKey, 100);
        if (key is not null)
        {
            var existing = await db.SalesOrders.AsNoTracking().SingleOrDefaultAsync(x => x.IdempotencyKey == key && !x.IsDeleted, cancellationToken);
            if (existing is not null) return existing.CreatedBy == actor && existing.CreateRequestHash == hash && existing.QuotationId is null
                ? SalesOrderResult.Success(existing.Id, existing.Number, existing.Version)
                : SalesOrderResult.Failure("This request key was already used for a different order. Reload the form.");
        }
        var branchId = command.BranchId;
        if (!branchId.HasValue && !command.WarehouseId.HasValue)
            branchId = (await db.ReadTransactionDefaultsAsync(principal, cancellationToken))?.BranchId;
        List<DirectSalesDraftLine> prepared;
        try { prepared = await DirectSalesDraft.BuildAsync(db, permissionChecker, audit, principal, PermissionResources.SalesOrder,
            command.CustomerId, command.CurrencyId, command.SalesPriceListId, command.PaymentTermId, command.WarehouseId,
            branchId, command.OrderDate, command.ExchangeRate, command.Lines, cancellationToken); }
        catch (InvalidOperationException e) { return SalesOrderResult.Failure(e.Message); }
        var rawThreshold = await db.SystemSettings.Where(x => x.SettingKey == QuotationService.DiscountApprovalSettingKey)
            .Select(x => x.Value).SingleOrDefaultAsync(cancellationToken);
        var threshold = decimal.TryParse(rawThreshold, out var parsed) && parsed is >= 0 and <= 100 ? parsed : 10;
        var order = new SalesOrder
        {
            Number = await numberService.NextAsync(SalesOrderDocumentType, "SO", 5), CustomerId = command.CustomerId,
            BranchId = branchId,
            CurrencyId = command.CurrencyId, SalesPriceListId = command.SalesPriceListId, PaymentTermId = command.PaymentTermId,
            OrderDate = command.OrderDate.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc), ExchangeRate = command.ExchangeRate,
            Notes = Clean(command.Notes, 2000), IdempotencyKey = key, CreateRequestHash = hash, CreatedBy = actor.Value, UpdatedBy = actor,
            RequiresApproval = prepared.Any(x => x.DiscountPercent > threshold),
            Subtotal = prepared.Sum(x => x.Total - x.Tax), TaxAmount = prepared.Sum(x => x.Tax), GrandTotal = prepared.Sum(x => x.Total)
        };
        if (order.RequiresApproval) order.ApprovalReason = "Line discount exceeds the approval threshold.";
        db.SalesOrders.Add(order);
        var lineNumber = 0;
        db.SalesOrderLines.AddRange(prepared.Select(x => new SalesOrderLine
        {
            SalesOrderId = order.Id, LineNumber = ++lineNumber, ProductId = x.Product.Id, UnitOfMeasureId = x.UomId,
            Description = x.Product.Name,
            WarehouseId = x.Product.IsInventoryItem ? command.WarehouseId : null, Quantity = x.Quantity,
            BaseUnitPrice = x.Price, UnitPrice = x.Price, DiscountPercent = x.DiscountPercent, DiscountAmount = x.Discount,
            TaxPercent = x.TaxPercent, TaxAmount = x.Tax, LineTotal = x.Total
        }));
        await db.SaveChangesAsync(cancellationToken);
        await audit.WriteAsync(principal, "CREATE", PermissionResources.SalesOrder, order.Id.ToString(),
            $"Created direct Sales Order {order.Number}.", after: Snapshot(order), cancellationToken: cancellationToken);
        return SalesOrderResult.Success(order.Id, order.Number, order.Version);
    }
}
