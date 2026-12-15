using System.Security.Claims;
using SOPAPPLICATION.Printing;
using SOPAPPLICATION.Security;
using SOPDB.Security;

namespace SOPDB.Printing;

public sealed partial class DocumentPrintService
{
    private async Task ApplyFieldPrivacyAsync(ClaimsPrincipal user, string resource, PrintDocument d, CancellationToken ct)
    {
        var policy = await fieldAccess!.GetPolicyAsync(user, resource, contextEntityId: d.Id.ToString(), cancellationToken: ct);
        string? Protect(string? value, params string[] keys) => ProtectValue(policy, value, keys);
        var kind = d.Kind;
        var purchasing = resource == PermissionResources.Purchasing;
        var inventory = resource == PermissionResources.Inventory;
        var dateKey = kind switch
        {
            "quotation" => "quotationDate", "sales-order" => "orderDate", "delivery-order" => "orderDate",
            "goods-issue" => "orderDate", "sales-invoice" or "supplier-invoice" => "invoiceDate",
            "purchase-request" => "requestDate", "purchase-order" => "orderDate", "goods-receipt" => "receiptDate",
            "payment" => "transactionDate", "general-journal" => "documentDate", "work-order" => "createdAt",
            _ => "postingDate"
        };
        d.Number = Protect(d.Number, "number") ?? "";
        d.Status = Protect(d.Status, "status") ?? "";
        d.Date = Protect(d.Date, dateKey) ?? "";
        d.Currency = Protect(d.Currency, "currencyId");
        d.Terms = Protect(d.Terms, "termsAndConditions");
        d.Notes = kind == "work-order" ? Protect(d.Notes, "description", "completionNote") :
            Protect(d.Notes, kind is "sales-order" ? "notes" : kind == "general-journal" ? "description" : "note");
        var partnerKey = purchasing ? "supplierId" : kind == "payment" ? "businessPartnerId" : kind == "work-order" ? "serviceCaseId" : "customerId";
        d.Partner = Protect("reference", partnerKey) is null ? null : await PartyAsync(d.Partner, PermissionResources.BusinessPartner, ["code", "name"]);
        d.Company = await PartyAsync(d.Company, PermissionResources.Company, ["legalName", "displayName"]);

        var fields = d.Fields.Select(field =>
        {
            var keys = field.Label switch
            {
                "Cabang" => new[] { "branchId" }, "Alamat cabang" => ["branchId"], "Pembayaran" => ["paymentTermId"],
                "Berlaku sampai" => ["validUntil"], "Revisi" => [kind == "quotation" ? "revisionNumber" : "revisionNo"],
                "Quotation" => ["quotationId"], "Sales Order" => [kind == "sales-invoice" ? "line.salesOrderId" : "number"],
                "Jatuh tempo" => ["dueDate"], "Diperlukan tanggal" => ["requiredDate"], "Pemohon" => ["requesterUserId"],
                "Departemen" => ["departmentId"], "Warehouse tujuan" or "Warehouse" or "Warehouse asal" => ["warehouseId"],
                "Purchase Order" => ["number"], "Nomor invoice supplier" => ["supplierInvoiceNumber"],
                "Tanggal efektif" => ["valueDate"], "Referensi" => kind == "general-journal" ? ["sourceNumber", "referenceNumber"] : ["referenceNumber"],
                "Tanggal reversal" => ["reversalDate"], "Alasan reversal" => ["reversalReason"],
                "Metode" => [inventory ? "status" : "paymentMethodId"], "Tanggal posting" => ["postingDate"],
                "Jenis" or "Alasan" or "Jenis penghitungan" => ["note"],
                "Pekerjaan" => ["subject"], "Lokasi layanan" => ["serviceAddress"], "Jenis pekerjaan" => ["workType"],
                "Prioritas" => ["priority"], "Mulai dijadwalkan" => ["scheduledStart"], "Selesai dijadwalkan" => ["scheduledEnd"],
                "Koordinator" => ["ownerUserId"], _ => Array.Empty<string>()
            };
            return new PrintField(field.Label, Protect(field.Value, keys) ?? "");
        }).Where(x => x.Value != "").ToList();
        d.Fields.Clear(); d.Fields.AddRange(fields);
        var branchPolicy = await fieldAccess.GetPolicyAsync(user, PermissionResources.Branch, cancellationToken: ct);
        for (var i = d.Fields.Count - 1; i >= 0; i--)
            if (d.Fields[i].Label == "Alamat cabang")
            {
                var address = ProtectValue(branchPolicy, d.Fields[i].Value, ["address"]);
                if (address is null) d.Fields.RemoveAt(i); else d.Fields[i] = d.Fields[i] with { Value = address };
            }

        var linePolicy = kind == "work-order"
            ? await fieldAccess.GetPolicyAsync(user, PermissionResources.WorkOrderLineItem, cancellationToken: ct) : policy;
        var accountPolicy = kind == "general-journal" && await permissionChecker.HasPermissionAsync(user, PermissionResources.FinanceAccount, PermissionActions.View)
            ? await fieldAccess.GetPolicyAsync(user, PermissionResources.FinanceAccount, cancellationToken: ct) : null;
        var indexes = new List<int>();
        var columns = new List<PrintColumn>();
        for (var i = 0; i < d.Columns.Count; i++)
        {
            var column = d.Columns[i];
            var keys = ColumnKeys(kind, column.Label, purchasing, inventory);
            if (kind == "general-journal" && column.Label == "Akun" && (accountPolicy is null || ProtectValue(accountPolicy, "value", ["accountNumber", "name"]) is null)) continue;
            if (column.Label != "No" && ProtectValue(linePolicy, "value", keys) is null) continue;
            indexes.Add(i); columns.Add(column);
        }
        var rows = d.Rows.Select(row => (IReadOnlyList<string>)indexes.Select(i =>
        {
            var value = d.Columns[i].Label == "No" ? row[i] : ProtectValue(linePolicy, row[i], ColumnKeys(kind, d.Columns[i].Label, purchasing, inventory)) ?? "";
            return kind == "general-journal" && d.Columns[i].Label == "Akun" ? ProtectValue(accountPolicy!, value, ["accountNumber", "name"]) ?? "" : value;
        }).ToArray()).ToList();
        d.Columns.Clear(); d.Columns.AddRange(columns); d.Rows.Clear(); d.Rows.AddRange(rows);
        var totals = d.Totals.Select(total => new PrintField(total.Label, Protect(total.Value, TotalKeys(kind, total.Label)) ?? ""))
            .Where(x => x.Value != "").ToList();
        d.Totals.Clear(); d.Totals.AddRange(totals);

        async Task<PrintParty?> PartyAsync(PrintParty? party, string partyResource, string[] nameKeys)
        {
            if (party is null || !await permissionChecker.HasPermissionAsync(user, partyResource, PermissionActions.View)) return null;
            var partyPolicy = await fieldAccess.GetPolicyAsync(user, partyResource, cancellationToken: ct);
            var name = ProtectValue(partyPolicy, party.Name, nameKeys);
            if (name is null) return null;
            return new(name, ProtectValue(partyPolicy, party.Address, ["address"]),
                ProtectValue(partyPolicy, party.Phone, ["phone"]), ProtectValue(partyPolicy, party.Email, ["email"]), ProtectValue(partyPolicy, party.TaxId, ["taxId"]));
        }
    }

    // A print is a detail view. Unknown fields fail closed; composite values require every contributing field.
    private static string? ProtectValue(FieldAccessPolicy policy, string? value, string[] keys)
    {
        if (value is null || keys.Length == 0 || keys.Any(key => !policy.IsFormVisible(key))) return null;
        return keys.Any(key => policy.Rules[key].IsSensitive && !policy.Rules[key].CanViewUnmasked) ? "••••" : value;
    }

    private static string[] ColumnKeys(string kind, string label, bool purchasing, bool inventory)
    {
        if (kind == "payment") return label switch
        { "Dokumen" => ["allocation.openItemId"], "Alokasi" => ["allocation.amount"], "Diskon" => ["allocation.discountAmount"], "Write-off" => ["allocation.writeOffAmount"], _ => [] };
        if (kind == "general-journal") return label switch
        { "Akun" => ["line.financeAccountId"], "Deskripsi" => ["line.description"], _ when label.StartsWith("Debit") => ["line.debitAmount", "line.exchangeRateSnapshot"], _ when label.StartsWith("Kredit") => ["line.creditAmount", "line.exchangeRateSnapshot"], _ => [] };
        if (kind == "work-order") return label switch
        { "Produk / Deskripsi" => ["productId", "description"], "Jenis" => ["itemType"], "Rencana qty" => ["plannedQuantity"], "Aktual qty" => ["actualQuantity"], "UOM" => ["uom"], "Hasil" => ["outcomeNote"], _ => [] };
        if (inventory) return label switch
        { "Produk / Deskripsi" => ["productId"], "Lot / Serial" => ["lotSerial"], "UOM" => ["uom"], "Diminta" or "Dikirim" or "Diterima" or "Qty sistem" or "Qty disesuaikan" or "Selisih" or "Qty dihitung" => ["quantity"], _ => [] };
        if (purchasing) return label switch
        {
            "Produk / Deskripsi" => ["productId", "note"], "Qty" => [kind == "purchase-request" ? "requestedQuantity" : kind == "purchase-order" ? "orderedQuantity" : "invoicedQuantity"],
            "UOM" => ["uom"], "Kebutuhan" => ["needType"], "Diperlukan" => ["requiredDate"], "Est. harga" => ["estimatedUnitPrice"],
            "Est. jumlah" => ["estimatedUnitPrice", "requestedQuantity"], "Harga" => ["unitPrice"], "Diskon" => ["discountAmount"],
            "Pajak" => ["taxAmount"], "Jumlah" => ["unitPrice", "taxAmount", "totalAmount"], "Diterima" => ["receivedQuantity"],
            "Diterima baik" => ["acceptedQuantity"], "Ditolak" => ["rejectedQuantity"], "Shelf" => ["warehouseId"], _ => []
        };
        var price = kind == "sales-invoice" ? "line.unitPrice" : "line.baseUnitPrice";
        return label switch
        {
            "Produk / Deskripsi" => ["line.productId"], "Qty" => ["line.quantity"], "UOM" => ["line.unitOfMeasureId"],
            "Harga" => [price, "line.discountPercent"], "Diskon" => [price, "line.discountPercent", "line.quantity"],
            "Pajak" => [price, "line.taxPercent", "line.quantity"], "Jumlah" => [price, "line.quantity", "line.discountPercent", "line.taxPercent"],
            "Sales Order" => ["number"], "Warehouse" or "Shelf" => ["line.warehouseId"], _ => []
        };
    }

    private static string[] TotalKeys(string kind, string label) => kind switch
    {
        "payment" => label.StartsWith("Jumlah") ? ["amount"] : label == "Dialokasikan" ? ["appliedAmount"] : ["amount", "appliedAmount"],
        "general-journal" => label.StartsWith("Total debit") ? ["totalDebit", "line.exchangeRateSnapshot"] : ["totalCredit", "line.exchangeRateSnapshot"],
        "purchase-request" => ["estimatedUnitPrice", "requestedQuantity"],
        "quotation" or "sales-order" => label.StartsWith("Subtotal") ? ["subtotal"] : label.StartsWith("Diskon") ? ["headerDiscountAmount"] : label == "Pajak" ? ["taxAmount"] : ["grandTotal"],
        _ => label.StartsWith("Subtotal") ? ["subtotalAmount"] : label.StartsWith("Diskon") ? ["discountAmount"] : label == "Pajak" ? ["taxAmount"] : label == "Biaya kirim" ? ["freightAmount"] : ["totalAmount"]
    };
}
