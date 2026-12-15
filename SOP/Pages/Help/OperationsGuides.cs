namespace SOP.Pages.Help;

internal static class OperationsGuides
{
    public static IReadOnlyList<ProductGuide> All { get; } =
    [
        Inventory("stock", "Memeriksa Stock Balance", "Saldo per produk, gudang, dan rak.",
            "Cari produk dan gudang yang akan diperiksa.", "Bandingkan On Hand, Reserved, dan Available sebelum menjanjikan stok.", "Buka Stock Ledger jika perlu menelusuri perubahan saldo.", "Available", "Stok yang masih tersedia setelah reservasi.", "Gunakan satuan dasar produk.", "8 PCS tersedia dari 10 PCS fisik dan 2 PCS dicadangkan."),
        Inventory("lot-serial", "Melacak Lot dan Serial dari Inventory", "Lokasi dan status unit atau lot.",
            "Cari nomor serial, lot, atau produk pada daftar.", "Buka unit dan cocokkan gudang, rak, serta status dengan barang fisik.", "Gunakan referensi transaksi pada detail untuk penelusuran lanjutan.", "Serial / Lot", "Identitas satu unit atau kelompok barang.", "Gunakan nomor yang tercatat pada barang.", "SN-A#001"),
        Inventory("ledger", "Menelusuri Stock Ledger dari Inventory", "Jejak transaksi yang mengubah saldo.",
            "Cari produk dan lokasi pada Stock Ledger.", "Baca tanggal, jenis transaksi, referensi, dan arah perubahan jumlah.", "Cocokkan referensi dengan dokumen penerimaan, pengeluaran, transfer, atau adjustment.", "Reference", "Dokumen penyebab perubahan stok.", "Cocokkan kode dengan dokumen sumber.", "Nomor Goods Receipt"),
        Inventory("reservation", "Membuat dan Melepas Reservation", "Cadangkan stok untuk kebutuhan tertentu.",
            "Buka Reservation dan gunakan tombol tambah jika tersedia.", "Pilih produk, gudang, dan sumber. Isi jumlah serta tanggal kedaluwarsa bila diperlukan.", "Buka detail untuk memeriksa saldo reservasi dan gunakan Release Reservation bila stok perlu dilepas.", "Requested / Reserved Quantity", "Jumlah yang dibutuhkan dan jumlah yang dicadangkan.", "Isi sesuai kebutuhan dan saldo yang tersedia.", "5 diminta, 3 dicadangkan"),
        Inventory("transfer", "Mengirim dan Menerima Transfer Stok", "Pindahkan barang antar gudang.",
            "Buat Transfer dan pilih gudang asal serta tujuan. Tambahkan produk dan kuantitas.", "Periksa baris, lalu jalankan Ship Transfer saat barang dikirim.", "Di lokasi tujuan, buka dokumen yang sama dan catat penerimaan melalui Receive Transfer.", "Source / Destination Warehouse", "Lokasi pengirim dan penerima.", "Pilih lokasi sesuai pergerakan fisik.", "Gudang Utama → Gudang Cabang"),
        Inventory("adjustment", "Mengajukan dan Memposting Adjustment", "Catat koreksi stok berdasarkan alasan yang berlaku.",
            "Buat Adjustment, pilih gudang dan alasan, lalu masukkan produk serta jumlah koreksi.", "Lengkapi lampiran jika diwajibkan oleh alasan yang dipilih.", "Gunakan Submit, Approve, dan Post sesuai status serta akses. Cocokkan hasilnya di Stock Ledger.", "Adjustment Reason", "Menentukan jenis koreksi dan kontrolnya.", "Pilih alasan yang sesuai dengan transaksi.", "Barang rusak"),
        Inventory("stock-count", "Melakukan Stock Count", "Bandingkan hasil hitung fisik dengan catatan sistem.",
            "Buat Stock Count untuk gudang dan produk yang akan dihitung.", "Catat hasil hitung fisik. Gunakan Recount jika selisih perlu diverifikasi.", "Periksa kembali selisih dan jalankan Post Stock Count jika tersedia.", "Counted Quantity", "Jumlah yang benar-benar dihitung.", "Gunakan satuan produk yang ditampilkan.", "18 PCS"),
        Inventory("reorder", "Mengatur Reorder Policy dari Inventory", "Tentukan ambang pengisian ulang per produk dan gudang.",
            "Buka Reorder Policy dan buat kebijakan untuk produk dan gudang.", "Isi minimum, maksimum, reorder point, safety stock, dan kelipatan pemesanan sesuai kebutuhan.", "Simpan dan cocokkan kebijakan dengan satuan dasar produk.", "Reorder Point / Safety Stock", "Ambang pemesanan dan stok cadangan.", "Gunakan satuan dasar produk dan nilai yang sesuai kebijakan gudang.", "20 / 5 PCS"),
        Entry("distribution", "Distribusi", "Menelusuri Unit History & Operations", "~/Distribution/Units", "distribution", "Temukan unit dan ikuti riwayatnya.",
            ["Cari unit berdasarkan identitas yang tersedia.", "Buka detail dan cocokkan serial, lokasi, kondisi, dan status.", "Tinjau riwayat serta gunakan tindakan yang tersedia sesuai status dan akses."], "Serial", "Identitas unit yang ditelusuri.", "Cocokkan dengan label fisik.", "SN-A#001"),
        Entry("utility", "Distribusi", "Menggunakan Distribution Utility", "~/Distribution/Utility", "utility", "Tinjau fungsi administrasi distribusi.",
            ["Buka Distribution Utility melalui menu Inventory jika tersedia.", "Baca cakupan tindakan pada halaman dan tinjau data yang akan diproses.", "Gunakan tindakan yang sesuai kebutuhan, lalu periksa hasilnya."], "Cakupan tindakan", "Data yang diproses oleh fungsi yang dipilih.", "Periksa perusahaan aktif dan keterangan pada halaman.", "Lingkup perusahaan aktif"),
        Report("operational", "Menjalankan Operational Reports", "~/Reports/Operational", "reports", "Tinjau data operasional dengan filter laporan.",
            ["Pilih laporan operasional yang sesuai.", "Atur filter yang tersedia dan jalankan laporan.", "Cocokkan hasil dengan periode dan unit kerja. Gunakan ekspor jika tersedia."], "Filter", "Membatasi data yang ditampilkan.", "Isi sesuai cakupan laporan.", "Periode berjalan"),
        Report("definition", "Membuat Report Definition", "~/Reports/Index?type=definition", "definitions", "Siapkan definisi laporan yang dapat digunakan kembali.",
            ["Buka Report Definition dan buat definisi sesuai dataset yang tersedia.", "Atur kolom dan filter, lalu jalankan Preview atau Test dari detail.", "Periksa hasilnya sebelum menggunakan Publish jika tersedia."], "Dataset / Columns", "Sumber dan kolom keluaran.", "Pilih kolom yang relevan untuk laporan.", "Tanggal dan nilai transaksi"),
        Report("saved-view", "Menyimpan Filter sebagai Saved View", "~/Reports/Index?type=saved-view", "definitions", "Simpan pengaturan tampilan agar bisa digunakan kembali.",
            ["Buka laporan yang akan digunakan.", "Atur filter, lalu gunakan Save View jika tersedia dan beri nama yang mudah dikenali.", "Buka Saved View dan periksa pengaturan sebelum menjalankan kembali laporan."], "View Name", "Nama untuk mengenali filter tersimpan.", "Gunakan nama yang menggambarkan tujuan.", "Penjualan bulanan"),
        Report("dashboard", "Menjalankan Report Dashboard", "~/Reports/Index?type=dashboard", "definitions", "Baca beberapa hasil laporan dari satu dashboard.",
            ["Buka daftar Dashboard dan pilih dashboard yang sesuai.", "Periksa filter dan jalankan dashboard melalui tindakan yang tersedia.", "Tinjau tiap widget dan cocokkan hasil dengan laporan sumber."], "Widget", "Bagian dashboard yang menampilkan satu hasil laporan.", "Periksa sumber dan filter widget.", "Ringkasan penjualan"),
        Report("schedule", "Menjadwalkan Pengiriman Laporan", "~/Reports/Index?type=schedule", "definitions", "Siapkan jadwal dan pantau hasil pengiriman laporan.",
            ["Buka laporan atau tampilan yang ingin dijadwalkan dan gunakan tindakan pembuatan jadwal.", "Isi pengaturan jadwal dan tujuan pengiriman pada form.", "Periksa status jadwal dan lihat riwayat eksekusi untuk memastikan hasil."], "Schedule / Destination", "Waktu eksekusi dan tujuan pengiriman.", "Periksa waktu serta tujuan sebelum mengaktifkan.", "Laporan rutin bulanan"),
        Report("execution", "Memeriksa Riwayat Eksekusi Laporan", "~/Reports/Index?type=execution", "definitions", "Periksa status dan keluaran laporan yang dijalankan.",
            ["Buka daftar eksekusi dan temukan laporan berdasarkan waktu atau nama.", "Buka detail, periksa status, parameter, dan pesan kegagalan jika ada.", "Unduh keluaran jika tersedia dan pastikan filternya sesuai kebutuhan."], "Execution Status", "Hasil eksekusi laporan.", "Periksa detail sebelum menjalankan ulang.", "Eksekusi selesai"),
        new("roles", "Membuat Role dan Mengatur Permission", "Atur tindakan yang boleh dilakukan sesuai tanggung jawab pengguna.",
            "~/Roles/Index", [new("roles", "Daftar Role & Permission.", "operations")],
            [
                "Buka Access & Users → Role & Permission. Pilih Tambah untuk role baru atau buka role yang ingin diperiksa. Isi nama yang menggambarkan tanggung jawabnya.",
                "Pada Action access, pilih resource dan tindakan yang dibutuhkan. Contoh, beri View dan Create untuk staf yang menyiapkan transaksi, lalu beri Approve kepada role yang bertanggung jawab menyetujui.",
                "Simpan role. Buka User → Role & scope untuk menugaskan role dan mengatur cakupan data pengguna. Tetapkan primary role sesuai tampilan field yang dibutuhkan.",
                "Periksa menu, tombol, dan data dari akun pengguna yang mendapat role. Jika pengguna memiliki beberapa role, izin tindakan mengikuti aturan allow-wins. Tinjau role lain jika pengguna masih bisa menjalankan tindakan yang Anda hapus dari satu role."
            ], "Access & Configuration",
            [
                new("Role", "Kelompok izin berdasarkan pekerjaan.", "Gunakan nama yang mudah dikenali.", "Purchasing Staff"),
                new("Resource / Action", "Modul dan tindakan yang diizinkan.", "Pilih hanya tindakan yang diperlukan pada resource terkait.", "Purchasing / View dan Create"),
                new("Primary Role", "Role yang menentukan tampilan field untuk pengguna.", "Tetapkan pada akun User.", "Purchasing Staff")
            ]),
        new("users", "Membuat User dan Mengatur Cakupan Akses", "Kelola identitas, role, cakupan data, kredensial, dan sesi pengguna.",
            "~/Users/Index", [new("users", "Daftar User untuk membuka profil dan akses.", "operations")],
            [
                "Buka Access & Users → User. Klik Tambah, isi identitas termasuk nama dan email, lalu lengkapi pilihan wajib pada form sebelum menyimpan.",
                "Buka pengguna dari daftar. Gunakan Overview untuk melihat ringkasan, lalu Identity untuk memeriksa identitas dan status kredensial. Gunakan Reset Link jika pengguna perlu mengganti kata sandi dan Anda punya akses.",
                "Buka Role & scope. Tetapkan role dan primary role. Atur cakupan sesuai penugasan, misalnya akses cabang tertentu. Role menentukan tindakan yang tersedia dan scope membatasi data yang bisa diakses.",
                "Periksa tab akses yang muncul pada profil, termasuk daftar perusahaan, cabang atau partner jika tersedia. Tambah atau cabut akses sesuai kebutuhan dan simpan.",
                "Uji menu dan dokumen dengan akun pengguna. Gunakan Session untuk memeriksa status sesi dan mencabut sesi aktif bila diperlukan. Lihat audit untuk menelusuri perubahan akses."
            ], "Access & Configuration",
            [
                new("Nama / Email", "Identitas pengguna dan alamat akun.", "Gunakan email yang sesuai dengan akun pengguna.", "Staf Purchasing"),
                new("Role & scope", "Izin tindakan dan batas data pengguna.", "Tetapkan role sesuai pekerjaan dan cakupan sesuai penugasan.", "Purchasing Staff / Cabang Bandung"),
                new("Session", "Kontrol sesi aktif dan status lockout.", "Pencabutan sesi mengharuskan pengguna masuk kembali.", "Revoke Sessions")
            ]),
        Entry("settings", "Access & Configuration", "Mengelola Settings ERP", "~/Settings/Index", "settings", "Tinjau pengaturan ERP sesuai cakupannya.",
            ["Buka Settings dan cari pengaturan yang akan diperbarui.", "Periksa nilai serta cakupan yang tampil sebelum mengubahnya.", "Simpan lalu verifikasi perilaku pada fitur terkait."], "Value / Scope", "Nilai dan lingkup penerapan pengaturan.", "Gunakan format yang diminta oleh pengaturan.", "Urutan kode dokumen"),
        new("workflow", "Membuat Workflow Approval dengan kartu tahap",
            "Susun tahap persetujuan, tentukan approver, lalu uji dan terbitkan versi workflow.",
            "~/Workflow/Index",
            [new("workflow", "Menu Workflow Approval untuk membuka definisi dan versinya.", "operations")],
            [
                "Buka Configuration → Workflow Approval. Pilih Tambah Workflow untuk definisi baru, atau buka definisi yang ada dan buat versi draft jika ingin merevisi workflow yang sudah terbit.",
                "Pada Definition, isi nama, pilih Resource sesuai dokumen, dan isi Event yang dipakai dokumen tersebut. Atur Effective From atau Effective To dalam UTC jika versi hanya berlaku pada periode tertentu.",
                "Pada Approval Step, buka kartu untuk mengedit. Ringkasan menampilkan nomor, nama, tipe approver, dan metode keputusan. Klik Tambah Step untuk menambah tahap. Untuk menghapus, buka kartu dan gunakan tombol hapus. Nomor tahap menyesuaikan urutan yang tersisa.",
                "Isi nama tahap, Approver Type dan Approver Reference sesuai tipe. Pilih Decision Method. Jika memakai MinimumCount atau MinimumPercentage, isi ambang pada kolom yang sesuai.",
                "Gunakan Step Condition JSON untuk tahap bersyarat. Isi {} pada tahap terakhir agar selalu tersedia sebagai tahap cadangan. Atur batas waktu, pengingat, eskalasi, dan delegasi jika diperlukan.",
                "Klik Tambah Workflow untuk menyimpan definisi baru. Jika sedang mengedit draft, tunggu status penyimpanan otomatis selesai sebelum kembali ke Overview.",
                "Pada Overview, buka Steps untuk memeriksa urutan dan aturan versi terpilih. Klik Kirim ke Test. Setelah peninjauan selesai, pengguna dengan akses Publish dapat menerbitkan versi tersebut. Versi Published sebelumnya menjadi Retired.",
                "Saat dokumen diajukan, approver memproses tugasnya melalui Approval Inbox. Gunakan Versions untuk melihat riwayat versi dan Instances untuk menelusuri eksekusi yang memakai versi terpilih."
            ], "Access & Configuration",
            [
                new("Resource / Event", "Modul dan pemicu yang menentukan kapan workflow dipilih.", "Gunakan pasangan yang didukung oleh dokumen.", "Purchasing / Submit"),
                new("Match Condition JSON", "Syarat pemilihan definisi workflow.", "Gunakan aturan field/operator/value, all, any, atau not sesuai data dokumen. {} tidak menambah syarat.", "{}"),
                new("Approver Type / Reference", "Menentukan pihak yang mendapat tugas persetujuan.", "User, Role, Position, dan ParentPosition memakai UUID sesuai tipe. DocumentOwnerManager memakai konteks atasan pemilik dokumen. ReferenceField memakai path field konteks.", "Role / pilih role Purchasing Manager"),
                new("Decision Method", "Jumlah persetujuan yang dibutuhkan untuk menyelesaikan tahap.", "AnyOne cukup satu approver. All membutuhkan semua approver. MinimumCount memakai jumlah minimal dan MinimumPercentage memakai persentase 0,01–100.", "MinimumCount / 2"),
                new("Step Condition JSON", "Syarat agar tahap berlaku.", "Tahap terakhir harus memakai {}.", "{}"),
                new("Due / Reminder / Escalation", "Pengaturan waktu untuk tenggat, pengingat, dan eskalasi.", "Isi dalam menit sesuai kebijakan persetujuan.", "Due 1440 menit"),
                new("Delegation", "Mengizinkan tugas persetujuan dialihkan.", "Periksa izin pada definisi versi dan kartu tahap yang berlaku.", "Izinkan delegasi pada tahap review")
            ]),
        Entry("custom", "Access & Configuration", "Membuat Custom Field", "~/CustomFields/Index", "custom", "Tambahkan field untuk data khusus modul.",
            ["Buka Custom Field dan pilih resource yang akan menerima field.", "Isi kode, label, tipe data, dan aturan input yang sesuai.", "Simpan lalu periksa tampilan dan pengisian field pada form terkait."], "Code / Label / Type", "Identitas, nama tampilan, dan jenis nilai.", "Pilih tipe sesuai data yang akan disimpan.", "asset_tag / Nomor aset / Teks"),
        Entry("forms", "Access & Configuration", "Mengatur Form Configuration", "~/FormConfigurations/Index", "forms", "Kelola konfigurasi dan versi form.",
            ["Buat konfigurasi atau revisi untuk resource yang sesuai.", "Atur field dan tinjau hasilnya pada Preview. Gunakan alur Test jika tersedia.", "Publikasikan versi yang sudah diperiksa dan pastikan form aktual menampilkan aturan yang diharapkan."], "Resource / Field Rules", "Form sasaran dan aturan tiap field.", "Periksa hasil preview sebelum Publish.", "Field tambahan untuk master produk"),
        Integration("outbox", "Memantau Integration Outbox", "Telusuri event yang menunggu pemrosesan.",
            ["Buka Outbox dan cari event yang terkait transaksi.", "Periksa jenis event, waktu, dan status pada detail.", "Buka Delivery untuk melacak hasil pengiriman bila event sudah diproses."], "Event", "Catatan perubahan yang akan dikirim melalui integrasi.", "Cocokkan referensi dengan transaksi sumber.", "Event perubahan dokumen"),
        Integration("delivery", "Menelusuri Integration Delivery", "Periksa percobaan pengiriman dan kegagalannya.",
            ["Cari pengiriman dari daftar Delivery.", "Periksa tujuan, status, dan pesan percobaan terakhir.", "Gunakan Retry jika tersedia setelah penyebab kegagalan sudah ditangani."], "Delivery Status", "Hasil pengiriman ke tujuan integrasi.", "Tinjau pesan percobaan sebelum mengulang.", "Failed"),
        Integration("webhook", "Memeriksa Webhook", "Tinjau tujuan dan status webhook.",
            ["Buka daftar Webhook dan pilih entri yang akan diperiksa.", "Periksa tujuan, event yang terkait, dan status konfigurasi.", "Gunakan Delivery untuk melihat hasil pengiriman ke tujuan tersebut."], "Endpoint / Event", "Tujuan HTTP dan kejadian pemicu.", "Cocokkan dengan konfigurasi integrasi yang disetujui.", "Endpoint penerima event ERP"),
        Integration("api-client", "Memeriksa API Client", "Tinjau identitas dan cakupan akses aplikasi terhubung.",
            ["Buka API Client dan cari aplikasi yang terhubung.", "Periksa status dan cakupan akses yang ditampilkan pada detail.", "Cocokkan cakupan dengan kebutuhan integrasi sebelum mengubah konfigurasi yang tersedia."], "Client / Scope", "Identitas aplikasi dan batas aksesnya.", "Gunakan cakupan yang sesuai fungsi aplikasi.", "Akses baca sesuai kebutuhan integrasi"),
        new("tasks", "Membuat, Menugaskan, dan Menyelesaikan Task", "Catat pekerjaan, pelaksana, checklist, dan hasil penyelesaian.",
            "~/Tasks/Index", [new("tasks", "Daftar Task untuk membuka pekerjaan dan progresnya.", "operations")],
            [
                "Buka Task dan pilih Tambah. Isi judul dan deskripsi yang menjelaskan hasil yang diharapkan. Pilih prioritas, tanggal mulai, dan tenggat bila diperlukan.",
                "Pilih pelaksana. Tambahkan checklist untuk pekerjaan yang perlu diperiksa satu per satu. Tandai item wajib serta pilih pelaksana dan tenggat per item jika diperlukan.",
                "Simpan lalu buka Task. Gunakan Overview untuk memeriksa status, Checklist untuk mencatat progres, dan Assignee untuk melihat pihak yang ditugaskan.",
                "Klik Start saat pekerjaan dimulai jika tindakan tersedia. Gunakan Komentar untuk pembaruan dan Attachment untuk bukti atau dokumen pendukung.",
                "Selesaikan checklist wajib lalu klik Complete dan periksa status akhir. Jika pekerjaan dibatalkan, gunakan Cancel bila tersedia dan periksa hasilnya pada detail."
            ], "Operasional",
            [
                new("Judul / Deskripsi", "Identitas pekerjaan dan hasil yang diharapkan.", "Gunakan judul yang spesifik agar mudah dicari.", "Verifikasi barang diterima"),
                new("Assignee / Due Date", "Pelaksana dan batas waktu tugas.", "Pilih pelaksana dan tenggat sesuai penugasan.", "Staf gudang / 16 November"),
                new("Checklist / Required", "Langkah yang harus diperiksa dan item wajib.", "Selesaikan item wajib sebelum menutup tugas.", "Cocokkan serial dengan dokumen penerimaan")
            ]),
        Entry("approval-inbox", "Operasional", "Memproses Approval Inbox", "~/Workflow/Inbox", "inbox", "Tinjau dokumen yang menunggu keputusan Anda.",
            ["Buka Approval Inbox dan pilih permintaan tertunda.", "Buka dokumen sumber dan periksa isi, alasan pengajuan, serta informasi pendukung.", "Gunakan tindakan keputusan yang tersedia, isi alasan jika diminta, lalu periksa hasil pada riwayat."], "Decision / Reason", "Keputusan dan catatan untuk pengaju.", "Isi alasan jika diminta oleh tindakan.", "Minta revisi kuantitas"),
        Entry("delivery-order", "Sales Order", "Menelusuri Delivery Order atau Surat Jalan", "~/SalesOrders/Index", "delivery", "Cari dokumen pengiriman dari pesanan penjualan.",
            ["Buka Sales Order dan pilih tab Delivery Order.", "Cocokkan nomor dan status surat jalan dengan pengiriman fisik.", "Periksa tab Goods Issue dan Line untuk membandingkan barang yang keluar dengan pesanan."], "Delivery Order", "Dokumen pengiriman terkait pesanan.", "Cocokkan nomor surat jalan dengan pesanan sumber.", "Nomor surat jalan pelanggan"),
        Entry("advance", "Finance", "Mengalokasikan Uang Muka", "~/Payments/Advances", "payment", "Gunakan saldo uang muka untuk menyelesaikan tagihan yang memenuhi syarat.",
            ["Buka Advances dan pilih saldo uang muka yang sesuai.", "Pilih tagihan tujuan dan isi nilai alokasi sesuai saldo yang tersedia.", "Periksa sisa saldo dan riwayat alokasi. Gunakan Cancel Application jika alokasi perlu dibatalkan dan tindakan tersedia."], "Application Amount", "Nilai uang muka yang dialokasikan.", "Gunakan nilai dalam batas saldo dan tagihan tujuan.", "500000 IDR"),
        Entry("giro", "Finance", "Mencatat Giro pada Payment", "~/Payments/Index?type=payment", "payment", "Catat instrumen giro dan pantau statusnya.",
            ["Buka Payment terkait dan masuk ke detail instrumen.", "Gunakan Tambah Giro dan lengkapi data instrumen sesuai dokumen bank.", "Simpan dan perbarui status instrumen melalui tindakan yang tersedia ketika proses bank berubah."], "Instrument Status", "Tahap pemrosesan giro.", "Pilih status sesuai bukti bank.", "Status sesuai hasil kliring"),
        Entry("withholding", "Finance", "Mencatat Pajak Potong pada Payment", "~/Payments/Index?type=payment", "payment", "Catat penilaian pajak potong pada alokasi pembayaran.",
            ["Buka Payment lalu gunakan Pajak potong jika tersedia.", "Pilih alokasi terkait dan isi data penilaian sesuai bukti transaksi.", "Periksa hasil dan dokumen bukti potong. Gunakan tindakan sertifikat atau unduh BPPU untuk pemeriksaan bila tersedia."], "Allocation / Evidence", "Baris pembayaran dan dokumen pendukung penilaian.", "Cocokkan dengan alokasi yang dikenai pajak potong.", "Alokasi ke invoice pemasok")
    ];

    private static ProductGuide Inventory(string type, string title, string description, string first, string second, string third,
        string field, string meaning, string rule, string example) =>
        Entry($"inventory-{type}", "Inventory", title, $"~/Inventory/Index?type={type}", "inventory", description,
            [$"Buka menu Inventory → {InventoryLabel(type)}.", first, second, third], field, meaning, rule, example);

    private static string InventoryLabel(string type) => type switch
    {
        "stock" => "Stock Balance", "lot-serial" => "Lot & Serial", "ledger" => "Stock Ledger",
        "reservation" => "Reservation", "transfer" => "Transfer", "adjustment" => "Adjustment",
        "stock-count" => "Stock Count", _ => "Reorder Policy"
    };

    private static ProductGuide Report(string id, string title, string url, string image, string description,
        IReadOnlyList<string> steps, string field, string meaning, string rule, string example) =>
        Entry($"reports-{id}", "Reports", title, url, image, description, steps, field, meaning, rule, example);

    private static ProductGuide Integration(string type, string title, string description, IReadOnlyList<string> steps,
        string field, string meaning, string rule, string example) =>
        Entry($"integrations-{type}", "Integrations", title, $"~/Integrations/Index?type={type}", "integrations",
            description, steps, field, meaning, rule, example);

    private static ProductGuide Entry(string id, string group, string title, string url, string image, string description,
        IReadOnlyList<string> steps, string field, string meaning, string rule, string example) =>
        new($"ops-{id}", title, description, url,
            [new(image, $"Tampilan awal modul {group} di ERP.")], steps, group,
            [new(field, meaning, rule, example)], "operations");
}
