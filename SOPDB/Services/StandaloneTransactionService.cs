using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Core;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPMODEL.Entities.Purchasing;
using SOPMODEL.Entities.Sales;
using SOPMODEL.Entities.Distribution;
using SOPMODEL.Entities.Inventory;
using SOPMODEL.Entities.Finance;

namespace SOPDB.Services;

public sealed partial class StandaloneTransactionService(ApplicationDbContext db,
    IPermissionChecker permissions, TransactionNumberService numbers, AuditService audit)
    : IStandaloneTransactionService
{
    public static string Resource(string kind) => kind is "issue" ? PermissionResources.SalesOrder :
        kind is "customer-return" ? PermissionResources.SalesInvoice : PermissionResources.Purchasing;
    public static string Title(string kind) => kind switch {
        "issue" => "Goods Issue", "receipt" => "Purchase Receipt", "invoice" => "Supplier Invoice",
        "customer-return" => "Customer Return", "supplier-return" => "Supplier Return", "refund" => "Supplier Refund", _ => "" };
    private static DocumentFlowResult Fail(string message) => DocumentFlowResult.Failure(message);
    public async Task<DocumentFlowResult> CreateAsync(StandaloneTransactionCommand c, ClaimsPrincipal user, CancellationToken token = default)
    {
        if (Title(c.Kind) == "" || !Guid.TryParse(user.FindFirstValue(ClaimTypes.NameIdentifier), out var actor) ||
            !await permissions.HasPermissionAsync(user, Resource(c.Kind), PermissionActions.Create))
            return Fail("Tidak memiliki akses membuat dokumen ini.");
        if ((c.SaveReceiptDraft || c.ReceiptDraftVersion != 0) && c.Kind != "receipt")
            return Fail("Draft hanya tersedia untuk Purchase Receipt.");
        using var entry = db.BeginTransactionEntry();
        var branch = await db.ResolveTransactionEntryBranchAsync(c.BranchId, user, Resource(c.Kind), token);
        var organization = await db.Branches.AsNoTracking().SingleOrDefaultAsync(x => x.Id == branch && x.IsActive, token);
        if (organization is null) return Fail("Pilih cabang aktif yang diizinkan.");
        var company = await db.Companies.AsNoTracking().SingleOrDefaultAsync(x => x.Id == organization.CompanyId, token);
        if (company is null || company.BaseCurrencyId != c.CurrencyId ||
            !await db.Currencies.AnyAsync(x => x.Id == c.CurrencyId && x.IsActive, token))
            return Fail("Transaksi langsung menggunakan mata uang dasar perusahaan.");
        var sales = c.Kind is "issue" or "customer-return";
        if (!await db.BusinessPartners.AnyAsync(x => x.Id == c.PartnerId && x.IsActive &&
            (x.PartnerType == "Both" || x.PartnerType == (sales ? "Customer" : "Supplier")), token))
            return Fail("Pilih customer/supplier aktif yang diizinkan.");
        if (c.RequestId == Guid.Empty || c.Date == default || c.DueDate < c.Date || c.Reference?.Length > 80 ||
            c.Note?.Length > 500 || c.Lines.Count is < 1 or > 100 || c.Lines.Any(x => x.Quantity <= 0 ||
            x.Quantity > 999999999m || decimal.Round(x.Quantity, 6) != x.Quantity ||
            decimal.Round(x.UnitPrice, 4) != x.UnitPrice || decimal.Round(x.UnitCost, 4) != x.UnitCost || decimal.Round(x.TaxAmount, 4) != x.TaxAmount || x.UnitPrice < 0 || x.UnitPrice > 999999999m || x.UnitCost < 0 || x.UnitCost > 999999999m ||
            x.TaxAmount < 0 || x.TaxAmount > 999999999m || x.RejectedQuantity < 0 || x.RejectedQuantity > x.Quantity))
            return Fail("Periksa tanggal, referensi, dan 1–100 baris dengan kuantitas positif serta nilai tidak negatif.");
        if (c.Lines.Any(x => x.Quantity * x.UnitPrice + x.TaxAmount > 999999999999999m || x.Quantity * x.UnitCost > 999999999999999m) ||
            c.Lines.Sum(x => x.Quantity * x.UnitPrice + x.TaxAmount) > 999999999999999m ||
            c.Lines.Sum(x => x.Quantity * x.UnitCost) > 999999999999999m)
            return Fail("Nilai transaksi melebihi kapasitas pencatatan.");
        if (c.DeliveryId.HasValue && c.Kind != "issue")
            return Fail("Delivery Order hanya dapat digunakan untuk Goods Issue.");
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(c))));
        var draft = c.Kind == "receipt"
            ? await db.PurchaseReceipts.SingleOrDefaultAsync(x => x.Id == c.RequestId &&
                x.PurchaseOrderId == null && x.Status == PurchaseReceiptStatuses.Draft, token)
            : null;
        if (draft is not null && c.ReceiptDraftVersion != 0)
        {
            if (draft.Version != c.ReceiptDraftVersion || draft.BranchId != branch ||
                !await permissions.HasPermissionAsync(user, PermissionResources.Purchasing, PermissionActions.Edit) ||
                !await RecordScopeGuard.AllowsAsync(db, user, PermissionResources.Purchasing, PermissionActions.Edit,
                    draft.BranchId, draft.WarehouseId, draft.CreatedBy, token) ||
                !await RecordScopeGuard.AllowsAsync(db, user, PermissionResources.Purchasing, PermissionActions.Edit,
                    branch, c.WarehouseId, draft.CreatedBy, token))
                return Fail("Draft receipt sudah berubah atau di luar scope Edit Anda.");
        }
        var old = draft is not null && c.ReceiptDraftVersion != 0 ? null : c.Kind switch {
            "issue" => await db.SalesGoodsIssues.Where(x => x.Id == c.RequestId && x.CreatedBy == actor).Select(x => new { x.Number, x.StandaloneHash }).SingleOrDefaultAsync(token),
            "receipt" => await db.PurchaseReceipts.Where(x => x.Id == c.RequestId && x.CreatedBy == actor).Select(x => new { x.Number, x.StandaloneHash }).SingleOrDefaultAsync(token),
            "invoice" => await db.SupplierInvoices.Where(x => x.Id == c.RequestId && x.CreatedBy == actor).Select(x => new { x.Number, x.StandaloneHash }).SingleOrDefaultAsync(token),
            "refund" => await db.SupplierRefunds.Where(x => x.Id == c.RequestId && x.CreatedBy == actor).Select(x => new { x.Number, x.StandaloneHash }).SingleOrDefaultAsync(token),
            _ => await db.TradeReturns.Where(x => x.Id == c.RequestId && x.CreatedBy == actor).Select(x => new { x.Number, x.StandaloneHash }).SingleOrDefaultAsync(token) };
        if (old is not null) return old.StandaloneHash == hash ? DocumentFlowResult.Success(c.RequestId, old.Number) : Fail("Permintaan ini sudah dipakai untuk data berbeda.");
        if (c.ReceiptDraftVersion != 0 && draft is null)
            return Fail("Draft receipt tidak tersedia.");
        if (c.Kind == "refund") return await RefundAsync(c, actor, branch, organization.CompanyId, hash, user, token);
        var ids = c.Lines.Select(x => x.ProductId).Distinct().ToArray();
        if (ids.Length != c.Lines.Count) return Fail("Gabungkan kuantitas produk yang sama dalam satu baris.");
        var products = await db.Products.AsNoTracking().Where(x => ids.Contains(x.Id) && x.IsActive &&
            (sales ? x.IsSellable : x.IsPurchasable)).ToDictionaryAsync(x => x.Id, token);
        if (products.Count != ids.Length) return Fail("Produk harus aktif dan sesuai jenis transaksi.");
        if (c.SaveReceiptDraft)
        {
            if (!await db.Warehouses.AnyAsync(x => x.Id == c.WarehouseId && x.BranchId == branch && x.IsActive, token) ||
                !await RecordScopeGuard.AllowsAsync(db, user, PermissionResources.Purchasing,
                    draft is null ? PermissionActions.Create : PermissionActions.Edit, branch, c.WarehouseId, token: token))
                return Fail("Pilih gudang aktif dalam cakupan penerimaan.");
            var receipt = draft ?? new PurchaseReceipt
            {
                Id = c.RequestId, Number = await numbers.NextAsync("PURCHASE_RECEIPT", "GR", 6),
                CompanyId = organization.CompanyId, BranchId = branch, CreatedBy = actor,
                Status = PurchaseReceiptStatuses.Draft
            };
            receipt.SupplierId = c.PartnerId;
            receipt.WarehouseId = c.WarehouseId;
            receipt.CurrencyId = c.CurrencyId;
            receipt.ReceiptDate = c.Date;
            receipt.Note = c.Note;
            receipt.StandaloneHash = hash;
            receipt.CustomData = JsonSerializer.Serialize(c);
            if (draft is null) db.PurchaseReceipts.Add(receipt);
            else receipt.Version++;
            await audit.WriteAsync(user, draft is null ? "CREATE" : "EDIT", PermissionResources.Purchasing,
                receipt.Id.ToString(), $"menyimpan draft Purchase Receipt {receipt.Number}.", cancellationToken: token);
            return DocumentFlowResult.Success(receipt.Id, receipt.Number);
        }
        var currency = await db.Currencies.AsNoTracking().SingleAsync(x => x.Id == c.CurrencyId, token);
        var digits = Math.Clamp(currency.MinorUnitDigits, 0, 4);
        decimal Money(decimal value) => decimal.Round(value, digits, MidpointRounding.AwayFromZero);
        if (c.Kind == "invoice")
        {
            if (string.IsNullOrWhiteSpace(c.Reference) || await db.SupplierInvoices.AnyAsync(x => x.SupplierId == c.PartnerId && x.SupplierInvoiceNumber == c.Reference.Trim(), token))
                return Fail("Nomor tagihan supplier wajib diisi dan tidak boleh duplikat untuk supplier yang sama.");
            if (c.Lines.Sum(x => Money(x.Quantity * x.UnitPrice) + Money(x.TaxAmount)) <= 0) return Fail("Nilai invoice harus positif.");
            var invoice = new SupplierInvoice { Id = c.RequestId, CompanyId = organization.CompanyId, BranchId = branch,
                SupplierId = c.PartnerId, CurrencyId = c.CurrencyId, SupplierInvoiceNumber = c.Reference.Trim(),
                Number = await numbers.NextAsync("SUPPLIER_INVOICE", "SI", 5), InvoiceDate = c.Date, DueDate = c.DueDate,
                Note = c.Note, CreatedBy = actor, UpdatedBy = actor, StandaloneHash = hash };
            var index = 0;
            foreach (var row in c.Lines) {
                var net = Money(row.Quantity * row.UnitPrice); var tax = Money(row.TaxAmount);
                db.SupplierInvoiceLines.Add(new SupplierInvoiceLine { SupplierInvoiceId = invoice.Id, LineNumber = ++index,
                    ProductId = row.ProductId, Uom = products[row.ProductId].DefaultUom, Quantity = row.Quantity,
                    UnitPrice = row.UnitPrice, TaxAmount = tax, LineTotal = net + tax, CreatedBy = actor });
                invoice.SubtotalAmount += net; invoice.TaxAmount += tax;
            }
            invoice.TotalAmount = invoice.SubtotalAmount + invoice.TaxAmount;
            if (invoice.TotalAmount <= 0) return Fail("Nilai invoice harus positif.");
            db.SupplierInvoices.Add(invoice);
            return await FinishAsync(c, invoice.Number, user, token);
        }
        if (c.DeliveryId is { } deliveryId)
        {
            var delivery = await db.OrderDeliveries.AsNoTracking().SingleOrDefaultAsync(delivery => delivery.Id == deliveryId &&
                    delivery.BranchId == branch && delivery.CustomerId == c.PartnerId &&
                    (delivery.Status == OrderDeliveryStatuses.Ready || delivery.Status == OrderDeliveryStatuses.PartiallyIssued) &&
                    !db.SalesOrderDeliveries.Any(link => link.OrderDeliveryId == delivery.Id), token);
            if (delivery is null ||
                !await permissions.HasPermissionAsync(user, PermissionResources.SalesOrder, PermissionActions.Edit) ||
                !await RecordScopeGuard.AllowsAsync(db, user, PermissionResources.SalesOrder,
                    PermissionActions.Edit, branch, c.WarehouseId, delivery.CreatedBy, token))
                return Fail("Pilih Delivery Order langsung yang aktif untuk customer dan cabang ini.");

            var remaining = await db.OrderDeliveryLines.AsNoTracking()
                .Where(line => line.OrderDeliveryId == deliveryId)
                .GroupBy(line => line.ProductId)
                .Select(group => new { ProductId = group.Key, Quantity = group.Sum(line => line.Quantity - line.IssuedQuantity) })
                .ToDictionaryAsync(line => line.ProductId, line => line.Quantity, token);
            if (c.Lines.Any(line => line.Quantity > remaining.GetValueOrDefault(line.ProductId)))
                return Fail("Produk atau kuantitas Goods Issue melebihi sisa Delivery Order.");
        }
        var stock = await StockAsync(c, actor, branch, organization.CompanyId, hash, products, digits, user, token, draft);
        if (!stock.Succeeded || c.DeliveryId is not { } sourceId) return stock;
        var linked = await new DocumentFlowService(db, permissions, numbers, audit)
            .LinkOrderDeliveriesToGoodsIssueAsync(new(c.RequestId, [sourceId]), user, token);
        return linked.Succeeded ? stock : linked;
    }
    private async Task<DocumentFlowResult> FinishAsync(StandaloneTransactionCommand c, string number, ClaimsPrincipal user, CancellationToken token)
    {
        await audit.WriteAsync(user, "CREATE_STANDALONE", Resource(c.Kind), c.RequestId.ToString(),
            "membuat " + Title(c.Kind) + " langsung " + number, cancellationToken: token);
        await db.SaveChangesAsync(token);
        return DocumentFlowResult.Success(c.RequestId, number);
    }
}
