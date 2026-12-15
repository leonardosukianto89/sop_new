using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Core;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPMODEL.Entities.Sales;

namespace SOPDB.Services;

public sealed partial class DocumentFlowService
{
    private async Task<DocumentFlowResult> CreateDirectDeliveryAsync(
        CreateOrderDeliveryCommand command, ClaimsPrincipal principal, CancellationToken token)
    {
        var actor = ActorId(principal);
        if (!actor.HasValue) return DocumentFlowResult.Failure("Identitas pengguna tidak valid.");
        using var entry = db.BeginTransactionEntry();
        var branchId = await db.ResolveTransactionEntryBranchAsync(command.BranchId ?? Guid.Empty,
            principal, PermissionResources.SalesOrder, token);
        if (branchId == Guid.Empty || !await db.Branches.AsNoTracking()
                .AnyAsync(x => x.Id == branchId && x.IsActive, token))
            return DocumentFlowResult.Failure("Pilih cabang aktif yang diizinkan.");
        var customer = await db.BusinessPartners.AsNoTracking().SingleOrDefaultAsync(
            x => x.Id == command.CustomerId && x.IsActive &&
                 (x.PartnerType == "Customer" || x.PartnerType == "Both"), token);
        if (customer is null) return DocumentFlowResult.Failure("Pilih customer aktif.");
        if (command.DeliveryDate == default || command.Note?.Length > 1000 ||
            string.IsNullOrWhiteSpace(command.IdempotencyKey) || command.IdempotencyKey.Length > 100)
            return DocumentFlowResult.Failure("Periksa tanggal, catatan, dan referensi permintaan.");
        if (command.Lines.Count is < 1 or > 100 ||
            command.Lines.Any(x => !x.ProductId.HasValue || x.SalesOrderLineId != Guid.Empty ||
                x.Quantity <= 0 || x.Quantity > 9999999999999.999999m || decimal.Round(x.Quantity, 6) != x.Quantity))
            return DocumentFlowResult.Failure("Isi 1–100 item dengan produk dan kuantitas positif, maksimal 6 desimal.");
        var ids = command.Lines.Select(x => x.ProductId!.Value).Distinct().ToArray();
        if (ids.Length != command.Lines.Count)
            return DocumentFlowResult.Failure("Gabungkan kuantitas produk yang sama dalam satu baris.");
        var products = await db.Products.AsNoTracking()
            .Where(x => ids.Contains(x.Id) && x.IsActive && x.IsSellable)
            .ToDictionaryAsync(x => x.Id, token);
        if (products.Count != ids.Length)
            return DocumentFlowResult.Failure("Produk harus aktif dan dapat dijual.");
        foreach (var line in command.Lines)
            if (products[line.ProductId!.Value].TrackingType == "Serial" &&
                decimal.Truncate(line.Quantity) != line.Quantity)
                return DocumentFlowResult.Failure("Kuantitas produk serial harus bilangan bulat.");

        var existing = await db.OrderDeliveries.AsNoTracking()
            .SingleOrDefaultAsync(x => x.IdempotencyKey == command.IdempotencyKey, token);
        if (existing is not null)
        {
            if (existing.CreatedBy != actor || existing.CustomerId != customer.Id ||
                existing.BranchId != branchId || existing.DeliveryDate != command.DeliveryDate ||
                existing.Note != Clean(command.Note, 1000))
                return DocumentFlowResult.Failure("Referensi permintaan sudah digunakan untuk dokumen berbeda.");
            var previous = await db.OrderDeliveryLines.AsNoTracking()
                .Where(x => x.OrderDeliveryId == existing.Id).OrderBy(x => x.LineNumber).ToListAsync(token);
            if (previous.Count != command.Lines.Count || previous.Zip(command.Lines)
                .Any(x => x.First.SalesOrderLineId.HasValue || x.First.ProductId != x.Second.ProductId ||
                    x.First.Quantity != x.Second.Quantity))
                return DocumentFlowResult.Failure("Item pada referensi permintaan sudah berubah.");
            return DocumentFlowResult.Success(existing.Id, existing.Number);
        }
        var now = DateTime.UtcNow;
        var delivery = new OrderDelivery
        {
            Number = await numberService.NextAsync(OrderDeliveryDocumentType, "OD", 5),
            CustomerId = customer.Id, BranchId = branchId, DeliveryDate = command.DeliveryDate,
            Status = OrderDeliveryStatuses.Ready, IdempotencyKey = command.IdempotencyKey,
            Note = Clean(command.Note, 1000), CreatedBy = actor.Value, UpdatedBy = actor.Value,
            CreatedAt = now, UpdatedAt = now
        };
        db.OrderDeliveries.Add(delivery);
        var number = 0;
        foreach (var line in command.Lines)
        {
            var product = products[line.ProductId!.Value];
            db.OrderDeliveryLines.Add(new OrderDeliveryLine
            {
                OrderDeliveryId = delivery.Id, ProductId = product.Id, LineNumber = ++number,
                Quantity = line.Quantity, CreatedAt = now,
                StandaloneUom = product.DefaultUom
            });
        }
        await db.SaveChangesAsync(token);
        await WriteAuditAsync(principal, PermissionResources.SalesOrder, delivery.Id,
            $"membuat Delivery Order langsung {delivery.Number}.", token);
        return DocumentFlowResult.Success(delivery.Id, delivery.Number);
    }
}

