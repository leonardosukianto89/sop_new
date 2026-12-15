using System.Globalization;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Security;
using SOPDB.Persistence;
using SOPDB.Security;

namespace SOPDB.Reporting;

public sealed record OperationalReportRequest(string Dataset, DateOnly From, DateOnly To, DateOnly AsOf, string Filters = "{}", string Group = "", string Metric = "Amount", bool Descending = false);
public sealed record OperationalDataset(string Code, string Label, string Resource, string Description);
public sealed class OperationalReports(ApplicationDbContext db, IPermissionChecker permissions)
{
    private const int MaximumRows = 50000;
    public static readonly OperationalDataset[] Datasets =
    [
        new("sales", "Sales Detail", "SALES_INVOICE", "Approved/Posted invoices and posted returns. Return quantity and value are negative; header freight is excluded from line totals."),
        new("purchases", "Purchase Detail", "PURCHASING", "Approved/Posted supplier invoices and posted returns. Return quantity and value are negative."),
        new("payments", "Payment Allocation Detail", "PAYMENT", "Allocations with payment status, fee and source invoice. Settlement occurs at Posted; Reversed keeps the original allocation history."),
        new("balances", "Receivables / Payables at Date", "PAYMENT", "Outstanding reconstructed from immutable settlement events through cutoff. Legacy balances without complete history cannot be reconstructed."),
        new("offsets", "Return Offset", "PAYMENT", "Return credit allocations and cancellation status; no cash movement."),
        new("stock", "Stock at Date", "INVENTORY", "Quantity and movement value from posted stock ledger through cutoff; reconcile opening inventory before using historical balances."),
        new("movements", "Stock Card", "INVENTORY", "Posted ledger with opening and running quantity per product and warehouse. Value is quantity times posted unit cost."),
        new("units", "Serial Unit Register", "INVENTORY", "Current unit position, condition, status and original receipt date. This register is current, not a historical snapshot."),
        new("standby", "Standby IMEI", "INVENTORY", "Units available for sale: Available status, quantity one and saleable condition. Unit-specific reservations are excluded. Available stock also accounts for reservations by product; the final IMEI is selected at goods issue."),
        new("unit-history", "Serial Unit History", "INVENTORY", "Immutable receipt, sale, invoice, return, transfer, condition and service events."),
        new("sales-outstanding", "Outstanding Delivery", "SALES_ORDER", "Sales order quantity less delivered and cancelled quantity; current operational position."),
        new("purchase-outstanding", "Outstanding Receipt", "PURCHASING", "Purchase order quantity less received and cancelled quantity; current operational position."),
        new("reorder", "Replenishment Suggestions", "INVENTORY", "Projected stock = available + open purchases - unreserved open sales. Suggest up to max when projected is below reorder point/minimum, rounded to order multiple.")
    ];
    private sealed record Column(string Key, string Resource, string Field);
    private readonly List<Column> columns = [];
    public IReadOnlyList<string> RuleColumns { get; private set; } = [];
    public IReadOnlyList<string> VisibleColumns { get; private set; } = [];
    private void C(string key, string resource, string field) { if (columns.All(x => x.Key != key)) columns.Add(new(key, resource, field)); }
    private static Dictionary<string, object?> Row(params (string Key, object? Value)[] cells) => cells.ToDictionary(x => x.Key, x => x.Value);
    private static async Task<List<T>> Read<T>(IQueryable<T> query, CancellationToken token)
    {
        var rows = await query.Take(MaximumRows + 1).ToListAsync(token);
        if (rows.Count > MaximumRows) throw new InvalidOperationException("More than 50,000 source rows. Narrow the date range or branch scope.");
        return rows;
    }
    public async Task<ReportTable> RunAsync(OperationalReportRequest request, ClaimsPrincipal user, CancellationToken token = default, bool export = false)
    {
        // Items and their immutable events must come from the same snapshot.
        // A concurrent payment must not look like incomplete legacy history.
        await using var transaction = db.Database.IsRelational() && db.Database.CurrentTransaction is null
            ? await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.RepeatableRead, token) : null;
        var result = await RunSnapshotAsync(request, user, token, export);
        if (transaction is not null) await transaction.CommitAsync(token);
        return result;
    }

    private async Task<ReportTable> RunSnapshotAsync(OperationalReportRequest request, ClaimsPrincipal user, CancellationToken token, bool export)
    {
        columns.Clear();
        var dataset = Datasets.SingleOrDefault(x => x.Code == request.Dataset) ?? throw new InvalidOperationException("Unknown operational dataset.");
        if (request.From > request.To) throw new InvalidOperationException("Start date must not exceed end date.");
        if (!await permissions.HasPermissionAsync(user, PermissionResources.Reporting, PermissionActions.View) || !await permissions.HasPermissionAsync(user, dataset.Resource, PermissionActions.View)) throw new UnauthorizedAccessException();
        if (export && (!await permissions.HasPermissionAsync(user, PermissionResources.Reporting, PermissionActions.Export) || !await permissions.HasPermissionAsync(user, dataset.Resource, PermissionActions.Export))) throw new UnauthorizedAccessException();
        using var scope = new SOPDB.Services.RecordCommandScope(db, dataset.Resource, export ? PermissionActions.Export : PermissionActions.View);
        var rows = request.Dataset switch
        {
            "sales" or "purchases" => await InvoiceRows(request, token),
            "stock" or "movements" => await StockRows(request, token),
            "units" or "standby" or "unit-history" => await UnitRows(request, token),
            "payments" => await PaymentRows(request, token),
            "balances" => await BalanceRows(request, token),
            "offsets" => await OffsetRows(request, token),
            "sales-outstanding" or "purchase-outstanding" => await OrderRows(request, token),
            "reorder" => await ReorderRows(token),
            _ => throw new InvalidOperationException("Unknown dataset.")
        };
        var policies = new Dictionary<string, FieldAccessPolicy>();
        foreach (var resource in columns.Select(x => x.Resource).Distinct())
        {
            if (!await permissions.HasPermissionAsync(user, resource, PermissionActions.View)) { policies[resource] = new FieldAccessPolicy(new Dictionary<string, FieldAccessRule>()); continue; }
            policies[resource] = await new FieldAccessService(db).GetPolicyAsync(user, resource, cancellationToken: token);
        }
        var visible = columns.Where(x => policies[x.Resource].IsTableVisible(x.Field)).ToArray();
        VisibleColumns = visible.Select(x => x.Key).ToArray();
        if (visible.Length == 0) throw new InvalidOperationException("No report fields are visible for your role.");
        bool CanUse(string key) => visible.Any(c => c.Key == key && (!policies[c.Resource].Rules[c.Field].IsSensitive || policies[c.Resource].Rules[c.Field].CanViewUnmasked));
        RuleColumns = VisibleColumns.Where(CanUse).ToArray();
        if (request.Filters.Length > 65536) throw new InvalidOperationException("Too many report filters.");
        using (var filters = JsonDocument.Parse(request.Filters))
        {
            if (filters.RootElement.ValueKind != JsonValueKind.Object) throw new InvalidOperationException("Filters must be a JSON object.");
            if (filters.RootElement.EnumerateObject().Count() > 64) throw new InvalidOperationException("Too many report filters.");
            foreach (var filter in filters.RootElement.EnumerateObject())
            {
                if (!CanUse(filter.Name)) throw new InvalidOperationException("Unknown or restricted filter field: " + filter.Name);
                rows = rows.Where(row => ReportValueFilter.Matches(row.GetValueOrDefault(filter.Name), filter.Value)).ToList();
            }
        }
        var groups = request.Group.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();
        if (groups.Count > 0)
        {
            if (groups.Any(x => !CanUse(x)) || !CanUse(request.Metric)) throw new InvalidOperationException("Unknown or restricted group/metric field.");
            if (request.Metric == "InvoiceAmount") throw new InvalidOperationException("Invoice amount is repeated on detail rows. Sum line amounts instead.");
            // Never combine transaction currencies or product UOMs into an unlabelled amount/quantity.
            foreach (var dimension in new[] { "Currency", "Uom" })
                if (CanUse(dimension) && !groups.Contains(dimension)) groups.Add(dimension);
            var result = ReportAggregation.Apply(new(columns.Select(x => x.Key).ToArray(), rows), groups, [new(request.Metric, "sum", request.Metric)], MaximumRows);
            return request.Descending ? result with { Rows = result.Rows.OrderByDescending(x => Convert.ToDecimal(x.GetValueOrDefault(request.Metric) ?? 0, CultureInfo.InvariantCulture)).ToArray() } : result;
        }
        var protectedRows = rows.Select(row => visible.ToDictionary(x => x.Key, x => policies[x.Resource].Rules[x.Field].IsSensitive && !policies[x.Resource].Rules[x.Field].CanViewUnmasked ? (object?)policies[x.Resource].ProtectTable(x.Field, Convert.ToString(row.GetValueOrDefault(x.Key), CultureInfo.InvariantCulture)) : row.GetValueOrDefault(x.Key))).ToArray();
        return new(visible.Select(x => x.Key).ToArray(), protectedRows);
    }

    private async Task<List<Dictionary<string, object?>>> InvoiceRows(OperationalReportRequest r, CancellationToken token)
    {
        var sales = r.Dataset == "sales"; var resource = sales ? "SALES_INVOICE" : "PURCHASING";
        C("Number", resource, "number"); C("Date", resource, "invoiceDate"); C("Status", resource, "status"); C("Branch", resource, "branchId"); C("Currency", resource, "currencyId");
        C("Partner", "BUSINESS_PARTNER", "name"); C("Member", "BUSINESS_PARTNER", "memberNumber"); C("Province", "BUSINESS_PARTNER", "provinceId"); C("City", "BUSINESS_PARTNER", "cityId"); C("Area", "BUSINESS_PARTNER", "areaId"); C("CustomerType", "BUSINESS_PARTNER", "customerTypeId"); C("Group", "BUSINESS_PARTNER", "customerClassId");
        C("Product", "PRODUCT", "name"); C("ProductCode", "PRODUCT", "code"); C("Uom", "PRODUCT", "defaultUom"); C("Brand", "PRODUCT", "brandId"); C("Type", "PRODUCT", "productTypeMasterId"); C("Category", "PRODUCT", "categoryId"); C("Model", "PRODUCT", "modelId"); C("Color", "PRODUCT", "colorId");
        C("Warehouse", resource, sales ? "line.warehouseId" : "warehouseId"); C("Quantity", resource, sales ? "line.quantity" : "invoicedQuantity"); C("Price", resource, sales ? "line.unitPrice" : "unitPrice"); C("Tax", resource, "taxAmount"); C("Discount", resource, "discountAmount"); C("Amount", resource, sales ? "line.lineTotal" : "totalAmount"); C("InvoiceAmount", resource, "totalAmount"); C("Note", resource, "note"); C("User", resource, "createdBy"); C("InputDate", resource, "createdAt");
        C("Salesperson", sales ? resource : "BUSINESS_PARTNER", "salespersonId"); C("Reference", resource, "referenceNumber");
        var result = new List<Dictionary<string, object?>>();
        if (sales)
        {
            var records = await Read(from line in db.SalesInvoiceLines.AsNoTracking() join head in db.SalesInvoices.AsNoTracking() on line.SalesInvoiceId equals head.Id
                join partner in db.BusinessPartners.AsNoTracking() on head.CustomerId equals partner.Id join product in db.Products.AsNoTracking() on line.ProductId equals product.Id join currency in db.Currencies on head.CurrencyId equals currency.Id
                where head.InvoiceDate >= r.From && head.InvoiceDate <= r.To && (head.Status == "Approved" || head.Status == "Posted")
                select new { head, line, partner, product, Currency = currency.CurrencyCode }, token);
            foreach (var x in records) result.Add(InvoiceRow(x.head.Number, x.head.InvoiceDate, x.head.Status, x.head.BranchId, x.Currency, x.partner, x.product, x.line.WarehouseId, x.line.Quantity, x.line.UnitPrice, x.line.TaxAmount, x.line.DiscountAmount, x.line.LineTotal, x.head.TotalAmount, x.head.Note, x.head.CreatedBy, x.head.CreatedAt, x.head.SalespersonId, x.head.ReferenceNumber));
        }
        else
        {
            var records = await Read(from line in db.SupplierInvoiceLines.AsNoTracking() join head in db.SupplierInvoices.AsNoTracking() on line.SupplierInvoiceId equals head.Id
                join partner in db.BusinessPartners.AsNoTracking() on head.SupplierId equals partner.Id join product in db.Products.AsNoTracking() on line.ProductId equals product.Id join currency in db.Currencies on head.CurrencyId equals currency.Id
                join order in db.PurchaseOrders on head.PurchaseOrderId equals order.Id
                where head.InvoiceDate >= r.From && head.InvoiceDate <= r.To && (head.Status == "Approved" || head.Status == "Posted")
                select new { head, line, partner, product, Currency = currency.CurrencyCode, order.WarehouseId }, token);
            foreach (var x in records) result.Add(InvoiceRow(x.head.Number, x.head.InvoiceDate, x.head.Status, x.head.BranchId, x.Currency, x.partner, x.product, x.WarehouseId, x.line.Quantity, x.line.UnitPrice, x.line.TaxAmount, 0, x.line.LineTotal, x.head.TotalAmount, x.head.Note, x.head.CreatedBy, x.head.CreatedAt, x.partner.SalespersonId, x.head.SupplierInvoiceNumber));
        }
        var returned = await Read(from line in db.TradeReturnLines.AsNoTracking() join head in db.TradeReturns.AsNoTracking() on line.TradeReturnId equals head.Id
            join partner in db.BusinessPartners.AsNoTracking() on head.BusinessPartnerId equals partner.Id join product in db.Products.AsNoTracking() on line.ProductId equals product.Id join currency in db.Currencies on head.CurrencyId equals currency.Id
            where head.Direction == (sales ? "Sales" : "Purchase") && head.Status == "Posted" && head.ReturnDate >= r.From && head.ReturnDate <= r.To select new { head, line, partner, product, Currency = currency.CurrencyCode }, token);
        foreach (var x in returned) result.Add(InvoiceRow(x.head.Number, x.head.ReturnDate, "Return", x.head.BranchId, x.Currency, x.partner, x.product, x.head.WarehouseId, -x.line.Quantity, x.line.UnitPrice, -x.line.TaxAmount, 0, -x.line.TotalAmount, -x.head.TotalAmount, x.head.Note, x.head.CreatedBy, x.head.CreatedAt, x.partner.SalespersonId, x.head.ReferenceNumber));
        return result.OrderBy(x => x["Date"]).ThenBy(x => x["Number"]).ToList();
    }
    private static Dictionary<string, object?> InvoiceRow(string number, DateOnly date, string status, Guid branch, string currency, SOPMODEL.Entities.MasterData.BusinessPartner p, SOPMODEL.Entities.MasterData.Product product, Guid? warehouse, decimal quantity, decimal price, decimal tax, decimal discount, decimal amount, decimal invoiceAmount, string? note, Guid? user, DateTime inputDate, Guid? salesman, string? reference) => Row(
        ("Number", number), ("Date", date), ("Status", status), ("Branch", branch), ("Currency", currency), ("Partner", p.Code + " · " + p.Name), ("Member", p.MemberNumber), ("Province", p.ProvinceId), ("City", p.CityId), ("Area", p.AreaId), ("CustomerType", p.CustomerTypeId), ("Group", p.CustomerClassId),
        ("Product", product.Code + " · " + product.Name), ("ProductCode", product.Code), ("Uom", product.DefaultUom), ("Brand", product.BrandId), ("Type", product.ProductTypeMasterId), ("Category", product.CategoryId), ("Model", product.ModelId), ("Color", product.ColorId), ("Warehouse", warehouse), ("Quantity", quantity), ("Price", price), ("Tax", tax), ("Discount", discount), ("Amount", amount), ("InvoiceAmount", invoiceAmount), ("Note", note), ("User", user), ("InputDate", inputDate), ("Salesperson", salesman), ("Reference", reference));

    private async Task<List<Dictionary<string, object?>>> StockRows(OperationalReportRequest r, CancellationToken token)
    {
        C("Product", "PRODUCT", "name"); C("ProductCode", "PRODUCT", "code"); C("Warehouse", "INVENTORY", "warehouseId"); C("Uom", "PRODUCT", "defaultUom"); C("Quantity", "INVENTORY", "quantity"); C("Amount", "INVENTORY", "stockValue");
        var cutoff = r.AsOf.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
        var records = await Read(from entry in db.StockLedgerEntries.AsNoTracking() join product in db.Products.AsNoTracking() on entry.ProductId equals product.Id
            join warehouse in db.Warehouses on entry.WarehouseId equals warehouse.Id where entry.PostedAt < cutoff && entry.Status == "Posted" orderby entry.PostedAt, entry.SourceNumber, entry.Id
            select new { entry, product.Code, product.Name, product.DefaultUom, Warehouse = warehouse.Code }, token);
        if (r.Dataset == "stock") return records.GroupBy(x => new { x.entry.ProductId, x.entry.WarehouseId, x.Code, x.Name, x.DefaultUom, x.Warehouse }).Select(g => Row(("Product", g.Key.Name), ("ProductCode", g.Key.Code), ("Warehouse", g.Key.Warehouse), ("Uom", g.Key.DefaultUom), ("Quantity", g.Sum(x => x.entry.Quantity)), ("Amount", g.Sum(x => x.entry.Quantity * x.entry.UnitCost)))).ToList();
        C("Date", "INVENTORY", "postingDate"); C("Number", "INVENTORY", "sourceNumber"); C("Movement", "INVENTORY", "status"); C("Serial", "INVENTORY", "lotSerial"); C("Opening", "INVENTORY", "quantity"); C("Balance", "INVENTORY", "quantity");
        var balances = new Dictionary<(Guid, Guid), decimal>(); var result = new List<Dictionary<string, object?>>();
        foreach (var x in records)
        {
            var key = (x.entry.ProductId, x.entry.WarehouseId); var opening = balances.GetValueOrDefault(key); balances[key] = opening + x.entry.Quantity;
            var date = DateOnly.FromDateTime(x.entry.PostedAt); if (date < r.From || date > r.To) continue;
            result.Add(Row(("Product", x.Name), ("ProductCode", x.Code), ("Warehouse", x.Warehouse), ("Uom", x.DefaultUom), ("Date", date), ("Number", x.entry.SourceNumber), ("Movement", x.entry.MovementType), ("Serial", x.entry.StockLotSerialId), ("Quantity", x.entry.Quantity), ("Amount", x.entry.Quantity * x.entry.UnitCost), ("Opening", opening), ("Balance", balances[key])));
        }
        return result;
    }

    private async Task<List<Dictionary<string, object?>>> UnitRows(OperationalReportRequest r, CancellationToken token)
    {
        C("Product", "PRODUCT", "name"); C("Serial", "INVENTORY", "lotSerial"); C("Status", "INVENTORY", "status"); C("Condition", "INVENTORY", "condition"); C("Warehouse", "INVENTORY", "warehouseId"); C("Date", "INVENTORY", "postingDate");
        if (r.Dataset is "units" or "standby")
        {
            C("Quantity", "INVENTORY", "quantity"); C("Amount", "INVENTORY", "stockValue"); C("AgeDays", "INVENTORY", "ageDays");
            C("AvailableStock", "INVENTORY", "quantity");
            var records = await Read(from unit in db.StockLotSerials.AsNoTracking() join product in db.Products.AsNoTracking() on unit.ProductId equals product.Id join warehouse in db.Warehouses on unit.WarehouseId equals warehouse.Id
                where unit.TrackingType == "Serial" && (r.Dataset != "standby" || unit.Status == "Available" && unit.Quantity == 1 && product.IsSellable && product.IsActive && (!unit.ConditionId.HasValue || db.DistributionReferences.Any(c => c.Id == unit.ConditionId && c.IsActive && c.CanSell)) && !db.InventoryReservations.Any(reservation => reservation.StockLotSerialId == unit.Id && SOPMODEL.Entities.Inventory.InventoryReservationStatuses.Open.Contains(reservation.Status) && reservation.ReservedQuantity > reservation.ConsumedQuantity + reservation.ReleasedQuantity))
                orderby unit.Number select new { unit, product.Name, Warehouse = warehouse.Code }, token);
            var keys = records.Select(x => x.unit.ProductId).Distinct().ToArray();
            var balances = await db.StockBalances.AsNoTracking().Where(x => keys.Contains(x.ProductId)).ToListAsync(token);
            return records.Select(x => Row(("Product", x.Name), ("Serial", x.unit.Number), ("Status", x.unit.Status), ("Condition", x.unit.Condition), ("Warehouse", x.Warehouse), ("Date", x.unit.ReceivedAt), ("Quantity", x.unit.Quantity), ("AvailableStock", balances.Where(b => b.ProductId == x.unit.ProductId && b.WarehouseId == x.unit.WarehouseId).Sum(b => b.AvailableQuantity)), ("Amount", x.unit.Quantity * x.unit.UnitCost), ("AgeDays", x.unit.ReceivedAt.HasValue ? r.AsOf.DayNumber - DateOnly.FromDateTime(x.unit.ReceivedAt.Value).DayNumber : (int?)null))).ToList();
        }
        C("Number", "INVENTORY", "sourceNumber"); C("Note", "INVENTORY", "note"); C("User", "INVENTORY", "createdBy");
        var start = r.From.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc); var end = r.To.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
        var events = await Read(from e in db.StockUnitEvents.AsNoTracking() join unit in db.StockLotSerials.AsNoTracking() on e.StockLotSerialId equals unit.Id join product in db.Products.AsNoTracking() on e.ProductId equals product.Id
            where e.EffectiveAt >= start && e.EffectiveAt < end orderby e.EffectiveAt, e.CreatedAt select new { e, unit.Number, product.Name }, token);
        return events.Select(x => Row(("Product", x.Name), ("Serial", x.Number), ("Status", x.e.EventType), ("Condition", x.e.Condition), ("Warehouse", x.e.ToWarehouseId ?? x.e.FromWarehouseId), ("Date", DateOnly.FromDateTime(x.e.EffectiveAt)), ("Number", x.e.SourceNumber), ("Note", x.e.Note), ("User", x.e.CreatedBy))).ToList();
    }

    private async Task<List<Dictionary<string, object?>>> PaymentRows(OperationalReportRequest r, CancellationToken token)
    {
        foreach (var (key, field) in new[] { ("Number", "number"), ("Date", "transactionDate"), ("Status", "status"), ("Direction", "direction"), ("Currency", "currencyId"), ("Invoice", "allocation.openItemId"), ("Amount", "allocation.amount"), ("Fee", "allocation.feeAmount"), ("Discount", "allocation.discountAmount"), ("WriteOff", "allocation.writeOffAmount"), ("Method", "paymentMethodId") }) C(key, "PAYMENT", field);
        C("Partner", "BUSINESS_PARTNER", "name");
        var records = await Read(from allocation in db.PaymentAllocations.AsNoTracking() join payment in db.Payments.AsNoTracking() on allocation.PaymentId equals payment.Id join item in db.OpenItems on allocation.OpenItemId equals item.Id
            join partner in db.BusinessPartners on item.BusinessPartnerId equals partner.Id join currency in db.Currencies on payment.CurrencyId equals currency.Id join method in db.PaymentMethods on payment.PaymentMethodId equals method.Id
            where payment.TransactionDate >= r.From && payment.TransactionDate <= r.To orderby payment.TransactionDate, payment.Number select new { allocation, payment, item.SourceNumber, Partner = partner.Name, Currency = currency.CurrencyCode, Method = method.Name }, token);
        return records.Select(x => Row(("Number", x.payment.Number), ("Date", x.payment.TransactionDate), ("Status", x.payment.Status), ("Direction", x.payment.Direction), ("Currency", x.Currency), ("Invoice", x.SourceNumber), ("Amount", x.allocation.Amount), ("Fee", x.allocation.FeeAmount), ("Discount", x.allocation.DiscountAmount), ("WriteOff", x.allocation.WriteOffAmount), ("Method", x.Method), ("Partner", x.Partner))).ToList();
    }

    private async Task<List<Dictionary<string, object?>>> BalanceRows(OperationalReportRequest r, CancellationToken token)
    {
        foreach (var key in new[] { "Number", "Type", "Date", "DueDate", "Currency", "Amount", "Settled", "Outstanding", "AgeDays", "AgeBucket" }) C(key, "PAYMENT", "openItem." + char.ToLowerInvariant(key[0]) + key[1..]);
        C("Partner", "BUSINESS_PARTNER", "name");
        var records = await Read(from item in db.OpenItems.AsNoTracking() join partner in db.BusinessPartners on item.BusinessPartnerId equals partner.Id join currency in db.Currencies on item.CurrencyId equals currency.Id
            where item.DocumentDate <= r.AsOf && (item.Status != "Cancelled" || item.SourceType == "PaymentAdvance" &&
                db.Payments.Any(payment => payment.Id == item.SourceId && payment.Status == "Reversed" && payment.ReversalDate > r.AsOf))
            orderby item.DueDate, item.Number select new { item, Partner = partner.Name, Currency = currency.CurrencyCode }, token);
        var ids = records.Select(x => x.item.Id).ToArray();
        var events = await Read(db.OpenItemSettlementEvents.AsNoTracking().Where(x => ids.Contains(x.OpenItemId)), token);
        var result = new List<Dictionary<string, object?>>();
        foreach (var x in records)
        {
            var history = events.Where(e => e.OpenItemId == x.item.Id).ToArray();
            if (history.Sum(e => e.Amount) != x.item.SettledAmount) throw new InvalidOperationException("Settlement history is incomplete for " + x.item.Number + ". Reconcile legacy opening balances before historical reporting.");
            var settled = history.Where(e => e.EffectiveDate <= r.AsOf).Sum(e => e.Amount);
            var age = Math.Max(0, r.AsOf.DayNumber - x.item.DueDate.DayNumber);
            result.Add(Row(("Number", x.item.SourceNumber), ("Type", x.item.ItemType), ("Date", x.item.DocumentDate), ("DueDate", x.item.DueDate), ("Currency", x.Currency), ("Amount", x.item.OriginalAmount), ("Settled", settled), ("Outstanding", x.item.OriginalAmount - settled), ("AgeDays", age), ("AgeBucket", age == 0 ? "Current" : age <= 30 ? "1-30" : age <= 60 ? "31-60" : age <= 90 ? "61-90" : "91+"), ("Partner", x.Partner)));
        }
        return result;
    }

    private async Task<List<Dictionary<string, object?>>> OffsetRows(OperationalReportRequest r, CancellationToken token)
    {
        foreach (var (key, field) in new[] { ("Number", "number"), ("Date", "transactionDate"), ("Status", "status"), ("SourceReturn", "allocation.openItemId"), ("Invoice", "allocation.openItemId"), ("Amount", "allocation.amount"), ("Currency", "currencyId") }) C(key, "PAYMENT", field);
        var records = await Read(from offset in db.ReturnOffsets.AsNoTracking() join returned in db.TradeReturns.AsNoTracking() on offset.TradeReturnId equals returned.Id join item in db.OpenItems on offset.TargetOpenItemId equals item.Id join currency in db.Currencies on item.CurrencyId equals currency.Id
            where offset.OffsetDate >= r.From && offset.OffsetDate <= r.To select new { offset, returned.Number, item.SourceNumber, Currency = currency.CurrencyCode }, token);
        return records.Select(x => Row(("Number", x.offset.Number), ("Date", x.offset.OffsetDate), ("Status", x.offset.Status), ("SourceReturn", x.Number), ("Invoice", x.SourceNumber), ("Amount", x.offset.Amount), ("Currency", x.Currency))).ToList();
    }

    private async Task<List<Dictionary<string, object?>>> OrderRows(OperationalReportRequest r, CancellationToken token)
    {
        var sales = r.Dataset == "sales-outstanding"; var resource = sales ? "SALES_ORDER" : "PURCHASING";
        C("Number", resource, "number"); C("Date", resource, "orderDate"); C("Product", "PRODUCT", "name"); C("Quantity", resource, sales ? "line.quantity" : "orderedQuantity"); C("Warehouse", resource, sales ? "line.warehouseId" : "warehouseId");
        if (sales)
        {
            var rows = await Read(from line in db.SalesOrderLines join order in db.SalesOrders on line.SalesOrderId equals order.Id join product in db.Products on line.ProductId equals product.Id
                where !order.IsDeleted && (order.Status == "Confirmed" || order.Status == "Processing" || order.Status == "PartiallyFulfilled") && line.Quantity > line.DeliveredQuantity + line.CancelledQuantity select new { order.Number, order.OrderDate, product.Name, line.WarehouseId, Quantity = line.Quantity - line.DeliveredQuantity - line.CancelledQuantity }, token);
            return rows.Select(x => Row(("Number", x.Number), ("Date", DateOnly.FromDateTime(x.OrderDate)), ("Product", x.Name), ("Quantity", x.Quantity), ("Warehouse", x.WarehouseId))).ToList();
        }
        var purchases = await Read(from line in db.PurchaseOrderLines join order in db.PurchaseOrders on line.PurchaseOrderId equals order.Id join product in db.Products on line.ProductId equals product.Id
            where (order.Status == "Approved" || order.Status == "PartiallyReceived" || order.Status == "PartiallyInvoiced") && line.OrderedQuantity > line.ReceivedQuantity + line.CancelledQuantity select new { order.Number, order.OrderDate, product.Name, order.WarehouseId, Quantity = line.OrderedQuantity - line.ReceivedQuantity - line.CancelledQuantity }, token);
        return purchases.Select(x => Row(("Number", x.Number), ("Date", x.OrderDate), ("Product", x.Name), ("Quantity", x.Quantity), ("Warehouse", x.WarehouseId))).ToList();
    }

    private async Task<List<Dictionary<string, object?>>> ReorderRows(CancellationToken token)
    {
        C("Product", "PRODUCT", "name"); C("Warehouse", "INVENTORY", "warehouseId"); foreach (var key in new[] { "Available", "OpenPurchase", "OpenSale", "Projected", "Minimum", "Maximum", "Quantity", "Over" }) C(key, "INVENTORY", "quantity");
        var policies = await Read(from policy in db.ReorderPolicies.AsNoTracking() join product in db.Products on policy.ProductId equals product.Id join warehouse in db.Warehouses on policy.WarehouseId equals warehouse.Id where policy.IsActive select new { policy, Product = product.Name, Warehouse = warehouse.Code }, token);
        var balances = await db.StockBalances.AsNoTracking().ToListAsync(token);
        var purchases = await (from line in db.PurchaseOrderLines join head in db.PurchaseOrders on line.PurchaseOrderId equals head.Id where head.Status == "Approved" || head.Status == "PartiallyReceived" || head.Status == "PartiallyInvoiced" select new { line.ProductId, head.WarehouseId, Quantity = line.OrderedQuantity - line.ReceivedQuantity - line.CancelledQuantity }).ToListAsync(token);
        var sales = await (from line in db.SalesOrderLines join head in db.SalesOrders on line.SalesOrderId equals head.Id where !head.IsDeleted && (head.Status == "Confirmed" || head.Status == "Processing" || head.Status == "PartiallyFulfilled") select new { line.ProductId, line.WarehouseId, Quantity = line.Quantity - line.DeliveredQuantity - line.CancelledQuantity - line.ReservedQuantity }).ToListAsync(token);
        return policies.Select(x => { var available = balances.Where(b => b.ProductId == x.policy.ProductId && b.WarehouseId == x.policy.WarehouseId).Sum(b => b.AvailableQuantity); var incoming = purchases.Where(p => p.ProductId == x.policy.ProductId && p.WarehouseId == x.policy.WarehouseId).Sum(p => Math.Max(0, p.Quantity)); var outgoing = sales.Where(p => p.ProductId == x.policy.ProductId && p.WarehouseId == x.policy.WarehouseId).Sum(p => Math.Max(0, p.Quantity)); var projected = available + incoming - outgoing; var threshold = Math.Max(x.policy.MinimumQuantity, x.policy.ReorderPoint) + x.policy.SafetyStock; var multiple = x.policy.OrderMultiple > 0 ? x.policy.OrderMultiple : 1; var suggested = projected < threshold ? decimal.Ceiling(Math.Max(0, x.policy.MaximumQuantity + x.policy.SafetyStock - projected) / multiple) * multiple : 0;
            return Row(("Product", x.Product), ("Warehouse", x.Warehouse), ("Available", available), ("OpenPurchase", incoming), ("OpenSale", outgoing), ("Projected", projected), ("Minimum", threshold), ("Maximum", x.policy.MaximumQuantity + x.policy.SafetyStock), ("Quantity", suggested), ("Over", Math.Max(0, projected - x.policy.MaximumQuantity - x.policy.SafetyStock))); }).ToList();
    }
}

public static class ReportValueFilter
{
    public static bool Matches(object? actual, JsonElement criterion)
    {
        if (criterion.ValueKind == JsonValueKind.Array) return criterion.GetArrayLength() <= 64 && criterion.EnumerateArray().All(item => item.ValueKind == JsonValueKind.Object && Matches(actual, item));
        if (criterion.ValueKind != JsonValueKind.Object) return Compare(actual, criterion) == 0;
        foreach (var op in criterion.EnumerateObject())
        {
            if (op.Name == "contains") { if (!Convert.ToString(actual, CultureInfo.InvariantCulture)?.Contains(op.Value.GetString() ?? "", StringComparison.OrdinalIgnoreCase) ?? true) return false; continue; }
            var c = Compare(actual, op.Value);
            if (!(op.Name switch { "eq" => c == 0, "ne" => c != 0, "gte" => c >= 0, "lte" => c <= 0, "gt" => c > 0, "lt" => c < 0, _ => throw new InvalidOperationException("Unsupported filter operator: " + op.Name) })) return false;
        }
        return true;
    }
    private static int Compare(object? actual, JsonElement expected)
    {
        if (actual is null) return expected.ValueKind == JsonValueKind.Null ? 0 : -1;
        if (expected.ValueKind == JsonValueKind.Null) return 1;
        if (actual is DateOnly date) return date.CompareTo(DateOnly.Parse(expected.GetString()!, CultureInfo.InvariantCulture));
        if (actual is DateTime instant) return instant.CompareTo(DateTime.Parse(expected.GetString()!, CultureInfo.InvariantCulture));
        if (actual is decimal or int or long or double) return Convert.ToDecimal(actual, CultureInfo.InvariantCulture).CompareTo(expected.GetDecimal());
        var value = expected.ValueKind == JsonValueKind.String ? expected.GetString() : expected.ToString();
        return string.Compare(Convert.ToString(actual, CultureInfo.InvariantCulture), value, StringComparison.OrdinalIgnoreCase);
    }
}
