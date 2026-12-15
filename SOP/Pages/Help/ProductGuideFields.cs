namespace SOP.Pages.Help;

internal static class ProductGuideFields
{
    private static readonly GuideField Code = new("Code", "Identitas record untuk pencarian dan referensi.", "Diisi otomatis dari urutan kode di Setting. Field pada form Create tidak dapat diedit.", "CAT0001");
    private static readonly GuideField Name = new("Name", "Nama yang tampil di daftar dan pilihan transaksi.", "Wajib, maksimal 200 karakter.", "Perangkat Komputer");
    private static readonly GuideField Status = new("Status", "Menentukan apakah master aktif.", "Pilih Active atau Inactive. Gunakan Active agar tersedia untuk pemilihan baru.", "Active");
    private static readonly GuideField Description = new("Description", "Catatan tentang cakupan atau penggunaan master.", "Opsional, maksimal 1.000 karakter.", "Kategori untuk laptop, desktop, dan periferal.");
    private const string Factor = "Angka 0,000000000001 sampai 999.999.999.999.";
    private const string PriceRange = "Angka 0 sampai 9.999.999.999.999.";

    public static IReadOnlyList<GuideField> For(string id) => id switch
    {
        "category" => [Code, Name, new("Parent Category", "Kategori induk yang menaungi kategori ini.", "Opsional. Pilih kategori aktif yang sudah dibuat, atau biarkan kosong untuk kategori utama.", "Induk Perangkat Komputer untuk subkategori Laptop"), Description, Status],
        "brand" => [Code, Name with { Example = "Lenovo" }, Description with { Example = "Merek untuk perangkat komputer dan aksesori." }, Status],
        "product-type" => [Code, Name with { Example = "Barang Stok" }, Status,
            new("Item Kind", "Jenis item yang ditetapkan sebagai referensi saat membuat produk.", "Pilih jenis dari daftar, misalnya Stock, NonStock atau Service.", "Stock"),
            new("Sellable / Purchasable / Inventory Item", "Menandai aktivitas jual, beli dan pengelolaan persediaan untuk jenis produk.", "Centang sesuai aktivitas yang diperlukan.", "Centang ketiganya untuk barang stok yang dibeli dan dijual.")],
        "uom-category" => [Code, Name with { Example = "Hitungan" }, Status],
        "uom" => [Code, Name with { Example = "Box" }, Status,
            new("UOM Category", "Kelompok satuan yang menggunakan acuan konversi yang sama.", "Wajib. Pilih kategori UOM aktif.", "Hitungan"),
            new("Symbol", "Singkatan satuan untuk formulir dan transaksi.", "Wajib, maksimal 20 karakter.", "BOX"),
            new("Decimal Precision", "Jumlah angka desimal untuk satuan.", "Bilangan bulat 0–9.", "0 untuk unit utuh"),
            new("Factor to Reference", "Jumlah satuan acuan dalam satu unit.", Factor, "12 jika 1 Box = 12 PCS"),
            new("Allow Fraction / Reference UOM", "Mengatur izin pecahan dan menandai satuan acuan.", "Centang sesuai jenis satuan. Gunakan faktor 1 untuk satuan acuan.", "PCS sebagai acuan dengan faktor 1")],
        "product" or "product-update" => [Code with { Example = "PR0017" }, Name with { Example = "Laptop 14 inci" }, Status,
            new("Item Kind", "Mengelompokkan barang stok, barang nonstok atau jasa.", "Wajib. Pilih Stock, NonStock, atau Service.", "Stock"),
            new("Category / Brand / Product Type", "Referensi kategori, merek, dan klasifikasi produk.", "Ketiganya wajib dipilih dari master yang tersedia.", "Laptop / Lenovo / Barang Stok"),
            new("Base UOM", "Satuan dasar untuk mengukur kuantitas produk.", "Wajib. Pilih satuan yang tersedia.", "PCS"),
            new("Tracking", "Cara mengenali stok per unit atau kelompok.", "Wajib. Pilih None, Lot, atau Serial.", "Serial untuk melacak tiap laptop"),
            new("Valuation Method / Picking Strategy", "Cara menilai stok dan menentukan urutan pengambilan.", "Pilih opsi yang tersedia pada form.", "FIFO"),
            new("Warna / Kelompok Barang", "Melengkapi profil distribusi produk.", "Opsional jika field tersedia. Pilih referensi yang ada.", "Hitam"),
            new("Harga Awal", "Nilai awal yang dicatat pada master produk.", "Angka 0 sampai 9.999.999.999.999.999.", "8500000"),
            new("Sellable / Purchasable / Inventory Item", "Mengaktifkan penjualan, pembelian, dan pelacakan persediaan.", "Centang sesuai penggunaan produk.", "Centang Purchasable untuk produk yang dibeli."),
            Description with { Example = "Laptop 14 inci, RAM 16 GB." }],
        "product-uom" => [new("Unit of Measure", "Satuan alternatif untuk produk.", "Wajib dipilih.", "Box"),
            new("Factor to Base", "Jumlah Base UOM dalam satu satuan alternatif.", Factor, "12 jika Base UOM = PCS dan 1 Box = 12 PCS"),
            new("Sales / Purchase / Inventory UOM", "Mengatur penggunaan satuan pada tiap aktivitas.", "Centang aktivitas yang menggunakan satuan ini.", "Purchase UOM")],
        "identifier" => [new("Product UOM", "Satuan produk yang dikenali oleh kode.", "Wajib. Tambahkan UOM ke produk terlebih dahulu bila belum tersedia.", "PCS"),
            new("Type", "Klasifikasi identifier.", "Pilih Barcode, QR, SupplierBarcode, atau Internal.", "Barcode"),
            new("Identifier Value", "Nilai yang dipindai atau dicari.", "Wajib, maksimal 100 karakter.", "8991234567890"),
            new("Primary identifier", "Menandai identifier utama.", "Centang bila kode ini menjadi acuan utama.", "Dicentang untuk barcode utama")],
        "supplier" => [new("Supplier / Purchase UOM", "Menentukan pemasok dan satuan pembelian.", "Keduanya wajib dipilih.", "Supplier A / Box"),
            new("Supplier Product Code", "Kode produk pada katalog pemasok.", "Opsional, maksimal 100 karakter.", "SUP-BOX-01"),
            new("Lead Time", "Perkiraan waktu tunggu dari pemasok.", "Bilangan bulat 0–3.650 hari.", "7"),
            new("Minimum Order Quantity", "Kuantitas minimum pemesanan.", "Angka 0 sampai 999.999.999.999.", "12"),
            new("Priority / Preferred supplier", "Urutan dan penanda pemasok pilihan.", "Priority berupa bilangan bulat 1–9.999. Centang Preferred jika berlaku.", "1 dan Preferred dicentang")],
        "warehouse" => [new("Warehouse", "Gudang tempat produk disimpan.", "Wajib dipilih.", "Gudang Utama"),
            new("Shelf", "Kode rak atau lokasi fisik.", "Wajib, maksimal 100 karakter.", "A-01-02"),
            new("Default Goods Receipt / Issue / Active", "Menandai lokasi default penerimaan, pengeluaran, dan status relasi.", "Centang sesuai fungsi lokasi.", "Active dan Default Goods Receipt")],
        "reorder" => [new("Product / Warehouse", "Kombinasi produk dan gudang yang dipantau.", "Pilih produk dan warehouse yang berlaku.", "Laptop / Gudang Utama"),
            new("Method", "Metode menentukan kebutuhan pengisian ulang.", "Pilih MinMax, ReorderPoint, DaysOfSupply, atau Manual.", "MinMax"),
            new("Minimum / Maximum / Reorder Point", "Ambang stok untuk menilai kapan stok perlu diisi kembali.", "Isi angka nonnegatif sesuai metode.", "Minimum 5, maksimum 20, reorder point 5")],
        "sales-price" or "purchase-price" => [
            new(id == "sales-price" ? "Product" : "Supplier Product", "Menentukan produk atau relasi pemasok yang menerima harga ini.", "Pilih produk atau relasi dari daftar pada versi Draft.", "Laptop 14 inci"),
            new("UOM", "Satuan yang menjadi dasar harga.", "Gunakan satuan produk yang sesuai dengan daftar harga.", "PCS"),
            new("Minimum Quantity", "Kuantitas mulai berlakunya tier harga.", PriceRange, "10"),
            new("Unit Price", "Harga per satuan dalam mata uang versi daftar harga.", PriceRange, "8500000"),
            new("Note", "Catatan tambahan untuk baris harga.", "Opsional, maksimal 1.000 karakter.", "Harga untuk pembelian minimal 10 unit.")],
        _ => []
    };
}

