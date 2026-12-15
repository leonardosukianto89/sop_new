# Kebutuhan Fungsional

## Batas akses pihak eksternal

- Aplikasi ERP hanya digunakan oleh user internal perusahaan.
- Customer dan Supplier disimpan sebagai Business Partner dan tidak mempunyai akun login,
  role, menu, ataupun portal di aplikasi ERP ini.
- Akses Customer/Supplier, bila dibutuhkan kemudian, dibangun pada project terpisah dan
  menggunakan API ERP sesuai authentication serta permission integrasi.

Dokumen ini memakai ID stabil agar kebutuhan dapat ditelusuri ke desain, implementasi,
dan pengujian. Status ditulis pada setiap kelompok kebutuhan.

## Platform dan Konfigurasi

**Terkonfirmasi**

- **PLT-001** Sistem mendukung satu perusahaan dengan banyak cabang.
- **PLT-002** Setiap cabang dapat memiliki banyak gudang.
- **PLT-003** Sistem mendukung banyak mata uang.
- **PLT-004** Sistem menyediakan mekanisme custom field sesuai kebutuhan pelanggan.
- **PLT-005** Sistem menyediakan API untuk integrasi dengan sistem eksternal.
- **PLT-006** Satu instalasi pelanggan menggunakan satu database.
- **PLT-007** Administrator dapat mengatur tampilan form.
- **PLT-008** Administrator dapat mengatur pola penomoran dokumen.
- **PLT-009** Administrator dapat mengatur workflow approval.
- **PLT-010** Pelanggan dapat membuat role dan permission sendiri.
- **PLT-049** Role mengatur CRUD/action per resource dan akses field untuk table/form,
  termasuk visibility, order, dan view-only.
- **PLT-011** Satu pelanggan hanya mengelola satu perusahaan.
- **PLT-012** Setiap pelanggan menggunakan database khusus yang tidak dibagikan dengan
  pelanggan lain.
- **PLT-013** Custom field tersedia pada semua master data dan mendukung teks, angka,
  tanggal, pilihan, checkbox, referensi master lain, dan lampiran.
- **PLT-014** Sistem menyediakan task yang dapat ditugaskan kepada user.
- **PLT-015** Sistem menyediakan pusat notifikasi in-app melalui ikon lonceng.
- **PLT-016** Task dapat dibuat manual atau otomatis oleh event sistem.
- **PLT-017** Task menyimpan judul, deskripsi, pembuat, prioritas, due date, status,
  referensi dokumen, komentar, checklist, dan lampiran.
- **PLT-018** Satu task dapat memiliki beberapa user sebagai assignee.
- **PLT-019** Task mendukung status To Do, In Progress, Done, Cancelled, dan Overdue.
- **PLT-020** Notifikasi mencakup task baru, approval, reject/revisi, mention, perubahan
  status, reminder due date, dan transaksi jatuh tempo.
- **PLT-021** Notifikasi mendukung read/unread, deep-link ke dokumen, mute, reminder
  berulang, dan eskalasi ke atasan.
- **PLT-022** Task multi-assignee dianggap selesai ketika salah satu assignee mengubah
  status menjadi Complete.
- **PLT-023** Sistem mencatat user dan waktu yang mengubah status task menjadi Complete.
- **PLT-024** Produk mendukung deployment cloud dan on-premise.
- **PLT-025** Client berupa web responsive untuk desktop, tablet, dan mobile.
- **PLT-026** Sistem mendukung login username/email dan password serta Google SSO.
- **PLT-027** Sistem tidak menyediakan self-registration; user dibuat melalui menu User.
- **PLT-028** Sistem memiliki akun administrator bawaan `yuckzzzz89@gmail.com` yang tidak
  dapat dihapus atau diubah oleh user lain.
- **PLT-029** Permission dapat diatur hingga menu, aksi, field, cabang, gudang,
  department, dan record sendiri/team.
- **PLT-030** Pembuat dokumen dapat menyetujui dokumennya sendiri jika memiliki permission.
- **PLT-031** API digunakan untuk integrasi eksternal, bukan sebagai kontrak backend
  utama client web.
- **PLT-032** Integrasi menyediakan OpenAPI/Swagger, test environment, integration log,
  retry, dan monitoring.
- **PLT-033** Sistem mendukung sekurangnya 100 concurrent active users per perusahaan.
- **PLT-034** Sistem mendukung bahasa Indonesia dan Inggris dengan timezone default
  Asia/Jakarta serta format tanggal/waktu yang dikonfigurasi.
- **PLT-035** Sistem mendukung enkripsi, batas ukuran attachment, dan data masking.
- **PLT-036** Cloud provisioning/upgrade diotomasi oleh vendor; deployment on-premise
  menyediakan tool administrator.
- **PLT-037** Integration API menggunakan REST/JSON dan versioning `/api/v1`.
- **PLT-038** API mendukung OpenAPI, OAuth2/API key, idempotency, rate limit, webhook,
  serta audit log.
- **PLT-039** Attachment dibatasi default 25 MB/file, memakai whitelist tipe file,
  malware scanning, dan batas total storage configurable.
- **PLT-040** Built-in administrator dapat mengubah credential miliknya sendiri dan
  dipulihkan melalui Google SSO khusus administrator.
- **PLT-041** User biasa dapat memakai forgot password dari login dan mengubah password
  melalui profil.
- **PLT-042** Semua endpoint transaksi API aktif secara default dan diamankan berdasarkan
  authentication serta permission user/integration principal.
- **PLT-043** Konfigurasi custom field, form, dan workflow melewati Draft → Test →
  Publish serta mendukung versioning dan rollback.
- **PLT-044** Notifikasi approval menampilkan jenis/nomor dokumen, requester, ringkasan
  perubahan, nilai, alasan, due date, dan deep-link/tombol aksi.
- **PLT-045** Reminder dan eskalasi dapat dikonfigurasi per workflow dengan default
  satu reminder pada due date.

**Asumsi yang perlu divalidasi**

- **PLT-046** Administrator dapat mengaktifkan atau menonaktifkan modul per pelanggan.
- **PLT-047** Custom field dapat diterapkan pada entitas dan dokumen yang dipilih tanpa
  perubahan source code.
- **PLT-048** Custom field mendukung konfigurasi validasi, kewajiban isi, hak akses,
  pencarian, filter, dan ekspor.

## Master Data Management

**Terkonfirmasi**

- **MDM-001** Sistem mengelola user, role, perusahaan, cabang, dan gudang.
- **MDM-002** Sistem mengelola Business Partner terpadu yang dapat berperan sebagai
  pelanggan, supplier, atau keduanya.
- **MDM-003** Sistem mengelola produk, kategori, merek, tipe, satuan, dan konversi.
- **MDM-004** Sistem mengelola mata uang, kurs, daftar harga, bank, dan chart of accounts.
- **MDM-005** Sistem mendukung barang stok, barang non-stok, jasa, paket/bundle, varian,
  batch/lot, serial number, dan tanggal kedaluwarsa.
- **MDM-006** Satu item dapat menggunakan beberapa satuan beserta faktor konversinya.
- **MDM-007** Kode master dibuat otomatis dari prefix dan jumlah digit yang dikonfigurasi
  administrator, misalnya `BR` + 4 digit menghasilkan `BR0001` sampai `BR9999`.
- **MDM-008** Master dapat menyimpan kode referensi lama milik pelanggan.
- **MDM-009** Administrator dapat mengatur apakah perubahan master memerlukan approval.
- **MDM-010** Sistem mendukung impor dan ekspor master secara massal.
- **MDM-011** Semua master mendukung custom field.

**Asumsi yang perlu divalidasi**

- **MDM-012** Sistem mencegah atau menandai data master duplikat.
- **MDM-013** Impor menyediakan template, validasi per baris, preview, dan laporan
  keberhasilan/kegagalan.

## CRM/Sales

**Terkonfirmasi**

- **CRM-001** Sistem mengelola Lead, Contact, Business Partner, Opportunity, pipeline,
  activity, task, meeting, call, note, dan attachment.
- **CRM-002** Lead dapat dikualifikasi dan dikonversi menjadi Business Partner.
- **CRM-003** Sistem melakukan pemeriksaan duplikasi lead/Business Partner.
- **CRM-004** Administrator dapat mengatur tahap pipeline, probability, expected close
  date, nilai peluang, alasan won/lost, dan mandatory field.
- **CRM-005** Satu lead/opportunity memiliki satu owner sales.
- **CRM-006** Sistem mendukung territory, sales team, target/quota, komisi, dan
  assignment otomatis.
- **CRM-007** Activity/follow-up dapat membuat task dan notifikasi berdasarkan
  konfigurasi.
- **CRM-008** Sistem mendukung impor lead, campaign/source, scoring, tagging,
  segmentasi, serta consent/preference komunikasi.
- **CRM-009** Quotation hanya dapat dibuat dari Opportunity.
- **CRM-010** Sistem menyediakan laporan funnel, conversion rate, pipeline aging,
  forecast, aktivitas, target vs actual, lead source, won/lost, dan performa sales/team.
- **CRM-011** Owner lead/opportunity dapat dipindahkan tanpa approval dan perubahan
  tersebut dicatat dalam audit trail.

**Ditunda**

- **CRM-012** Integrasi email, WhatsApp, telepon, website form, dan calendar.

## Quotation

**Terkonfirmasi**

- **QUO-001** User dapat membuat quotation sesuai role untuk pelanggan terdaftar.
- **QUO-002** Quotation mendukung produk/jasa, multi-currency, kurs, daftar harga,
  pajak, diskon baris/header, biaya tambahan, dan termin pembayaran.
- **QUO-003** Harga dasar tidak dapat diubah langsung; penyesuaian harga menggunakan
  diskon.
- **QUO-004** Diskon yang melebihi batas configurable memerlukan approval.
- **QUO-005** Quotation memiliki versi/revisi, masa berlaku, status, catatan, syarat
  dan ketentuan, lampiran, serta template cetak configurable.
- **QUO-006** Quotation mendukung alternatif produk dan penerimaan sebagian baris.
- **QUO-007** Quotation yang diterima dikonversi menjadi Sales Order dan tidak dapat
  langsung dikonversi menjadi Invoice.
- **QUO-008** Sistem mendukung approval, pembatalan, duplikasi, audit trail, serta
  alasan kalah/ditolak.
- **QUO-009** Sistem menyediakan laporan per sales/customer, conversion rate, nilai
  pipeline, quotation kedaluwarsa, alasan kalah, dan margin.
- **QUO-011** Satu quotation dapat menghasilkan beberapa Sales Order.
- **QUO-012** Beberapa user dapat membuka dan mengedit working draft Quotation yang sama
  secara realtime.
- **QUO-013** User dapat melihat presence serta field/line yang sedang diedit user lain.
- **QUO-014** Perubahan Draft disimpan otomatis setelah debounce 1000 ms dan validasi server, lalu
  dibroadcast kepada user lain setelah berhasil diterima server.
- **QUO-015** Perubahan pada field/line berbeda dapat digabung; perubahan stale pada
  field/line yang sama wajib menghasilkan conflict dan tidak boleh saling menimpa diam-diam.
- **QUO-016** Submit membuat immutable Quotation Version secara atomik setelah seluruh
  pending edit selesai dan full validation berhasil.
- **QUO-017** Submit, Approve, Reject, Cancel, Convert, dan Create Revision tetap berupa
  transactional command yang hanya dapat berhasil satu kali untuk state/version yang sama.

**Ditunda**

- **QUO-010** Pengiriman quotation melalui email/WhatsApp dan tracking status dibuka.

## Order dan Invoice

**Terkonfirmasi**

- **SOI-001** Sales Order dibuat dari quotation dan sistem memantau pemenuhannya.
- **SOI-002** Sistem mendukung partial fulfillment, backorder, pembatalan sisa, dan
  reservasi stok.
- **SOI-003** Sales Order dapat dipenuhi dari beberapa gudang.
- **SOI-004** Sistem mendukung retur penjualan.
- **SOI-005** Invoice dibuat berdasarkan Sales Order.
- **SOI-006** Nomor invoice mengikuti konfigurasi cabang dan periode.
- **SOI-007** Credit limit dan overdue pelanggan dapat memblokir Sales Order.
- **SOI-008** Pemblokiran kredit dapat di-override melalui approval.
- **SOI-009** Sistem menyediakan laporan outstanding order, fulfillment, backorder,
  penjualan, invoice belum dibayar, umur piutang, margin, dan retur.
- **SOI-010** Perubahan Sales Order terhadap quotation sumber memerlukan approval.
- **SOI-011** Approval perubahan Sales Order menghasilkan notifikasi yang menjelaskan
  dokumen dan perubahan yang diminta.
- **SOI-012** Satu Sales Order dapat memiliki beberapa invoice.
- **SOI-013** Satu invoice dapat menggabungkan beberapa Sales Order dari pelanggan yang
  sama.
- **SOI-014** Invoice mendukung partial invoice, uang muka/down payment,
  termin/milestone, recurring invoice, credit note, pembatalan, dan koreksi.
- **SOI-015** Invoice menjadi final dan terkunci setelah approval.

**Terbuka**

- **SOI-016** Detail field yang wajib ditampilkan pada notifikasi approval perubahan
  Sales Order.

## Payment Management

**Terkonfirmasi**

- **PAY-001** Sistem mendukung kas, transfer bank, kartu, virtual account, giro/cek,
  dan payment gateway.
- **PAY-002** Satu pembayaran dapat dialokasikan ke beberapa invoice.
- **PAY-003** Satu invoice dapat dibayar melalui beberapa pembayaran/parsial.
- **PAY-004** Sistem menangani uang muka, pembayaran tanpa referensi, lebih/kurang
  bayar, write-off, refund, biaya bank, dan selisih kurs.
- **PAY-005** Credit note dari retur dapat dialokasikan untuk mengurangi tagihan.
- **PAY-006** Pembayaran memerlukan approval sebelum posting.
- **PAY-007** Posting pembayaran otomatis membentuk jurnal terkait.
- **PAY-008** Sistem menangani PPh 23/withholding tax dan menyimpan bukti potong.
- **PAY-009** Sistem menyediakan laporan daftar penerimaan, pembayaran belum
  dialokasikan, cash forecast, umur piutang, collection, dan histori pelanggan.

**Di luar cakupan saat ini**

- **PAY-010** Rekonsiliasi bank, impor/API mutasi, dan auto/manual bank matching.

## Inventory

**Terkonfirmasi**

- **INV-001** Sistem menyimpan saldo stok per produk dan gudang serta menampilkan
  agregasi per cabang dan perusahaan.
- **INV-002** Sistem mencatat penerimaan, pengeluaran, transfer, adjustment,
  reservation, dan disposal.
- **INV-003** Sistem memperbolehkan stok negatif.
- **INV-004** Metode valuasi persediaan dapat dikonfigurasi.
- **INV-005** Batch/lot, serial number, dan tanggal kedaluwarsa dapat diaktifkan per
  produk dan memiliki traceability.
- **INV-006** Transfer stok mendukung pengiriman dan penerimaan terpisah dengan status
  In Transit serta proses selisih penerimaan.
- **INV-007** Stock opname mendukung cycle count, freeze, blind count, recount,
  approval selisih, dan adjustment otomatis.
- **INV-008** Stok direservasi ketika Sales Order disetujui.
- **INV-009** Landed cost ditambahkan ke nilai persediaan.
- **INV-010** Transaksi stok otomatis membentuk jurnal setelah approval/posting.
- **INV-011** Sistem mendukung minimum/maximum stock, reorder point, safety stock,
  lead time, dan rekomendasi pembelian otomatis.
- **INV-012** Sistem menyediakan laporan on hand, available, reserved, in transit,
  kartu stok, aging, traceability, kedaluwarsa, slow/dead stock, valuasi, dan selisih
  opname.
- **INV-013** Valuasi tersedia dalam FIFO, Moving Average, dan Specific Identification,
  dipilih per produk dengan default FIFO.
- **INV-014** Kekurangan reservasi stok menghasilkan backorder dan task purchasing.
- **INV-015** Dasar alokasi landed cost dipilih per dokumen antara nilai, kuantitas,
  berat, volume, atau manual.
- **INV-016** Strategi picking dipilih per produk dengan default FIFO dan mendukung FEFO.

**Terbuka**

- **INV-017** Proses recall batch/serial.

## Supplier

**Terkonfirmasi**

- **SUP-001** Profil supplier mendukung banyak kontak/alamat, rekening bank, NPWP/NIK,
  dokumen legal, sertifikasi, kategori, wilayah layanan, mata uang, pajak, dan termin.
- **SUP-002** Supplier memiliki status Prospective, Active, On Hold, Blocked, dan
  Inactive beserta approval, alasan, dan audit trail.
- **SUP-003** Onboarding/qualification mendukung checklist, dokumen wajib, masa berlaku,
  task, reminder, dan approval.
- **SUP-004** Supplier dapat ditandai preferred/approved per kategori, cabang, atau
  produk serta mendukung blacklist dan conflict-of-interest declaration.
- **SUP-005** Evaluasi supplier mencakup harga, kualitas, ketepatan waktu, service,
  retur, dan penilaian manual dengan bobot/periode configurable.
- **SUP-006** Perubahan rekening bank tidak memerlukan maker-checker approval khusus.

**Di luar cakupan saat ini**

- **SUP-007** Supplier portal untuk profil, RFQ/PO, supplier quotation, ASN, dan invoice.

## Purchasing

**Terkonfirmasi**

- **PUR-001** Sistem mendukung Purchase Request yang dapat dibuat sesuai role.
- **PUR-002** Sistem mendukung RFQ supplier dan perbandingan penawaran.
- **PUR-003** Sistem membuat Purchase Order dan memantau status serta saldo terbukanya.
- **PUR-004** Satu PR dapat dipecah ke beberapa PO/supplier.
- **PUR-005** Beberapa PR dapat digabung menjadi satu PO.
- **PUR-006** Approval awal menggunakan satu tingkat.
- **PUR-007** Arsitektur workflow memungkinkan pengembangan approval berdasarkan nilai,
  cabang, departemen, kategori, atau kondisi lain.
- **PUR-008** PO mendukung multi-currency, kurs, pajak, diskon baris/header, biaya
  tambahan, termin pembayaran, dan uang muka.
- **PUR-009** Penerimaan barang mendukung penuh/sebagian, toleransi lebih/kurang,
  lokasi gudang, batch/lot, serial number, dan tanggal kedaluwarsa.
- **PUR-010** Pembelian jasa menggunakan penerimaan jasa atau progress pekerjaan.
- **PUR-011** Tagihan supplier wajib melalui three-way matching terhadap PO dan
  penerimaan.
- **PUR-012** Sistem mendukung pembatalan, penutupan saldo PO, dan revisi setelah
  approval sesuai hak akses.
- **PUR-013** Sistem mendukung retur supplier dan debit note.
- **PUR-014** Proses purchasing terhubung dengan pembayaran supplier.
- **PUR-015** Perubahan dan tindakan penting memiliki audit trail.
- **PUR-016** Sistem menyediakan laporan outstanding PR/PO, pembelian per supplier/item,
  histori harga, lead time, jatuh tempo utang, dan performa supplier.

- **PUR-017** Sistem menerapkan tolerance + approval atas selisih harga/jumlah pada
  three-way matching.
- **PUR-018** Tolerance dapat dikonfigurasi berdasarkan persentase, nominal, kuantitas,
  supplier, dan kategori dengan default 0.
- **PUR-019** Purchasing tahap awal mengikuti proses standar procure-to-pay tanpa customization
  khusus di luar konfigurasi yang telah disetujui.
- **PUR-020** Serial Number/IMEI barang aktual dicatat saat Goods Receipt hanya untuk Product
  dengan tracking Serial; Product tracking None/Lot tidak dipaksa mengisi serial.

## Sales transaction standardization

- **SAL-001** Sales tahap awal mengikuti proses standar Opportunity, Quotation, Sales Order,
  fulfillment/Delivery, Invoice, Return, Credit Note, dan Payment.
- **SAL-002** Product tracking Serial dapat di-reserve pada Sales Order dan wajib dipilih saat
  Delivery; Invoice menyimpan snapshot serial/IMEI hasil fulfillment.
- **SAL-003** Product tracking None tidak meminta serial/IMEI, sedangkan tracking Lot meminta
  pembagian quantity per lot/batch.
- **SAL-004** Satu unit serial-tracked dapat mempunyai beberapa identifier seperti Serial Number,
  IMEI slot 1, dan IMEI slot 2.
- **SAL-005** Product Service tidak memiliki saldo stock, reservation, picking, lot, serial, atau
  IMEI; fulfillment dicatat sebagai progress/acceptance jasa tanpa stock movement.
- **SAL-006** Product NonStock tidak memiliki saldo inventory; bukti pengiriman/penerimaan yang
  digunakan hanya bersifat administratif dan tidak membentuk Stock Ledger.

## Finance

**Terkonfirmasi**

- **FIN-001** Chart of accounts mendukung hierarki parent-child, tipe akun, mata uang,
  dan mapping akun default untuk master/transaksi.
- **FIN-002** Tahun fiskal dapat dikonfigurasi.
- **FIN-003** Sistem mendukung jurnal manual, recurring journal, accrual, reversal
  otomatis, allocation journal, dan opening balance.
- **FIN-004** Jurnal mengikuti Draft → Approval → Posting.
- **FIN-005** Jurnal posted tidak dapat diedit dan dikoreksi melalui reversal.
- **FIN-006** Transaksi operasional menghasilkan jurnal terintegrasi.
- **FIN-007** Periode memiliki status Open, Soft Close, dan Hard Close.
- **FIN-008** Pembukaan kembali periode memerlukan approval dan audit trail.
- **FIN-009** Sistem menghitung realized/unrealized gain-loss dan revaluasi mata uang
  berdasarkan kurs per tanggal dari input manual atau API.
- **FIN-010** Sistem mendukung PPN, PPh 21, PPh 22, PPh 23, PPh 4(2), withholding tax,
  faktur pajak, dan ekspor data pajak.
- **FIN-011** Sistem mendukung budget per akun/cabang/department/cost center,
  commitment dari PO, budget checking, dan approval over-budget.
- **FIN-012** Transaksi dan baris jurnal mendukung cost center, department, project,
  dan analytic dimension.
- **FIN-013** Sistem mendukung transaksi antarcabang dan balancing otomatis.
- **FIN-014** Sistem menyediakan trial balance, general ledger, balance sheet, profit
  and loss, cash flow, AP/AR aging, laporan pajak, budget vs actual, dan laporan per
  cabang/dimension.
- **FIN-015** Standar akuntansi dapat dikonfigurasi tanpa default universal.
- **FIN-016** Mode posting jurnal operasional dapat dikonfigurasi per jenis transaksi.

## Laporan

**Terkonfirmasi**

- **RPT-001** Sistem menyediakan laporan bawaan untuk seluruh domain operasional dan
  finance yang telah dikonfirmasi.
- **RPT-002** Administrator dapat membuat laporan dengan memilih field, filter,
  grouping, sorting, formula, pivot, dan chart.
- **RPT-003** Dashboard configurable per role/user dan mendukung drill-down.
- **RPT-004** Laporan dapat diekspor ke Excel, CSV, dan PDF.
- **RPT-005** Laporan dapat dijadwalkan dan dikirim melalui email.
- **RPT-006** Laporan mendukung snapshot/as-of date.
- **RPT-007** Data laporan dibatasi sesuai role dan aktivitas ekspor diaudit.
- **RPT-008** User dapat menyimpan dan membagikan filter/view sesuai permission.
