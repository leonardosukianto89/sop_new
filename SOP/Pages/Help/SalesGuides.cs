namespace SOP.Pages.Help;

internal static class SalesGuides
{
    public static IReadOnlyList<ProductGuide> All { get; } =
    [
        Guide("opportunity", "Opportunity", "Membuat dan Menindaklanjuti Opportunity",
            "Kelola peluang dari Lead atau buat langsung untuk Business Partner.",
            "~/Opportunities/Index",
            ["Buka Opportunity dari Lead yang sudah dikonversi, atau klik Tambah Opportunity dari daftar untuk membuat peluang langsung.",
             "Pilih Business Partner, owner, dan mata uang. Isi judul, stage, probabilitas, nilai estimasi, tanggal target, sumber, dan skor jika tersedia.",
             "Gunakan Overview untuk mengubah data, stage, atau owner melalui tindakan yang tersedia. Gunakan Activity untuk mencatat dan memperbarui tindak lanjut.",
             "Buka tab Quotation untuk membuat atau melihat penawaran. Gunakan tindakan penutupan di Overview sesuai hasil peluang."],
            [new("Business Partner / Owner / Currency", "Customer yang terkait, penanggung jawab, dan mata uang peluang.", "Pilih dari daftar pada form.", "PT Contoh / Sales / IDR"),
             new("Stage / Probability / Lead Score", "Tahap penjualan, peluang menang, dan penilaian prospek.", "Probabilitas dan skor berupa bilangan bulat 0–100.", "Qualified / 60 / 75"),
             new("Estimated Value / Expected Close Date", "Nilai dan tanggal target penjualan.", "Nilai minimal 0. Isi tanggal sesuai rencana tindak lanjut.", "25000000 / 15 Desember 2026")]),
        Guide("quotation", "Quotation", "Membuat, Menyetujui, dan Menerima Quotation",
            "Buat penawaran langsung atau dari Opportunity dan siapkan baris yang diterima untuk Sales Order.",
            "~/Quotations/Index",
            ["Buka Opportunity → Quotation → Tambah Quotation. Periksa Opportunity sumber, tanggal penawaran, masa berlaku, daftar harga, dan termin pembayaran.",
             "Simpan header. Buka tab Line, lalu tambahkan produk, UOM, kuantitas, dan harga. Periksa diskon serta pajak sebelum mengajukan penawaran.",
             "Gunakan tindakan Submit dan persetujuan di Overview sesuai status dan hak akses. Tab Approval menampilkan informasi persetujuan.",
             "Gunakan Accept All setelah pelanggan menerima penawaran yang sudah Approved atau Sent. Buka tab Sales Order untuk membuat atau menelusuri pesanan terkait."],
            [new("Opportunity", "Sumber opsional untuk penawaran.", "Biarkan pilihan langsung untuk input mandiri. Jika memakai Opportunity, customer dan currency mengikuti sumber.", "Pengadaan perangkat gudang"),
             new("Quotation Date / Valid Until", "Tanggal penawaran dan akhir masa berlakunya.", "Tanggal akhir harus sesuai dengan masa penawaran.", "13–30 November 2026"),
             new("Exchange Rate", "Kurs untuk nilai penawaran.", "Nilai positif. Form menggunakan langkah 0,000001.", "1 jika mata uang sama"),
             new("Product / UOM / Quantity", "Barang atau jasa, satuan, dan jumlah yang ditawarkan.", "Pilih UOM yang tersedia untuk produk. Isi kuantitas positif.", "Laptop / PCS / 10")]),
        Guide("order", "Sales Order", "Membuat dan Memenuhi Sales Order",
            "Buat pesanan dari Quotation dan telusuri pemenuhan serta penagihannya.",
            "~/SalesOrders/Index",
            ["Buka Quotation → Sales Order → Tambah Sales Order. Pilih tanggal dan gudang, lalu isi kuantitas yang akan dipesan dari baris yang tersedia.",
             "Periksa sumber dan kuantitas di tab Line. Gunakan Submit atau Approve di Overview jika tersedia untuk status dan hak akses Anda.",
             "Pada tab Goods Issue, lakukan reservasi dan buat pengeluaran jika tindakan tersedia. Pilih baris, tanggal, kuantitas, dan serial yang sesuai untuk barang berserial.",
             "Periksa Delivery Order untuk dokumen pengiriman. Gunakan tab Sales Invoice untuk membuat atau membuka tagihan terkait."],
            [new("Order Date / Warehouse", "Tanggal order dan gudang untuk pemenuhan.", "Isi tanggal dan pilih gudang sesuai transaksi.", "Gudang Utama"),
             new("Quantity", "Jumlah dari baris Quotation yang akan dipesan.", "Gunakan jumlah yang masih dapat dipesan pada baris sumber.", "5 dari 10 yang tersedia"),
             new("Issue Date / Serial", "Tanggal pengeluaran dan identitas unit yang dikeluarkan.", "Tanggal wajib pada form Goods Issue. Pilih serial sesuai unit fisik jika diperlukan.", "Serial yang terdaftar pada pilihan")]),
        Guide("invoice", "Sales Invoice", "Membuat dan Memeriksa Sales Invoice",
            "Tagih baris Sales Order dan telusuri sumber atau retur dari invoice.",
            "~/SalesInvoices/Index",
            ["Buka Sales Order → Sales Invoice → Tambah Sales Invoice. Periksa order sumber, cabang, tanggal invoice, dan jatuh tempo.",
             "Isi kuantitas yang akan ditagih dari baris yang tersedia. Pilih serial jika form menampilkan pilihan untuk baris tersebut.",
             "Isi biaya kirim bila ada. Jika menggunakan Tax Code, aktifkan penghitungan dari Tax Codes dan pilih kode yang sesuai. Simpan lalu jalankan Approve jika tersedia. Approval mengunci invoice dan membuat Open Item AR.",
             "Periksa rincian tagihan di Line dan sumbernya di Sales Order. Gunakan Customer Return dari detail invoice jika tindakan tersedia."],
            [new("Branch / Invoice Date / Due Date", "Cabang penagih, tanggal dokumen, dan jatuh tempo.", "Pilih cabang dan masukkan tanggal yang sesuai termin.", "Cabang Bandung"),
             new("Quantity / Serial", "Jumlah dan unit yang ditagih dari order.", "Gunakan sisa kuantitas yang dapat ditagih. Pilih serial sesuai baris bila diminta.", "2 unit"),
             new("Freight Amount / Tax Codes", "Biaya pengiriman dan referensi penghitungan pajak.", "Biaya kirim minimal 0. Pilih Tax Code bila penghitungan kode pajak diaktifkan.", "0 jika tanpa biaya kirim")]),
        Guide("return", "Customer Return", "Membuat dan Menelusuri Customer Return",
            "Catat barang yang dikembalikan pelanggan berdasarkan Sales Invoice.",
            "~/CustomerReturns/Index",
            ["Buka detail Sales Invoice dan klik Customer Return jika tersedia. Periksa invoice, pelanggan, dan baris sumber.",
             "Pilih baris yang dikembalikan dan isi kuantitas sesuai barang yang diterima kembali. Isi tanggal, gudang, dan alasan. Pilih serial dan kondisi unit sesuai barang yang dikembalikan.",
             "Simpan retur dan periksa jumlah serta kondisi barang sebelum menjalankan Post jika tersedia. Setelah posting, gunakan Return Offset bila tersedia untuk mengalokasikan saldo retur ke invoice yang memenuhi syarat.",
             "Buka daftar Customer Return untuk mencari dokumen dan menelusuri invoice sumbernya."],
            [new("Source Invoice", "Invoice asal retur pelanggan.", "Gunakan invoice yang memuat barang yang dikembalikan.", "Invoice penjualan laptop"),
             new("Return Quantity", "Jumlah barang yang diterima kembali.", "Gunakan jumlah positif dalam batas kuantitas yang masih dapat diretur.", "1 dari 3 unit"),
             new("Date / Warehouse / Reason", "Tanggal retur, gudang penerima, dan alasan retur.", "Wajib. Alasan maksimal 500 karakter.", "Barang rusak saat diterima"),
             new("Serial / Condition", "Identitas dan kondisi barang yang dikembalikan.", "Pilih serial yang sesuai sumber dan kondisi barang bila tersedia.", "Serial pada unit fisik")])
    ];

    private static ProductGuide Guide(string image, string group, string title, string description, string url,
        IReadOnlyList<string> steps, IReadOnlyList<GuideField> fields) =>
        new($"sales-{image}", title, description, url,
            [new(image, $"Tampilan ERP untuk {group}.")], steps, group, fields, "sales");
}

