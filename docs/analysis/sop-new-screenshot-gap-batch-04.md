# Analisis SOP NEW — Batch 04: Grafik/Tabel dan Utility

Tanggal: 28 Oktober 2026. Lanjutan [Batch 03](sop-new-screenshot-gap-batch-03.md). Batch ini mencakup lima lampiran: Grafik/Tabel, Utility utama, dua salinan identik panel Transaksi Dibatalkan/Diubah, serta Cek Status/Jumlah IMEI. Hash kedua salinan panel audit sama; menu dihitung sekali. Pada akhir batch ini: 21 lampiran, 20 gambar unik. Rekap terbaru ada pada [daftar kumulatif](README.md).

**[T]** = menu terlihat; **[U]** = kandidat field, rumus atau perilaku yang diusulkan. Tidak ada screenshot form/hasil dari menu batch ini. Status berdasarkan source code yang diperiksa, belum UAT. Tidak ada proses verifikasi, recalculation, pembatalan, atau perubahan database yang dijalankan.

## A. Lima belas laporan Grafik / Tabel

Nama di kolom kedua **[T]**; dimensi/kolom/rumus pada kolom terakhir **[U]**. Seluruhnya **Parsial**: sumber domain/metadata tersedia, tetapi paket analytics dan query agregasi/ranking/visualisasi khusus belum ditemukan.

| ID | Nama menu | Kandidat field, parameter dan hal yang perlu dipastikan |
| --- | --- | --- |
| RG01 | Ranking Penjualan Barang | Periode, produk/customer/salesman atau dimensi terpilih, qty/net sales, urutan, top-N, kontribusi. Basis ranking belum terlihat. |
| RG02 | Ranking Piutang Customer | Cutoff, customer, currency, outstanding, overdue, peringkat; saldo historis dari AR. |
| RG03 | Ranking Pembayaran Customer | Periode, customer, payment/allocation, nominal diterima, ranking; tentukan tanggal transaksi/value date/cair. |
| RG04 | Komposisi Ageing Schedule Piutang | Cutoff, bucket umur, outstanding AR, persen kontribusi; definisi umur/bucket belum terlihat. |
| RG05 | Analisa Penjualan ( Bulanan / Mingguan ) | Periode, interval bulan/minggu, sales/retur/netto, qty/nilai, perubahan antarkurun. Definisi awal minggu dan periode pembanding perlu ditentukan. |
| RG06 | Ranking Pembelian Barang | Periode, produk/supplier, qty/nilai pembelian, ranking/kontribusi; basis PO/receipt/invoice perlu dipilih. |
| RG07 | Ranking Hutang Supplier | Cutoff, supplier, currency, outstanding/overdue AP dan ranking. |
| RG08 | Ranking Pembayaran Supplier | Periode, supplier, payment/allocation, nominal keluar, ranking; tentukan basis pencairan giro. |
| RG09 | Komposisi Ageing Schedule Hutang | Cutoff, bucket umur, outstanding AP, persentase. |
| RG10 | Analisa Pembelian Barang ( Bulanan ) | Bulan, produk/supplier, qty/nilai pembelian, refund/retur bila termasuk, pembanding. |
| RG11 | Ranking Persediaan Barang | Cutoff, produk/gudang, saldo qty/nilai, umur, ranking. Tidak diasumsikan ranking berdasarkan qty saja. |
| RG12 | Ranking Cost - Revenue Gabungan | Periode, dimensi produk/partner/cabang, revenue, cost/HPP, selisih atau margin, ranking. Arti Gabungan dan cakupan biaya belum terlihat. |
| RG13 | Ranking Cost - Revenue Khusus HP | Seperti RG12 dengan scope HP yang disepakati; jangan menganggap semua produk serial otomatis HP. |
| RG14 | Komposisi Ageing Hutang - Piutang | Cutoff, bucket, nilai AR dan AP, currency, kontribusi; tampilkan kedua posisi dengan definisi yang konsisten. |
| RG15 | Analisa Penjualan Barang ( Harian ) | Tanggal, qty/sales/retur/net sales, cabang/salesman/produk dan pembanding. Penjualan harian berbeda dari penerimaan kas harian. |

SOP NEW mempunyai `VisualizationJson`, Dashboard dan widget type Chart. UI yang diperiksa menampilkan metadata/widget list dan hasil report tabel; belum ditemukan renderer analytics khusus untuk menu di atas. Fondasi cost layer/allocation dan jurnal sudah ada, sehingga cost/revenue tidak dinyatakan sebagai tidak mempunyai sumber sama sekali.

Lima belas entri ini menambah inventaris laporan dari 88 menjadi **103 entri submenu pada delapan kelompok Report**. Rincian Kwitansi/Faktur dan Cost Revenue sebagai kelompok terpisah masih belum dikirim; dua ranking cost/revenue pada Grafik/Tabel tidak otomatis merupakan isi kelompok Cost Revenue.

## B. Delapan menu utama Utility

| ID | Menu [T] | Status SOP NEW | Kandidat field/proses [U] |
| --- | --- | --- | --- |
| U01 | User Maintenance | Ada | User, username/email, nama, aktif/status, role/primary role, branch/warehouse default, scope, session, undangan/reset. Form lama belum terlihat; jangan membuat modul user duplikat. |
| U02 | Change Password | Ada | Password saat ini, password baru, konfirmasi. Form Profile dan ChangePasswordAsync tersedia. |
| U03 | Verifikasi Database | Parsial/konfirmasi | Health check dan migration/schema tool ada. Checker integritas bisnis lintas invoice–stok–IMEI–payment belum ditemukan. Kandidat: scope/periode, jenis pemeriksaan, jumlah diperiksa, selisih/error dan hasil. Nama menu belum membuktikan repair otomatis. |
| U04 | Proses Faktur dan Harga Pokok | Parsial/konfirmasi | Valuasi dan operational posting ada; belum ditemukan utility proses massal/recalculation yang setara. Kandidat: dokumen/periode/produk, basis cost, nilai sebelum/sesudah, preview dampak, hasil, alasan/approval jika mutasi. Arti proses lama belum jelas. |
| U05 | Perubahan / Pembatalan Faktur | Parsial | Edit Draft/Cancel sebagian dokumen tersedia; coverage purchasing/inventory tidak seragam dan posted correction perlu dibedakan. Kandidat: dokumen, status, alasan, nilai sebelum/sesudah, dampak stok/AR/AP/jurnal dan otorisasi. |
| U06 | Transaksi yang Dibatalkan / Diubah | Parsial | AuditLog dan tab audit per record tersedia; belum ada paket 12 daftar lintas dokumen seperti bagian C. |
| U07 | Cek Status / Jumlah IMEI | Parsial | Serial/identifier/unique index tersedia; belum ada paket 7 checker pada bagian D. |
| U08 | Proteksi Data Transaksi | Parsial/konfirmasi | Permission, field access, version, posted lock dan Fiscal Calendar/module lock ada. Cakupan utility lama belum terlihat. Kandidat: scope/periode/modul, status lock, user/role yang diizinkan, alasan, tanggal berlaku dan histori reopen. |

## C. Dua belas akses riwayat/pengawasan transaksi

Nama **[T]**. Seluruh kandidat field **[U]**. Status **Parsial**, kecuali gap pencatatan cetak dijelaskan tersendiri. Akses berulang pada dua lampiran identik tidak dihitung dua kali.

| ID | Menu | Kandidat field dan gap |
| --- | --- | --- |
| UA01 | Transaksi Penjualan yang Dibatalkan | Dokumen/customer/tanggal, nilai, status lama/baru, waktu batal, petugas, alasan, referensi koreksi. Sales cancel foundation ada. |
| UA02 | Transaksi Pembelian yang Dibatalkan | Dokumen/supplier/tanggal, nilai, status, pelaku/waktu/alasan, dampak receipt/AP; cancel lifecycle lengkap perlu diperiksa per jenis dokumen. |
| UA03 | Transaksi Penyesuaian yang Dibatalkan | Adjustment/gudang/produk/qty/nilai, reason, waktu/petugas/alasan batal. Enum Cancelled belum membuktikan command cancel tersedia. |
| UA04 | Pembayaran Customer yang Dibatalkan | Payment/customer/invoice, nominal, tanggal transaksi/batal, pelaku/alasan, pemulihan outstanding. Payment Cancel tersedia untuk status yang didukung. |
| UA05 | Pembayaran Supplier yang Dibatalkan | Payment/supplier/invoice, nominal, tanggal/batal, pelaku/alasan, perubahan AP/instrumen. |
| UA06 | Perubahan pada Transaksi Penjualan | Dokumen/line, field, nilai lama/baru, waktu, pelaku, alasan, versi. Audit snapshot ada; query lintas transaksi belum tersedia sebagai menu khusus. |
| UA07 | Perubahan pada Transaksi Pembelian | Header/line purchasing, perubahan field/nilai, waktu/pelaku, versi dan alasan. |
| UA08 | Tanggal Pembayaran Customer Di-Input | Payment/customer, tanggal bayar, waktu input, user/PIC. Pisahkan tanggal transaksi dari CreatedAt. |
| UA09 | Tanggal Pembayaran Supplier Di-Input | Payment/supplier, tanggal bayar, waktu input, user/PIC. |
| UA10 | Pencetakkan Kwitansi / Faktur Penjualan | Dokumen, jenis cetak, waktu, user, versi/copy, alasan cetak ulang bila diperlukan. Print tersedia; event audit cetak khusus belum ditemukan pada Print page/service/JS yang diperiksa. |
| UA11 | Tanggal Transaksi Di-Input oleh masing2 User | User, jenis/nomor dokumen, tanggal transaksi, waktu input, jumlah/nilai, selisih tanggal bila diperlukan. |
| UA12 | Perubahan User Maintenance | User target, actor, waktu, perubahan role/scope/status/profil, nilai lama/baru dengan masking field sensitif. Audit user sudah tersedia; report khusus belum ada. |

`AuditLog` sudah mempunyai ActorUserId/Name, Action, Resource, EntityId, BeforeJson, AfterJson, CreatedAt, correlation dan hash chain. Fondasi itu dapat digunakan untuk daftar pengawasan, tetapi perlu pemetaan jenis kejadian dan filter periode/user/dokumen. Event akses print atau permintaan dialog cetak tidak membuktikan kertas benar-benar tercetak [U]; tentukan apa yang dicatat oleh fitur lama/baru.

## D. Tujuh pemeriksaan IMEI dan transaksi

| ID | Menu [T] | Status | Kandidat field/hasil [U] |
| --- | --- | --- | --- |
| UI01 | Panjang IMEI Pembelian | Belum ditemukan checker khusus | Dokumen/line, produk, IMEI/tipe identifier, panjang aktual, aturan yang diharapkan, hasil/error. Aturan format harus sesuai identifier; jangan menerapkan satu panjang ke semua nomor seri. |
| UI02 | Cek Status IMEI | Parsial | IMEI, status tersimpan, status dari histori transaksi, kondisi, lokasi, dokumen terakhir, selisih. |
| UI03 | Cek Status IMEI Standby | Parsial/konfirmasi | IMEI, status standby yang didefinisikan, reservasi/penjualan/pindah/service, lokasi, hasil pengecekan. |
| UI04 | Cek Jumlah IMEI | Parsial | Produk/dokumen/gudang, qty tracked, jumlah unit/identifier, selisih. Jumlah slot IMEI berbeda dari jumlah unit fisik. |
| UI05 | Cek Jenis Transaksi | Parsial/konfirmasi | Jenis sumber, dokumen/line, IMEI, arah mutasi, kecocokan referensi; makna Jenis pada checker lama perlu form. |
| UI06 | Cek Nota / Faktur Penjualan | Parsial | Invoice/SO/Goods Issue, produk/qty/unit, nilai, status, referensi AR, hasil konsistensi; cakupan lama belum terlihat. |
| UI07 | Cek Nota / Faktur Pembelian | Parsial | PO/receipt/invoice, produk/qty/IMEI, harga/nilai, AP, hasil konsistensi; gunakan fondasi matching yang tersedia. |

Pemetaan database sudah mempunyai unique index `(ProductId, Number)` pada StockLotSerial dan unique index `Value` pada StockSerialIdentifier. Karena itu tidak tepat menyatakan proteksi duplikasi serial sama sekali belum ada. Yang masih kurang adalah capture/alokasi unit end-to-end, aturan format dan panel rekonsiliasi dengan hasil yang dapat ditelusuri.

## E. Backlog tambahan

| ID | Prioritas usulan | Lingkup |
| --- | --- | --- |
| G30 | P2 | Paket 15 Grafik/Tabel: dataset agregat, ranking, timeseries, ageing composition dan renderer. Bergantung G15/G17/G18/G23. |
| G31 | P1/P2 | Daftar audit/pengawasan lintas dokumen UA01–UA12; filter periode/user/status/dokumen dan perbedaan tanggal input/transaksi. |
| G32 | P1 | Paket 7 pemeriksaan IMEI/transaksi UI01–UI07; memperinci G04/G14/G19. |
| G33 | P1/P2 | Verifikasi integritas bisnis database dengan hasil/selisih; arti utility dan kebutuhan repair masih konfirmasi. |
| G34 | P1/konfirmasi | Definisi Proses Faktur/HPP dan koreksi/pembatalan: scope, preview dampak, batas status/period lock, lifecycle konsisten. |
| G35 | P1 | Pemetaan Proteksi Data Transaksi ke permission/fiscal/module/posted lock yang sudah tersedia; perlu cakupan dan UAT. |
| G36 | P2 | Event dan daftar riwayat cetak/cetak ulang kwitansi/faktur; kemampuan print sudah ada. |

## F. Bukti kode

`SOP/Pages/Account/Profile.cshtml(.cs)` untuk ganti password; `SOP/Pages/Users` dan `Roles`; `SOPMODEL/Entities/AuditLog.cs`, `SOPDB/Services/AuditService.cs`, `SOP/TagHelpers/RecordAuditTagHelpers.cs`; `SOPDB/Sales/SalesOrderService.cs`, `SalesInvoiceService.cs`, `SOPDB/Finance/PaymentService.cs`; `SOPMODEL/Entities/Finance/FiscalCalendar.cs`, `SOPDB/Finance/FiscalCalendarService.cs`; `SOPDB/Finance/OperationalPostingProcessor.cs`; `SOPDB/Persistence/ApplicationDbContext.cs` mapping StockLotSerial/StockSerialIdentifier; `SOPDB/Inventory/InventoryPostingService.cs`; `SOP/Pages/Reports`, `SOPMODEL/Entities/Reporting/ReportingModels.cs`, `SOPDB/Reporting/ReportDataEngine.cs`; `SOP/Pages/Print/Document.cshtml.cs`, `SOPDB/Printing/DocumentPrintService.cs`, `SOP/wwwroot/js/document-print.js`.

Nama menu lama tidak otomatis menjadi keputusan untuk membuat utility yang dapat mengubah data. Analisis ini mencatat kebutuhan informasi dan proses yang perlu diperjelas; user baru meminta inventaris/gap.
