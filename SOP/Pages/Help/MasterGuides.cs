namespace SOP.Pages.Help;

internal static class MasterGuides
{
    public static IReadOnlyList<ProductGuide> All { get; } =
    [
        Guide("company", "Company", "Organisasi", "Identitas perusahaan dan pengaturan dasar transaksi.",
            "Isi nama legal dan nama tampilan, lalu pilih mata uang dasar, zona waktu, dan bahasa.",
            "Periksa bulan awal tahun fiskal dan lengkapi data pajak serta kontak sesuai dokumen perusahaan.",
            [new("Legal Name / Display Name", "Nama resmi dan nama yang tampil di ERP.", "Keduanya wajib, masing-masing maksimal 200 karakter.", "PT Contoh Niaga / Contoh Niaga"),
             new("Base Currency", "Mata uang dasar perusahaan.", "Wajib dipilih.", "IDR"),
             new("Timezone / Default Language", "Zona waktu dan bahasa bawaan perusahaan.", "Keduanya wajib, maksimal 100 dan 20 karakter.", "Asia/Jakarta / id-ID"),
             new("Fiscal Year Start Month", "Bulan awal tahun fiskal.", "Bilangan 1–12.", "1 untuk Januari"),
             new("Tax ID / Registration No. / PKP Number", "Identitas pajak dan registrasi badan usaha.", "Maksimal 30, 100, dan 100 karakter.", "Gunakan nomor pada dokumen resmi.")]),
        Guide("branch", "Branch", "Organisasi", "Cabang operasional di bawah satu perusahaan.",
            "Pastikan perusahaan induk yang tampil sudah sesuai, lalu isi nama dan alamat cabang.",
            "Tambahkan telepon atau email jika tersedia. Tandai Head Office jika cabang merupakan kantor pusat. Hanya satu kantor pusat aktif per perusahaan.",
            [new("Company", "Perusahaan pemilik cabang.", "Perusahaan mengikuti induk saat form dibuka.", "PT Contoh Niaga"),
             Name(200, "Cabang Bandung"), Address(),
             new("Phone / Email", "Kontak cabang.", "Opsional, maksimal 50 dan 254 karakter. Gunakan format email valid.", "bandung@example.com")]),
        Guide("warehouse", "Warehouse", "Organisasi", "Gudang tempat penerimaan, penyimpanan, dan pengeluaran barang.",
            "Pilih Branch, isi nama dan alamat gudang, lalu pilih Warehouse Type.",
            "Tinjau izin stok negatif dan centang Default Receipt atau Default Issue hanya jika gudang menjadi lokasi bawaan.",
            [new("Branch", "Cabang tempat gudang berada.", "Pilih cabang yang sesuai.", "Cabang Bandung"),
             Name(200, "Gudang Utama"), Address(),
             new("Warehouse Type", "Jenis operasional gudang.", "Wajib dipilih dari daftar.", "Gunakan jenis sesuai fungsi gudang."),
             new("Allow Negative Stock", "Mengatur apakah saldo gudang boleh di bawah nol.", "Centang sesuai kebijakan gudang.", "Tidak dicentang"),
             new("Default Receipt / Default Issue", "Menandai gudang bawaan untuk penerimaan atau pengeluaran.", "Centang sesuai fungsi gudang.", "Default Receipt")]),
        Guide("department", "Department", "Organisasi", "Unit kerja perusahaan untuk mengelompokkan aktivitas.",
            "Pilih Company dan Branch yang sesuai, lalu masukkan nama unit kerja.",
            "Periksa status dan isi catatan internal jika diperlukan.",
            [Name(200, "Purchasing"),
             new("Company / Branch", "Cakupan organisasi departemen.", "Pilih cabang yang sesuai dengan perusahaan.", "PT Contoh Niaga / Cabang Bandung"),
             new("Internal Note", "Catatan untuk pengguna internal.", "Opsional, maksimal 500 karakter.", "Menangani pembelian barang.")]),
        Guide("position", "Position", "Organisasi", "Jabatan dalam perusahaan dan departemen.",
            "Pilih perusahaan dan departemen jika jabatan terkait unit kerja tertentu.",
            "Isi nama jabatan. Masukkan level dan centang Managerial jika sesuai struktur organisasi.",
            [new("Company / Department", "Cakupan jabatan.", "Company wajib. Department dapat dipilih bila relevan.", "PT Contoh Niaga / Purchasing"),
             Name(150, "Purchasing Manager"),
             new("Level", "Tingkat jabatan dalam struktur organisasi.", "Opsional, bilangan bulat 0–999.", "3"),
             new("Managerial", "Menandai jabatan manajerial.", "Centang jika sesuai.", "Dicentang"),
             new("Description / Internal Note", "Uraian jabatan dan catatan internal.", "Opsional, masing-masing maksimal 1.000 karakter.", "Mengawasi pembelian.")],
            "~/Positions/Index"),
        Guide("business-partner-group", "Business Partner Group", "Business Partner", "Kelompok pelanggan atau pemasok dengan pengaturan transaksi bersama.",
            "Pilih Customer atau Supplier pada Group Kind, lalu isi nama grup.",
            "Pilih daftar harga sesuai jenis grup dan Payment Term bila diperlukan. Setelah menyimpan, buka detail grup untuk menambahkan partner yang sesuai.",
            [new("Group Kind", "Menentukan jenis anggota grup.", "Wajib, pilih Customer atau Supplier.", "Customer"),
             Name(150, "Pelanggan Grosir"),
             new("Sales / Purchase Price List", "Daftar harga yang terkait dengan grup.", "Pilih daftar jual untuk Customer atau daftar beli untuk Supplier.", "Harga Grosir"),
             new("Payment Term", "Termin pembayaran yang dikaitkan dengan grup.", "Pilih jika diperlukan.", "Net 30")]),
        Guide("holiday-calendar", "Holiday Calendar", "Organisasi", "Tanggal libur perusahaan atau cabang.",
            "Pilih perusahaan dan cabang bila libur hanya berlaku pada cabang tertentu.",
            "Isi tanggal, jenis, dan nama libur. Centang pengulangan tahunan hanya untuk tanggal yang berulang setiap tahun.",
            [new("Company / Branch", "Menentukan cakupan hari libur.", "Company wajib. Pilih Branch bila berlaku khusus cabang.", "PT Contoh Niaga"),
             new("Holiday Date / Holiday Type", "Tanggal dan jenis hari libur.", "Keduanya wajib diisi.", "17 Agustus / jenis dari daftar"),
             Name(150, "Hari Kemerdekaan"),
             new("Recurring Annual", "Menandai hari libur yang berulang setiap tahun.", "Centang sesuai kebutuhan.", "Dicentang untuk 17 Agustus")]),
        Guide("currency", "Currency", "Finance", "Mata uang yang digunakan dalam transaksi.",
            "Isi kode, nama, dan simbol mata uang. Pilih posisi simbol dan jumlah digit pecahan.",
            "Isi kode ISO jika relevan. Periksa pembulatan dan penggunaan mata uang untuk penjualan atau pembelian.",
            [new("Currency Code", "Kode mata uang untuk pencarian dan transaksi.", "Wajib, 1–10 karakter.", "IDR"),
             Name(100, "Rupiah Indonesia"),
             new("Symbol / Symbol Position", "Simbol dan posisinya terhadap nominal.", "Simbol wajib, maksimal 20 karakter. Pilih posisinya.", "Rp sebelum nominal"),
             new("Minor Unit Digits", "Jumlah digit pecahan mata uang.", "Bilangan bulat 0–9.", "2"),
             new("Rounding Increment", "Kelipatan pembulatan nominal.", "Jika diisi, 0,000000001–9.999.999.999.", "0,01"),
             new("ISO Code / ISO Numeric Code", "Kode alfabetis dan numerik standar mata uang.", "Gunakan 3 karakter untuk ISO Code dan 3 digit untuk ISO Numeric Code.", "IDR / 360")]),
        Guide("bank", "Bank", "Finance", "Referensi lembaga bank untuk pengaturan keuangan.",
            "Isi Bank Code, nama, negara, dan jenis bank. Lengkapi nama singkat dan SWIFT/BIC jika tersedia.",
            "Jika sistem menampilkan peringatan nama serupa, periksa daftar bank sebelum mengonfirmasi pembuatan.",
            [new("Bank Code", "Kode referensi lembaga bank.", "Wajib, maksimal 30 karakter.", "Kode sesuai referensi bank"),
             Name(200, "Bank Contoh"),
             new("Country Code / Bank Type", "Negara dan jenis lembaga bank.", "Keduanya wajib. Kode negara 2 huruf.", "ID / jenis dari daftar"),
             new("Short Name", "Nama singkat bank.", "Opsional, maksimal 100 karakter.", "Bank Contoh"),
             new("SWIFT/BIC", "Kode identifikasi bank untuk transfer.", "Opsional, 8 atau 11 karakter.", "Gunakan kode resmi bank.")])
    ];

    private static GuideField Name(int limit, string example) =>
        new("Name", "Nama yang tampil pada daftar dan pilihan transaksi.", $"Wajib, maksimal {limit} karakter.", example);

    private static GuideField Address() =>
        new("Address", "Alamat lokasi operasional.", "Wajib, maksimal 500 karakter.", "Jl. Contoh No. 10, Bandung");

    private static ProductGuide Guide(string id, string title, string group, string description,
        string fill, string review, IReadOnlyList<GuideField> fields, string? route = null) =>
        new($"master-{id}", $"Membuat dan Update {title}", description,
            route ?? $"~/MasterData/Index?type={id}", [new(id, $"Form pembuatan {title}.")],
            [$"Buka menu {title}, cari data yang sudah ada, lalu gunakan tombol Tambah untuk membuat data baru.",
             fill, review, "Simpan dan periksa data pada daftar.",
             "Untuk memperbarui data, buka kode atau nama pada daftar, gunakan Edit pada halaman detail jika tersedia, lalu simpan perubahan."],
            group, fields, "master");
}

