using System.Security.Claims;

namespace SOPAPPLICATION.MasterData;

public sealed record DistributionField(string Name, string Label, string Type = "text", string? ReferenceKind = null, bool Sensitive = false)
{
    public string Key => char.ToLowerInvariant(Name[0]) + Name[1..];
}

public static class DistributionFields
{
    public static readonly DistributionField[] Partner =
    [
        new("LegacyCode", "Kode Lama"), new("BranchId", "Cabang", "reference", "Branch"),
        new("ProvinceId", "Provinsi", "reference", "Province"), new("CityId", "Kota", "reference", "City"),
        new("AreaId", "Area", "reference", "Area"), new("PostalCode", "Kode Pos"),
        new("SalespersonId", "Salesman", "reference", "Salesperson"), new("CustomerTypeId", "Tipe Customer", "reference", "CustomerType"),
        new("CustomerClassId", "Golongan", "reference", "CustomerClass"), new("Phone2", "Telepon Kedua"),
        new("Mobile", "HP / WhatsApp"), new("Fax", "Faks"), new("OwnerName", "Nama Pemilik"), new("Website", "Website", "url"),
        new("TaxName", "Nama Faktur Pajak"), new("TaxAddress", "Alamat Faktur Pajak", "textarea"),
        new("NationalId", "NIK", Sensitive: true), new("InternalNote", "Catatan Internal", "textarea"),
        new("IsBlacklisted", "Blacklist", "checkbox"), new("BlacklistReason", "Alasan Blacklist", "textarea"),
        new("CreditLimit", "Plafon Kredit", "number"), new("CreditLimitCurrencyId", "Mata Uang Plafon", "reference", "Currency"),
        new("EnforceCreditLimit", "Terapkan Batas Kredit", "checkbox"), new("BlockOverdue", "Blokir Tagihan Lewat Jatuh Tempo", "checkbox"),
        new("DefaultPaymentTermId", "TOP Default", "reference", "PaymentTerm"), new("DefaultDiscountPercent", "Diskon Default (%)", "number"),
        new("MemberNumber", "Nomor Member"), new("BirthDate", "Tanggal Lahir", "date")
    ];
    public static readonly DistributionField[] Product =
    [
        new("LegacyCode", "Kode Lama"), new("ColorId", "Warna", "reference", "Color"),
        new("ConditionId", "Kondisi", "reference", "Condition"), new("ModelId", "Model", "reference", "Model"),
        new("DistributionGroupId", "Kelompok Barang", "reference", "ProductGroup"), new("Variant", "Varian / Kapasitas"),
        new("MinimumSellingPrice", "Harga Jual Minimum (Mata Uang Dasar)", "number")
    ];
    public static readonly DistributionField[] SalesInvoice =
    [
        new("SalespersonId", "Salesperson", "reference", "Salesperson"), new("ReferenceNumber", "Reference"), new("ReferenceDate", "Reference Date", "date"),
        new("DeliveryNoteNumber", "Delivery Note Number"), new("TaxInvoiceNumber", "Tax Invoice Number")
    ];
    public static IReadOnlyList<DistributionField> For(string type) => type switch { "product" => Product, "sales-invoice" => SalesInvoice, _ => Partner };
}

public interface IDistributionMasterService
{
    Task<OperationalMasterResult> UpdateProfileAsync(string type, Guid id, long version, IReadOnlyDictionary<string, string?> values, ClaimsPrincipal user, CancellationToken token = default);
    Task<OperationalMasterResult> SaveReferenceAsync(Guid? id, long version, string kind, string code, string name, Guid? parentId, Guid? branchId, Guid? userId, Guid? brandId, bool canSell, bool canTransfer, bool active, string? note, ClaimsPrincipal user, CancellationToken token = default);
}
