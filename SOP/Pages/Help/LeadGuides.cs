namespace SOP.Pages.Help;

internal static class LeadGuides
{
    private const string Leads = "~/Leads/Index";

    private static readonly IReadOnlyList<GuideField> LeadFields =
    [
        new("Nama", "Nama prospek atau kontak yang ingin ditindaklanjuti.", "Wajib, maksimal 200 karakter.", "Rina Pratama"),
        new("Company", "Nama perusahaan tempat prospek bekerja.", "Opsional, maksimal 200 karakter.", "PT Contoh Niaga"),
        new("Email / Phone", "Kontak prospek dan dasar pemeriksaan duplikat.", "Isi minimal salah satu. Gunakan email valid jika diisi. Batas email 254 dan telepon 50 karakter. Email atau telepon yang sama tidak boleh dipakai oleh Lead lain yang masih tercatat dan belum Disqualified.", "rina@example.com"),
        new("Owner Sales", "Pengguna yang bertanggung jawab menindaklanjuti prospek.", "Pilih pengguna aktif.", "Staf sales penanggung jawab"),
        new("Currency", "Mata uang untuk nilai perkiraan.", "Pilih mata uang aktif.", "IDR"),
        new("Source", "Sumber prospek.", "Wajib, maksimal 100 karakter.", "Pameran"),
        new("Score", "Penilaian awal kualitas prospek.", "Bilangan bulat 0–100.", "75"),
        new("Estimated Value", "Perkiraan nilai penjualan dalam mata uang Lead.", "Tidak boleh negatif.", "25000000"),
        new("Expected Close Date", "Perkiraan tanggal transaksi akan tercapai.", "Isi tanggal yang sesuai dengan rencana tindak lanjut.", "15 Desember 2026")
    ];

    public static IReadOnlyList<ProductGuide> All { get; } =
    [
        Guide("lead-create", "Membuat Lead", "Catat prospek baru, kontak, dan estimasi awal penjualan.", "~/Leads/Create",
            [new("create", "Form Tambah Lead dengan identitas, kontak, owner, dan estimasi.")],
            ["Buka CRM & Sales → Lead. Cari nama, email, atau nomor telepon prospek untuk memeriksa duplikat.",
             "Klik Tambah Lead. Isi nama, sumber, dan minimal satu kontak. Pilih owner dan mata uang.",
             "Isi skor, perkiraan nilai, dan tanggal penutupan, lalu klik Buat Lead. Lead baru berstatus New."], LeadFields),
        Guide("lead-update", "Mencari dan Update Lead", "Temukan prospek dan perbarui kontak atau penilaian sebelum konversi.", Leads,
            [new("list", "Daftar Lead dengan pencarian dan tautan kode ke detail.")],
            ["Buka CRM & Sales → Lead. Cari berdasarkan nomor, nama, perusahaan, kontak, owner, atau status.",
             "Klik kode Lead untuk membuka detail. Klik Edit jika tersedia, perbarui field yang diperlukan, lalu klik Simpan.",
             "Periksa kembali data pada detail. Lead berstatus Converted atau Disqualified tidak dapat diedit."], LeadFields),
        Guide("lead-convert", "Konversi Lead ke Opportunity dan Customer", "Gunakan Business Partner yang sudah ada atau biarkan sistem mencocokkan dan membuat customer.", Leads,
            [new("list", "Klik kode Lead dari daftar untuk membuka detail dan menjalankan konversi.")],
            ["Buka detail Lead. Klik Convert ke Opportunity jika tombol tersedia. Lead berstatus Converted atau Disqualified tidak dapat dikonversi lagi dari halaman ini.",
             "Pilih Business Partner yang sudah dikenal jika tersedia. Jika pilihan dikosongkan, sistem mencari partner aktif berdasarkan email atau telepon. Jika tidak ada kecocokan, sistem membuat Customer dengan nama perusahaan atau nama Lead.",
             "Isi judul dan probabilitas Opportunity, lalu klik Convert. Periksa status Converted dan gunakan Buka Opportunity di detail Lead."],
            [new("Business Partner", "Partner yang akan dikaitkan dengan Opportunity.", "Opsional. Jika dipilih, gunakan Customer, Customer & Supplier, atau Prospect yang aktif dan tersedia di daftar.", "PT Contoh Niaga"),
             new("Opportunity Title", "Judul peluang yang dibuat dari Lead.", "Wajib. Gunakan maksimal 200 karakter.", "Pengadaan laptop PT Contoh Niaga"),
             new("Probability (%)", "Peluang transaksi berhasil setelah konversi.", "Bilangan bulat 0–100.", "60")]),
        Guide("lead-relations", "Menelusuri Relasi Lead Setelah Konversi", "Temukan Opportunity, Business Partner, dan Quotation yang terkait melalui Opportunity.", Leads,
            [new("opportunities", "Daftar Opportunity sebagai jalur tambahan untuk menemukan peluang.")],
            ["Buka detail Lead berstatus Converted dan klik Buka Opportunity.",
             "Di Opportunity, periksa Business Partner, owner, mata uang, nilai estimasi, skor, sumber, dan tanggal penutupan. Opportunity hasil konversi dimulai dengan stage Qualified dan status Open.",
             "Gunakan tab Quotation di Opportunity untuk melihat penawaran terkait atau memulai penawaran jika tombol tambah tersedia.",
             "Untuk memeriksa master customer, cari Business Partner yang tercantum pada Opportunity melalui menu Business Partner."], [])
    ];

    private static ProductGuide Guide(string id, string title, string description, string route,
        IReadOnlyList<GuideScreenshot> screenshots, IReadOnlyList<string> steps, IReadOnlyList<GuideField> fields) =>
        new(id, title, description, route, screenshots, steps, "Lead", fields, "lead");
}
