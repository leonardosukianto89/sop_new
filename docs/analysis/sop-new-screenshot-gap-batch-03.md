# Analisis SOP NEW — Batch 03: filter lanjutan dan laporan keuangan operasional

Tanggal: 28 Oktober 2026. Lanjutan [Batch 02](sop-new-screenshot-gap-batch-02.md). Batch ini mencakup enam screenshot tambahan: bagian bawah filter Detail Penjualan, menu Pembelian, Pembayaran Customer, Pembayaran Supplier, Piutang dan Hutang. Pada akhir penerimaan batch ini terdapat 16 lampiran dan 88 entri menu laporan pada tujuh kelompok. Rekap terbaru ada pada [daftar kumulatif](README.md).

## Cara membaca

**[T]** = label/pilihan terlihat pada screenshot. **[U]** = kandidat field/rumus/proses yang diusulkan. Nama menu belum membuktikan kolom keluaran atau proses posting di baliknya. **Parsial** berarti sumber domain ditemukan tetapi report/alur belum setara; bukan hasil UAT. Analisis memakai source code tanpa menjalankan transaksi atau mengubah database.

## A. Sepuluh tambahan filter Detail Penjualan [T]

ID melanjutkan F01–F21 pada Batch 02. Merek, User/PIC, Type, Kota, Area, No. Referensi/Surat Jalan dan 14 pilihan Group Report yang terlihat kembali tidak dihitung ulang.

| ID | Field | Pilihan/kontrol terlihat | Gap SOP NEW |
| --- | --- | --- | --- |
| F22 | Propinsi | Semua / pilih nilai + lookup | Belum ada provinsi terstruktur pada BusinessPartner. Perlu master/relasi dan filter query. |
| F23 | Keterangan | Semua / isi nilai | Note invoice/line ada; perlu tentukan catatan mana dan pencocokan exact/contains. Foto tidak membuktikan operator pencarian. |
| F24 | Harga Penjualan per Barang | Semua / >= / <= dan satu nilai pembanding | UnitPrice tersedia; engine report yang diperiksa baru memakai equality. Pastikan harga sebelum/sesudah diskon, UOM dan currency. Ini bukan dua batas minimum–maksimum sekaligus. |
| F25 | Nilai Penjualan per Nota | Semua / >= / <= dan satu nilai pembanding | Total invoice tersedia; perlu filter pada tingkat header, lalu detail mengikuti nota terpilih. Tentukan total sebelum/sesudah pajak/diskon. |
| F26 | Multi No. Nota | Semua / nomor awal s/d nomor akhir | Rentang nomor nota terbukti terlihat. Urutan kode alfanumerik dan inklusivitas batas perlu ditetapkan. Belum ada bukti multi-select bebas. |
| F27 | No. Anggota / Member | Semua / nomor awal s/d nomor akhir | MemberNumber pada customer belum ditemukan; perlu field, indeks dan filter rentang. |
| F28 | Cara Pembayaran | Semua / Tunai / NonTunai | PaymentMethod/Term ada; arti Tunai perlu konfirmasi: metode uang tunai atau cara penjualan tunai/kredit. Jangan otomatis menyamakannya dengan Cash vs BankTransfer. |
| F29 | Mata Uang | Semua / pilih currency + lookup | CurrencyId tersedia; perlu filter report. Total lintas currency tidak boleh dijumlahkan sebagai satu nominal tanpa aturan konversi [U]. |
| F30 | Lokasi Barang | Semua / pilih lokasi + lookup | Shelf/gudang tersedia; perlu tentukan apakah lokasi saat transaksi atau posisi barang sekarang dan hubungan ke invoice/Goods Issue. |
| F31 | Status Pembayaran | Semua / Lunas / Belum Lunas | OpenItem/Allocation tersedia; perlu filter pada invoice dan tanggal acuan. Konfirmasi apakah pembayaran parsial masuk Belum Lunas dan kapan giro dianggap settlement. |

Total inventaris filter menjadi **31 baris parameter/kontrol**: tanggal mulai/akhir dihitung terpisah sesuai Batch 02, sedangkan setiap kelompok rentang nota/member dihitung satu. Jumlah pilihan Group Report tetap **14**. Form masih mempunyai scrollbar; tidak diasumsikan sudah seluruhnya terlihat.

## B. Tiga belas laporan Pembelian Barang

Nama laporan **[T]**; seluruh kandidat kolom/filter di kolom terakhir **[U]**. Hasil report belum tersedia.

| ID | Nama laporan | Status | Kandidat field dan gap |
| --- | --- | --- | --- |
| RB01 | Detail | Parsial | Invoice/tanggal, supplier, PO/receipt, produk, gudang, qty, harga, diskon, pajak, nilai, referensi. Purchasing dataset sekarang hanya membaca header PO. |
| RB02 | Rekapitulasi | Parsial | Periode, dimensi supplier/produk/gudang, qty/nilai/diskon/pajak, total. Perlu join dan agregasi runtime. |
| RB03 | Perincian IMEI | Parsial | Invoice/receipt line, produk, IMEI/identifier, kondisi, gudang, cost. Input dan relasi unit pembelian belum lengkap. |
| RB04 | Pembayaran Faktur | Parsial | Supplier invoice, Open Item AP, payment/allocation, tanggal, metode, nilai settlement, biaya bila dipakai, sisa. Perlu query gabungan. |
| RB05 | Outstanding Penerimaan | Parsial | PO/line, produk, ordered/received/cancelled, sisa terima, supplier, gudang, tanggal kebutuhan. Quantity sumber tersedia. |
| RB06 | Order Pembelian Barang | Parsial | PO/tanggal, supplier, produk, qty, harga, nilai, status penerimaan/invoice. Header PO tersedia, report detail belum setara. |
| RB07 | History IMEI Pembelian | Parsial | IMEI, dokumen asal, tanggal, supplier, kejadian pindah/tukar/retur/service, lokasi/kondisi. Histori unit belum lengkap. |
| RB08 | Harga Pembelian Terakhir | Parsial | Produk, supplier, invoice/tanggal terakhir, UOM, currency, harga/diskon, qty. Tentukan basis harga PO vs invoice vs landed cost. |
| RB09 | Perbandingan Harga Pembelian | Parsial | Produk, supplier/periode, UOM/currency, qty/tier, harga bruto/netto. Rumus pembanding belum terlihat. |
| RB10 | Refund Pembelian Barang | Parsial | Supplier, refund, retur/debit note/invoice asal, tanggal, nominal, metode, status. Payment Refund ada, alur sumber retur belum lengkap. |
| RB11 | Tukar Imei Pembelian Barang | Belum ditemukan proses/report khusus | Supplier, dokumen asal, IMEI lama/pengganti, alasan, tanggal, kondisi, user. |
| RB12 | Status Terakhir Imei Pembelian | Parsial | IMEI asal pembelian, status/kondisi/lokasi terakhir, tanggal dan sumber perubahan. Bedakan status tersedia/terjual dari kondisi fisik. |
| RB13 | Komposisi Pembelian Barang | Parsial | Dimensi produk/merek/jenis/kelompok/supplier, qty/nilai dan kontribusi persen. Memerlukan agregasi dan basis netto yang disepakati. |

## C. Delapan laporan Pembayaran dari Customer

Nama **[T]**, kolom **[U]**. Belum ada dataset gabungan report payment–allocation–invoice–instrument–advance pada engine yang diperiksa.

| ID | Nama laporan | Status | Kandidat field dan gap |
| --- | --- | --- | --- |
| PC01 | Perincian Pembayaran | Parsial | Customer, payment/tanggal, invoice/allocation, metode, kas/bank, amount, diskon/write-off, referensi, status. |
| PC02 | Rekapitulasi Pembayaran | Parsial | Periode, customer/cabang/metode, total payment, applied/unapplied, jumlah dokumen. Agregasi belum berjalan pada report engine. |
| PC03 | Summary Pembayaran | Parsial/konfirmasi | Ringkasan penerimaan/alokasi per dimensi; beda dengan Rekapitulasi perlu contoh hasil. |
| PC04 | Pencairan Giro Customer | Parsial | Nomor giro, customer, bank, tanggal terima/jatuh tempo/setor/cair, nominal, status/tolak. Model instrument ada; event lifecycle dan form pencairan belum ditemukan. |
| PC05 | Perincian Ageing Schedule Giro | Parsial | Giro/customer/bank, tanggal acuan/jatuh tempo, sisa belum cair, umur/bucket, status. Pisahkan umur giro dari umur invoice. |
| PC06 | Pembayaran Titipan / Deposit | Parsial | Customer, sumber titipan, tanggal, invoice tujuan, nominal pemakaian, sisa, refund. Buku mutasi dan pemakaian titipan belum lengkap. |
| PC07 | Daftar Master Customer | Parsial | Kode/nama, group/type, wilayah, salesman, kontak, TOP/plafon, aktif; BusinessPartner report ada, field customer lanjutan masih kurang. |
| PC08 | Titipan Customer | Parsial | Customer, currency, saldo awal titipan, penerimaan, penggunaan, refund, saldo akhir. Jangan otomatis menyamakan seluruh unapplied payment dengan titipan bisnis. |

## D. Delapan laporan Pembayaran ke Supplier

| ID | Nama laporan [T] | Status | Kandidat field/gap [U] |
| --- | --- | --- | --- |
| PS01 | Perincian Pembayaran | Parsial | Supplier, payment/tanggal, invoice AP, allocation, metode, kas/bank, nominal, biaya bila dipakai, referensi, status. |
| PS02 | Rekapitulasi Pembayaran | Parsial | Periode, supplier/cabang/metode, amount/applied/unapplied, jumlah dokumen. |
| PS03 | Summary Pembayaran | Parsial/konfirmasi | Ringkasan pengeluaran/alokasi; perbedaan dengan Rekapitulasi menunggu output. |
| PS04 | Pencairan Giro Supplier | Parsial | Supplier, giro/bank, tanggal terbit/jatuh tempo/cair, nominal, status; perlu lifecycle instrumen keluar dan dampak kas/AP. |
| PS05 | Perincian Ageing Schedule Giro | Parsial | Supplier/giro, tanggal acuan/jatuh tempo, sisa belum cair, bucket umur, status. |
| PS06 | Pembayaran Titipan / Deposit | Parsial | Supplier, sumber advance, tanggal, invoice tujuan, penggunaan, sisa/refund. |
| PS07 | Daftar Master Supplier | Parsial | Kode/nama, group, kontak, wilayah bila dibutuhkan, TOP, rekening, aktif. Detail field lama belum terlihat. |
| PS08 | Titipan Supplier | Parsial | Supplier, currency, opening, advance keluar, pemakaian, refund diterima, saldo akhir. |

## E. Sepuluh laporan Piutang Customer

| ID | Nama laporan [T] | Status | Kandidat field/gap [U] |
| --- | --- | --- | --- |
| AR01 | Piutang Customer | Parsial | Customer/invoice, tanggal/jatuh tempo, currency, nilai awal, settlement, outstanding, status. Open Item AR ada; report khusus belum ada. |
| AR02 | Piutang yang akan Jatuh Tempo | Parsial | Tanggal acuan, rentang jatuh tempo/horizon, customer/invoice, outstanding, hari menuju jatuh tempo. Horizon belum diketahui. |
| AR03 | Piutang dan Pembayaran Customer | Parsial | Invoice, payment/allocation, tanggal efektif, nilai tagihan/pembayaran, sisa. Hindari penggandaan tagihan pada beberapa allocation. |
| AR04 | Pembayaran Piutang per Jenis | Parsial/konfirmasi | Customer, payment, jenis, amount, invoice/sisa. Arti Jenis perlu form: metode, instrumen, atau klasifikasi lain. |
| AR05 | Piutang per Tanggal | Parsial | Cutoff, customer/invoice, nilai/settlement sampai cutoff, sisa historis. Outstanding terkini bukan saldo pada tanggal lalu. |
| AR06 | Kartu Piutang Customer | Parsial | Periode/customer/currency, saldo awal, tanggal/dokumen, penambahan/pengurangan, saldo berjalan. |
| AR07 | Rekapitulasi Kartu Piutang Customer | Parsial | Customer/currency, opening, mutasi debit/kredit, closing; agregasi kartu. |
| AR08 | Ageing Schedule Piutang Customer | Parsial | Cutoff, customer/invoice, due date, outstanding historis, hari/bucket umur. Basis umur dan batas bucket menunggu form/hasil. |
| AR09 | Piutang dan Pembayaran / Titipan | Parsial | Tagihan, pembayaran invoice, titipan diterima/digunakan/tersisa, sisa tagihan. Pisahkan pembayaran dan pemakaian titipan agar tidak dihitung dua kali. |
| AR10 | Piutang Customer ( + Saldo Awal ) | Parsial/konfirmasi | Saldo awal dan sumbernya, invoice lama/baru, settlement, sisa. Belum jelas saldo awal periode report atau saldo bawaan saat migrasi. |

## F. Sebelas laporan Hutang Supplier

| ID | Nama laporan [T] | Status | Kandidat field/gap [U] |
| --- | --- | --- | --- |
| AP01 | Hutang Supplier | Parsial | Supplier/invoice AP, tanggal/jatuh tempo, currency, original/settled/outstanding, status. |
| AP02 | Hutang yang akan Jatuh Tempo | Parsial | Tanggal acuan/horizon, supplier/invoice, due date, outstanding, sisa hari. |
| AP03 | Hutang dan Pembayaran Supplier | Parsial | Invoice, payment/allocation, tanggal efektif, nilai tagihan, pelunasan, sisa. |
| AP04 | Pembayaran Hutang per Jenis | Parsial/konfirmasi | Supplier, payment/jenis, invoice, amount, sisa; definisi jenis perlu dipastikan. |
| AP05 | Hutang per Tanggal | Parsial | Saldo AP historis sampai cutoff; rekonstruksi invoice dan settlement. |
| AP06 | Kartu Hutang Supplier | Parsial | Periode/supplier/currency, opening, dokumen/tanggal, penambahan/pengurangan, saldo berjalan. |
| AP07 | Rekapitulasi Kartu Hutang Supplier | Parsial | Supplier/currency, saldo awal, mutasi, saldo akhir. |
| AP08 | Ageing Schedule Hutang Supplier | Parsial | Cutoff, supplier/invoice, due date, outstanding historis, umur/bucket. |
| AP09 | Hutang dan Pembayaran / Titipan | Parsial | Invoice AP, pembayaran, advance ke supplier, pemakaian/refund/saldo advance, sisa hutang. |
| AP10 | Perhitungan Hutang - Piutang ( Netting ) | Belum ditemukan report khusus | Partner, dokumen AR/AP, currency, saldo masing-masing, nilai yang dapat diperhitungkan, sisa AR/AP. Nama menu membuktikan laporan perhitungan, belum membuktikan settlement/posting otomatis. |
| AP11 | Hutang Supplier ( + Saldo Awal ) | Parsial/konfirmasi | Saldo awal periode atau saldo bawaan, sumber dokumen, invoice/mutasi, settlement dan closing. |

## G. Gap sumber data dan aturan yang perlu disepakati

- `OpenItem` sudah mempunyai partner, branch, currency, source document, DocumentDate, DueDate, OriginalAmount, SettledAmount dan OutstandingAmount. Ini fondasi AR/AP, bukan report ageing/kartu/as-of siap pakai.
- `Payment` dan `PaymentAllocation` sudah mendukung penerimaan/pengeluaran, metode, bank, tanggal transaksi/value date, nominal, alokasi, discount/write-off dan sisa unapplied.
- `PaymentInstrument` sudah mempunyai nomor, bank, IssueDate, DueDate, amount dan status Received/Deposited/Cleared/Bounced/Cancelled. Enum status tidak otomatis menyediakan event tanggal setor/cair/tolak atau form mutasinya; service yang diperiksa belum menyediakan command lifecycle giro tersebut.
- Field hasil hitung untuk laporan historis harus mempertimbangkan tanggal efektif pembayaran, pembatalan dan koreksi, bukan mengambil SettledAmount hari ini untuk semua cutoff [U]. Basis invoice date, posting date, transaction date dan value date perlu konsisten.
- Umur **giro** dan umur **piutang/hutang invoice** adalah dua perhitungan berbeda [U]. Bucket belum terlihat; tidak diasumsikan otomatis 30/60/90 hari.
- Nama report `+ Saldo Awal` belum membuktikan kebutuhan impor/migrasi. Jika saldo bawaan memang diperlukan, kandidat [U] adalah dokumen opening per partner/invoice, tanggal saldo, tanggal jatuh tempo, currency, nominal, sumber legacy dan kontrol duplikasi. Saldo awal periode report dapat dihitung dari histori tanpa membuat opening baru.
- BusinessPartner dapat berperan Both, tetapi itu belum berarti ada settlement netting. Jika nantinya diminta, dokumen AR/AP terpilih, amount offset, tanggal, currency, approval, jejak jurnal dan saldo tersisa merupakan [U] tambahan proses.
- Invoice lunas tidak selalu sama dengan pembayaran tunai: discount/write-off/titipan/giro dapat memengaruhi settlement. Definisi status pembayaran dan Cara Pembayaran pada filter harus ditentukan [U].

## H. Backlog lanjutan

| ID | Prioritas usulan | Lingkup |
| --- | --- | --- |
| G21 | P1/P2 | Paket 13 laporan pembelian dengan dataset PO–receipt–invoice–IMEI–payment. |
| G22 | P1/P2 | Paket 8 laporan pembayaran customer dan 8 supplier. |
| G23 | P1 | Paket 10 laporan piutang dan 11 hutang, termasuk kartu, ageing, saldo per tanggal. |
| G24 | P1 | Lifecycle giro dan histori tanggal/status; memperinci G08. |
| G25 | P1 | Buku titipan/advance dan dokumen pemakaian/refund; memperinci G08. |
| G26 | P1/konfirmasi | Definisi dan sumber saldo awal AR/AP. Alur opening khusus hanya bila dibutuhkan. |
| G27 | P2/konfirmasi | Report perhitungan netting AR/AP; settlement otomatis merupakan usulan terpisah. |
| G28 | P1 | Rekonstruksi saldo dan settlement historis untuk cutoff; memperinci G19. |
| G29 | P1/P2 | Tambahan F22–F31, operator numeric/range dan pemetaan lunas/tunai/lokasi. Memperinci G16. |

## I. Bukti kode

Sumber: `SOPMODEL/Entities/Finance/Payments.cs`; `SOPAPPLICATION/Finance/PaymentContracts.cs`; `SOPDB/Finance/PaymentService.cs`; `SOP/Pages/Payments/Overview.cshtml.cs`, `AddAllocation.cshtml`, `OpenItemSource.cshtml`; `SOPMODEL/Entities/Purchasing/PurchasingModels.cs`; `SOPDB/Purchasing/PurchasingService.cs`; `SOPDB/Sales/SalesInvoiceService.cs`; `SOPMODEL/Entities/MasterData/BusinessPartner.cs`; `SOPDB/Reporting/ReportDataEngine.cs` dan `ReportingService.cs`.

## J. Rekap saat akhir Batch 03

22 Stock + 16 Penjualan + 13 Pembelian + 8 Pembayaran Customer + 8 Pembayaran Supplier + 10 Piutang + 11 Hutang = **88 entri submenu laporan**. Ini hitungan akses menu, bukan 88 mesin report independen atau 88 fitur yang seluruhnya belum ada. Beberapa dapat berbagi dataset dan variasi filter/grouping.

Lanjutan [Batch 04](sop-new-screenshot-gap-batch-04.md) mencatat Grafik/Tabel dan Utility. [Batch 05](sop-new-screenshot-gap-batch-05.md) mencatat form pembayaran beserta klarifikasi langsung pengguna.
