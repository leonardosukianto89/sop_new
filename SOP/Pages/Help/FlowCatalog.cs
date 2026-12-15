namespace SOP.Pages.Help;

internal static class FlowCatalog
{
    public static IReadOnlyList<HelpFlow> All { get; } =
    [
        new("sales", "CRM & Sales", "Prospek sampai pembayaran pelanggan", "Ikuti penjualan dari Lead hingga piutang dilunasi.", [
            new("Lead", "Sales", "Prospek terkualifikasi", "Buat Lead, lengkapi kontak dan kebutuhan, lalu kualifikasi dan konversi prospek yang siap ditindaklanjuti.", "lead-convert"),
            new("Opportunity", "Sales", "Peluang tercatat", "Buka Opportunity hasil konversi atau buat langsung untuk customer aktif. Isi owner, tahap, nilai perkiraan dan tanggal target.", "crm-opportunity-documents"),
            new("Quotation", "Sales / Approver", "Penawaran diterima", "Tambahkan produk, harga, pajak dan masa berlaku. Ajukan persetujuan bila berlaku dan catat penerimaan customer sebelum membuat Sales Order.", "sales-quotation"),
            new("Sales Order", "Sales / Approver", "Pesanan siap dipenuhi", "Buat dari Quotation yang diterima. Periksa kuantitas, gudang dan tanggal, setujui sesuai workflow lalu reservasi stok yang tersedia.", "sales-order"),
            new("Pengeluaran & Pengiriman", "Gudang", "Barang keluar dan pengiriman tercatat", "Gunakan Goods Issue dari Sales Order untuk posting kuantitas dan serial yang benar. Gunakan Delivery Order untuk mencatat pengiriman dan pantau status di dokumen sumber.", "crm-goods-issue-menu"),
            new("Sales Invoice", "Finance", "Piutang dan jurnal", "Pilih pesanan atau baris yang siap ditagih, periksa tanggal dan jatuh tempo, lalu setujui invoice.", "sales-invoice"),
            new("Payment", "Finance", "Piutang dilunasi", "Buat penerimaan, pilih customer dan akun kas/bank, alokasikan ke invoice terbuka, lalu posting dan cek sisa piutang.", "finance-settlement")
        ]),
        new("sales-direct", "CRM & Sales", "Penjualan langsung", "Mulai dari Quotation, Sales Order, atau Sales Invoice sesuai dokumen yang sudah dimiliki.", [
            new("Pilih titik awal", "Sales", "Dokumen penjualan mandiri", "Buat Quotation langsung untuk penawaran tanpa Opportunity. Jika sudah ada pesanan, buka Tambah Sales Order tanpa memilih Quotation. Untuk penjualan langsung yang siap ditagih, buka Tambah Sales Invoice tanpa Sales Order."),
            new("Isi detail", "Sales", "Harga dan item tercatat", "Pilih customer, cabang, mata uang dan produk. Pada transaksi stok, periksa gudang, kuantitas dan identitas unit."),
            new("Selesaikan transaksi", "Sales / Finance", "Pesanan dipenuhi atau invoice disetujui", "Lanjutkan sesuai dokumen yang dibuat. Untuk invoice langsung, periksa pilihan terkait stok sebelum persetujuan dan catat penerimaan atas piutang yang terbentuk.")
        ]),
        new("delivery-direct", "CRM & Sales", "Surat jalan dan pengeluaran langsung", "Catat pengiriman atau pengeluaran barang tanpa Sales Order.", [
            new("Delivery Order", "Sales / Gudang", "Surat jalan siap", "Dari Delivery Order klik Buat Delivery Order. Isi customer, cabang, tanggal dan item, lalu simpan dan cetak bila perlu.", "crm-delivery-standalone"),
            new("Goods Issue", "Gudang", "Stok keluar", "Untuk pengeluaran mandiri, pilih Buat Goods Issue Langsung. Pilih gudang, produk dan kuantitas, isi serial atau lot bila diperlukan, lalu posting. Gunakan jalur bersumber untuk memperbarui pemenuhan dokumen terkait.", "standalone-issue")
        ]),
        new("customer-return", "CRM & Sales", "Retur pelanggan dan kredit", "Terima barang kembali dan gunakan nota kredit untuk mengurangi tagihan pelanggan.", [
            new("Customer Return", "Sales / Gudang", "Barang diterima kembali", "Buat retur dari invoice dan pilih item yang dikembalikan. Jika invoice sumber tidak tersedia, pilih Buat Langsung dan isi customer, gudang, alasan, kuantitas, biaya stok dan nilai kredit.", "standalone-customer-return"),
            new("Posting", "Gudang / Finance", "Stok dan kredit diperbarui", "Cocokkan kondisi dan identitas barang dengan unit fisik. Posting dan periksa kuantitas stok serta saldo nota kredit."),
            new("Alokasi kredit", "Finance", "Piutang berkurang", "Dari detail retur pilih tagihan customer yang masih terbuka. Masukkan tanggal dan nilai potongan sesuai sisa nota kredit serta saldo tagihan.")
        ]),
        new("sales-purchasing", "CRM & Sales / Purchasing", "Memenuhi pesanan dengan pembelian ke supplier", "Telusuri kebutuhan stok dari Sales Order sampai barang siap dikirim ke customer.", [
            new("Sales Order", "Sales", "Kebutuhan barang teridentifikasi", "Buka Sales Order dan bandingkan jumlah pesanan dengan stok tersedia di gudang. Catat produk yang perlu dibeli."),
            new("Purchase Request", "Purchasing", "Kebutuhan terhubung ke penjualan", "Buat PR untuk jumlah yang kurang. Isi relasi Sales Order saat tersedia agar dokumen pembelian dapat ditelusuri dari penjualan."),
            new("PO & Receipt", "Purchasing / Gudang", "Barang dari supplier diterima", "Proses PR melalui RFQ bila diperlukan atau buat PO. Terima barang dari PO, verifikasi jumlah dan serial, lalu posting."),
            new("Pemenuhan", "Sales / Gudang", "Barang siap dikirim", "Periksa relasi PR, PO dan Goods Receipt dari dokumen penjualan. Setelah stok tersedia, reservasi lalu proses Goods Issue dan Delivery Order sesuai pesanan.", "crm-opportunity-documents")
        ]),
        new("purchase", "Purchasing", "Permintaan pembelian sampai pembayaran supplier", "Ajukan kebutuhan, pesan barang, terima, cocokkan tagihan, lalu bayar.", [
            new("Purchase Request", "Pemohon / Approver", "Kebutuhan disetujui", "Buat PR, isi item dan tanggal kebutuhan lalu ajukan. Setelah disetujui, pilih jalur RFQ jika perlu membandingkan pemasok atau buat PO dari PR."),
            new("Purchase Order", "Purchasing / Approver", "Pesanan supplier disetujui", "Pilih supplier, gudang, harga dan termin. Periksa sisa kuantitas PR dan selesaikan persetujuan PO."),
            new("Purchase Receipt", "Gudang", "Barang baik masuk stok", "Buat receipt dari PO. Catat jumlah baik dan ditolak, serta serial atau lot untuk produk yang memerlukannya. Posting penerimaan sesuai barang fisik."),
            new("Supplier Invoice", "Finance / Approver", "Utang terbentuk", "Input nomor invoice supplier dan tanggal jatuh tempo. Periksa pencocokan PO, receipt dan invoice. Selesaikan variance sebelum persetujuan."),
            new("Payment", "Finance", "Utang dilunasi", "Buat pembayaran keluar, pilih supplier serta kas/bank, alokasikan ke invoice terbuka dan posting.")
        ]),
        new("rfq", "Purchasing", "RFQ dan pemilihan supplier per item", "Bandingkan penawaran lalu bagi pesanan sesuai pemenang tiap item.", [
            new("PR disetujui", "Pemohon / Approver", "Baris siap sourcing", "Pilih baris PR Approved atau Partially Sourced yang masih memiliki sisa kuantitas."),
            new("RFQ", "Purchasing", "Permintaan penawaran terbit", "Buat RFQ dari baris PR. Tetapkan tenggat dan supplier undangan, periksa tab Item lalu terbitkan."),
            new("Supplier Bid", "Purchasing", "Penawaran per item tercatat", "Catat respons tiap supplier. Di Supplier Bid List, buka penawaran dan periksa harga, jumlah, spesifikasi dan lead time setiap item."),
            new("Pemenang", "Purchasing / Approver", "Alokasi disetujui", "Tentukan supplier dan kuantitas per item. Ajukan keputusan dan periksa sisa jumlah jika hanya sebagian yang dialokasikan."),
            new("Purchase Order", "Purchasing", "PO sesuai supplier pemenang", "Buat PO dari alokasi yang telah disetujui. Periksa setiap PO agar item dan kuantitas sesuai keputusan.")
        ]),
        new("purchase-direct", "Purchasing", "Pembelian dan penerimaan langsung", "Mulai dari PO, receipt, atau tagihan sesuai kebutuhan.", [
            new("PO langsung", "Purchasing", "Draft PO tanpa PR", "Buat Purchase Order dari daftar. Isi header, simpan draft, tambahkan item dari tab Line Item dan ajukan sesuai alur."),
            new("Receipt langsung", "Gudang", "Penerimaan tanpa PO", "Pilih Buat Langsung, supplier, cabang dan gudang. Isi jumlah total, jumlah ditolak, biaya stok serta serial atau lot, lalu posting.", "standalone-receipt"),
            new("Invoice langsung", "Finance / Approver", "Utang per nomor tagihan", "Pilih Buat Langsung, input satu nomor tagihan beserta baris dan jatuh tempo, lalu setujui. Ulangi untuk nomor tagihan berikutnya.", "standalone-invoice")
        ]),
        new("supplier-return", "Purchasing", "Retur barang ke supplier", "Keluarkan stok yang diretur dan gunakan nota debit untuk mengurangi utang.", [
            new("Supplier Return", "Purchasing / Gudang", "Barang retur teridentifikasi", "Pilih invoice sumber atau gunakan Buat Langsung. Isi supplier, gudang, alasan, kuantitas, nilai kredit dan identitas unit.", "standalone-supplier-return"),
            new("Posting", "Gudang / Finance", "Stok keluar dan nota debit terbentuk", "Cek saldo dan unit fisik, lalu posting. Buka detail dan periksa saldo kredit."),
            new("Alokasi", "Finance", "Utang supplier berkurang", "Pilih invoice terbuka milik supplier yang sama dan terapkan potongan hingga batas saldo kredit serta utang.")
        ]),
        new("supplier-refund", "Purchasing", "Koreksi harga supplier", "Catat klaim selisih harga dan gunakan saldo klaim untuk memotong tagihan.", [
            new("Pilih sumber", "Purchasing", "Baris yang dikoreksi terpilih", "Buat refund dari receipt bila memakai alur berbasis penerimaan. Untuk alur dari invoice, pilih baris invoice disetujui dari supplier, cabang dan mata uang yang sama.", "standalone-refund"),
            new("Hitung klaim", "Purchasing", "Selisih harga tercatat", "Isi kuantitas dan harga baru yang lebih rendah. Periksa nilai klaim dan simpan."),
            new("Potong invoice", "Finance", "Sisa klaim dan utang diperbarui", "Pilih tagihan terbuka, isi tanggal serta jumlah potongan. Ulangi pada invoice lain bila masih ada saldo klaim.")
        ]),
        new("service", "Service", "Penanganan Service Case", "Ubah keluhan atau permintaan layanan menjadi pekerjaan yang bisa ditugaskan dan dipantau.", [
            new("Service Case", "Service Desk", "Keluhan atau permintaan tercatat", "Buat Case untuk customer. Isi subjek, deskripsi, prioritas, owner serta target penyelesaian."),
            new("Work Order", "Koordinator Service", "Pekerjaan dijadwalkan", "Dari Case buat Work Order. Isi jenis pekerjaan, penanggung jawab, jadwal dan lokasi. Tambahkan kebutuhan pada Work Order Line Item."),
            new("Service Assignment", "Koordinator / Teknisi", "Teknisi ditugaskan", "Buat assignment dari Work Order, pilih teknisi dan jadwal, lalu perbarui status setelah pekerjaan dimulai."),
            new("Penyelesaian", "Teknisi / Service Desk", "Hasil pekerjaan tercatat", "Catat hasil dan material yang dipakai bila ada. Selesaikan assignment dan Work Order, lalu tutup Case setelah semua pekerjaan terkait diperiksa.")
        ]),
        new("service-material", "Service", "Pemakaian material Work Order", "Catat suku cadang yang dipakai teknisi dan biaya aktual pekerjaan.", [
            new("Kebutuhan material", "Koordinator Service", "Produk dan jumlah direncanakan", "Pada Work Order, tambahkan line item material dan pilih produk yang akan dipakai."),
            new("Posting material", "Gudang / Teknisi", "Stok keluar dan biaya tercatat", "Buka baris material dan gunakan tindakan posting yang tersedia. Pilih lokasi serta unit yang sesuai dan periksa biaya aktual pada Work Order.")
        ]),
        new("inventory-transfer", "Inventory", "Transfer stok antar gudang", "Ikuti barang dari gudang asal sampai diterima di tujuan.", [
            new("Buat Transfer", "Gudang asal", "Barang pindah terdaftar", "Isi gudang asal dan tujuan, produk, jumlah, serta identitas lot atau serial jika dibutuhkan.", "inventory-transfer"),
            new("Ship", "Gudang asal", "Barang dalam perjalanan", "Cocokkan barang fisik, lalu jalankan Ship Transfer pada dokumen."),
            new("Receive", "Gudang tujuan", "Barang diterima", "Buka transfer yang sama, cocokkan barang yang tiba, jalankan Receive Transfer dan periksa saldo serta ledger.")
        ]),
        new("inventory-count", "Inventory", "Hitung fisik dan koreksi stok", "Verifikasi selisih stok dan posting perubahan berdasarkan hasil pemeriksaan.", [
            new("Stock Count", "Gudang", "Hasil hitung fisik tercatat", "Buat Stock Count per gudang, masukkan hasil hitung dan serial atau lot jika diperlukan. Jalankan Recount bila ada selisih yang perlu dicek.", "inventory-stock-count"),
            new("Posting hasil", "Gudang / Approver", "Saldo sesuai hasil hitung", "Periksa selisih, lengkapi persetujuan sesuai akses, lalu posting Stock Count."),
            new("Adjustment terpisah", "Gudang / Approver", "Koreksi dengan alasan tercatat", "Untuk koreksi di luar Stock Count, buat Adjustment dengan alasan, jumlah, dan lampiran bila diminta. Submit, Approve, lalu Post sesuai status. Periksa Stock Ledger.", "inventory-adjustment")
        ]),
        new("inventory-trace", "Inventory", "Reservasi dan penelusuran stok", "Periksa stok tersedia, cadangkan barang, dan telusuri pergerakannya.", [
            new("Stock Balance", "Gudang / Sales", "Saldo tersedia diketahui", "Cocokkan On Hand, Reserved dan Available berdasarkan produk dan gudang.", "inventory-stock"),
            new("Reservation", "Gudang / Sales", "Stok dicadangkan", "Buat reservasi manual dengan referensi kebutuhan, atau reservasi dari Sales Order. Lepaskan melalui alur yang sama bila kebutuhan batal.", "inventory-reservation"),
            new("Unit & Ledger", "Gudang", "Lokasi dan histori terverifikasi", "Cari lot atau serial untuk melihat status dan lokasi. Gunakan Stock Ledger untuk menelusuri tanggal, kuantitas dan dokumen yang mengubah stok.", "inventory-ledger")
        ]),
        new("finance-payment", "Finance", "Pelunasan penuh, sebagian, atau beberapa invoice", "Catat dana masuk atau keluar dan cocokkan saldo tagihan setelah posting.", [
            new("Open Item", "Finance", "Tagihan dan saldo diketahui", "Filter piutang atau utang berdasarkan partner, mata uang dan tanggal. Catat sisa tagihan yang akan dialokasikan."),
            new("Payment & Allocation", "Finance", "Dana dialokasikan", "Buat Inbound atau Outbound, isi akun kas/bank dan nominal. Tambahkan satu baris Allocation untuk tiap invoice sesuai saldo dan bukti bayar.", "finance-settlement"),
            new("Posting", "Approver / Finance", "Saldo tagihan diperbarui", "Selesaikan persetujuan, posting, lalu cek kembali Open Item. Jika salah alokasi pada Payment Posted, gunakan reversal dan buat pengganti bila perlu.", "finance-payment-correction")
        ]),
        new("finance-advance", "Finance", "Titipan, pemakaian, dan pengembalian dana", "Terima atau bayar uang muka sebelum invoice tersedia, lalu gunakan saldo yang terbentuk.", [
            new("Advance", "Finance", "Saldo titipan terbentuk", "Buat Payment Advance, pilih pihak Customer atau Supplier dan akun kas/bank. Posting setelah persetujuan."),
            new("Pakai saldo", "Finance", "Invoice terpotong", "Buka Advances, pilih saldo dan tagihan yang cocok, masukkan jumlah, lalu periksa sisa saldo."),
            new("Refund", "Finance", "Sisa dana dikembalikan", "Bila dana dikembalikan, buat Payment Refund, pilih pihak yang sesuai, dan alokasikan seluruh nominal ke kredit, retur, atau titipan yang memenuhi syarat sebelum posting.")
        ]),
        new("finance-cash", "Finance", "Kas besar, kas kecil, dan rekonsiliasi", "Siapkan akun kas dan catat perpindahan dana sampai saldo cocok dengan bukti.", [
            new("Akun kas", "Finance / Admin", "Kas besar dan kecil terpisah", "Siapkan akun Finance yang sesuai untuk masing-masing kas, lalu pastikan akun yang diperlukan tersedia pada transaksi.", "finance-cash"),
            new("Mutasi", "Finance", "Dana tercatat di akun tujuan", "Untuk pengisian kas kecil, catat perpindahan dari kas besar ke kas kecil. Catat pengeluaran menurut bukti dan akun biaya yang sesuai."),
            new("Pencocokan", "Finance", "Selisih teridentifikasi", "Bandingkan buku besar dengan kas fisik atau rekening koran pada tanggal sama. Telusuri transaksi tertunda atau salah akun dan verifikasi koreksi.", "finance-cash-reconciliation")
        ]),
        new("finance-close", "Finance", "Jurnal penyesuaian dan tutup buku", "Periksa jurnal, saldo dan kesiapan periode sebelum mengunci posting.", [
            new("Rekonsiliasi", "Finance", "Saldo dan dokumen diperiksa", "Cocokkan kas, bank, piutang, utang dan transaksi yang belum diposting. Jalankan Trial Balance pada periode yang sama.", "finance-report-review"),
            new("Penyesuaian", "Finance / Approver", "Jurnal penyesuaian terposting", "Catat penyesuaian dengan referensi bukti, tanggal periode terbuka, dan debit serta kredit yang seimbang. Gunakan alur persetujuan sebelum posting.", "finance-adjustment"),
            new("Tutup periode", "Finance", "Posting dibatasi sesuai status periode", "Tinjau Closing Task dan Module Lock di Fiscal Calendar, lalu tutup periode sesuai hak akses dan cek ulang status modul.", "finance-month-end")
        ]),
        new("finance-accrual", "Finance", "Biaya dibayar di muka dan akrual", "Tempatkan beban di periode yang sesuai.", [
            new("Jurnal awal", "Finance", "Aset dibayar di muka atau utang akrual tercatat", "Gunakan General Journal untuk mencatat pembayaran di muka atau biaya yang sudah terjadi tetapi belum ditagih.", "finance-prepaid-accrual"),
            new("Pengakuan periodik", "Finance", "Beban masuk periode manfaat", "Posting pengakuan bertahap sesuai periode. Untuk jurnal berulang, siapkan Journal Schedule jika dipakai."),
            new("Penyelesaian", "Finance", "Saldo akrual atau aset diperbarui", "Saat invoice atau akhir masa manfaat tiba, periksa saldo dan selesaikan akrual sesuai prosedur agar beban tidak tercatat dua kali.")
        ]),
        new("finance-instruments", "Finance", "Pembayaran dengan giro dan pajak potong", "Lengkapi pembayaran dengan instrumen bank atau bukti potong bila transaksi memerlukannya.", [
            new("Payment", "Finance", "Pembayaran dan tagihan tercatat", "Buat Payment dan isi alokasi yang sesuai. Pilih metode pembayaran berdasarkan bukti transaksi."),
            new("Pajak potong", "Finance", "Nilai pembayaran bersih diketahui", "Pada Payment Draft, pilih alokasi yang dikenai pajak, masukkan penilaian, lalu periksa bukti potong dan nilai pembayaran bersih. Contoh, alokasi Rp100.000 dengan pajak Rp2.000 menghasilkan pembayaran bersih Rp98.000."),
            new("Instrumen giro", "Finance", "Total giro aktif sesuai nilai bersih", "Jika memakai giro, tambahkan instrumen sebesar pembayaran bersih. Jika sebelumnya giro dicatat sebesar nilai bruto, batalkan instrumen tersebut dengan alasan dan tambahkan giro penggantinya."),
            new("Persetujuan dan kliring", "Finance / Approver", "Payment disetujui dan giro cair", "Submit Payment dan minta approver yang ditugaskan menyetujuinya. Perbarui status giro menjadi Deposited lalu Cleared sesuai bukti bank."),
            new("Posting", "Finance", "Jurnal dan saldo tagihan diperbarui", "Klik Post setelah Payment Approved dan semua giro aktif Cleared. Periksa jurnal kas, jurnal pajak potong, dan saldo invoice. Pada contoh ini, saldo invoice berkurang Rp100.000 dengan kas Rp98.000 dan pajak potong Rp2.000.")
        ]),
        new("reporting", "Reporting", "Definisi, jadwal, dan hasil laporan", "Siapkan laporan yang bisa dipakai ulang dan pantau eksekusinya.", [
            new("Report Definition", "Analis / Admin", "Dataset dan kolom siap", "Pilih dataset, kolom dan filter. Periksa Preview atau Test sebelum Publish."),
            new("Saved View / Dashboard", "Analis", "Tampilan rutin tersimpan", "Jalankan laporan dengan filter yang diperlukan, lalu simpan tampilan atau gunakan dashboard untuk memantau beberapa hasil."),
            new("Schedule", "Analis / Admin", "Laporan dijadwalkan", "Atur waktu dan tujuan pengiriman. Periksa riwayat eksekusi, parameter, keluaran, serta pesan kegagalan bila ada.")
        ]),
        new("approval", "Operasional", "Persetujuan dokumen", "Hubungkan pengajuan transaksi dengan keputusan dan riwayat persetujuan.", [
            new("Konfigurasi", "Admin", "Workflow dan approver siap", "Buat definisi workflow untuk resource yang sesuai. Atur tahap dan approver, uji, lalu publikasikan versi."),
            new("Pengajuan", "Pemohon", "Dokumen menunggu keputusan", "Lengkapi dokumen dan kirim lewat Submit. Periksa status atau instance setelah pengajuan."),
            new("Approval Inbox", "Approver", "Keputusan tercatat", "Buka item tertunda, tinjau dokumen sumber, pilih keputusan yang tersedia dan isi alasan bila diminta. Cek hasil pada dokumen.", "approval-inbox")
        ]),
        new("tasks", "Operasional", "Penugasan dan penyelesaian tugas", "Catat tanggung jawab dan cek progres hingga pekerjaan selesai.", [
            new("Task", "Koordinator", "Tugas memiliki pelaksana", "Buat Task manual atau buka tugas dari dokumen terkait. Isi penanggung jawab, tenggat dan checklist."),
            new("Pelaksanaan", "Pelaksana", "Progres dan hasil tercatat", "Mulai tugas, lengkapi checklist dan catat hasil. Gunakan Complete setelah semua pekerjaan yang diperlukan selesai.")
        ]),
        new("product-setup", "Master Data", "Menyiapkan produk untuk pembelian dan penjualan", "Lengkapi referensi, tracking, harga dan lokasi sebelum memakai produk pada transaksi.", [
            new("Referensi produk", "Admin Master Data", "Kategori dan satuan tersedia", "Siapkan kategori, merek, jenis produk dan Unit of Measure yang akan dipakai.", "category"),
            new("Master Product", "Admin Master Data", "Produk siap dikonfigurasi", "Buat produk, tentukan satuan default, tracking dan status dapat dijual, dibeli atau disimpan sesuai kebutuhan.", "product-update"),
            new("Supplier, harga & gudang", "Purchasing / Sales / Gudang", "Produk siap dipakai di transaksi", "Isi supplier, lokasi default di gudang, identifier dan konversi satuan bila perlu. Atur harga di Sales atau Purchase Price List dan Reorder Policy jika digunakan.", "reorder")
        ]),
        new("access-setup", "Access & Configuration", "Menyiapkan akses pengguna", "Tetapkan hak tindakan dan cakupan data sesuai tugas pengguna.", [
            new("Role & Permission", "Admin", "Hak modul ditetapkan", "Buat atau pilih role dan atur izin View, Create, Edit, Approve atau Post sesuai kebutuhan."),
            new("User & Scope", "Admin", "Pengguna mendapat cakupan kerja", "Pasangkan role ke user. Atur perusahaan, cabang, gudang atau cakupan lain sesuai penugasan."),
            new("Verifikasi", "Admin / Pengguna", "Akses sesuai tanggung jawab", "Periksa menu, transaksi yang terlihat, dan tombol tindakan pada akun pengguna dengan cakupan yang ditetapkan.")
        ]),
        new("forms-setup", "Access & Configuration", "Menambah field dan menerbitkan konfigurasi form", "Siapkan field tambahan lalu periksa dan terbitkan aturan form.", [
            new("Custom Field", "Admin", "Field tambahan tersedia", "Pilih resource, isi kode, label, tipe dan validasi input. Simpan definisi field."),
            new("Form Configuration", "Admin", "Aturan form diuji", "Buat atau revisi konfigurasi form, atur visibilitas dan kewajiban field, lalu periksa Preview dan Test."),
            new("Publish", "Admin", "Form aktif diperbarui", "Terbitkan versi yang sudah diperiksa. Buka form transaksi untuk memastikan aturan bekerja sesuai konfigurasi.")
        ]),
        new("integration", "Integration", "Menelusuri event integrasi", "Periksa pengiriman event dan histori pemrosesan integrasi.", [
            new("Outbox", "Admin Integrasi", "Event sumber ditemukan", "Cari event berdasarkan resource, dokumen atau waktu. Periksa status dan identitas referensi."),
            new("Pemrosesan", "Admin Integrasi", "Hasil pengiriman diketahui", "Buka detail event atau riwayat pengiriman. Cocokkan pesan kegagalan dan gunakan tindakan ulang jika tersedia setelah masalah diperbaiki.")
        ])
    ];
}
