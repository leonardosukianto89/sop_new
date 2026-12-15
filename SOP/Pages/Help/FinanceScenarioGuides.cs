namespace SOP.Pages.Help;

internal static class FinanceScenarioGuides
{
    public static IReadOnlyList<ProductGuide> All { get; } =
    [
        Guide("settlement", "Melunasi Piutang dan Utang", "Alokasikan pembayaran penuh, sebagian, atau ke beberapa invoice.",
            "~/Payments/Index?type=payment", new("payment", "Form awal Payment."),
            ["Periksa partner, mata uang, dan sisa tagihan di Open Item. Buat Payment Inbound untuk penerimaan pelanggan atau Outbound untuk pembayaran pemasok.",
             "Simpan Payment, buka tab Allocation, lalu gunakan Tambah Allocation. Pilih tagihan dan isi nilai yang dialokasikan dari bukti pembayaran.",
             "Untuk tagihan Rp5 juta, alokasikan Rp5 juta jika lunas atau Rp3 juta jika dibayar sebagian. Sisa setelah posting masing-masing Rp0 atau Rp2 juta.",
             "Untuk pembayaran Rp7 juta bagi dua invoice partner yang sama, tambahkan dua baris alokasi, misalnya Rp5 juta dan Rp2 juta. Cocokkan total dengan bukti pembayaran.",
             "Jalankan persetujuan dan Post sesuai alur. Buka kembali Open Item untuk memeriksa saldo tiap invoice."],
            new("Open Item / Amount", "Tagihan tujuan dan nominal yang diterapkan.", "Batasi tiap alokasi pada saldo tagihan dan total dana yang tersedia.", "Rp3 juta dari saldo Rp5 juta")),
        Guide("payment-correction", "Mengoreksi Payment yang Sudah Diposting", "Balikkan pembayaran yang salah lalu periksa kembali saldo tagihan.",
            "~/Payments/Index?type=payment", new("payment", "Form Payment yang dipakai saat mencatat ulang pembayaran."),
            ["Buka Payment Posted dan cocokkan nominal, rekening, dan baris Allocation dengan bukti.",
             "Jika tersedia, gunakan Reverse pada detail. Isi tanggal pada periode yang mengizinkan posting dan alasan yang merujuk kesalahan serta bukti transaksi.",
             "Periksa dokumen pembalik dan saldo Open Item. Buat Payment pengganti bila dana benar-benar diterima atau dibayar, lalu pilih invoice yang tepat dan posting sesuai alur.",
             "Contoh Rp3 juta salah dialokasikan ke invoice A. Setelah reversal, periksa saldo invoice A kembali. Setelah Payment pengganti diposting, saldo invoice B harus berkurang Rp3 juta."],
            new("Reversal Date / Reason", "Tanggal dan alasan pembalikan.", "Keduanya wajib. Alasan maksimal 500 karakter.", "Salah alokasi invoice A")),
        Guide("month-end", "Menutup Buku Bulanan", "Periksa saldo dan jurnal sebelum mengunci periode fiskal.",
            "~/FiscalCalendar/Index", new("fiscal-calendar", "Form Fiscal Calendar sebagai referensi pengaturan tahun fiskal.", "master"),
            ["Tentukan cabang dan periode. Cocokkan kas dan bank, periksa piutang serta utang terbuka, dan selesaikan transaksi yang masih menunggu posting.",
             "Posting jurnal penyesuaian yang disetujui. Periksa neraca saldo dan simpan hasil pemeriksaan periode.",
             "Buka Fiscal Calendar, pilih tahun dan tab Period, lalu buka bulan yang akan ditutup. Periksa Closing Task serta status Module Lock.",
             "Gunakan Close sesuai akses dan kebijakan Finance. SoftClosed memerlukan override untuk posting. HardClosed menolak posting pada modul yang dikunci. Periksa kembali status tiap modul."],
            new("Period / Module Lock", "Bulan dan modul yang akan dikunci.", "Cocokkan periode dan modul sebelum menyimpan.", "November, modul Finance")),
        Guide("cash-reconciliation", "Mencocokkan Kas Fisik dan Mutasi Bank", "Telusuri selisih saldo antara ERP, kas fisik, dan rekening bank.",
            "~/Reports/Financial", new("financial-statements", "Laporan keuangan dengan pilihan laporan, periode, cabang, dan departemen."),
            ["Samakan tanggal akhir, mata uang, cabang, dan akun. Ambil saldo ERP, hasil hitung kas fisik, atau rekening koran pada tanggal yang sama.",
             "Cocokkan nominal dan referensi transaksi satu per satu. Tandai transaksi yang belum tercatat, salah akun, atau masih menunggu kliring bank.",
             "Contoh saldo ERP Rp10 juta dan bank Rp9 juta dengan setoran Rp1 juta yang belum muncul. Catat selisih waktu pada daftar pencocokan dan cek lagi pada mutasi berikutnya.",
             "Jika bukti menunjukkan transaksi belum dicatat atau salah akun, gunakan menu transaksi asal atau jurnal penyesuaian sesuai penyebab. Jalankan ulang laporan dan periksa sisa selisih."],
            new("Account / Cutoff Date", "Akun dan batas waktu yang dibandingkan.", "Samakan tanggal, mata uang, dan lingkup data.", "Bank Operasional per 30 November")),
        Guide("prepaid-accrual", "Mencatat Biaya Dibayar di Muka dan Akrual", "Catat biaya sesuai periode manfaat atau saat biaya terjadi.",
            "~/GeneralJournals/Index", new("journal", "Form General Journal untuk pencatatan biaya dan penyesuaian."),
            ["Gunakan General Journal dengan akun sesuai bagan akun Finance dan tanggal posting pada periode yang sesuai.",
             "Contoh sewa Rp12 juta untuk 12 bulan. Saat pembayaran dicatat, debit Sewa Dibayar di Muka dan kredit Kas atau Bank Rp12 juta jika pembayaran belum dibukukan. Tiap bulan debit Beban Sewa dan kredit Sewa Dibayar di Muka Rp1 juta.",
             "Contoh listrik November Rp750.000 belum ditagih. Debit Beban Listrik dan kredit Utang Akrual Rp750.000 pada akhir November.",
             "Saat invoice listrik masuk, selesaikan akrual sesuai prosedur Finance agar beban yang sama tidak dibukukan dua kali. Untuk jurnal rutin, tinjau Journal Schedule jika digunakan."],
            new("Posting Date / Debit / Credit", "Periode pencatatan dan pasangan akun.", "Gunakan periode yang terbuka dan jumlah debit serta kredit yang sama.", "Beban Sewa Rp1 juta per bulan")),
        Guide("return-credit", "Mengalokasikan Saldo Retur dan Supplier Refund", "Gunakan saldo kredit untuk mengurangi tagihan yang memenuhi syarat.",
            "~/SupplierRefunds/Index", new("refund", "Daftar Supplier Refund untuk mencari saldo kredit.", "purchasing"),
            ["Buka detail retur yang sudah diposting atau Supplier Refund. Periksa partner, mata uang, sisa kredit, dan invoice tujuan.",
             "Pada detail retur, gunakan Return Offset jika tersedia. Pada Supplier Refund, gunakan Potong Invoice. Pilih invoice dan isi nominal sesuai saldo yang tersedia.",
             "Jika kredit Rp500.000 dialokasikan ke invoice dengan saldo Rp2 juta, periksa apakah saldo invoice menjadi Rp1,5 juta dan saldo kredit berkurang Rp500.000.",
             "Buka Open Item dan histori alokasi untuk mencocokkan hasil dengan dokumen retur atau refund."],
            new("Target Invoice / Offset Amount", "Tagihan tujuan dan kredit yang digunakan.", "Pilih invoice yang memenuhi syarat dan batasi jumlah pada saldo kredit serta tagihan.", "Rp500.000")),
        Guide("report-review", "Membaca Neraca Saldo dan Menelusuri Selisih", "Periksa saldo akun lalu telusuri jurnal dan dokumen asal.",
            "~/Reports/Financial", new("financial-statements", "Laporan keuangan dengan pilihan laporan, periode, cabang, dan departemen."),
            ["Buka Reports → Financial Statements, pilih Trial Balance pada Report, isi From dan To, lalu pilih Branch serta Department jika diperlukan. Klik Run Report. Gunakan periode dan cakupan yang sama dengan laporan pembanding.",
             "Periksa akun yang berubah di luar perkiraan. Contoh beban sewa naik dua kali lipat, bandingkan saldo bulan ini dengan bulan sebelumnya.",
             "Telusuri akun pada laporan buku besar atau General Journal. Cocokkan nomor jurnal, tanggal posting, nilai, dan referensi dengan bukti sumber.",
             "Jika ditemukan kesalahan, gunakan alur koreksi dokumen atau jurnal yang sesuai, lalu jalankan ulang laporan dengan filter yang sama."],
            new("Period / Branch / Account", "Cakupan laporan dan akun yang ditelusuri.", "Gunakan cakupan yang sama saat membandingkan hasil.", "November / Cabang Bandung / Beban Sewa"))
    ];

    private static ProductGuide Guide(string id, string title, string description, string url,
        GuideScreenshot screenshot, IReadOnlyList<string> steps, GuideField field) =>
        new($"finance-{id}", title, description, url, [screenshot], steps, "Finance", [field], "service-finance");
}

