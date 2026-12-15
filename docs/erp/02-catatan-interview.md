# Catatan Interview

## Sesi 1 — Konteks Bisnis dan Batas MVP

- **Tanggal:** 2026-07-21
- **Narasumber:** Belum diisi
- **Pewawancara:** Codex
- **Status:** Selesai

### Informasi awal dari narasumber

Sistem yang diinginkan adalah ERP dengan domain berikut:

- Master Data Management
- CRM/Sales
- Quotation
- Order/Invoice
- Payment Management
- Inventory
- Supplier
- Purchasing
- Finance
- Laporan

### Pertanyaan sesi 1

1. Apa jenis usaha perusahaan, produk/jasa yang dijual, dan model penjualannya
   (B2B, B2C, proyek, retail, distribusi, atau kombinasi)?
2. Berapa entitas perusahaan, cabang, gudang, mata uang, dan negara yang harus
   ditangani pada fase pertama?
3. Siapa saja kelompok pengguna sistem dan kira-kira berapa jumlah pengguna aktif?
4. Proses saat ini memakai aplikasi atau dokumen apa, dan tiga masalah terbesarnya apa?
5. Dari sepuluh domain yang disebutkan, mana yang wajib masuk MVP dan mana yang boleh
   menyusul? Kapan target MVP digunakan?
6. Apakah sistem akan menggantikan sistem lama atau berintegrasi dengannya? Sebutkan
   integrasi wajib seperti bank, payment gateway, marketplace, e-Faktur/pajak,
   akuntansi, atau layanan lain.
7. Apakah ada contoh dokumen nyata yang dapat dijadikan acuan, misalnya quotation,
   sales order, invoice, purchase order, surat jalan, atau laporan?

### Jawaban

1. Pembuat produk adalah vendor ERP. Produk tidak ditujukan hanya untuk satu jenis
   perusahaan, tetapi harus dapat melayani berbagai macam bisnis. Modul harus lengkap
   dan fleksibel.
2. Satu perusahaan dapat memiliki banyak cabang, satu cabang dapat memiliki banyak
   gudang, dan sistem harus mendukung banyak mata uang.
3. Seluruh kelompok pengguna/fungsi perusahaan menjadi sasaran pengguna. Jumlah
   pengguna aktif belum ditentukan.
4. Tidak ada sistem atau masalah proses saat ini yang dijadikan acuan karena produk
   dibangun sebagai produk generik.
5. Seluruh modul masuk ke dalam produk dan harus dapat dikustomisasi, termasuk
   kemampuan menambahkan field sesuai kebutuhan.
6. Target waktu MVP belum ditentukan.
7. Belum ada integrasi eksternal tertentu, tetapi sistem harus memiliki API.

### Kesimpulan dan keputusan

- Produk diposisikan sebagai ERP generik dan dapat dikonfigurasi untuk berbagai bisnis.
- Semua domain yang telah disebutkan termasuk dalam cakupan produk.
- Model organisasi wajib mendukung perusahaan, banyak cabang per perusahaan, dan
  banyak gudang per cabang.
- Produk wajib mendukung multi-currency.
- Produk wajib menyediakan custom field dan API.
- Persona, tenancy, kedalaman setiap modul, roadmap, dan target MVP masih terbuka.

## Sesi 2 — Fondasi Produk dan Kustomisasi

- **Tanggal:** 2026-07-21
- **Narasumber:** Belum diisi
- **Pewawancara:** Codex
- **Status:** Selesai

### Pertanyaan sesi 2

1. Bagaimana produk akan dipasang: SaaS multi-tenant dalam satu aplikasi/database,
   database terpisah per pelanggan, instalasi terpisah, on-premise, atau kombinasi?
2. Apakah satu pelanggan dapat memiliki beberapa perusahaan/legal entity, atau cukup
   satu perusahaan dengan banyak cabang? Apakah transaksi dan laporan konsolidasi
   antarperusahaan dibutuhkan?
3. Negara mana yang menjadi target awal? Apakah aturan pajak, format invoice, chart of
   accounts, bahasa, dan zona waktu harus dapat dikonfigurasi per perusahaan?
4. Selain custom field, kustomisasi apa yang dibutuhkan: form/layout, nomor dokumen,
   status dokumen, workflow approval, formula, validasi, template cetak, atau laporan?
5. Siapa yang boleh melakukan kustomisasi: tim vendor saja, administrator pelanggan,
   atau keduanya? Apakah perubahan harus melalui draft, uji, dan publish/versioning?
6. Apakah pelanggan dapat membuat role dan permission sendiri? Perlukah pembatasan
   akses berdasarkan perusahaan, cabang, gudang, departemen, dan kepemilikan data?
7. Walaupun semua modul masuk produk, tiga proses apa yang harus selesai end-to-end
   pada rilis pertama? Contoh: quotation-to-payment, procure-to-pay, atau
   inventory-to-finance.

### Jawaban

1. Produk menggunakan satu database.
2. Satu pelanggan tidak membutuhkan beberapa perusahaan/legal entity.
3. Target negara awal adalah Indonesia.
4. Kustomisasi selain custom field mencakup tampilan form, penomoran dokumen, dan
   workflow approval.
5. Kustomisasi hanya dilakukan oleh administrator.
6. Pelanggan dapat membuat role dan permission sendiri.
7. Urutan rilis pertama dimulai dari Data Management, kemudian Purchasing, lalu
   Quotation.

### Kesimpulan dan keputusan

- Satu pelanggan mengelola satu perusahaan; perusahaan dapat memiliki banyak cabang
  dan setiap cabang dapat memiliki banyak gudang.
- Pada sesi ini, penggunaan shared multi-tenant sempat dicatat sebagai asumsi. Asumsi
  tersebut kemudian dibatalkan oleh jawaban Sesi 3: satu database hanya digunakan
  untuk satu perusahaan pelanggan.
- Lokalisasi awal berfokus pada Indonesia.
- Administrator mengelola custom field, tampilan form, penomoran dokumen, dan workflow
  approval.
- Pelanggan dapat mendefinisikan role dan permission.
- Prioritas tingkat tinggi: Master Data Management, Purchasing, lalu Quotation.

## Sesi 3 — Master Data Management

- **Tanggal:** 2026-07-21
- **Narasumber:** Belum diisi
- **Pewawancara:** Codex
- **Status:** Selesai

### Pertanyaan sesi 3

1. Apakah satu database tersebut digunakan bersama oleh banyak pelanggan (shared
   multi-tenant), dengan setiap data memiliki `TenantId` dan tidak dapat dilihat
   pelanggan lain?
2. Master data mana yang wajib dibuat pada rilis pertama: perusahaan, cabang, gudang,
   pengguna, pelanggan, supplier, produk/jasa, kategori, merek, satuan, mata uang,
   pajak, daftar harga, syarat pembayaran, bank, atau chart of accounts?
3. Apakah pelanggan dan supplier sebaiknya menjadi satu master "Business Partner"
   yang dapat memiliki kedua peran, atau disimpan sebagai master terpisah?
4. Jenis item apa yang harus didukung: barang stok, non-stok, jasa, paket/bundle,
   varian, batch/lot, serial number, dan tanggal kedaluwarsa?
5. Apakah satu item dapat menggunakan beberapa satuan beserta konversinya, misalnya
   beli per karton dan simpan/jual per unit?
6. Bagaimana kode master dibuat: otomatis, manual, atau dapat dipilih per jenis data?
   Apakah kode harus unik per perusahaan atau per cabang?
7. Apakah master data perlu proses draft dan approval sebelum aktif? Siapa yang boleh
   mengubah, menonaktifkan, atau menggabungkan data duplikat?
8. Apakah diperlukan impor massal dari Excel/CSV, ekspor, template contoh, validasi
   baris, dan laporan kegagalan impor?
9. Custom field akan tersedia pada master apa saja? Tipe field apa yang wajib:
   teks, angka, tanggal, pilihan, checkbox, referensi ke master lain, atau lampiran?

### Jawaban

1. Tidak. Satu database hanya digunakan oleh satu perusahaan dan tidak dibagikan
   dengan pelanggan lain.
2. Master wajib: user, role, perusahaan, cabang, gudang, pelanggan, supplier, produk,
   kategori, merek, tipe, satuan, konversi satuan, mata uang, kurs, daftar harga, bank,
   dan chart of accounts.
3. Pelanggan dan supplier digabung menjadi satu master Business Partner yang dapat
   memiliki kedua peran.
4. Semua jenis item diperlukan: barang stok, non-stok, jasa, paket/bundle, varian,
   batch/lot, serial number, dan tanggal kedaluwarsa.
5. Satu item dapat memiliki beberapa satuan beserta konversinya.
6. Kode master dibuat otomatis dan tersedia kode referensi untuk menyimpan kode lama
   milik pelanggan.
7. Approval master data dapat diwajibkan atau tidak, sesuai konfigurasi.
8. Impor dan ekspor massal diperlukan.
9. Custom field diperlukan pada semua master dan mendukung semua tipe yang ditanyakan:
   teks, angka, tanggal, pilihan, checkbox, referensi ke master lain, dan lampiran.

### Kesimpulan dan keputusan

- Arsitektur database adalah single-tenant: satu database khusus untuk satu perusahaan
  pelanggan.
- Cakupan master data rilis pertama telah ditentukan.
- Pelanggan dan supplier menggunakan model Business Partner terpadu.
- Seluruh tipe item dan multi-satuan diperlukan.
- Setiap master menggunakan kode otomatis dan dapat menyimpan kode referensi lama.
- Approval master data bersifat configurable.
- Impor/ekspor massal dan custom field lengkap menjadi kebutuhan inti.

## Sesi 4 — Purchasing

- **Tanggal:** 2026-07-21
- **Narasumber:** Belum diisi
- **Pewawancara:** Codex
- **Status:** Selesai

### Pertanyaan sesi 4

1. Dokumen purchasing apa yang diperlukan: Purchase Request, Request for Quotation
   supplier, perbandingan penawaran, Purchase Order, Goods Receipt, tagihan supplier,
   retur, debit note, dan pembayaran supplier?
2. Siapa yang dapat membuat Purchase Request? Apakah permintaan harus menyebut supplier
   atau cukup barang/jasa, jumlah, tanggal dibutuhkan, cabang, gudang, dan cost center?
3. Apakah satu Purchase Request dapat dipecah menjadi beberapa PO/supplier dan beberapa
   Purchase Request dapat digabung menjadi satu PO?
4. Apakah approval Purchase Request dan PO dapat dikonfigurasi berdasarkan nilai,
   cabang, departemen, kategori barang, atau kondisi lain? Apakah perlu multi-level,
   parallel approval, delegation, reject, revise, dan resubmit?
5. Apakah PO mendukung multi-currency, kurs, pajak, diskon per baris/header, biaya
   tambahan, termin pembayaran, serta uang muka?
6. Apakah penerimaan barang dapat dilakukan sebagian, berlebih/kurang dengan toleransi,
   serta mencatat batch, serial number, kedaluwarsa, dan lokasi gudang?
7. Untuk jasa, apakah penerimaan menggunakan service receipt/progress pekerjaan?
8. Apakah tagihan supplier perlu three-way matching antara PO, penerimaan, dan invoice?
   Bagaimana sistem menangani selisih harga atau jumlah?
9. Apakah pembatalan, penutupan sisa PO, retur ke supplier, dan revisi PO setelah
   approval diperlukan? Apakah semua perubahan harus memiliki audit trail?
10. Laporan purchasing apa yang wajib: outstanding PR/PO, pembelian per supplier/item,
    lead time, harga terakhir, jatuh tempo utang, dan performa supplier?

### Jawaban

1. Semua dokumen diperlukan: Purchase Request, RFQ supplier, perbandingan penawaran,
   Purchase Order, penerimaan barang, penerimaan jasa/progress, tagihan supplier,
   retur/debit note, dan pembayaran supplier.
2. Pembuat Purchase Request ditentukan berdasarkan role.
3. Satu PR dapat dipecah menjadi beberapa PO/supplier dan beberapa PR dapat digabung
   menjadi satu PO.
4. Approval dapat dikonfigurasi berdasarkan berbagai kondisi. Untuk versi awal,
   implementasikan approval standar satu tingkat.
5. PO mendukung multi-currency, kurs, pajak, diskon baris/header, biaya tambahan,
   termin pembayaran, dan uang muka.
6. Penerimaan dapat sebagian, berlebih/kurang dengan toleransi, serta mencatat lokasi,
   batch, serial number, dan kedaluwarsa.
7. Pembelian jasa memerlukan dokumen penerimaan jasa/progress pekerjaan.
8. Tagihan supplier wajib menggunakan three-way matching. Kebijakan penanganan selisih
   masih perlu dipilih dari opsi yang disiapkan.
9. Pembatalan, penutupan sisa PO, revisi setelah approval, retur supplier, dan audit
   trail diperlukan.
10. Semua laporan yang ditanyakan diperlukan: outstanding PR/PO, pembelian per
    supplier/item, histori harga, lead time, jatuh tempo utang, dan performa supplier.

### Kesimpulan dan keputusan

- Purchasing mencakup proses lengkap dari permintaan hingga pembayaran dan retur.
- Otorisasi pembuatan PR berbasis role.
- Split/merge antara PR dan PO didukung.
- Approval versi awal adalah satu tingkat; konfigurasi approval lanjutan masuk roadmap.
- Three-way matching wajib, tetapi kebijakan toleransi dan selisih belum diputuskan.
- Semua perubahan penting harus memiliki audit trail.

## Sesi 5 — Kebijakan Selisih Purchasing dan Quotation

- **Tanggal:** 2026-07-21
- **Narasumber:** Belum diisi
- **Pewawancara:** Codex
- **Status:** Selesai

### Pertanyaan sesi 5A — Selisih three-way matching

Pilih kebijakan awal:

- **A — Strict block:** invoice supplier tidak dapat diposting jika harga atau jumlah
  berbeda dari PO/penerimaan.
- **B — Tolerance + approval (rekomendasi):** selisih dalam batas dapat diposting;
  selisih di atas batas ditahan untuk koreksi atau approval.
- **C — Warning only:** semua selisih boleh diposting dengan peringatan dan audit trail.

Jika memilih B, tentukan apakah toleransi berdasarkan persentase, nominal, kuantitas,
atau kombinasi; serta apakah aturan dapat berbeda per supplier/kategori.

### Pertanyaan sesi 5B — Quotation

1. Siapa yang dapat membuat quotation: sales, admin, atau berdasarkan role?
2. Apakah quotation hanya untuk Business Partner yang sudah terdaftar, atau boleh untuk
   lead/prospek yang belum menjadi pelanggan?
3. Apakah quotation mendukung produk dan jasa, multi-currency, daftar harga, kurs,
   pajak, diskon per baris/header, biaya tambahan, dan termin pembayaran?
4. Apakah harga dapat diubah manual? Jika ya, apakah perubahan harga/diskon tertentu
   wajib approval satu tingkat pada versi awal?
5. Apakah quotation memiliki versi/revisi, masa berlaku, status, catatan, syarat dan
   ketentuan, lampiran, serta template cetak yang dapat dikonfigurasi?
6. Apakah satu quotation dapat memiliki beberapa opsi/alternatif produk dan apakah
   pelanggan boleh menerima hanya sebagian baris?
7. Setelah diterima, quotation dikonversi menjadi Sales Order, langsung Invoice, atau
   keduanya sesuai konfigurasi?
8. Apakah diperlukan pengiriman quotation melalui email/WhatsApp dan pencatatan bahwa
   pelanggan membuka, menerima, atau menolak penawaran?
9. Apakah dibutuhkan approval, pembatalan, duplikasi quotation, audit trail, serta
   alasan kalah/ditolak?
10. Laporan apa yang wajib: quotation per sales/customer, conversion rate, nilai
    pipeline, quotation kedaluwarsa, alasan kalah, dan margin?

### Jawaban

#### Purchasing

- Kebijakan selisih menggunakan **Tolerance + approval**.

#### Quotation

1. Hak membuat quotation ditentukan berdasarkan role.
2. Quotation hanya dapat dibuat untuk pelanggan yang sudah terdaftar.
3. Quotation mendukung produk/jasa, multi-currency, kurs, daftar harga, pajak, diskon
   per baris/header, biaya tambahan, dan termin pembayaran.
4. Harga tidak dapat diubah langsung. Penyesuaian dilakukan melalui diskon; diskon
   yang melebihi batas memerlukan approval.
5. Versi/revisi, masa berlaku, status, catatan, syarat dan ketentuan, lampiran, dan
   template cetak configurable diperlukan.
6. Quotation dapat memiliki alternatif produk dan pelanggan dapat menerima sebagian
   baris.
7. Konversi dokumen wajib berurutan: Quotation → Sales Order → Invoice.
8. Pengiriman melalui email/WhatsApp dan tracking dibuka belum diperlukan saat ini.
9. Approval, pembatalan, duplikasi, audit trail, dan alasan kalah/ditolak diperlukan.
10. Laporan quotation per sales/customer, conversion rate, pipeline, kedaluwarsa,
    alasan kalah, dan margin diperlukan.

#### Koordinasi

- Sistem harus menyediakan task yang dapat ditugaskan kepada user.
- Sistem harus menyediakan notifikasi melalui ikon lonceng di aplikasi.

### Kesimpulan dan keputusan

- Purchasing menggunakan tolerance + approval; nilai dan dimensi toleransi masih
  perlu dikonfigurasi.
- Quotation hanya untuk pelanggan terdaftar dan dibuat sesuai role.
- Harga berasal dari daftar harga dan tidak diedit langsung; diskon melewati batas
  memicu approval.
- Alur dokumen wajib Quotation → Sales Order → Invoice.
- Email/WhatsApp belum masuk versi awal.
- Task assignment dan notifikasi in-app menjadi kebutuhan lintas modul.

## Sesi 6 — Task, Notifikasi, Sales Order, dan Invoice

- **Tanggal:** 2026-07-21
- **Narasumber:** Belum diisi
- **Pewawancara:** Codex
- **Status:** Selesai

### Pertanyaan sesi 6A — Task dan notifikasi

1. Apakah task dapat dibuat manual dan otomatis dari kejadian sistem, misalnya dokumen
   menunggu approval, quotation akan kedaluwarsa, PO terlambat, atau invoice jatuh tempo?
2. Data task apa yang diperlukan: judul, deskripsi, assignee, pembuat, prioritas,
   due date, status, referensi dokumen, komentar, checklist, dan lampiran?
3. Apakah satu task hanya untuk satu user atau dapat ditugaskan ke beberapa user/role?
4. Status task apa yang diperlukan: To Do, In Progress, Done, Cancelled, dan Overdue?
5. Apakah notifikasi lonceng muncul untuk task baru, approval, reject/revisi, mention,
   perubahan status, pengingat due date, serta transaksi jatuh tempo?
6. Apakah notifikasi perlu status read/unread, tautan langsung ke dokumen, pilihan
   mute, frekuensi reminder, dan eskalasi ke atasan?

### Pertanyaan sesi 6B — Sales Order dan Invoice

7. Apakah Sales Order harus menyalin quotation yang diterima dan dilarang mengubah
   item/harga, atau perubahan tertentu tetap diperbolehkan dengan approval?
8. Apakah Sales Order mendukung partial fulfillment, backorder, pembatalan sisa,
   reservasi stok, pengiriman dari beberapa gudang, dan retur?
9. Apakah invoice dibuat berdasarkan Sales Order, pengiriman, atau keduanya sesuai
   konfigurasi? Apakah partial invoice, uang muka, termin/milestone, credit note,
   pembatalan, dan koreksi diperlukan?
10. Apakah nomor invoice harus mengikuti cabang dan periode? Kapan invoice dianggap
    final: saat approval, posting, atau penerbitan?
11. Apakah credit limit dan overdue pelanggan harus dapat memblokir Sales Order atau
    Invoice, dengan opsi override melalui approval?
12. Laporan apa yang wajib: outstanding order, fulfillment, backorder, penjualan,
    invoice belum dibayar, umur piutang, margin, dan retur?

### Jawaban

#### Task dan notifikasi

1. Task dapat dibuat manual maupun otomatis dari kejadian sistem.
2. Task memerlukan judul, deskripsi, assignee, pembuat, prioritas, due date, status,
   referensi dokumen, komentar, checklist, dan lampiran.
3. Satu task dapat ditugaskan kepada beberapa user.
4. Status task mencakup To Do, In Progress, Done, Cancelled, dan Overdue.
5. Notifikasi muncul untuk task baru, approval, reject/revisi, mention, perubahan
   status, reminder due date, dan transaksi jatuh tempo.
6. Notifikasi mendukung read/unread, tautan langsung ke dokumen, mute, reminder
   berulang, dan eskalasi ke atasan.

#### Sales Order dan Invoice

7. Satu quotation dapat menghasilkan beberapa Sales Order. Aturan perubahan Sales
   Order terhadap quotation belum dijawab.
8. Sales Order mendukung partial fulfillment, backorder, pembatalan sisa, reservasi
   stok, pengiriman dari beberapa gudang, dan retur.
9. Invoice dibuat berdasarkan Sales Order. Dukungan partial invoice, uang muka,
   milestone, credit note, pembatalan, dan koreksi belum dikonfirmasi melalui jawaban ini.
10. Penomoran invoice mengikuti cabang dan periode. Titik finalisasi invoice masih
    perlu dikonfirmasi karena pertanyaan sebelumnya memiliki dua bagian.
11. Credit limit dan overdue dapat memblokir Sales Order, dengan override melalui
    approval.
12. Semua laporan yang ditanyakan diperlukan: outstanding order, fulfillment,
    backorder, penjualan, invoice belum dibayar, umur piutang, margin, dan retur.

### Kesimpulan dan keputusan

- Task dan notifikasi lengkap menjadi layanan lintas modul.
- Task dapat memiliki banyak assignee dan dapat dibuat oleh user atau event sistem.
- Satu quotation dapat dikonversi secara bertahap menjadi beberapa Sales Order.
- Sales Order mendukung pemenuhan dan pengiriman kompleks.
- Invoice bersumber dari Sales Order dan bernomor berdasarkan cabang/periode.
- Kontrol kredit pelanggan dapat memblokir order dengan approval override.

## Sesi 7 — Invoice dan Payment Management

- **Tanggal:** 2026-07-21
- **Narasumber:** Belum diisi
- **Pewawancara:** Codex
- **Status:** Selesai

### Pertanyaan sesi 7

1. Jika Sales Order berbeda dari quotation (item, jumlah, gudang, tanggal, atau diskon),
   apakah perubahan diperbolehkan? Perubahan apa yang memerlukan approval?
2. Apakah satu Sales Order dapat memiliki beberapa invoice dan satu invoice dapat
   menggabungkan beberapa Sales Order dari pelanggan yang sama?
3. Apakah invoice mendukung partial invoice, uang muka/down payment, termin/milestone,
   recurring invoice, credit note, pembatalan, dan koreksi?
4. Invoice dianggap final dan tidak dapat diedit saat approval, saat posting ke
   finance, atau saat diterbitkan? Bagaimana koreksi setelah final dilakukan?
5. Metode pembayaran apa yang diperlukan: kas, transfer bank, kartu, virtual account,
   giro/cek, payment gateway, dan lainnya?
6. Apakah satu pembayaran dapat dialokasikan ke beberapa invoice dan satu invoice
   dapat dibayar beberapa kali/parsial?
7. Apakah sistem mendukung uang muka pelanggan, pembayaran tanpa referensi, lebih bayar,
   kurang bayar, write-off, refund, charge/biaya bank, dan selisih kurs?
8. Apakah alokasi pembayaran dilakukan manual, otomatis berdasarkan nomor referensi,
   atau keduanya? Apakah dapat dibatalkan dan dialokasikan ulang dengan audit trail?
9. Apakah penerimaan pembayaran memerlukan approval sebelum posting? Apakah posting
   otomatis membentuk jurnal kas/bank, piutang, diskon, biaya, dan selisih kurs?
10. Apakah rekonsiliasi bank diperlukan melalui impor mutasi bank/API, auto-matching,
    manual matching, dan reconciliation statement?
11. Bagaimana penanganan withholding tax Indonesia seperti PPh 23 yang dipotong oleh
    pelanggan? Apakah bukti potong perlu disimpan dan dilacak?
12. Apakah semua laporan diperlukan: daftar penerimaan, pembayaran belum dialokasikan,
    rekonsiliasi bank, cash forecast, umur piutang, collection, dan histori pelanggan?

### Jawaban

1. Untuk task dengan beberapa assignee, task selesai ketika salah satu user mengubah
   status menjadi Complete. Sistem harus mencatat siapa yang melakukan perubahan.
2. Sales Order tidak boleh berbeda dari quotation tanpa approval. Permintaan approval
   harus menghasilkan notifikasi yang jelas.
3. Satu Sales Order dapat memiliki beberapa invoice dan satu invoice dapat
   menggabungkan beberapa Sales Order pelanggan yang sama.
4. Invoice mendukung partial invoice, uang muka, termin/milestone, recurring invoice,
   credit note, pembatalan, dan koreksi.
5. Invoice menjadi final dan tidak dapat diedit setelah approval.
6. Semua metode pembayaran diperlukan: kas, transfer bank, kartu, virtual account,
   giro/cek, dan payment gateway. Nilai retur barang juga dapat digunakan untuk
   mengurangi tagihan melalui credit note.
7. Satu pembayaran dapat dialokasikan ke beberapa invoice dan satu invoice dapat
   dibayar beberapa kali.
8. Uang muka, pembayaran tanpa referensi, lebih/kurang bayar, write-off, refund, biaya
   bank, dan selisih kurs diperlukan.
9. Pembayaran memerlukan approval dan posting otomatis membentuk jurnal.
10. Rekonsiliasi bank tidak diperlukan.
11. PPh 23/withholding tax dan penyimpanan bukti potong diperlukan.
12. Semua laporan payment yang ditanyakan diperlukan.

### Kesimpulan dan keputusan

- Penyelesaian task bersifat any-assignee dan pelakunya tercatat di audit trail.
- Perbedaan Sales Order dari quotation memerlukan approval dan notifikasi jelas.
- Invoice mendukung relasi many-to-many dengan Sales Order untuk pelanggan yang sama.
- Invoice terkunci setelah approval; koreksi dilakukan melalui mekanisme koreksi resmi.
- Payment mendukung seluruh metode dan skenario alokasi/penyesuaian yang ditanyakan.
- Retur barang mengurangi tagihan melalui credit note, bukan dicatat sebagai kas.
- Pembayaran memerlukan approval dan menghasilkan jurnal otomatis.
- Rekonsiliasi bank ditetapkan di luar cakupan saat ini.

## Sesi 8 — Inventory

- **Tanggal:** 2026-07-21
- **Narasumber:** Belum diisi
- **Pewawancara:** Codex
- **Status:** Selesai

### Pertanyaan sesi 8

1. Apakah stok dicatat per perusahaan, cabang, gudang, dan lokasi/bin di dalam gudang?
   Apakah satu gudang dapat digunakan oleh beberapa cabang?
2. Dokumen inventory apa yang diperlukan: goods receipt, goods issue, transfer antar
   lokasi/gudang/cabang, adjustment, stock opname, reservation, dan disposal?
3. Apakah stok negatif dilarang, diperbolehkan, atau configurable per produk/gudang?
4. Metode valuasi apa yang diperlukan: Moving Average, FIFO, Specific Identification,
   atau semuanya dapat dipilih per produk/kategori?
5. Apakah batch/lot, serial number, dan kedaluwarsa wajib dapat diaktifkan per produk?
   Apakah diperlukan FEFO/FIFO picking serta recall/traceability?
6. Apakah transfer stok menggunakan status In Transit, pengiriman dan penerimaan
   terpisah, serta approval? Bagaimana jika jumlah diterima berbeda?
7. Apakah stock opname mendukung cycle count, freeze stok, blind count, recount,
   approval selisih, dan posting adjustment otomatis?
8. Apakah reservasi stok dibuat saat Sales Order disetujui? Jika stok kurang, apakah
   dibuat backorder, task pembelian, atau keduanya?
9. Apakah landed cost seperti freight, asuransi, bea, dan biaya lain dialokasikan ke
   nilai persediaan? Dasar alokasinya nilai, kuantitas, berat, volume, atau manual?
10. Apakah setiap transaksi stok harus otomatis membentuk jurnal setelah approval atau
    posting?
11. Apakah diperlukan minimum/maximum stock, reorder point, safety stock, lead time,
    dan rekomendasi pembelian otomatis?
12. Apakah semua laporan diperlukan: stock on hand/available/reserved/in transit,
    kartu stok, aging, batch/serial traceability, kedaluwarsa, slow/dead stock,
    stock valuation, dan selisih opname?

### Jawaban

1. Stok dicatat sampai tingkat gudang dan dapat dilihat teragregasi dari tingkat
   perusahaan atau cabang. Lokasi/bin tidak diperlukan.
2. Semua dokumen inventory yang ditanyakan diperlukan: penerimaan, pengeluaran,
   transfer, adjustment, stock opname, reservation, dan disposal.
3. Stok negatif diperbolehkan.
4. Metode valuasi dapat ditentukan sendiri melalui konfigurasi.
5. Batch/lot, serial number, dan kedaluwarsa dapat diaktifkan per produk. Traceability
   diperlukan; aturan FIFO/FEFO dan recall belum dikonfirmasi.
6. Transfer dengan status In Transit, proses kirim/terima terpisah, dan penanganan
   selisih diperlukan.
7. Stock opname mendukung cycle count, freeze stok, blind count, recount, approval
   selisih, dan adjustment otomatis.
8. Reservasi stok pada Sales Order disetujui. Tindakan saat stok kurang—backorder,
   task purchasing, atau keduanya—masih perlu dipastikan.
9. Landed cost ditambahkan ke nilai persediaan. Dasar alokasi belum dipilih.
10. Transaksi stok otomatis membentuk jurnal setelah approval/posting.
11. Minimum/maximum stock, reorder point, safety stock, lead time, dan rekomendasi
    pembelian otomatis diperlukan.
12. Semua laporan inventory yang ditanyakan diperlukan.

### Kesimpulan dan keputusan

- Granularitas stok berhenti di gudang, dengan agregasi cabang/perusahaan.
- Stok negatif diizinkan.
- Metode valuasi configurable; ruang lingkup konfigurasi masih perlu dirinci.
- Tracking batch/serial/kedaluwarsa dapat diaktifkan per produk.
- Transfer dua langkah, opname lengkap, landed cost, replenishment, jurnal otomatis,
  dan laporan inventory masuk cakupan.

## Sesi 9 — Finance dan Accounting

- **Tanggal:** 2026-07-21
- **Narasumber:** Belum diisi
- **Pewawancara:** Codex
- **Status:** Selesai

### Pertanyaan sesi 9

1. Apakah chart of accounts memiliki struktur parent-child, kode otomatis/manual,
   tipe akun, mata uang akun, serta mapping akun default per transaksi, produk,
   kategori, pajak, bank, pelanggan, dan supplier?
2. Standar akuntansi apa yang menjadi acuan awal? Apakah tahun fiskal selalu Januari–
   Desember atau dapat dikonfigurasi?
3. Apakah diperlukan jurnal manual, recurring journal, accrual, reversal otomatis,
   allocation journal, dan opening balance?
4. Apakah jurnal manual memakai draft → approval → posting? Apakah jurnal yang sudah
   posted tidak boleh diedit dan koreksinya wajib reversal?
5. Apakah posting dari modul operasional dilakukan otomatis setelah dokumen disetujui,
   atau masuk antrean/draft jurnal dahulu?
6. Apakah periode dapat memiliki status Open, Soft Close, dan Hard Close? Siapa yang
   dapat membuka kembali periode dan apakah perlu approval/audit trail?
7. Multi-currency: apakah diperlukan realized/unrealized gain-loss, revaluation akhir
   periode, kurs per tanggal, dan pilihan sumber kurs manual/API?
8. Pajak Indonesia apa yang diperlukan pada awal: PPN masukan/keluaran, PPh 21/22/23/4(2),
   withholding tax, faktur pajak, serta ekspor data untuk sistem pajak?
9. Apakah diperlukan budget per akun/cabang/departemen/cost center, commitment dari PO,
   budget checking, dan approval jika melebihi budget?
10. Apakah cost center, department, project, dan analytic dimension diperlukan pada
    setiap baris jurnal dan transaksi operasional?
11. Apakah diperlukan inter-branch transaction dan balancing otomatis walaupun masih
    dalam satu perusahaan?
12. Apakah semua laporan diperlukan: trial balance, general ledger, balance sheet,
    profit and loss, cash flow, AP/AR aging, tax, budget vs actual, dan laporan per
    cabang/dimension?

### Jawaban

1. Chart of accounts mendukung parent-child, tipe akun, mata uang akun, dan mapping akun
   default untuk master serta transaksi.
2. Tahun fiskal dapat dikonfigurasi. Standar akuntansi default belum disebutkan secara
   spesifik.
3. Jurnal manual, recurring, accrual, reversal otomatis, allocation, dan opening
   balance diperlukan.
4. Jurnal mengikuti Draft → Approval → Posting; jurnal posted dikoreksi melalui reversal.
5. Jurnal operasional diperlukan, tetapi jawaban belum membedakan apakah langsung
   posted setelah approval atau masuk draft jurnal dahulu.
6. Status periode Open, Soft Close, Hard Close, reopening dengan approval, dan audit
   trail diperlukan.
7. Realized/unrealized gain-loss, revaluation, kurs per tanggal, serta sumber kurs
   manual/API diperlukan.
8. Seluruh pajak Indonesia yang ditanyakan diperlukan.
9. Budget, commitment PO, budget checking, dan approval over-budget diperlukan.
10. Cost center, department, project, dan analytic dimension diperlukan.
11. Transaksi antarcabang dan balancing otomatis diperlukan.
12. Seluruh laporan finance yang ditanyakan diperlukan.

### Kesimpulan dan keputusan

- Finance mencakup general ledger lengkap, multi-currency, lokalisasi pajak Indonesia,
  budgeting, dimensions, inter-branch, period closing, dan laporan keuangan.
- Jurnal posted immutable dan dikoreksi melalui reversal.
- Standar akuntansi default serta mode posting jurnal operasional masih perlu dipilih.

## Sesi 10 — Klarifikasi Finance dan CRM/Sales

- **Tanggal:** 2026-07-21
- **Narasumber:** Belum diisi
- **Pewawancara:** Codex
- **Status:** Selesai

### Pertanyaan sesi 10A — Klarifikasi Finance

1. Pilih standar default: **PSAK/SAK Indonesia**, **SAK ETAP**, **SAK EMKM**, atau
   hanya configurable tanpa default khusus?
2. Pilih mode jurnal operasional: **A)** langsung posted setelah dokumen approved,
   **B)** selalu masuk draft jurnal untuk approval finance, atau **C)** configurable
   per jenis transaksi?

### Pertanyaan sesi 10B — CRM/Sales

3. Apakah CRM memerlukan Lead, Contact, Account/Business Partner, Opportunity,
   sales pipeline, activity, task, meeting, call, note, dan attachment?
4. Apakah lead boleh dibuat bebas lalu dikonversi menjadi Business Partner setelah
   lolos kualifikasi? Apakah duplicate checking diperlukan?
5. Apakah tahap pipeline dapat dikonfigurasi administrator beserta probability,
   expected close date, nilai peluang, alasan won/lost, dan mandatory field?
6. Apakah lead/opportunity dapat dimiliki satu atau beberapa sales dan dipindahkan
   dengan approval/audit trail?
7. Apakah diperlukan sales territory, sales team, target/quota, komisi, dan assignment
   otomatis berdasarkan wilayah/produk/sumber lead?
8. Apakah activity dan follow-up dapat otomatis membuat task serta notifikasi lonceng?
9. Apakah diperlukan impor lead, sumber/campaign, scoring, tagging, segmentasi, dan
   consent/preference komunikasi?
10. Apakah quotation hanya dapat dibuat dari opportunity yang qualified/won, atau
    boleh langsung dari Business Partner tanpa opportunity?
11. Apakah integrasi email, WhatsApp, telepon, website form, dan calendar ditunda atau
    masuk versi awal CRM?
12. Apakah semua laporan diperlukan: funnel, conversion rate, pipeline aging,
    forecast, aktivitas sales, target vs actual, lead source, won/lost, dan performa
    per sales/team?

### Jawaban

#### Finance

1. Standar akuntansi configurable tanpa default.
2. Mode jurnal operasional configurable per jenis transaksi.

#### CRM/Sales

3. Lead, Contact, Business Partner, Opportunity, pipeline, activity, task, meeting,
   call, note, dan attachment diperlukan.
4. Lead dapat dibuat lalu dikonversi menjadi Business Partner setelah kualifikasi;
   pemeriksaan duplikasi diperlukan.
5. Tahap pipeline, probability, expected close date, nilai, alasan won/lost, dan
   mandatory field dapat dikonfigurasi.
6. Satu lead/opportunity tidak dimiliki beberapa sales. Dicatat sementara satu owner;
   aturan pemindahan owner masih perlu dikonfirmasi.
7. Sales territory, team, target/quota, komisi, dan assignment otomatis diperlukan.
8. Activity/follow-up dapat membuat task dan notifikasi berdasarkan konfigurasi.
9. Impor lead, campaign/source, scoring, tagging, segmentasi, dan consent komunikasi
   diperlukan.
10. Quotation wajib dibuat dari opportunity.
11. Integrasi email, WhatsApp, telepon, website form, dan calendar ditunda.
12. Seluruh laporan CRM/Sales yang ditanyakan diperlukan.

### Kesimpulan dan keputusan

- Standar akuntansi dan mode posting jurnal tidak memiliki default universal; keduanya
  dikonfigurasi sesuai pelanggan/jenis transaksi.
- CRM lengkap menjadi sumber opportunity sebelum quotation.
- Lead yang qualified dikonversi menjadi Business Partner sebelum proses quotation.
- Automation task/notifikasi CRM bersifat configurable.
- Integrasi channel komunikasi tidak masuk versi awal.

## Sesi 11 — Supplier Management dan Reporting

- **Tanggal:** 2026-07-21
- **Narasumber:** Belum diisi
- **Pewawancara:** Codex
- **Status:** Selesai

### Pertanyaan sesi 11A — Supplier Management

1. Konfirmasi CRM: apakah lead/opportunity hanya memiliki satu owner tetapi dapat
   dipindahkan ke sales lain? Jika dapat dipindahkan, apakah perlu approval atau cukup
   audit trail?
2. Selain identitas Business Partner, apakah profil supplier memerlukan banyak kontak,
   alamat, rekening bank, NPWP/NIK, dokumen legal, sertifikasi, kategori barang/jasa,
   wilayah layanan, mata uang, pajak, dan termin pembayaran?
3. Apakah supplier memiliki status Prospective, Active, On Hold, Blocked, dan Inactive,
   dengan approval saat aktivasi/blokir serta alasan dan audit trail?
4. Apakah diperlukan proses onboarding dan qualification supplier dengan checklist,
   dokumen wajib, masa berlaku dokumen, task, reminder, dan approval?
5. Apakah supplier dapat ditandai preferred/approved per kategori, cabang, atau produk?
   Apakah blacklist dan conflict-of-interest declaration diperlukan?
6. Apakah evaluasi supplier diperlukan berdasarkan harga, kualitas, ketepatan waktu,
   service, jumlah retur, serta penilaian manual? Apakah bobot dan periodenya configurable?
7. Apakah perubahan rekening bank supplier memerlukan maker-checker approval dan
   notifikasi khusus untuk mencegah fraud?
8. Apakah supplier portal untuk mengelola profil, menerima RFQ/PO, mengirim quotation,
   ASN, dan invoice masuk versi awal atau ditunda?

### Pertanyaan sesi 11B — Reporting

9. Selain laporan bawaan, apakah administrator dapat membuat laporan sendiri dengan
   memilih field, filter, grouping, sorting, formula, pivot, dan chart?
10. Apakah dashboard configurable per role/user dan mendukung drill-down ke transaksi?
11. Format ekspor apa yang diperlukan: Excel, CSV, PDF; apakah laporan dapat dijadwalkan
    dan dikirim melalui email?
12. Apakah laporan harus memiliki snapshot/as-of date, pembatasan data sesuai role,
    audit ekspor, dan kemampuan menyimpan serta membagikan filter/view?

### Jawaban

#### Supplier Management

1. Owner lead/opportunity dapat dipindahkan ke sales lain tanpa approval. Perubahan
   owner tetap dicatat dalam audit trail.
2. Profil supplier memerlukan banyak kontak/alamat, rekening bank, NPWP/NIK, dokumen
   legal, sertifikasi, kategori barang/jasa, wilayah layanan, mata uang, pajak, dan
   termin pembayaran.
3. Status Prospective, Active, On Hold, Blocked, dan Inactive beserta approval, alasan,
   serta audit trail diperlukan.
4. Onboarding dan qualification dengan checklist, dokumen wajib, masa berlaku, task,
   reminder, dan approval diperlukan.
5. Preferred/approved supplier, blacklist, dan conflict-of-interest declaration
   diperlukan.
6. Evaluasi supplier berdasarkan harga, kualitas, ketepatan waktu, service, retur, dan
   penilaian manual dengan bobot/periode configurable diperlukan.
7. Perubahan rekening bank supplier tidak memerlukan maker-checker approval khusus.
8. Supplier portal tidak diperlukan pada versi awal.

#### Reporting

9. Administrator dapat membuat laporan dengan memilih field, filter, grouping,
   sorting, formula, pivot, dan chart.
10. Dashboard configurable per role/user dan mendukung drill-down ke transaksi.
11. Ekspor Excel, CSV, PDF, penjadwalan, dan pengiriman laporan melalui email diperlukan.
12. Snapshot/as-of date, pembatasan data sesuai role, audit ekspor, serta penyimpanan
    dan pembagian filter/view diperlukan.

### Kesimpulan dan keputusan

- Supplier Management mencakup profile, lifecycle, onboarding, qualification,
  preferred/blacklist, conflict declaration, dan evaluasi configurable.
- Perubahan rekening bank tidak memiliki maker-checker khusus.
- Supplier portal berada di luar cakupan versi awal.
- Reporting mencakup laporan bawaan dan self-service reporting yang tetap mengikuti
  hak akses serta audit.

## Sesi 12 — Security, Deployment, API, dan Operasional

- **Tanggal:** 2026-07-21–2026-07-22
- **Narasumber:** Belum diisi
- **Pewawancara:** Codex
- **Status:** Selesai

### Pertanyaan sesi 12

1. Produk akan dijalankan cloud, on-premise, atau mendukung keduanya? Siapa yang
   melakukan provisioning dan upgrade database per pelanggan?
2. Apakah aplikasi berupa web responsive untuk desktop/tablet/mobile? Apakah aplikasi
   mobile native diperlukan?
3. Apakah login mendukung username/password, MFA, SSO Microsoft/Google, kebijakan
   password, session timeout, lockout, dan reset password oleh administrator?
4. Seberapa rinci permission: menu, aksi create/read/update/delete/approve/post/export,
   field, cabang, gudang, department, dan record milik sendiri/team?
5. Apakah segregation of duties diperlukan, misalnya pembuat tidak boleh menyetujui
   dokumen sendiri? Apakah admin dapat mengatur konflik role?
6. Audit trail perlu mencatat login, perubahan sebelum/sesudah, approval, posting,
   ekspor, impersonation, dan konfigurasi? Berapa lama audit disimpan?
7. API digunakan hanya untuk integrasi atau menjadi backend utama aplikasi? Pilih REST,
   GraphQL, atau keduanya; apakah webhook, idempotency, versioning, rate limit, API key,
   dan OAuth2 diperlukan?
8. Apakah dokumentasi API OpenAPI/Swagger, sandbox/test environment, serta integration
   log dan retry diperlukan?
9. Berapa target user bersamaan, transaksi per hari, jumlah produk, Business Partner,
   gudang, dan pertumbuhan data untuk satu pelanggan?
10. Apa target waktu respons transaksi/laporan, uptime, jam operasional, RPO, RTO,
    frekuensi backup, dan lama retensi backup?
11. Bahasa awal hanya Indonesia atau juga Inggris? Apakah timezone, format tanggal,
    angka, dan mata uang configurable per user/perusahaan?
12. Apakah diperlukan enkripsi data, antivirus attachment, batas ukuran file, retensi
    dokumen, data masking, serta mekanisme ekspor/hapus data pribadi?

### Jawaban

1. Produk mendukung deployment cloud dan on-premise. Mekanisme provisioning/upgrade
   belum ditentukan.
2. Aplikasi cukup berupa web responsive untuk desktop/tablet/mobile dan tetap
   menyediakan API. Aplikasi mobile native tidak diperlukan.
3. Login awal menggunakan username/email dan password atau Google SSO. Tidak ada
   self-registration; user dibuat melalui menu User. Akun administrator bawaan memakai
   email `yuckzzzz89@gmail.com` serta tidak dapat dihapus atau diubah oleh user lain.
4. Permission rinci mencakup menu, aksi, field, cabang, gudang, department, dan scope
   record sendiri/team.
5. Pembuat dokumen diperbolehkan menyetujui dokumennya sendiri. Konflik role configurable
   belum dikonfirmasi.
6. Audit trail mencatat seluruh event yang ditanyakan. Masa retensi belum ditentukan.
7. API hanya digunakan untuk integrasi. Gaya API dan mekanisme proteksinya belum dipilih.
8. OpenAPI/Swagger, test environment, integration log, retry, dan monitoring diperlukan.
9. Kapasitas yang disebutkan adalah user bersamaan; volume transaksi/master belum
   diberikan.
10. Sistem harus mendukung sedikitnya 100 user melakukan aktivitas secara bersamaan.
    Target response time, uptime, RPO/RTO, backup, dan retensi backup belum diberikan.
11. Sistem mendukung bahasa Indonesia dan Inggris. Timezone default Asia/Jakarta.
    Format tabel adalah `dd/MM/yyyy` dan `dd/MM/yyyy hh:ii` untuk waktu; format dokumen
    adalah `dd mmm yyyy` dan `dd mmm yyyy hh:ii` untuk waktu.
12. Enkripsi, batas ukuran file, dan data masking diperlukan. Antivirus attachment,
    retensi dokumen, serta ekspor/hapus data pribadi tidak diminta saat ini.

### Kesimpulan dan keputusan

- Produk mendukung cloud/on-premise dengan single-tenant database per perusahaan.
- Client berupa web responsive; API hanya untuk integrasi eksternal.
- Local login dan Google SSO didukung tanpa self-registration.
- Built-in administrator dilindungi dari penghapusan/perubahan oleh user lain.
- Permission granular dan self-approval diperbolehkan.
- Target kapasitas awal adalah 100 concurrent users.
- Dual-language dan format regional Indonesia ditetapkan.
- Angka SLA/backup, detail API, audit retention, dan batas file masih terbuka.

## Sesi 13 — Finalisasi Nonfungsional dan API

- **Tanggal:** 2026-07-22
- **Narasumber:** Belum diisi
- **Pewawancara:** Codex
- **Status:** Selesai

### Pertanyaan sesi 13

1. Provisioning dan upgrade: **A)** otomatis oleh platform/vendor untuk cloud dan tool
   admin untuk on-premise, **B)** selalu manual, atau **C)** model lain?
2. API integrasi: apakah setuju menggunakan REST/JSON dengan `/api/v1`, OpenAPI,
   OAuth2 client credentials/API key, idempotency, rate limit, webhook, dan audit log?
3. Apakah API perlu membaca/menulis semua transaksi sesuai permission, atau hanya
   endpoint tertentu yang diaktifkan administrator?
4. Pilih target performa: transaksi biasa p95 ≤2 detik, pencarian/list p95 ≤3 detik,
   laporan biasa ≤10 detik, dan laporan berat diproses async. Setuju atau ingin angka lain?
5. Pilih SLA awal: uptime 99,5% per bulan, RPO 15 menit, RTO 4 jam. Setuju atau ubah?
6. Pilih backup awal: full backup harian + transaction/log backup berkala, retensi 30
   hari, serta uji restore berkala. Setuju atau ubah?
7. Berapa volume target per perusahaan: transaksi/hari, produk, Business Partner,
   quotation/order/invoice per tahun, dan ukuran database?
8. Berapa lama audit trail harus disimpan: 1 tahun, 5 tahun, 10 tahun, atau configurable?
9. Batas attachment: apakah setuju default 25 MB/file, tipe file whitelist, dan total
   storage configurable? Apakah file perlu malware scanning meskipun sebelumnya tidak dipilih?
10. Untuk waktu, apakah format 24 jam yang dimaksud (`HH:mm`), misalnya 22/07/2026 14:30?
11. Apakah akun administrator bawaan boleh mengubah email/password miliknya sendiri?
    Bagaimana recovery jika akun Google/email tersebut tidak dapat diakses?
12. Apakah sistem perlu menyediakan health check, centralized log, metrics, alert,
    error tracking, dan halaman status job/integrasi?

### Jawaban

1. Memilih A: provisioning/upgrade otomatis oleh vendor untuk cloud dan melalui tool
   administrator untuk on-premise.
2. Setuju menggunakan REST/JSON `/api/v1`, OpenAPI, OAuth2/API key, idempotency, rate
   limit, webhook, dan audit log.
3. Jawaban "ya" ditafsirkan sementara bahwa API dapat mengakses seluruh transaksi
   sesuai permission; perlu konfirmasi karena pertanyaan menawarkan dua pilihan.
4. Setuju target performa: transaksi biasa p95 ≤2 detik, pencarian/list p95 ≤3 detik,
   laporan biasa ≤10 detik, dan laporan berat asynchronous.
5. Setuju uptime 99,5% per bulan, RPO 15 menit, dan RTO 4 jam.
6. Setuju full backup harian, log backup berkala, retensi 30 hari, dan uji restore.
7. Penambahan/aktivitas product master lebih dari 50 per hari dan transaksi lebih dari
   1.000 per hari. Total produk/Business Partner belum diberikan.
8. Retensi audit trail configurable.
9. Setuju attachment maksimum 25 MB/file, whitelist tipe file, storage configurable,
   dan malware scanning.
10. Setuju format waktu 24 jam menggunakan `HH:mm`.
11. Administrator bawaan boleh mengubah email/password miliknya sendiri. Recovery
    menggunakan login Google/Gmail khusus administrator. User lain menggunakan lupa
    password dari halaman login dan dapat mengubah password dari profil.
12. Health check, centralized log, metrics, alert, error tracking, dan halaman status
    background job/integrasi diperlukan.

### Kesimpulan dan keputusan

- Baseline performa, availability, recovery, backup, attachment, dan observability
  telah ditetapkan.
- Public integration API menggunakan REST yang versioned dan diaudit.
- Cloud dikelola otomatis oleh vendor; on-premise memakai admin tooling.
- Account recovery dibedakan untuk built-in administrator dan user biasa.
- Scope API dan beberapa volume total masih perlu dikonfirmasi.

## Sesi 14 — Klarifikasi Terakhir dan Batas Rilis

- **Tanggal:** 2026-07-22
- **Narasumber:** Belum diisi
- **Pewawancara:** Codex
- **Status:** Selesai; persetujuan scope prototype masih terbuka

### Pertanyaan sesi 14

1. Konfirmasi API: apakah semua endpoint transaksi aktif dan aksesnya hanya dibatasi
   permission, tanpa perlu administrator mengaktifkan endpoint satu per satu?
2. Purchasing tolerance + approval: apakah batas dapat diatur berdasarkan persentase,
   nominal, kuantitas, supplier, dan kategori? Default awal tetap 0?
3. Inventory valuation: metode apa yang tersedia—Moving Average, FIFO, dan Specific
   Identification—serta apakah dipilih per produk?
4. Jika reservasi stok tidak cukup, apakah sistem membuat backorder dan task purchasing
   sekaligus?
5. Landed cost: apakah dasar alokasi dapat dipilih per dokumen antara nilai, kuantitas,
   berat, volume, atau manual?
6. Apakah FIFO/FEFO picking serta recall batch/serial diperlukan?
7. Notifikasi approval yang "jelas": apakah wajib menampilkan jenis/nomor dokumen,
   requester, ringkasan perubahan, nilai, alasan, due date, dan tombol/deep-link aksi?
8. Reminder/eskalasi: apakah interval dan penerima eskalasi dapat dikonfigurasi per
   workflow, dengan default satu reminder saat due date?
9. Konfirmasi volume: "product lebih dari 50 per hari" berarti penambahan 50 master
   produk baru per hari atau transaksi yang melibatkan produk? Berapa perkiraan total
   produk aktif dan Business Partner?
10. Apa target waktu rilis pertama dan tiga indikator keberhasilannya?
11. Apakah konfigurasi custom field/form/workflow menggunakan Draft → Test → Publish
    dengan versioning dan rollback?

### Jawaban

1. Semua endpoint API transaksi aktif secara default dan hanya dibatasi permission
   berdasarkan user/authentication yang digunakan.
2. Tolerance purchasing dapat dikonfigurasi berdasarkan seluruh dimensi yang ditanyakan
   dengan default 0.
3. Inventory menyediakan Moving Average, FIFO, dan Specific Identification, dipilih per
   produk, dengan default FIFO.
4. Kekurangan stok membuat backorder dan task purchasing sekaligus.
5. Dasar alokasi landed cost dapat dipilih per dokumen antara nilai, kuantitas, berat,
   volume, atau manual.
6. Strategi picking dipilih pada produk dengan default FIFO. Dukungan FEFO dianggap
   bagian pilihan; proses recall masih perlu dikonfirmasi tersendiri.
7. Notifikasi approval harus menampilkan seluruh informasi yang ditanyakan.
8. Reminder/eskalasi configurable per workflow dengan default satu reminder saat due date.
9. Target jumlah produk aktif sekitar 1.000–10.000. Jumlah Business Partner belum
   ditentukan.
10. Target waktu adalah 3 hari. Indikator keberhasilan yang disampaikan: aplikasi
    berjalan normal tanpa bug.
11. Konfigurasi custom field, form, dan workflow menggunakan Draft → Test → Publish,
    versioning, dan rollback.

### Kesimpulan dan keputusan

- Scope integration API, tolerance purchasing, inventory valuation/replenishment,
  landed cost, notifikasi, reminder, dan lifecycle konfigurasi telah dikunci.
- Target kapasitas produk aktif adalah 1.000–10.000 dengan >1.000 transaksi/hari dan
  minimal 100 concurrent users.
- Target 3 hari tidak sebanding dengan cakupan ERP production-ready. Target tersebut
  diposisikan sebagai prototype/vertical slice sampai scope tiga hari disepakati.
- "Tanpa bugs" perlu diganti dengan acceptance criteria yang dapat diuji.
# Sesi 12 — Realtime Collaboration

- **Tanggal:** 2026-07-23
- **Status:** Selesai

### Hasil diskusi

- Beberapa user boleh mengedit working draft Quotation yang sama secara realtime.
- WebSocket dibuat sebagai modul pada backend ERP yang sama, bukan project/service terpisah.
- Edit memperbarui Draft setelah debounce 1000 ms dan validasi server; versi resmi baru dibentuk
  immutable ketika Submit.
- User dapat melihat presence dan field/line yang sedang diedit user lain.
- Field menggunakan soft lock sementara dengan heartbeat/TTL, bukan database lock panjang.
- Different field/line dapat digabung; same-field stale edit menghasilkan conflict dan tidak
  memakai silent last-write-wins.
- Status action tetap transactional dan hanya satu concurrent command yang berhasil.
- Deployment awal hanya satu process/instance. Redis dihapus dari scope awal; presence, room,
  dan soft lock memakai in-memory store.
- Abstraction collaboration store wajib disiapkan agar distributed store dapat ditambahkan
  sebelum deployment menjadi multi-process/instance.
