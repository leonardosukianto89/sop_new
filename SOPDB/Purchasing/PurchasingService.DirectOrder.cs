using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Purchasing;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPMODEL.Entities.Purchasing;

namespace SOPDB.Purchasing;

public sealed partial class PurchasingService
{
    public async Task<PurchasingResult> CreateDirectPurchaseOrderAsync(
        CreateDirectPurchaseOrderCommand command, ClaimsPrincipal principal,
        CancellationToken cancellationToken = default)
    {
        if (!await CanAsync(principal, PermissionActions.Create))
            return PurchasingResult.Failure("Tidak memiliki akses membuat Purchase Order.");
        var actor = ActorId(principal);
        if (!actor.HasValue) return PurchasingResult.Failure("Identitas actor tidak valid.");

        using var entry = db.BeginTransactionEntry();
        var entryBranch = await db.ResolveTransactionEntryBranchAsync(command.BranchId, principal,
            PermissionResources.Purchasing, cancellationToken);
        if (entryBranch == Guid.Empty)
            return PurchasingResult.Failure("Pilih Branch yang diizinkan atau atur Default Branch pada profil User.");
        command = command with { BranchId = entryBranch };

        if (command.IdempotencyKey?.Length > 120 || command.Note?.Length > 1000)
            return PurchasingResult.Failure("The order reference or note is too long.");
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(
            JsonSerializer.Serialize(command with { IdempotencyKey = null }))));
        var key = Clean(command.IdempotencyKey, 120);
        if (key is not null)
        {
            var existing = await db.PurchaseOrders.AsNoTracking()
                .SingleOrDefaultAsync(x => x.IdempotencyKey == key, cancellationToken);
            if (existing is not null)
            {
                if (!await RecordScopeGuard.AllowsAsync(db, principal, PermissionResources.Purchasing,
                        PermissionActions.Create, existing.BranchId, existing.WarehouseId, existing.CreatedBy, cancellationToken))
                    return PurchasingResult.Failure("The order is outside your permitted scope.");
                using var metadata = JsonDocument.Parse(existing.CustomData);
                return metadata.RootElement.TryGetProperty("directCreateHash", out var value) && value.GetString() == hash
                    ? PurchasingResult.Success(existing.Id, existing.Number)
                    : PurchasingResult.Failure("This request key was already used for a different order. Reload the form.");
            }
        }
        if (command.Lines is null || command.Lines.Count > 100)
            return PurchasingResult.Failure("A draft order supports up to one hundred lines.");
        if (command.OrderDate == default || command.RequiredDate < command.OrderDate ||
            command.ExchangeRateSnapshot <= 0 || command.FreightAmount < 0)
            return PurchasingResult.Failure("Check the order dates, exchange rate and freight amount.");
        if (!await RecordScopeGuard.AllowsAsync(db, principal, PermissionResources.Purchasing,
                PermissionActions.Create, command.BranchId, command.WarehouseId, actor, cancellationToken))
            return PurchasingResult.Failure("The branch or warehouse is outside your permitted scope.");
        if (!await db.Branches.AnyAsync(x => x.Id == command.BranchId && x.IsActive, cancellationToken) ||
            !await db.Departments.AnyAsync(x => x.Id == command.DepartmentId && x.IsActive &&
                (x.BranchId == null || x.BranchId == command.BranchId) && db.Branches.Any(b => b.Id == command.BranchId && b.CompanyId == x.CompanyId), cancellationToken))
            return PurchasingResult.Failure("Select an active branch and department.");
        if (command.WarehouseId.HasValue && !await db.Warehouses.AnyAsync(x => x.Id == command.WarehouseId &&
                x.BranchId == command.BranchId && x.IsActive, cancellationToken))
            return PurchasingResult.Failure("Select an active warehouse belonging to the selected branch.");
        var currency = await db.Currencies.AsNoTracking().SingleOrDefaultAsync(x => x.Id == command.CurrencyId &&
            x.IsActive && !x.IsDeleted && x.IsPurchaseEnabled, cancellationToken);
        if (currency is null) return PurchasingResult.Failure("The purchase order currency is unavailable.");
        if (command.PaymentTermId.HasValue && !await db.PaymentTerms.AnyAsync(x => x.Id == command.PaymentTermId &&
                x.IsActive && !x.IsDeleted && (x.AppliesTo == "Purchase" || x.AppliesTo == "Both"), cancellationToken))
            return PurchasingResult.Failure("Payment Term tidak valid.");
        var supplier = await new SupplierEligibilityService(db).CheckAsync(command.SupplierId, command.OrderDate, cancellationToken);
        if (!supplier.Eligible) return PurchasingResult.Failure(supplier.Message);

        var ids = command.Lines.Select(x => x.ProductId).Distinct().ToArray();
        var products = await db.Products.AsNoTracking().Where(x => ids.Contains(x.Id) && x.IsActive && x.IsPurchasable)
            .ToDictionaryAsync(x => x.Id, cancellationToken);
        if (products.Count != ids.Length) return PurchasingResult.Failure("Select active products available for purchasing.");
        var now = DateTime.UtcNow;
        var order = new PurchaseOrder
        {
            SupplierId = command.SupplierId, BranchId = command.BranchId, DepartmentId = command.DepartmentId,
            WarehouseId = command.WarehouseId, CurrencyId = command.CurrencyId, PaymentTermId = command.PaymentTermId,
            OrderDate = command.OrderDate, RequiredDate = command.RequiredDate, ExchangeRateSnapshot = command.ExchangeRateSnapshot,
            FreightAmount = command.FreightAmount, Note = Clean(command.Note, 1000), IdempotencyKey = key,
            CustomData = JsonSerializer.Serialize(new { directCreateHash = hash }),
            CreatedAt = now, UpdatedAt = now, CreatedBy = actor, UpdatedBy = actor
        };
        var lines = new List<PurchaseOrderLine>();
        foreach (var input in command.Lines)
        {
            var product = products[input.ProductId];
            if (input.Quantity <= 0 || decimal.Round(input.Quantity, 4) != input.Quantity ||
                input.Quantity > 100000000m || input.UnitPrice < 0 || input.UnitPrice > 1000000000000m ||
                input.DiscountAmount < 0 || input.TaxAmount < 0 || input.Note?.Length > 500)
                return PurchasingResult.Failure("Check line quantity, unit price, discount and tax. Quantity supports four decimal places.");
            if (product.IsInventoryItem && !command.WarehouseId.HasValue)
                return PurchasingResult.Failure("Select a warehouse for stock products.");
            var gross = decimal.Round(input.Quantity * input.UnitPrice, currency.MinorUnitDigits, MidpointRounding.AwayFromZero);
            var discount = decimal.Round(input.DiscountAmount, currency.MinorUnitDigits, MidpointRounding.AwayFromZero);
            var tax = decimal.Round(input.TaxAmount, currency.MinorUnitDigits, MidpointRounding.AwayFromZero);
            if (discount > gross) return PurchasingResult.Failure("Diskon line PO tidak boleh melebihi nilai bruto.");
            lines.Add(new PurchaseOrderLine
            {
                PurchaseOrderId = order.Id, LineNumber = lines.Count + 1, ProductId = product.Id,
                NeedType = product.IsInventoryItem ? PurchaseNeedTypes.Stock : PurchaseNeedTypes.Service,
                Uom = product.DefaultUom, OrderedQuantity = input.Quantity, UnitPrice = input.UnitPrice,
                DiscountAmount = discount, TaxAmount = tax, LineTotal = gross - discount + tax,
                Note = Clean(input.Note, 500), CreatedAt = now, CreatedBy = actor
            });
            order.SubtotalAmount += gross - discount;
            order.DiscountAmount += discount;
            order.TaxAmount += tax;
        }
        order.FreightAmount = decimal.Round(order.FreightAmount, currency.MinorUnitDigits, MidpointRounding.AwayFromZero);
        order.TotalAmount = order.SubtotalAmount + order.TaxAmount + order.FreightAmount;
        order.Number = await numberService.NextAsync(PurchaseOrderDocumentType, "PO", 5);
        db.PurchaseOrders.Add(order);
        db.PurchaseOrderLines.AddRange(lines);
        await db.SaveChangesAsync(cancellationToken);
        await audit.WriteAsync(principal, "CREATE", PermissionResources.Purchasing, order.Id.ToString(),
            $"Created direct Purchase Order {order.Number}.", after: new { Order = Snapshot(order), Lines = lines.Select(x => new
                { x.Id, x.ProductId, x.Uom, x.OrderedQuantity, x.UnitPrice, x.DiscountAmount, x.TaxAmount, x.LineTotal }) },
            cancellationToken: cancellationToken);
        return PurchasingResult.Success(order.Id, order.Number);
    }
    public async Task<PurchasingResult> AddDirectPurchaseOrderLineAsync(
        AddDirectPurchaseOrderLineCommand command, ClaimsPrincipal principal, CancellationToken cancellationToken = default)
    {
        if (!await CanAsync(principal, PermissionActions.Edit))
            return PurchasingResult.Failure("Tidak memiliki akses mengubah Purchase Order.");
        var actor = ActorId(principal);
        if (!actor.HasValue) return PurchasingResult.Failure("Identitas actor tidak valid.");
        var order = await db.PurchaseOrders.SingleOrDefaultAsync(x => x.Id == command.PurchaseOrderId, cancellationToken);
        if (order is null) return PurchasingResult.Failure("Purchase Order tidak ditemukan.");
        if (!await RecordScopeGuard.AllowsAsync(db, principal, PermissionResources.Purchasing,
                PermissionActions.Edit, order.BranchId, order.WarehouseId, order.CreatedBy, cancellationToken))
            return PurchasingResult.Failure("The order is outside your permitted scope.");
        if (order.Status != PurchaseOrderStatuses.Draft || order.Version != command.ExpectedVersion)
            return PurchasingResult.Failure("Purchase Order harus Draft dan version terbaru. Muat ulang dokumen.");
        using var metadata = JsonDocument.Parse(order.CustomData);
        if (!metadata.RootElement.TryGetProperty("directCreateHash", out _) ||
            await db.PurchaseRequestPurchaseOrders.AnyAsync(x => x.PurchaseOrderId == order.Id, cancellationToken) ||
            await db.RfqPurchaseOrderLinks.AnyAsync(x => x.PurchaseOrderId == order.Id, cancellationToken))
            return PurchasingResult.Failure("Add products directly only to a direct purchase order. Use the source PR or RFQ for sourced orders.");
        var count = await db.PurchaseOrderLines.CountAsync(x => x.PurchaseOrderId == order.Id, cancellationToken);
        if (count >= 100) return PurchasingResult.Failure("A draft order supports up to one hundred lines.");
        var product = await db.Products.AsNoTracking().SingleOrDefaultAsync(x => x.Id == command.Line.ProductId && x.IsActive && x.IsPurchasable, cancellationToken);
        if (product is null) return PurchasingResult.Failure("Select active products available for purchasing.");
        if (product.IsInventoryItem && !order.WarehouseId.HasValue)
            return PurchasingResult.Failure("Select a warehouse for stock products.");
        var currency = await db.Currencies.AsNoTracking().SingleOrDefaultAsync(x => x.Id == order.CurrencyId && x.IsActive && !x.IsDeleted && x.IsPurchaseEnabled, cancellationToken);
        if (currency is null) return PurchasingResult.Failure("The purchase order currency is unavailable.");
        var eligibility = await new SupplierEligibilityService(db).CheckAsync(order.SupplierId, order.OrderDate, cancellationToken);
        if (!eligibility.Eligible) return PurchasingResult.Failure(eligibility.Message);
        var input = command.Line;
        if (input.Quantity <= 0 || decimal.Round(input.Quantity, 4) != input.Quantity || input.Quantity > 100000000m ||
            input.UnitPrice < 0 || input.UnitPrice > 1000000000000m || input.DiscountAmount < 0 || input.TaxAmount < 0 ||
            input.DiscountAmount > 1000000000000m || input.TaxAmount > 1000000000000m || input.Note?.Length > 500)
            return PurchasingResult.Failure("Check line quantity, unit price, discount and tax. Quantity supports four decimal places.");
        var gross = decimal.Round(input.Quantity * input.UnitPrice, currency.MinorUnitDigits, MidpointRounding.AwayFromZero);
        var discount = decimal.Round(input.DiscountAmount, currency.MinorUnitDigits, MidpointRounding.AwayFromZero);
        var tax = decimal.Round(input.TaxAmount, currency.MinorUnitDigits, MidpointRounding.AwayFromZero);
        if (discount > gross) return PurchasingResult.Failure("Diskon line PO tidak boleh melebihi nilai bruto.");
        var number = await db.PurchaseOrderLines.Where(x => x.PurchaseOrderId == order.Id).Select(x => (int?)x.LineNumber).MaxAsync(cancellationToken) ?? 0;
        var line = new PurchaseOrderLine { PurchaseOrderId = order.Id, LineNumber = number + 1, ProductId = product.Id,
            NeedType = product.IsInventoryItem ? PurchaseNeedTypes.Stock : PurchaseNeedTypes.Service, Uom = product.DefaultUom,
            OrderedQuantity = input.Quantity, UnitPrice = input.UnitPrice, DiscountAmount = discount, TaxAmount = tax,
            LineTotal = gross - discount + tax, Note = Clean(input.Note, 500), CreatedBy = actor.Value, CreatedAt = DateTime.UtcNow };
        db.PurchaseOrderLines.Add(line);
        order.SubtotalAmount += gross - discount;
        order.DiscountAmount += discount;
        order.TaxAmount += tax;
        order.TotalAmount = order.SubtotalAmount + order.TaxAmount + order.FreightAmount;
        Touch(order, actor.Value);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return PurchasingResult.Failure("Purchase Order harus Draft dan version terbaru. Muat ulang dokumen.");
        }
        catch (DbUpdateException exception) when (DatabaseFailure.IsUniqueViolation(exception))
        {
            return PurchasingResult.Failure("Purchase Order harus Draft dan version terbaru. Muat ulang dokumen.");
        }
        await audit.WriteAsync(principal, "ADD_LINE", PermissionResources.Purchasing, order.Id.ToString(),
            $"Added line {line.LineNumber} to Purchase Order {order.Number}.", after: new { line.Id, line.ProductId, line.OrderedQuantity, line.LineTotal, order.Version }, cancellationToken: cancellationToken);
        return PurchasingResult.Success(order.Id, order.Number);
    }

}
