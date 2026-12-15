namespace SOP.Pages.Help;

internal static class PartnerGuides
{
    private const string PartnerList = "~/MasterData/Index?type=business-partner";

    public static IReadOnlyList<ProductGuide> All { get; } =
    [
        Create("business-partner", "Business Partner", "Customer & Supplier",
            "Gunakan satu data partner untuk perusahaan yang berperan sebagai pelanggan sekaligus pemasok.",
            "Jika perusahaan sudah terdaftar dengan satu peran, buka data tersebut dan ubah Partner Type sesuai kebutuhan."),
        Update("business-partner", "Business Partner", "Perbarui identitas, kontak, atau peran partner yang sudah terdaftar.",
            "Pilih Customer & Supplier jika partner yang sama menjalankan kedua peran."),
        Create("supplier", "Supplier", "Supplier",
            "Daftarkan pemasok untuk dipilih dalam transaksi pembelian.",
            "Untuk menghubungkan pemasok dengan barang yang dijualnya, buka produk dan gunakan tab Supplier."),
        Update("supplier", "Supplier", "Perbarui informasi pemasok yang dipakai di transaksi pembelian.",
            "Gunakan Supplier atau Customer & Supplier agar partner tetap dapat dipilih sebagai pemasok."),
        Create("customer", "Customer", "Customer",
            "Daftarkan pelanggan untuk dipilih dalam transaksi penjualan.",
            "Setelah tersimpan, periksa nama pelanggan dari daftar Business Partner sebelum membuat transaksi penjualan."),
        Update("customer", "Customer", "Perbarui informasi pelanggan yang dipakai di transaksi penjualan.",
            "Gunakan Customer atau Customer & Supplier agar partner tetap dapat dipilih sebagai pelanggan.")
    ];

    public static IReadOnlyList<GuideField> Fields { get; } =
    [
        new("Code", "Identitas partner untuk pencarian dan referensi transaksi.", "Dibuat otomatis oleh sistem.", "Kode yang tampil pada form."),
        new("Business Partner Name", "Nama perusahaan atau individu yang tampil di daftar partner.", "Wajib, maksimal 200 karakter.", "PT Contoh Niaga"),
        new("Partner Type", "Menentukan apakah partner dapat berperan sebagai pelanggan, pemasok, atau keduanya.", "Wajib. Pilih Customer, Supplier, atau Customer & Supplier.", "Supplier"),
        new("Tax ID", "Identitas pajak partner, misalnya NPWP.", "Opsional, maksimal 30 karakter.", "Nomor pajak yang terdaftar"),
        new("Phone", "Nomor telepon untuk menghubungi partner.", "Opsional, maksimal 50 karakter.", "+62 21 555 0100"),
        new("Email", "Alamat surel kontak partner.", "Opsional, gunakan format email yang valid, maksimal 254 karakter.", "kontak@example.com"),
        new("Address", "Alamat yang dicatat untuk partner.", "Opsional, maksimal 500 karakter.", "Jl. Contoh No. 10, Jakarta"),
        new("Status", "Menentukan apakah data partner masih aktif.", "Pilih Active atau Inactive sesuai kondisi partner.", "Active")
    ];

    private static ProductGuide Create(string id, string group, string role, string description, string followUp) =>
        new($"partner-create-{id}", $"Membuat Master {group}", description, "~/MasterData/CreateBusinessPartner",
            [new(id, $"Form tambah Business Partner dengan peran {role}.")],
            ["Buka menu Business Partner. Cari nama perusahaan atau individu untuk memeriksa apakah datanya sudah terdaftar.",
             $"Klik Tambah Business Partner. Isi nama, pilih {role} pada Partner Type, lalu lengkapi identitas pajak dan kontak jika tersedia.",
             "Periksa nama dan peran partner, lalu klik Tambah Business Partner untuk menyimpan.",
             followUp], group);

    private static ProductGuide Update(string id, string group, string description, string roleHint) =>
        new($"partner-update-{id}", $"Update Master {group}", description, PartnerList,
            [new(id, "Contoh field identitas dan peran pada form tambah. Buka Overview → Edit untuk memperbarui partner yang sudah ada.")],
            ["Buka Business Partner, cari nama atau kode partner, lalu buka detailnya.",
             "Pada Overview, klik Edit dan perbarui identitas, kontak, atau status sesuai kebutuhan.",
             roleHint,
             "Simpan perubahan, lalu periksa kembali informasi partner pada Overview."], group);
}
