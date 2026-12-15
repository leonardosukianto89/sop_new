# Analisis sementara SOP NEW vs screenshot aplikasi lama — Batch 02

Tanggal: 28 Oktober 2026. Lanjutan [Batch 01](sop-new-screenshot-gap-batch-01.md). Total sumber yang diterima: 10 screenshot.

## Sumber dan batas analisis

| Screenshot batch ini | Isi |
| --- | --- |
| 1 | Transaksi Penjualan Barang: header, daftar barang, rincian IMEI terjual, total dan panel customer/produk. |
| 2 | Menu Report: 10 kelompok utama dan 22 pilihan laporan Stock. |
| 3 | Menu Report Penjualan Barang: 16 pilihan laporan. |
| 4 | Form parameter Report Detail Penjualan Barang: periode, filter, dan 14 pilihan Group Report. |

Penanda mengikuti Batch 01: **[T]** terlihat pada screenshot, **[U]** usulan analisis. **Ada** berarti padanan ditemukan pada kode yang diperiksa; **Parsial** berarti fondasi tersedia tetapi belum setara; **Belum ditemukan** berarti belum ditemukan field/alur/laporan khusus pada lingkup pemeriksaan; **Konfirmasi** berarti makna bisnis belum jelas.

Ini pembaruan daftar kebutuhan, bukan implementasi fitur. Pemeriksaan menggunakan source code/model/UI/service; aplikasi dan database aktif tidak diuji. Nilai transaksi, nama, alamat, dan nomor IMEI pada foto tidak disalin ke dokumen ini.

## A. Hal baru yang memperjelas Batch 01

1. Field **Salesman** sekarang terbukti ada pada penjualan, selain pada master customer. Filter laporan juga memisahkan **Salesman** dari **User/PIC**; keduanya tidak boleh langsung dianggap identik.
2. Penjualan menampilkan **dua tingkat detail**: line barang dan unit/IMEI terjual. Model Sales Invoice/Goods Issue SOP NEW belum mempunyai detail penghubung unit IMEI yang setara.
3. Field IMEI yang terlihat adalah **Kode Barang, IMEI, No. Mesin, Kondisi, Keterangan**. No. Mesin belum boleh otomatis disamakan dengan IMEI kedua.
4. Plafon/piutang merupakan informasi yang terlihat pada layar transaksi, bukan hanya master customer: **Limit Plafond, Saldo Piutang, Piutang, Sisa Plafond, dan informasi jatuh tempo**.
5. Ada baris penjualan dengan harga nol. Harga nol terlihat, tetapi label dan aturan bonus/promosi belum terlihat. Kode pricing mengizinkan harga dasar nol; gap yang masih perlu dipastikan adalah semantik dan kontrol bisnisnya, bukan sekadar kemampuan menyimpan angka nol.
6. Jenis laporan yang dibutuhkan sekarang lebih konkret: **22 laporan stok dan 16 laporan penjualan**, dengan filter lintas master/transaksi dan pilihan pengelompokan.
7. SOP NEW sudah mempunyai query report, preview, CSV/XLSX/PDF, download, saved view, dan metadata group/aggregate. Namun, dataset/query yang diperiksa belum setara dengan laporan operasional tersebut.

## B. Field Transaksi Penjualan Barang — Screenshot 1

SOP NEW memisahkan Sales Order, Sales Goods Issue, Sales Invoice dan Payment. Kesetaraan informasi dinilai lintas dokumen; tidak diasumsikan semuanya harus disimpan pada satu header.

### B1. Header

| ID | Field [T] | Status SOP NEW | Gap/pemetaan |
| --- | --- | --- | --- |
| S01 | Kode Cabang | Ada | SalesInvoice.BranchId. Sales Order tidak mempunyai BranchId langsung; konteks penjualan perlu konsisten antar dokumen. |
| S02 | Nama di samping kode cabang | Konfirmasi | Kandidat petugas/PIC atau nama cabang. CreatedBy/user tersedia; arti kontrol lama belum dipastikan. |
| S03 | Nota | Ada | SalesInvoice.Number. |
| S04 | Tanggal Nota | Ada | InvoiceDate. |
| S05 | Reff | Belum ditemukan sebagai field header khusus | [U] ReferenceNumber/ExternalReference. Angka contoh pada foto tidak menentukan jenis referensinya. |
| S06 | Customer — kode dan nama | Ada | CustomerId ke BusinessPartner. |
| S07 | No. SO | Ada/parsial | Relasi Sales Order tersedia, termasuk invoice dari beberapa SO. Jika kontrol lama menerima referensi order eksternal, perlu field terpisah [U]; jangan mengubah nomor SO internal menjadi nama channel. |
| S08 | Tanggal SO | Ada | SalesOrder.OrderDate; perlu ditampilkan pada konteks invoice. |
| S09 | Term dalam hari | Parsial | PaymentTermId tersedia pada SO/Invoice; nilai hari eksplisit dan aturan pengisian perlu dicocokkan. |
| S10 | Jatuh tempo | Ada | SalesInvoice.DueDate. |
| S11 | Salesman — kode dan nama | Belum ditemukan sebagai relasi transaksi khusus | [U] SalespersonId dan snapshot nama/kode bila diperlukan. CreatedBy/OwnerUserId tidak otomatis menjadi salesman. |

### B2. Daftar penjualan dan rincian unit

| ID | Field [T] | Status SOP NEW | Gap/pemetaan |
| --- | --- | --- | --- |
| S12 | Kode Barang | Ada | Product.Code melalui line. |
| S13 | Nama Barang | Ada | Product.Name/Description. |
| S14 | Gudang per baris | Ada | WarehouseId pada SO/Invoice line dan Goods Issue. |
| S15 | QTY | Ada | Quantity dan jumlah delivered/invoiced tersedia. |
| S16 | Harga | Ada | UnitPrice. |
| S17 | Jumlah | Ada | LineTotal. |
| S18 | Total QTY di judul daftar | Parsial | Quantity line tersedia; tampilan total qty dokumen belum setara. Total lintas UOM harus didefinisikan. |
| S19 | Rincian IMEI — Kode Barang | Parsial | Product dan StockLotSerial tersedia; detail unit aktual yang terkait ke line penjualan belum tersedia. |
| S20 | Rincian IMEI — IMEI | Parsial | StockSerialIdentifier.Value mendukung identifier unit. SalesInvoiceLine dan SalesGoodsIssueLine belum mempunyai relasi unit/daftar IMEI. |
| S21 | Rincian IMEI — No. Mesin | Belum ditemukan sebagai field khusus detail penjualan | [U] Identifier unit dengan tipe yang disepakati. Konfirmasi apakah nomor seri perangkat, nomor mesin lain, atau identitas kedua. |
| S22 | Rincian IMEI — Kondisi | Parsial | StockLotSerial.Status ada sebagai string; kondisi fisik dan snapshot kondisi ketika dijual belum dimodelkan sebagai detail penjualan. |
| S23 | Rincian IMEI — Keterangan | Belum ditemukan pada detail unit penjualan | Note invoice/line tersedia, tetapi bukan catatan per IMEI. |
| S24 | Baris dengan harga nol | Ada/konfirmasi aturan | Pricing tidak menolak base price nol. Penanda bonus, alasan, promo, dampak stok/HPP dan approval adalah [U], belum terbukti sebagai field lama. |

Usulan [U]: penghubung unit penjualan berisi invoice/order/goods-issue line, StockLotSerialId/identifier, snapshot IMEI/nomor lain/kondisi/catatan, gudang dan tanggal keluar. Validasi jumlah unit berlaku **per line yang memakai serial**, bukan terhadap total qty seluruh dokumen. Barang tanpa serial tidak otomatis wajib memiliki IMEI.

### B3. Total dan informasi kontekstual

| ID | Field/panel [T] | Status SOP NEW | Gap/pemetaan |
| --- | --- | --- | --- |
| S25 | Jumlah Rp. | Ada | SubtotalAmount dan Currency tersedia. |
| S26 | Discount (%) | Parsial | DiscountPercent pada line ada; persentase diskon header pada invoice belum ada sebagai field khusus. |
| S27 | Discount nominal | Ada/parsial | Invoice.DiscountAmount dan line discount ada. Saat create invoice, harga/diskon dihitung dari SO; pengalaman edit diskon header perlu dipastikan. |
| S28 | PPN / No. dan checkbox PPN | Parsial/konfirmasi | TaxPercent/TaxAmount tersedia. Nomor/identitas faktur pajak khusus belum ditemukan; arti tepat label No. pada form lama perlu diperjelas. |
| S29 | Keterangan | Ada | Invoice.Note. |
| S30 | TOTAL, PPN, GRAND | Ada | Overview invoice sudah menampilkan subtotal, diskon, tax, freight dan total. Tata letak/label dapat disesuaikan; tidak perlu dikategorikan sebagai seluruhnya belum ada. |
| S31 | Panel produk: nama, jenis, type | Parsial | Master katalog tersedia; panel di samping form penjualan belum setara. |
| S32 | Panel produk: Harga Price List | Parsial | Sales Price List tersedia; tampilkan konteks tanggal/UOM/tier yang dipakai [U]. |
| S33 | Panel produk: Stock per tanggal | Parsial | Saldo/ledger tersedia; tampilan stok pada tanggal transaksi perlu dilengkapi. |
| S34 | Panel customer: nama, alamat/kota, telepon | Parsial | Identitas dasar partner tersedia; kota terstruktur dan panel transaksi belum setara. |
| S35 | LIMIT PLAFOND | Belum ditemukan field/aturan khusus | Lanjutan G03 Batch 01. [U] Credit limit dengan currency dan scope yang jelas. |
| S36 | SALDO PIUTANG | Parsial | AR Open Item tersedia; agregat pada layar penjualan belum setara. |
| S37 | Piutang transaksi | Parsial/konfirmasi | Nilai invoice dan AR tersedia. Arti piutang pada panel perlu dipastikan, termasuk status pembayaran yang diperhitungkan. |
| S38 | SISA PLAFOND | Belum ditemukan sebagai proyeksi transaksi | [U] Perhitungan exposure dan remaining credit. Jangan menyimpulkan saldo pada foto sudah/belum memasukkan transaksi aktif hanya dari angkanya. |
| S39 | Informasi J-TEMPO | Parsial | DueDate tersedia; indikator jatuh tempo hari ini/lewat jatuh tempo dan kemungkinan blocking perlu ditentukan. |
| S40 | Referensi foto .JPG | Parsial | Foto produk dari berkas terlihat melalui label/tooltip. Attachment foundation tersedia; preview produk di layar transaksi belum setara. Lokasi file jaringan lama bukan spesifikasi penyimpanan baru. |

### B4. Toolbar yang terlihat

**[T]** New, Save, Cancel, Find, Edit, View, Stock, Record Moving, Cash, Stby Imei, Cek, Invoice, Paymt, Piutang, Close, F-Pjk, Export, Harga, History, H-Modal; daftar barang mempunyai Edit/Delete/Add.

- List/edit/autosave, audit, print invoice, Payment dan AR sudah mempunyai padanan fondasi.
- **Stock**, **Harga**, **Piutang**, dan **H-Modal** perlu akses kontekstual yang jelas. H-Modal belum diasumsikan sama dengan harga jual; kemungkinan terkait modal/HPP perlu konfirmasi.
- **Cash**, **Cek**, **Stby Imei**, dan **F-Pjk** belum dapat dinilai lengkap hanya dari nama tombol. Catat sebagai akses/proses yang perlu form lanjutan.
- Export report sudah ada; export penjualan/faktur pajak dengan skema khusus belum otomatis tersedia.

## C. Kelompok Report utama — Screenshot 2 dan 3

| ID | Menu [T] | Status/padanan sementara |
| --- | --- | --- |
| RC01 | Stock | InventoryStock dataset tersedia; 22 report khusus lihat bagian D. |
| RC02 | Penjualan Barang | SalesOrder dataset tersedia; belum ada dataset operasional invoice–line–IMEI yang setara; 16 report lihat bagian E. |
| RC03 | Pembelian Barang | Purchasing dataset saat ini memetakan PurchaseOrder; detail report lama belum dikirim. |
| RC04 | Pembayaran dari Customer | Payment dataset tersedia; report inbound beserta invoice/allocation perlu dataset gabungan. |
| RC05 | Pembayaran ke Supplier | Payment dataset tersedia; report outbound beserta invoice/allocation perlu dataset gabungan. |
| RC06 | Piutang Customer | Open Item AR tersedia sebagai sumber domain; belum ada dataset report AR khusus pada registry yang diperiksa. |
| RC07 | Hutang Supplier | Open Item AP tersedia sebagai sumber domain; belum ada dataset report AP khusus pada registry yang diperiksa. |
| RC08 | Kwitansi / Faktur | Print invoice dan payment tersedia; pilihan/report khusus kelompok ini menunggu screenshot. |
| RC09 | Cost Revenue | Cost layer/allocation dan jurnal operasional tersedia; dataset report cost/revenue gabungan belum ditemukan. |
| RC10 | Grafik / Tabel | Metadata dashboard/visualization tersedia; isi menu lama dan chart bisnis yang diperlukan belum terlihat. |

## D. Inventaris 22 laporan Stock — Screenshot 2

Nama laporan **[T]**. Seluruh kandidat kolom/filter berikut **[U]**, karena foto belum memperlihatkan hasil atau form parameter report stok. Status Parsial berarti sumber domain sudah ada; bukan berarti report siap pakai telah tersedia.

| ID | Nama laporan [T] | Status | Kandidat field/filter dan gap |
| --- | --- | --- | --- |
| RS01 | Saldo Barang | Parsial | Produk/kode/nama, UOM, on-hand, reserved, available, nilai stok; total lintas gudang. Dataset StockBalance ada, perlu join master dan agregasi. |
| RS02 | Saldo Barang per Gudang | Parsial | Produk, gudang, shelf, saldo/available, unit cost/nilai; filter gudang/produk. |
| RS03 | Kebutuhan Barang | Parsial | Produk/gudang, stok proyeksi, min/max, outstanding beli/jual, kebutuhan, qty usulan; perhitungan replenishment belum ditemukan. |
| RS04 | Kelebihan Barang (Over) | Parsial | Produk/gudang, saldo/proyeksi, batas max, qty/nilai lebih; rumus Over perlu disepakati. |
| RS05 | Penyesuaian / Mutasi Barang | Parsial | Tanggal, dokumen, produk, asal/tujuan, qty masuk/keluar, cost, alasan, user, status; sumber ledger/adjustment/transfer ada. |
| RS06 | Kartu Stock Barang | Parsial | Periode, produk/gudang, saldo awal, tanggal, dokumen, masuk, keluar, saldo berjalan, nilai; query ledger dan opening balance diperlukan. |
| RS07 | HP yang Pindah Gudang | Parsial | Dokumen/tanggal transfer, produk/IMEI, asal/tujuan, status kirim/terima. Transfer quantity ada; detail unit IMEI belum setara. |
| RS08 | Barang yang di Service | Parsial | Produk/IMEI, service center, kondisi, tanggal kirim/kembali, umur service, status. Case/WO ada; tracking fisik unit perlu dilengkapi. |
| RS09 | Saldo Stock Balance | Parsial/konfirmasi | Saldo produk/gudang tersedia. Arti Balance dan beda dengan Saldo Barang belum jelas; rekonsiliasi saldo vs ledger merupakan usulan, bukan hasil observasi. |
| RS10 | Saldo Stock per Tanggal | Parsial | Tanggal acuan, produk/gudang, saldo/nilai pada cutoff; perlu rekonstruksi ledger, tidak cukup membaca saldo terkini. |
| RS11 | Saldo Stock per Tanggal (dari Perincian) | Parsial/konfirmasi | Tanggal, produk/gudang, IMEI/kondisi, saldo detail. Arti Perincian perlu konfirmasi; sumber unit serial historis belum lengkap. |
| RS12 | Stock Harian HP | Parsial | Tanggal, produk/gudang, opening, receipt, issue, transfer, closing; rangkaian saldo per hari diperlukan. |
| RS13 | View Historical IMEI | Parsial | IMEI, produk, tanggal, peristiwa/dokumen, partner, gudang/kondisi sebelum–sesudah, user; histori unit end-to-end belum ada. |
| RS14 | View Standby IMEI | Parsial/konfirmasi | Produk/IMEI, gudang, kondisi, status, tanggal masuk/umur. Definisi Standby tidak diasumsikan identik dengan available atau reserved. |
| RS15 | View IMEI Pembelian | Parsial | IMEI, produk, supplier, receipt/invoice, tanggal, cost; capture unit pembelian dan penghubung dokumen masih kurang. |
| RS16 | View Kode Barang Standby | Parsial/konfirmasi | Kode/nama produk, gudang, kondisi, qty standby; tergantung definisi Standby dan agregasi unit. |
| RS17 | View Historical Kode Barang | Parsial | Produk, tanggal, jenis/dokumen mutasi, masuk/keluar, saldo; ledger ada, report gabungan belum tersedia. |
| RS18 | View IMEI Terjual | Parsial | IMEI, produk, invoice/Goods Issue, tanggal, customer, salesman, harga/kondisi; asosiasi unit terjual masih kurang. |
| RS19 | Price List per Status Barang | Parsial | Produk, kondisi/status barang, price list, UOM/tier, harga, tanggal berlaku; dimensi harga per kondisi belum tersedia sebagai relasi khusus. |
| RS20 | Ageing Stock Barang (HP) | Parsial | Tanggal acuan, produk/IMEI, tanggal asal umur, umur hari/bucket, qty/nilai. Tentukan umur dari receipt, gudang, atau sumber lain; jangan memakai CreatedAt tanpa definisi bisnis. |
| RS21 | Saldo Stock Moving | Parsial/konfirmasi | Arti Moving belum terlihat; mungkin pergerakan/klasifikasi atau konteks valuasi. Kolom/rumus baru ditetapkan setelah hasil report tersedia. |
| RS22 | Saldo Stock HP per Supplier | Parsial | Supplier, produk/IMEI, gudang, saldo/nilai; perlu provenance unit dari supplier hingga stok tersisa. Relasi ProductSupplier saja tidak membuktikan asal supplier stok aktual. |

## E. Inventaris 16 laporan Penjualan Barang — Screenshot 3

Nama laporan **[T]**. Kandidat field di bawah **[U]**; filter Detail pada bagian F sudah benar-benar terlihat. Hasil/kolom report belum ditampilkan pada screenshot.

| ID | Nama laporan [T] | Status | Kandidat field dan gap |
| --- | --- | --- | --- |
| RP01 | Detail | Parsial | Nota/tanggal, SO, customer, produk/gudang/qty/harga/diskon/pajak/nilai, salesman, PIC, referensi; perlu gabungan header–line–master dan filter bagian F. |
| RP02 | Rekapitulasi | Parsial | Dimensi terpilih, qty, bruto, diskon, pajak, netto/total, jumlah dokumen; agregasi runtime belum tersedia pada engine yang diperiksa. |
| RP03 | Perincian IMEI | Parsial | Invoice/line, IMEI, No. Mesin, kondisi, keterangan, customer, gudang, tanggal; detail unit terjual belum tersedia. |
| RP04 | Outstanding Pengiriman | Parsial | SO/line, customer, produk, ordered/cancelled/delivered, sisa kirim, tanggal/gudang, status; quantity domain ada, report khusus belum ditemukan. |
| RP05 | Pelunasan Faktur | Parsial | Invoice, customer, nilai tagihan, total settlement, sisa, status lunas, tanggal lunas; bedakan dari daftar pembayaran per kejadian. |
| RP06 | Pembayaran Faktur | Parsial | Invoice, payment, tanggal, metode, allocation, diskon/write-off, sisa; perlu join PaymentAllocation–OpenItem–Invoice. |
| RP07 | Penjualan dan Discount | Parsial | Invoice/line, produk/customer, bruto, diskon persen/nominal, netto, salesman; data diskon tersedia, report khusus belum ada. |
| RP08 | Penjualan yang Over Limit | Belum ditemukan alur/report khusus | Customer, limit berlaku, exposure saat transaksi, nilai transaksi, kelebihan, override/approver. Perlu snapshot plafon/exposure saat transaksi, bukan hanya limit hari ini. |
| RP09 | Harga Penjualan Terakhir | Parsial | Produk/customer/UOM/currency, invoice/tanggal terakhir, qty/tier, harga bruto/netto; tentukan status dokumen dan pembanding yang sah. |
| RP10 | Perbandingan Harga Penjualan | Parsial | Produk, periode/customer/salesman/UOM/currency, harga min/max/rata-rata atau transaksi pembanding; definisi pembandingan belum terlihat. |
| RP11 | Refund Penjualan Barang | Parsial | Refund, tanggal, customer, retur/credit note/invoice asal, nilai, metode, status; hubungan retur–nota–refund belum lengkap. |
| RP12 | Tukar Imei Penjualan Barang | Belum ditemukan proses/report khusus | Invoice/line, IMEI lama/pengganti, tanggal, alasan, kondisi, customer, petugas; butuh dokumen tukar dengan histori. |
| RP13 | Customer yang Tidak Aktif | Parsial/konfirmasi | Customer, salesman/area, tanggal pembelian terakhir, hari tanpa transaksi, status. Konfirmasi apakah tidak aktif berarti IsActive=false atau tidak bertransaksi selama periode tertentu. |
| RP14 | Omzet dan Penerimaan Kas Harian | Parsial | Tanggal/cabang/kas, omzet, retur, penerimaan cash/bank, titipan, refund; invoice date dan payment date harus dipisahkan. |
| RP15 | Komposisi Penjualan Barang | Parsial | Dimensi produk/merek/jenis/kelompok/model, qty/nilai, kontribusi persen; perlu agregasi dan denominator yang konsisten. |
| RP16 | Perbandingan Penjualan Barang (Sales vs Retur) | Parsial; sumber retur belum tersedia | Periode, dimensi, sales qty/nilai, retur qty/nilai, net sales, rasio retur; tentukan retur berdasarkan tanggal retur atau cohort invoice. |

## F. Field filter Report Detail Penjualan Barang — Screenshot 4

Semua label/pilihan di bagian ini **[T]**. Sebagian isi form dapat di-scroll; daftar hanya mencatat kontrol yang terlihat.

| ID | Filter | Pilihan/perilaku yang terlihat | Status SOP NEW |
| --- | --- | --- | --- |
| F01 | Periode Nota / Invoice — dari | Pemilih tanggal | Tanggal sumber ada; UI report operasional dengan tanggal awal belum tersedia. |
| F02 | Periode Nota / Invoice — s/d | Pemilih tanggal | AsOfDate tersedia pada contract, tetapi berbeda dari rentang periode; UI preview saat ini menggunakan tanggal hari berjalan. |
| F03 | Tgl SO | Checkbox | OrderDate ada; pemilihan basis InvoiceDate vs SO date belum tersedia pada report ini. |
| F04 | Kelompok Transaksi | Semua / Penjualan / Retur Penjualan | Sales ada; retur masih placeholder; combined dataset dan perlakuan nilai retur perlu dibuat. |
| F05 | PPN | Semua / Dengan PPN / Tanpa PPN | Tax data ada; filter khusus dan definisi status PPN perlu dibuat. Pajak nol tidak otomatis berarti tanpa PPN. |
| F06 | No. Invoice | Semua / pilih nilai + lookup | Nomor invoice ada; dataset report invoice dan lookup parameter belum tersedia. |
| F07 | Status | Semua / pilih nilai + lookup | Arti status belum jelas: status barang atau dokumen. Tentukan katalog/field sebelum implementasi. |
| F08 | Kode Customer | Semua / pilih customer + lookup | CustomerId ada; lookup dan filter lintas report perlu dibuat. |
| F09 | Kode Barang | Semua / pilih produk + lookup | ProductId ada pada line; report engine SalesOrder saat ini membaca header, sehingga filter detail produk belum setara. |
| F10 | Group Customer | Semua / pilih group + lookup | CustomerGroupId tersedia di master; perlu join dan keputusan memakai group saat transaksi atau group terkini. |
| F11 | Gudang | Semua / pilih gudang + lookup | WarehouseId ada pada line; perlu query detail. |
| F12 | Jenis Barang | Semua / pilih jenis + lookup | Perlu pemetaan master jenis dan join produk. |
| F13 | Salesman | Semua / pilih salesman + lookup | Master/relasi salesman belum tersedia. |
| F14 | Kelompok Barang | Semua / pilih kelompok + lookup | Hierarki category ada; pemetaan kelompok perlu ditetapkan. |
| F15 | Type Customer | Semua / pilih tipe + lookup | PartnerType belum otomatis sama dengan grosir/retail. Jangan memakai Customer/Supplier/Both sebagai pengganti tanpa pemetaan. |
| F16 | Merek | Semua / pilih merek + lookup | BrandId ada pada produk; perlu join detail. |
| F17 | User / PIC | Semua / pilih user + lookup | User/CreatedBy tersedia; tentukan apakah pencatat, PIC, atau petugas lain. Terpisah dari salesman. |
| F18 | Type | Semua / pilih type + lookup | Type/model produk perlu pemetaan dan join. |
| F19 | Kota | Semua / pilih kota + lookup | Field kota terstruktur pada partner belum tersedia. |
| F20 | Area | Semua / pilih area + lookup | Master/relasi area customer belum tersedia. |
| F21 | No. Referensi / Surat Jalan | Semua / pilih nilai + lookup | Referensi/surat jalan khusus pada penjualan belum tersedia. Konfirmasi satu pencarian lintas dua referensi atau field gabungan. |

Catatan [U]: pemilihan Semua sebaiknya tidak menyisakan filter tersembunyi; lookup harus mengikuti hak akses; validasi rentang tanggal dan parameter harus berlaku juga pada preview/export. Pada foto Batch 02 belum terlihat multi-select atau rentang kode. Batch 03 kemudian memperlihatkan rentang nomor nota dan nomor member; multi-select bebas tetap belum terbukti.

### F2. Empat belas pilihan Group Report [T]

| ID | Pilihan terlihat | Padanan/kebutuhan |
| --- | --- | --- |
| GR01 | Barang | Product pada line; join dan agregasi. |
| GR02 | Customer | Customer pada header. |
| GR03 | Salesman | Master/relasi salesman. |
| GR04 | Gudang | Warehouse pada line. |
| GR05 | Tanggal | Tentukan tanggal nota/SO sesuai basis filter. |
| GR06 | Tgl. ID | Arti tanggal ID perlu konfirmasi; mungkin waktu pencatatan, tetapi belum ditetapkan. |
| GR07 | No. Invoice | Nomor dokumen. |
| GR08 | Kelompok | Pemetaan kelompok produk. |
| GR09 | Merek | Brand produk. |
| GR10 | Jenis | Pemetaan jenis produk. |
| GR11 | Type | Pemetaan type/model produk. |
| GR12 | Status | Arti status perlu konfirmasi. |
| GR13 | User ID | User/petugas yang ditentukan, terpisah dari salesman. |
| GR14 | Total / Rekap | Agregat total; belum terlihat kolom atau rumus hasilnya. |

Pilihan tampak sebagai radio button; jangan mengasumsikan grouping bertingkat/multiple otomatis diperlukan. Tombol **OK**, **Close**, dan **E** terlihat; arti E belum dipastikan sebagai Export.

## G. Gap teknis reporting yang ditemukan dari kode

1. Registry `ReportDatasetCodes` mempunyai 10 dataset. `ReportDataEngine` memetakannya ke satu entity per dataset: Company, BusinessPartner, Product, StockBalance, Opportunity, Quotation, SalesOrder, PurchaseOrder, Payment, FinanceAccount. Belum ada dataset report khusus SalesInvoice/Line, GoodsIssue/IMEI, OpenItem/Allocation, StockLedger atau Service unit.
2. Query engine membaca scalar property dari satu entity. Belum ada join domain untuk customer–invoice–line–produk–IMEI–payment. Banyak kolom/filter pada foto tidak bisa dipenuhi hanya dengan membuat Report Definition baru.
3. Filter yang diperiksa memakai equality terhadap property. Belum ada penerapan parameter rentang tanggal, pemilihan basis tanggal, dan lookup lintas master seperti form lama. `ParameterJson` dinormalisasi/disimpan, tetapi tidak diteruskan sebagai filter dinamis ke pemanggilan data engine yang diperiksa.
4. `GroupJson` dan `AggregateJson` disimpan sebagai metadata. Pemanggilan/runtime `ReportDataEngine` belum memakai keduanya untuk group/sum/rekap. Metadata tersimpan belum berarti hasil agregasi sudah berjalan.
5. `AsOfDate` membatasi tanggal baris bila entity mempunyai property tanggal yang dikenali; ini tidak merekonstruksi histori saldo. `StockBalance` mempunyai UpdatedAt, tetapi tidak mempunyai property tanggal yang dipilih engine tersebut. Laporan saldo per tanggal harus berasal dari ledger/detail historis dan cutoff yang disepakati.
6. Preview/result table, ekspor fisik CSV/XLSX/PDF dan download sudah mempunyai kode implementasi; tidak dikategorikan sebagai belum ada. Keberhasilan runtime ekspor/PDF belum diuji pada analisis ini.
7. Dataset yang menggabungkan line barang, beberapa IMEI, dan beberapa pembayaran harus menjaga tingkat detail agar qty/nilai tidak terhitung berulang [U]. Tentukan satu baris hasil per barang, unit, invoice, atau allocation sesuai jenis laporan.
8. Laporan historical/over-limit memerlukan data kondisi/assignment/limit pada saat kejadian bila itu tujuan bisnisnya [U]. Audit perubahan field saja belum otomatis menjadi histori unit atau snapshot exposure kredit.

## H. Tambahan backlog dan kaitan dengan Batch 01

| ID | Prioritas usulan | Tambahan/penajaman |
| --- | --- | --- |
| G13 | P1 | Lengkapi konteks penjualan: referensi, SO/tanggal, salesman, term, identitas pajak setelah arti No. jelas, panel produk/customer. |
| G14 | P1 | Hubungkan unit IMEI terjual ke invoice/Goods Issue line; No. Mesin, kondisi, keterangan dan histori. Memperinci G04/G07. |
| G15 | P1 | Dataset operasional reporting yang menggabungkan invoice/detail/produk/partner dan payment/AR; perluasan sumber stok/serial/service. |
| G16 | P1 | Form filter laporan: 21 kontrol yang terlihat dan 14 pilihan Group Report; parameter/query/agregasi runtime yang setara. |
| G17 | P1/P2 | Paket 22 laporan stok; mulai saldo, kartu stok, saldo per tanggal dan IMEI tersedia/terjual sesuai definisi Standby. |
| G18 | P1/P2 | Paket 16 laporan penjualan; mulai Detail/Rekap, IMEI, outstanding pengiriman dan pembayaran/pelunasan. Retur/refund/tukar bergantung fitur domainnya. |
| G19 | P1 | Saldo historis dan cutoff laporan; jejak asal supplier/unit; snapshot kondisi/limit/assignment sesuai kebutuhan. Memperinci G09. |
| G20 | P2/konfirmasi | Tetapkan semantik harga nol: apakah bonus/promo, kontrol persetujuan, serta penyajian qty/nilai/HPP; angka nol sudah didukung pricing. |

**G03** kini terbukti juga diperlukan di transaksi dan laporan: limit, exposure, sisa plafon, overdue dan report Over Limit. **G02** diperkuat oleh filter wilayah/salesman. **G05** diperlukan untuk report Sales vs Retur, refund dan transaksi retur. **G11** diperlukan untuk Barang yang di Service.

## I. Hal yang tetap belum bisa dipastikan

- Arti nama di samping cabang, Reff, No. Mesin, No. pada PPN/No., Status report, Tgl. ID, Standby, Moving dan Balance.
- Kebijakan kredit: saldo sebelum/sesudah transaksi, outstanding order yang dihitung, blocking atau warning, serta override.
- Arti Customer Tidak Aktif, basis umur Ageing, perbandingan harga, dan cohort penjualan vs retur.
- Kolom keluaran, subtotal, pembulatan, tanda retur, layout cetak, serta data yang tidak terlihat akibat scroll.
- Rincian menu Report Pembelian, Pembayaran Customer/Supplier, Piutang/Hutang, Kwitansi/Faktur, Cost Revenue dan Grafik/Tabel.
- Kebutuhan penjualan langsung tanpa quotation/SO belum terbukti hanya karena foto lama menggabungkan informasi pada satu layar.

## J. Bukti kode utama

| Area | Sumber repository |
| --- | --- |
| Header dan detail penjualan | `SOPMODEL/Entities/Sales/SalesOrder.cs`, `SalesOrderLine.cs`, `SalesInvoice.cs`, `SalesInvoiceLine.cs`, `SalesGoodsIssue.cs` |
| Form invoice/Goods Issue | `SOP/Pages/SalesInvoices/Create.cshtml`, `Overview.cshtml.cs`; `SOP/Pages/SalesOrders/CreateGoodsIssue.cshtml` |
| Harga/diskon nol | `SOPDB/Sales/QuotationService.cs` bagian validasi baseUnitPrice dan `SOPDB/Sales/SalesInvoiceService.cs` bagian perhitungan line |
| Serial/identifier/status unit | `SOPMODEL/Entities/Inventory/InventoryModels.cs` bagian StockLotSerial dan StockSerialIdentifier |
| Registry/metadata reporting | `SOPMODEL/Entities/Reporting/ReportingModels.cs`; `SOPAPPLICATION/Reporting/ReportingContracts.cs` |
| Dataset, filter dan as-of query | `SOPDB/Reporting/ReportDataEngine.cs` |
| Eksekusi report/parameter | `SOPDB/Reporting/ReportingService.cs` bagian ExecuteAsync |
| UI report dan parameter preview | `SOP/Pages/Reports/Create.cshtml`, `Overview.cshtml`, `Overview.cshtml.cs`; `SOP/Pages/Shared/_Layout.cshtml` tree Reporting |
| CSV/XLSX/PDF dan download | `SOPDB/Reporting/ReportFileWriter.cs`, `ReportExportWorker.cs`; `SOP/Pages/Reports/Download.cshtml.cs` |

Batch ini memperluas daftar pertama. Seluruh usulan kolom report tetap perlu dibandingkan dengan screenshot hasil laporan sebelum dijadikan spesifikasi final.

## K. Pembaruan lanjutan

[Batch 03](sop-new-screenshot-gap-batch-03.md) menambahkan F22–F31, 13 laporan pembelian, 16 pembayaran customer/supplier dan 21 piutang/hutang. Inventaris filter menjadi 31 baris parameter/kontrol; 14 pilihan grouping tidak berubah. Grafik/Tabel dan Utility dicatat pada [Batch 04](sop-new-screenshot-gap-batch-04.md), form pembayaran pada [Batch 05](sop-new-screenshot-gap-batch-05.md). Gunakan [daftar kumulatif](README.md) untuk jumlah dan backlog terbaru.
