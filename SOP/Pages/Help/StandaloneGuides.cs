namespace SOP.Pages.Help;

internal static class StandaloneGuides
{
    private static readonly GuideField[] Common = [
        new("Customer / Supplier", "Pihak pemilik transaksi.", "Wajib aktif dan sesuai peran transaksi. Pilihan mengikuti hak akses.", "PT Contoh"),
        new("Cabang / Gudang", "Cabang penanggung jawab dan lokasi pergerakan barang.", "Pilih cabang lalu klik Muat pilihan. Gudang aktif pada cabang yang sama wajib untuk dokumen stok; atur lokasi receipt/issue default produk terlebih dahulu.", "Jakarta / Gudang Utama"),
        new("Mata uang dasar", "Mata uang pencatatan transaksi langsung.", "Jalur langsung ini hanya menerima mata uang dasar perusahaan, agar nilai stok, utang dan kredit konsisten.", "IDR"),
        new("Kuantitas / Satuan", "Jumlah barang dalam satuan default produk yang tertulis pada pilihan produk.", "Positif, maksimal 6 desimal dan 999.999.999 unit. Produk serial harus bilangan bulat. Isi 1–100 baris; gabungkan produk yang sama.", "2 PCS"),
        new("Serial / Lot", "Identitas barang fisik yang diterima, dikeluarkan, atau diretur.", "Serial satu per baris, 3–50 karakter termasuk huruf, angka, dan simbol, tidak duplikat. Jumlah serial sesuai jumlah diterima baik/dikeluarkan. Nomor lot wajib hanya untuk tracking Lot, maksimal 100 karakter.", "SN-A!001"),
        new("Harga / Biaya / Pajak", "Harga menentukan nilai tagihan atau kredit; biaya menentukan nilai stok masuk; pajak adalah total pajak baris.", "Tidak negatif, maksimal 4 desimal dan 999.999.999. Nilai akhir dibulatkan sesuai mata uang. Biaya stok berbeda dari harga jual/retur.", "Harga 150.000, biaya 100.000"),
        new("Referensi / Catatan", "Nomor dokumen eksternal dan informasi pendukung.", "Referensi maksimal 80 karakter. Catatan maksimal 500 karakter, wajib sebagai alasan retur.", "Dokumen historis sebelum penggunaan ERP")
    ];
    private static ProductGuide Guide(string kind, string title, string description, string group, string[] steps, GuideField[]? fields = null) =>
        new("standalone-" + kind, title, description, "~/Standalone/Create?kind=" + kind,
            [new(kind, "Form input langsung " + title + ".", "standalone")], steps, group, fields ?? Common, "standalone");
    public static IReadOnlyList<ProductGuide> All { get; } = [
        Guide("issue", "Membuat Goods Issue Tanpa Sales Order", "Keluarkan barang ke customer langsung dengan histori stok dan serial.", "Goods Issue", [
            "Buka CRM & Sales → Goods Issue lalu klik Buat Goods Issue Langsung. Untuk pengeluaran yang sudah terkait Sales Order atau Delivery Order, gunakan alur dari dokumen sumber agar kuantitas pemenuhan ikut diperbarui.",
            "Pilih Customer aktif dan Cabang, klik Muat pilihan, lalu pilih Gudang serta mata uang dasar. Isi tanggal dan referensi jika diperlukan.",
            "Pilih produk inventory yang dapat dijual dan kuantitas. Tambahkan item lain menggunakan Tambah item. Stok tersedia harus cukup setelah dikurangi reservasi dan stok diblokir.",
            "Untuk serial, isi satu nomor unit tersedia per baris. Unit harus berada di gudang yang dipilih dan kondisinya mengizinkan penjualan. Untuk lot, isi nomor lot dengan saldo yang cukup.",
            "Periksa barang fisik lalu klik Simpan dan Posting. Stok berkurang dan serial berstatus Sold. Buka nomor Goods Issue dari daftar untuk melihat line item serta serial. Dokumen langsung tidak memperbarui kuantitas Sales Order atau Delivery Order yang tidak ditautkan."
        ]),
        Guide("customer-return", "Membuat Customer Return Tanpa Invoice", "Catat barang kembali dari customer tanpa mewajibkan invoice sumber.", "Customer Return", [
            "Buka Customer Returns lalu klik Buat Langsung. Jalur Tambah Retur tetap digunakan jika invoice sumber tersedia.",
            "Pilih Customer dan Cabang, klik Muat pilihan lalu pilih Gudang dan mata uang dasar. Isi tanggal, referensi eksternal dan alasan retur yang jelas.",
            "Pilih produk, kuantitas, harga kredit per unit dan pajak total baris. Isi Biaya stok per unit berdasarkan biaya barang yang dikembalikan, bukan harga jual. Gunakan bukti historis untuk menentukan biaya.",
            "Untuk unit serial yang pernah terdaftar, nomor harus berstatus Sold dengan histori penjualan kepada customer tersebut. Serial historis yang belum terdaftar dapat dimasukkan dengan biaya yang dapat dipertanggungjawabkan. Nomor serial 3–50 karakter, satu per unit. Untuk lot, isi nomor lot.",
            "Klik Simpan dan Posting setelah pemeriksaan. Stok masuk dan nota kredit customer terbentuk. Halaman detail menyediakan pemotongan tagihan customer yang sama sesuai saldo serta hak akses. Retur langsung tidak mengubah invoice sumber yang tidak dipilih."
        ]),
        Guide("receipt", "Membuat Purchase Receipt Tanpa PO", "Terima barang dari supplier langsung, termasuk lot atau serial.", "Purchase Receipt", [
            "Buka Purchasing → Purchase Receipt / Goods & Service Receipt lalu klik Buat Langsung. Gunakan tombol penerimaan dari PO jika ingin memperbarui saldo PO.",
            "Pilih Supplier dan Cabang terlebih dahulu, klik Muat pilihan, lalu pilih Gudang aktif dan mata uang dasar. Isi tanggal penerimaan dan referensi eksternal.",
            "Pilih produk inventory yang dapat dibeli. Isi Jumlah diterima total, Jumlah ditolak, dan Biaya stok per unit. Jumlah diterima baik dihitung sebagai total dikurangi ditolak dan harus positif. Hanya jumlah diterima baik yang masuk stok.",
            "Untuk produk serial, masukkan satu serial unik per unit diterima baik, 3–50 karakter. Untuk tracking Lot, isi nomor lot. Pastikan lokasi penerimaan default produk sudah dikonfigurasi di gudang.",
            "Gunakan Tambah item untuk baris berikutnya. Periksa barang fisik dan biaya lalu klik Simpan dan Posting. Penerimaan, stok dan histori unit terbentuk tanpa membuat PO atau invoice otomatis. Buka detail penerimaan untuk melihat line item dan serial."
        ]),
        Guide("invoice", "Membuat Supplier Invoice Tanpa PO", "Input tagihan supplier satu per satu tanpa mewajibkan PO atau penerimaan.", "Supplier Invoice", [
            "Buka Purchasing → Supplier Invoice lalu klik Buat Langsung.",
            "Pilih Supplier dan Cabang, klik Muat pilihan, kemudian pilih mata uang dasar perusahaan. Isi tanggal invoice dan jatuh tempo; jatuh tempo tidak boleh sebelum tanggal invoice.",
            "Isi Nomor invoice supplier sesuai tagihan asli. Wajib diisi, maksimal 80 karakter, dan tidak boleh sama dengan invoice lain dari supplier yang sama.",
            "Pilih produk aktif yang dapat dibeli, kuantitas positif, harga per unit dan total pajak baris. Tambahkan item sesuai tagihan; total invoice harus positif. Form ini tidak menerima stok atau membuat serial otomatis.",
            "Klik Simpan untuk Persetujuan. Invoice tersimpan sebagai Matched untuk jalur langsung, tanpa three-way match PO. Buka detail lalu lakukan Approve melalui pengguna berwenang; persetujuan membentuk utang supplier dan posting sesuai konfigurasi akun.",
            "Jika ada beberapa tagihan dari supplier yang sama, ulangi Buat Langsung untuk setiap nomor tagihan. Setiap invoice memiliki tanggal, jatuh tempo, saldo dan pembayaran sendiri."
        ]),
        Guide("supplier-return", "Membuat Supplier Return Tanpa Invoice", "Kembalikan stok ke supplier langsung serta bentuk kredit supplier.", "Supplier Return", [
            "Buka Supplier Returns / Retur Pembelian lalu klik Buat Langsung. Jika invoice sumber tersedia, gunakan jalur Tambah Retur bersumber.",
            "Pilih Supplier dan Cabang, klik Muat pilihan, lalu pilih Gudang serta mata uang dasar. Isi tanggal, referensi dan alasan retur.",
            "Pilih produk yang dapat dibeli, kuantitas, harga kredit per unit dan pajak total baris. Stok tersedia di gudang harus mencukupi. Nilai barang keluar mengikuti valuasi stok yang berlaku, sedangkan harga retur menentukan nilai kredit.",
            "Untuk serial, isi nomor unit yang tersedia, berasal dari supplier tersebut dan berada pada gudang yang dipilih. Untuk lot, pilih nomor lot dengan saldo cukup. Barang diblokir perlu ditangani melalui alur kondisi barang sebelum jalur langsung ini.",
            "Klik Simpan dan Posting. Stok berkurang, unit serial berstatus ReturnedToSupplier dan nota debit supplier terbentuk. Gunakan detail retur untuk memotong tagihan pihak yang sama sesuai saldo dan hak akses."
        ]),
        Guide("refund", "Membuat Supplier Refund dari Beberapa Invoice", "Klaim selisih harga tanpa penerimaan dan gunakan untuk memotong utang supplier.", "Supplier Refund", [
            "Buka Supplier Refund lalu klik Buat Refund dari Invoice. Refund mengoreksi harga barang, bukan mengeluarkan stok; untuk pengembalian fisik gunakan Supplier Return.",
            "Pilih Supplier dan Cabang, klik Muat pilihan lalu pilih mata uang dasar. Invoice sumber harus sudah Approved atau Posted, berasal dari supplier, cabang dan mata uang yang sama.",
            "Pilih Baris invoice. Pilihan menampilkan nomor ERP, nomor tagihan supplier, produk, kuantitas dan harga asal. Tambah item untuk memilih baris dari invoice lain milik supplier yang sama.",
            "Isi kuantitas yang dikoreksi dan Harga baru. Harga baru harus lebih rendah. Nilai klaim = kuantitas × (harga invoice − harga baru), sebelum pajak. Kuantitas kumulatif yang diklaim tidak boleh melampaui kuantitas invoice. Baris yang sudah diklaim melalui penerimaan tidak boleh diklaim ulang.",
            "Isi tanggal yang tidak mendahului invoice sumber, referensi dan catatan, lalu klik Simpan Klaim Refund. Detail menampilkan seluruh baris invoice, selisih harga, total dan sisa klaim.",
            "Pada Potong Invoice Supplier, pilih invoice tujuan yang masih terbuka, isi tanggal dan jumlah lalu klik Terapkan Potongan. Pengguna perlu akses posting Payment. Jumlah tidak boleh melebihi sisa klaim atau saldo invoice yang belum dialokasikan. Ulangi untuk invoice berikutnya jika klaim masih bersisa."
        ], [
            new("Baris invoice", "Baris tagihan yang harganya dikoreksi.", "Boleh berasal dari beberapa invoice supplier yang sama. Invoice Approved/Posted, cabang dan mata uang sama, tanggal invoice tidak setelah tanggal klaim. Setiap baris sumber hanya sekali per dokumen.", "SI00001 / INV-001, Laptop"),
            new("Kuantitas", "Jumlah unit yang mendapat koreksi harga.", "Positif, maksimal 6 desimal. Total semua klaim untuk baris yang sama tidak boleh melebihi kuantitas invoice.", "2"),
            new("Harga baru", "Harga per unit yang disepakati setelah koreksi.", "Tidak negatif dan harus di bawah harga asal. Maksimal 4 desimal. Klaim ini menghitung selisih sebelum pajak.", "Harga asal 100.000 → harga baru 90.000; 2 unit menghasilkan klaim 20.000"),
            new("Invoice tujuan / Jumlah", "Tagihan terbuka yang dipotong memakai saldo klaim.", "Supplier, perusahaan, cabang dan mata uang harus sama. Tidak melebihi sisa klaim atau saldo tagihan setelah alokasi pembayaran.", "Potong SI00002 sebesar 20.000")
        ])
    ];
}
