# Analisis sementara SOP NEW vs screenshot aplikasi lama — Batch 01

Tanggal: 28 Oktober 2026. Sumber: enam screenshot yang dikirim pengguna dan source code pada workspace SOP NEW.

Dokumen ini adalah baseline historis Batch 01. Lihat [daftar kumulatif](README.md) untuk seluruh kiriman terbaru, termasuk laporan/Utility dan form pembayaran customer/supplier.

## Ruang lingkup dan cara membaca

- Ini inventaris kebutuhan dan gap sementara, bukan persetujuan implementasi atau perubahan proses bisnis.
- Screenshot 1, 2, dan 5 memperlihatkan menu. Field di balik menu tersebut belum bisa dipastikan sebelum screenshot form tersedia.
- Screenshot 3, 4, dan 6 memperlihatkan form Master Stock Barang, Customer, dan Pembelian.
- Pemeriksaan SOP NEW dilakukan terhadap entity, Razor Pages, application contract, service, dan persistence terkait. Aplikasi/database aktif tidak dijalankan atau diubah; status ini bukan hasil UAT.
- **Ada**: padanan ditemukan dalam kode/model/UI yang diperiksa; tidak berarti keseluruhan modul sudah lolos UAT.
- **Parsial**: fondasi tersedia, tetapi field, tampilan, atau alurnya belum setara.
- **Belum ditemukan**: belum ditemukan field/proses native khusus dalam lingkup kode yang diperiksa. `CustomData` dan fondasi Custom Field tidak otomatis berarti field tersebut sudah dikonfigurasi dan terhubung pada form.
- **Konfirmasi**: istilah, pemetaan, atau detail belum cukup jelas dari foto.
- **[T]** = label/field/menu terlihat pada screenshot. **[U]** = usulan field/proses dari analisis; bukan hasil pembacaan form yang belum dikirim.
- Nilai contoh, nama orang, alamat, nomor identitas, dan nominal transaksi pada foto tidak disalin menjadi kebutuhan atau seed data.

## Temuan utama

1. SOP NEW sudah mempunyai Product, Category, Brand, Product Type, UOM, barcode/identifier, gudang/shelf, stok/ledger, serial/IMEI model, reorder policy, Business Partner, kelompok partner, bank/rekening, currency, payment term, pembelian, penjualan, pembayaran, histori, dan pencetakan beberapa transaksi.
2. Gap profil customer paling jelas: cabang customer, klasifikasi customer yang lebih rinci, alamat terstruktur, pemilik, kontak tambahan, identitas/alamat faktur, blacklist, salesman, plafon, membership, dan ringkasan piutang/titipan.
3. Gap produk paling jelas: warna/varian, pemetaan jenis–kelompok–model yang tegas, status/kondisi barang, serta ringkasan stok/HPP/order seperti screenshot dalam satu tampilan.
4. Serial/IMEI sudah dimodelkan, tetapi form Goods Receipt dan Sales Goods Issue belum menyediakan daftar IMEI per unit. Transfer detail juga belum memiliki referensi serial. Tukar IMEI, pindah IMEI, dan ubah kondisi IMEI belum ditemukan sebagai proses khusus.
5. Retur customer dan supplier masih berupa halaman placeholder. Jenis `Refund`/`Advance` pada Payment dan jenis Open Item sudah ada, tetapi itu belum sama dengan alur retur–nota koreksi–refund atau buku titipan yang lengkap.
6. Pembelian tersedia sebagai rangkaian PR → PO → Goods Receipt → Supplier Invoice. Screenshot lama menggabungkan banyak informasi dalam satu layar; kesetaraan perlu dipetakan per dokumen, bukan hanya menyamakan nama menu.
7. Kode sudah mempunyai cost layer, cost allocation, dan operational posting processor. Karena itu HPP/jurnal tidak dikategorikan sebagai sepenuhnya belum ada. Yang belum setara adalah tampilan, cakupan alur, konfigurasi, dan verifikasinya. Processor terkait bergantung pada account mapping; runtime belum diuji pada analisis ini.

## A. Inventaris menu Tabel — Screenshot 1

Field pada tabel ini adalah **[U] usulan minimum**, karena foto hanya memperlihatkan menu.

| ID | Menu lama [T] | Padanan/status SOP NEW | Field minimum/usulan dan pekerjaan tersisa |
| --- | --- | --- | --- |
| T01 | Tabel Barang/Produk | Ada: Product dan katalog produk | Kode, nama, category, brand, product type, satuan, tracking, aktif; gap rinci lihat bagian C. |
| T02 | Tabel Propinsi | Belum ditemukan sebagai master wilayah khusus | Kode, nama provinsi, aktif; relasi kota dan area [U]. |
| T03 | Tabel Bank | Ada: Bank | Kode, nama bank; gunakan master/rekening yang tersedia. Field lama lainnya menunggu form. |
| T04 | Tabel Jenis Pembayaran | Ada: Payment Method | Kode, nama, tipe, arah penerimaan/pengeluaran, kebutuhan rekening/instrumen, aktif. |
| T05 | Tabel Mata Uang | Ada: Currency/Exchange Rate | Kode, nama, simbol, precision, rounding, kurs/tanggal. Tidak perlu membuat master duplikat. |
| T06 | Tabel Perusahaan / Group | Parsial; Company/Branch dan Business Partner Group tersedia | Kode, nama, jenis group/perusahaan, induk, aktif [U]. Perlu konfirmasi apakah ini perusahaan internal atau pengelompokan pihak eksternal. |
| T07 | Tabel Jenis Barang | Parsial: Category/Product Type | Kode, nama, deskripsi, aktif [U]. Tentukan arti jenis pada sistem lama. |
| T08 | Tabel Kelompok Barang | Parsial: Category memiliki ParentId | Kode, nama, parent/jenis, aktif [U]. Pastikan perlu level terpisah atau cukup hierarki category. |
| T09 | Tabel Type Barang | Parsial: ProductTypeMaster | Kode, nama model/type, merek, jenis/kelompok [U]. ProductTypeMaster saat ini tidak memiliki relasi merek; jangan otomatis menganggapnya identik dengan model HP. |
| T10 | Tabel Merek Barang | Ada: ProductBrand | Kode, nama, deskripsi, aktif. |
| T11 | Tabel Status Barang | Parsial: IsActive, status lot/serial, quarantine/blocked quantity | Kode status/kondisi, nama, deskripsi, aturan boleh jual/pindah [U]. Aktif/nonaktif tidak cukup untuk mewakili semua kondisi barang. |
| T12 | Tabel Gudang | Ada: Warehouse dan WarehouseProductLocation | Kode, nama, cabang, tipe, alamat, shelf/lokasi, aktif. |
| T13 | Tabel Satuan | Ada: UnitOfMeasure/ProductUom | Kode, nama, simbol, precision, konversi, satuan dasar. |
| T14 | Tabel Warna | Belum ditemukan sebagai master/relasi native | Kode, nama warna, aktif; relasi ke produk/varian [U]. |
| T15 | Tabel Reason | Parsial: InventoryAdjustmentReason | Kode, nama, allowed type, aktif tersedia. Cakupan alasan retur, tukar IMEI, kondisi, dan transaksi lain menunggu form [U]. |

## B. Inventaris menu Master — Screenshot 2

| ID | Menu [T] | Status/padanan | Gap atau field yang perlu dicatat |
| --- | --- | --- | --- |
| M01 | Stock Barang | Ada/parsial: Product, Inventory | Identitas, gudang, saldo, harga dan min/max; lihat bagian C. |
| M02 | Proses Stock | Konfirmasi | Ada posting ledger dan adjustment. Arti proses lama belum terlihat. Kandidat [U]: periode, gudang, produk, jenis proses, preview selisih, hasil proses. |
| M03 | Proses Min-Max | Parsial: ReorderPolicy | Min, max, reorder point, safety stock, lead time, order multiple tersedia. Proses menghitung usulan pembelian/transfer massal belum ditemukan. Kandidat hasil [U]: stok proyeksi, kebutuhan, qty usulan, sumber pemenuhan. |
| M04 | Customer | Parsial: BusinessPartner Customer/Both | Lihat bagian D. |
| M05 | Salesman | Belum ditemukan sebagai master penjualan khusus | [U] Kode, nama, kontak, user terkait bila punya login, cabang, area, aktif, relasi customer. Target/komisi belum terlihat pada foto. |
| M06 | Supplier | Ada/parsial: BusinessPartner Supplier/Both | Identitas dasar, group dan rekening tersedia. Detail supplier lama belum terlihat; jangan menganggap semua field customer berlaku juga pada supplier. |
| M07 | Perubahan Harga | Ada/parsial: Sales/Purchase Price List dengan versi | Harga/tier/periode tersedia. [U] Perubahan massal: produk, harga lama/baru, tanggal berlaku, alasan, persetujuan. Perlu form lama untuk menilai kesetaraan. |
| M08 | Bank | Ada/konfirmasi cakupan | Bank dan PartnerBankAccount tersedia. Perlu dibedakan bank referensi, rekening partner, dan rekening kas/bank perusahaan. |
| M09 | Reset No. | Parsial/konfirmasi | Sequence/prefix/jumlah digit tersedia; reset nomor khusus belum ditemukan. Kandidat [U]: jenis dokumen, scope cabang/periode, nomor berikutnya, alasan, pemeriksaan duplikasi, histori. |
| M10 | Perubahan Master Barang | Parsial/konfirmasi | Edit master dan audit tersedia. Belum ditemukan proses khusus perubahan/rekode/penggabungan produk. Kandidat [U]: produk, field/nilai lama/baru, alasan, tanggal berlaku, dampak referensi. |

## C. Field Master Stock Barang — Screenshot 3

| Field/kelompok [T] | Status | Detail gap/pemetaan |
| --- | --- | --- |
| Filter Aktif / Semua | Ada secara konsep | IsActive tersedia; kesetaraan filter pada setiap list perlu UAT. Ini filter, bukan field transaksi. |
| Kode Barang | Ada | Product.Code. Kode otomatis SOP NEW belum memiliki field referensi kode lama tersendiri pada Product. |
| Kode Barang (Barcode) | Ada | ProductIdentifier pada Product UOM; barcode produk berbeda dari IMEI unit. |
| Jenis | Parsial/konfirmasi | Category/ProductType; definisikan arti dan pemetaannya. |
| Kelompok | Parsial/konfirmasi | Category bertingkat dapat menjadi padanan; belum ada FK kelompok terpisah pada Product. |
| Merek | Ada | BrandId. |
| Type/model | Parsial/konfirmasi | ProductTypeMaster ada; hubungan model HP–merek dan spesifikasi varian belum eksplisit. |
| Warna | Belum ditemukan | Master warna + ColorId/atribut varian [U]. |
| Nama Barang | Ada | Product.Name. |
| Status Barang / Detail | Parsial/konfirmasi | IsActive dan status unit ada; arti kode contoh pada foto tidak disimpulkan. Perlu katalog status/detail dan aturan penggunaannya. |
| Checkbox IMEI / No. Seri | Parsial | TrackingType Serial tersedia. Capture, validasi, dan pemilihan unit pada transaksi perlu dilengkapi. |
| Gudang | Ada | Warehouse melalui relasi stok/lokasi; produk boleh berada di banyak gudang. |
| Lokasi | Ada | WarehouseProductLocation.Shelf dan saldo/ledger terkait. |
| Harga Price List | Ada/parsial | Product.UnitPrice dan Sales Price List ada. Tampilan perlu menjelaskan price list, currency, UOM, tanggal dan tier yang dipakai. |
| Satuan di samping harga | Ada | UOM tersedia; arti tepat kontrol pada foto perlu dicocokkan dengan form yang lebih jelas. |
| Minimal di samping harga | Konfirmasi | Belum jelas harga minimum atau quantity minimum. Jangan disamakan dengan minimum stock. |
| Keterangan | Ada | Description. |
| Stock Awal | Parsial | InitialBalance adjustment tersedia; ringkasan awal periode pada form produk belum setara. |
| Masuk Barang | Parsial | Ledger tersedia; agregat masuk per periode belum tampil pada overview Product. |
| Keluar Barang | Parsial | Ledger dan Goods Issue tersedia; agregat keluar per periode belum tampil seperti foto. |
| Stock Akhir | Parsial | Saldo on-hand tersedia; ringkasan akhir periode dan rekonsiliasi perlu tampilan khusus. |
| Harga Awal | Parsial/konfirmasi | Ada UnitPrice dan unit cost opening adjustment, tetapi makna harga awal lama perlu ditentukan. Field UI “Harga Awal” SOP NEW memetakan UnitPrice; jangan otomatis menyamakannya dengan opening cost. |
| Order Beli | Parsial | PO quantity tersedia; outstanding order per produk/gudang belum diringkas pada overview Product. |
| Order Jual | Parsial | SO/reservation tersedia; outstanding order per produk/gudang belum diringkas seperti foto. |
| Harga Pokok | Parsial | Cost layer/allocation dan processor valuasi ada. Belum ada kartu HPP terkini seperti foto; basis per unit/gudang/periode harus jelas. |
| Batas Minimal Stock | Ada/parsial | ReorderPolicy.MinimumQuantity per produk–gudang tersedia. |
| Max. Stock | Ada/parsial | ReorderPolicy.MaximumQuantity tersedia. |
| Total seluruh gudang: awal, masuk, keluar, akhir, min, max | Parsial | Saldo tiap gudang tersedia; agregat enam angka seperti bagian bawah screenshot belum tersedia pada overview Product. Jumlah gudang harus dinamis. |

Tambahan **[U]** untuk konteks distribusi HP, bukan field yang terbukti ada pada foto: kode referensi produk lama, model dasar, atribut kapasitas RAM/storage bila diperlukan, relasi varian warna/kapasitas, foto/lampiran produk, dan tanggal/periode acuan ringkasan. Tentukan dahulu apakah varian merupakan SKU terpisah atau atribut sebelum menambah tabel.

Angka ringkasan stok, HPP, outstanding order, dan total lintas gudang sebaiknya merupakan hasil perhitungan dokumen/ledger, bukan kolom yang dapat diubah bebas pada master.

## D. Field Customer — Screenshot 4

| Field/kelompok [T] | Status SOP NEW | Gap/pemetaan |
| --- | --- | --- |
| Kode Cabang | Belum ditemukan pada BusinessPartner | [U] Relasi cabang customer; konfirmasi satu cabang atau beberapa cabang. Scope user/cabang transaksi tidak otomatis menjadi cabang pada master customer. |
| Kode Customer | Ada | BusinessPartner.Code. [U] Tambahkan referensi kode lama jika kode baru tetap otomatis. |
| Type Customer | Parsial | PartnerType saat ini Customer/Supplier/Both. Customer Group dapat mengelompokkan grosir/retail, tetapi belum tentu sama dengan seluruh tipe/golongan pada foto. |
| Nama Customer | Ada | Name. |
| Black List | Belum ditemukan sebagai field/aturan khusus | [U] Flag blocked/blacklist, alasan, tanggal, user, serta aksi transaksi yang dibatasi. IsActive mempunyai makna berbeda. |
| Alamat Perusahaan dua baris | Parsial | Address tersedia satu field. [U] Address line atau beberapa alamat bila dibutuhkan. |
| Kota | Belum ditemukan sebagai field terstruktur | [U] CityId/nama kota, relasi provinsi. |
| Propinsi | Belum ditemukan sebagai field terstruktur | [U] ProvinceId. |
| Area | Belum ditemukan | [U] AreaId/kode area; arti angka/klasifikasi menunggu form lebih jelas. |
| No. Telp. | Ada | Phone. |
| Faks | Belum ditemukan | [U] Fax; jangan memindahkan nomor identitas ke field fax hanya karena data lama pernah mengisinya demikian. |
| Pos/kode pos | Belum ditemukan | [U] PostalCode sebagai teks. |
| No. Telp. 2 | Belum ditemukan | [U] Phone2 atau daftar kontak. |
| No. HP | Parsial | Phone generik ada; belum ada field HP/WhatsApp tersendiri. |
| Nama Pemilik | Belum ditemukan pada master partner | [U] OwnerName/contact person. Owner Opportunity/Case tidak otomatis berarti pemilik toko. |
| Group | Ada/konfirmasi | CustomerGroupId tersedia. Bedakan dari Type Customer dan Golongan sebelum menyatukan field. |
| No. Rek. | Ada | PartnerBankAccount sebagai relasi, mendukung beberapa rekening. |
| Nama Bank | Ada | BankId pada rekening partner. |
| Email | Ada | Email. |
| Website | Belum ditemukan pada BusinessPartner | [U] Website. |
| Salesman | Belum ditemukan sebagai relasi customer | [U] SalespersonId, tanggal penugasan, histori pergantian. |
| Golongan | Parsial/konfirmasi | Group tersedia, tetapi golongan mungkin klasifikasi tersendiri. |
| Nama untuk Faktur Pajak | Belum ditemukan terpisah | [U] TaxName/legal billing name. |
| NPWP | Ada/parsial | TaxId tersedia; belum dipasangkan dengan profil nama/alamat faktur khusus. |
| Alamat Perusahaan untuk Faktur Pajak dua baris | Belum ditemukan terpisah | [U] TaxAddress/BillingAddress. |
| Keterangan | Belum ditemukan sebagai field native customer | [U] InternalNote. NIK terlihat sebagai isi keterangan pada foto, bukan sebagai label field tersendiri. Jika dipisah, NIK adalah usulan field khusus. |
| Total Piutang | Parsial | AR Open Item tersedia; ringkasan customer belum tampil seperti foto. Periode dan pengertian total harus ditentukan. |
| Bayar | Parsial | Payment/Allocation tersedia; agregat pada customer belum tampil. |
| Titipan | Parsial | Advance/unapplied amount dan tipe advance Open Item tersedia; buku titipan, pemakaian, refund, serta ringkasan customer belum lengkap. |
| Plafond | Belum ditemukan | [U] CreditLimit, currency, scope, tanggal berlaku; pemeriksaan kredit pada transaksi. |
| Sisa | Belum ditemukan sebagai ringkasan plafon | [U] RemainingCredit dihitung; definisikan penggunaan plafon dan dampak order outstanding. |
| TOP (hari) | Parsial | PaymentTerm tersedia melalui group; default/override per customer dan tampilan hari belum setara. |
| Disc. (%) | Parsial | Harga group/tier tersedia; belum ada default discount percentage khusus customer. |
| No. Anggota / Member | Belum ditemukan | [U] MemberNumber, status membership bila diperlukan. |
| Tgl. Lahir | Belum ditemukan | [U] BirthDate. |
| Nama berkas .JPG dan nama customer di kanan | Parsial/konfirmasi | Attachment foundation tersedia; foto/preview khusus profil customer belum ditemukan. Nama berkas terlihat, tetapi fungsi dan aturan fotonya belum jelas. |
| Tombol Point | Belum ditemukan sebagai loyalty module | Form dan mekanisme poin belum terlihat. Kandidat [U]: saldo, sumber perolehan, penukaran, kedaluwarsa, mutasi. |

Nomor telepon, rekening, NPWP/NIK, kode pos, dan nomor member perlu diperlakukan sebagai teks/identifier agar nol awal tidak hilang [U]. Ringkasan piutang, bayar, titipan, dan sisa plafon merupakan output perhitungan; rumus bisnisnya belum diasumsikan dari angka foto.

## E. Field Pembelian — Screenshot 6

SOP NEW memisahkan data pada Purchase Order, Goods Receipt, dan Supplier Invoice. Status di bawah menilai kesetaraan informasi, bukan mengharuskan seluruhnya digabung dalam satu tabel.

| Field/kelompok [T] | Status | Gap/pemetaan |
| --- | --- | --- |
| Kode Cabang | Ada | BranchId pada dokumen purchasing. |
| Nama di samping kode cabang | Konfirmasi | Belum jelas nama cabang atau petugas. Jika petugas, gunakan actor/user yang sesuai [U]. |
| No. Invoice | Ada | Nomor internal dan SupplierInvoiceNumber sudah dibedakan; tentukan label mana yang cocok dengan sistem lama. |
| Tanggal Invoice | Ada | InvoiceDate. |
| Supplier: kode dan nama | Ada | SupplierId ke BusinessPartner. |
| No. PI / Tgl. | Konfirmasi | PO/reference tersedia pada alur, tetapi makna PI belum dipastikan dan belum ada pasangan field PI khusus. |
| Referensi / Tgl. | Belum ditemukan sebagai pasangan khusus pada invoice | SourceReference pada PR tidak sama dengan referensi dan tanggal pada transaksi pembelian. [U] ReferenceNumber, ReferenceDate. |
| Surat Jalan | Belum ditemukan sebagai field khusus receipt/invoice | [U] DeliveryNoteNumber, DeliveryNoteDate bila dibutuhkan, relasi penerimaan dan lampiran. |
| Total QTY daftar pembelian | Parsial | Quantity tiap line ada; total qty eksplisit seperti foto perlu ditambahkan pada ringkasan. Total lintas UOM perlu aturan. |
| Kode Barang | Ada | Product.Code melalui line. |
| Nama Barang | Ada | Product.Name melalui line. |
| QTY | Ada | Ordered/received/invoiced quantity sesuai dokumen. |
| Harga | Ada | UnitPrice/UnitCost sesuai dokumen. |
| Jumlah per baris | Ada | LineTotal/LineAmount. |
| Detail IMEI dari item | Parsial | Model serial ada dan receipt memiliki TrackingSnapshotJson, tetapi form receipt belum menangkap daftar IMEI atau membuat unit serial terstruktur. |
| Jumlah sebelum potongan | Ada/parsial | Subtotal tersedia dalam model; overview belum menyajikan seluruh breakdown seperti foto. |
| Discount (%) | Belum ditemukan sebagai field invoice khusus | PO memiliki DiscountAmount per line, tetapi Supplier Invoice belum mempunyai header/line discount percentage tersendiri. |
| Discount nominal | Parsial | Ada pada PO line; belum ada field discount header/line khusus Supplier Invoice. |
| J-Tempo dalam hari | Parsial | PaymentTerm pada PO ada; hari jatuh tempo pada invoice belum ada sebagai field tersendiri/hasil kalkulasi yang terlihat. |
| Tanggal jatuh tempo | Ada | SupplierInvoice.DueDate. |
| Checkbox PPN | Parsial | Tax Code dan nominal TaxAmount ada; pilihan kode/tarif/termasuk pajak dan kalkulasi pada form pembelian belum setara. Arti checkbox lama perlu konfirmasi. |
| Keterangan | Ada | Note. |
| TOTAL | Ada/parsial | Model mempunyai subtotal/total, tetapi istilah total sebelum pajak perlu diperjelas. |
| PPN nominal | Ada/parsial | TaxAmount tersedia; breakdown UI dan asal tarif belum setara. |
| GRAND | Ada/parsial | TotalAmount tersedia; ringkasan eksplisit subtotal–diskon–pajak–biaya–grand total perlu dilengkapi. |
| Panel DATA BARANG/PRODUK: nama, jenis, type | Parsial | Product/catalog tersedia; panel kontekstual pada layar pembelian belum setara. |
| Panel produk: Harga Price List | Parsial | Price List tersedia; perlu resolver/konteks price list saat transaksi [U]. |
| Panel produk: Stock per tanggal | Parsial | Saldo/ledger tersedia; tampilan as-of pada form pembelian belum setara. |
| Panel DATA SUPPLIER: nama, alamat, telepon | Parsial | Field dasar tersedia; belum tampil sebagai panel kontekstual yang sama. |
| Panel supplier: Saldo Hutang dan Hutang | Parsial/konfirmasi | AP Open Item tersedia; belum ada panel tersebut. Bedakan saldo sebelum transaksi, hutang transaksi, dan saldo setelah transaksi. |
| Referensi berkas .JPG di kanan atas | Konfirmasi | Attachment foundation ada; belum jelas apakah foto produk atau berkas dokumen. Jangan menganggapnya field wajib invoice. |

Usulan tambahan **[U]**: scan/import IMEI per line dengan validasi duplikasi dan jumlah unit; jejak hubungan invoice–receipt–PO–payment; snapshot nama/alamat/harga/pajak yang dipakai saat posting; dan shortcut dokumen terkait. Tombol lama `D. Note`, `Invoice`, `Payment`, `Harga`, `Mutasi`, dan `Penjualan` perlu dicocokkan dengan form lanjutan; nama tombol belum membuktikan proses di baliknya.

## F. Inventaris transaksi — Screenshot 5

Semua nama menu di kolom pertama terlihat **[T]**. Semua field minimum di kolom terakhir merupakan **[U] usulan**, karena screenshot form transaksi tersebut belum ada, kecuali pembelian di bagian E.

| ID | Menu lama | Status SOP NEW | Kandidat field/proses minimum yang masih perlu dipastikan |
| --- | --- | --- | --- |
| X01 | Pembayaran Supplier — Single | Ada/parsial | Payment Outbound dengan satu AP allocation: nomor, cabang, supplier, tanggal, metode, kas/bank, invoice, jumlah, referensi, catatan. |
| X02 | Pembayaran Supplier — Multi | Ada/konfirmasi | Beberapa allocation pada satu Payment tersedia. Konfirmasi apakah Multi lama berarti banyak invoice, supplier, atau instrumen; jangan menyamakannya otomatis. |
| X03 | Pembayaran Supplier — Titipan | Parsial | Supplier, jenis advance keluar, tanggal, nilai awal/sisa, pemakaian ke invoice, referensi, status. Perlu buku titipan dan dokumen pemakaian. |
| X04 | Pembayaran Supplier — Pencairan Dana | Parsial/konfirmasi | PaymentInstrument/status dasar tersedia. Nomor instrumen, bank, tanggal terbit/jatuh tempo/cair, nilai, status cair/tolak, biaya, alasan. Form dan lifecycle pencairan belum ditemukan. |
| X05 | Order | Ada/konfirmasi | Purchase Order tersedia. Jenis order dan alur langsung dari menu lama perlu dikonfirmasi. |
| X06 | Pembelian | Ada/parsial | PR/PO/Receipt/Supplier Invoice; field lihat bagian E. Kebutuhan pembelian langsung tanpa PR/PO belum disimpulkan dari foto. |
| X07 | Tukar IMEI Pembelian | Belum ditemukan sebagai proses khusus | Supplier, invoice/receipt asal, produk, IMEI lama, IMEI pengganti, tanggal, alasan, biaya/selisih jika ada, persetujuan. |
| X08 | Perincian Pembelian | Parsial/konfirmasi | Line/relasi dokumen tersedia. Perlu pastikan apakah menu ini daftar barang, daftar IMEI, atau laporan lintas transaksi. |
| X09 | Retur Pembelian | Belum tersedia; halaman placeholder | Nomor/tanggal, cabang, supplier, invoice/receipt asal, gudang, produk, IMEI, qty, nilai, pajak, alasan, status, debit note. |
| X10 | Perincian Retur Beli | Belum tersedia | Relasi header retur, line barang/IMEI, qty/nilai, kondisi, dokumen asal dan status pengiriman/penerimaan. |
| X11 | Refund Pembelian | Parsial | Payment Refund ada; alur yang menghubungkan retur/debit note dengan pengembalian uang supplier belum lengkap. Supplier, retur/nota asal, nilai, metode, rekening, tanggal, referensi. |
| X12 | Pembayaran Customer — Single | Ada/parsial | Payment Inbound dengan satu AR allocation: nomor, cabang, customer, tanggal, metode, kas/bank, invoice, nilai, referensi. |
| X13 | Pembayaran Customer — Multi | Ada/konfirmasi | Multi-allocation tersedia; arti Multi lama perlu form. Sisa per invoice dan total alokasi perlu terlihat. |
| X14 | Pembayaran Customer — Titipan | Parsial | Customer, jenis advance masuk, penerimaan, saldo, pemakaian ke invoice, refund, histori. |
| X15 | Pembayaran Customer — Pencairan Dana | Parsial/konfirmasi | Instrumen/status dasar ada; lifecycle pencairan, penolakan, mutasi kas/bank dan jejak sumber belum setara. |
| X16 | Penjualan | Ada/parsial | Quotation/SO/Goods Issue/Sales Invoice ada. Form penjualan sudah diterima pada Batch 02; field dan gap lanjutannya dicatat pada dokumen tersebut. |
| X17 | Tukar IMEI Penjualan | Belum ditemukan sebagai proses khusus | Customer, invoice/Goods Issue asal, produk, IMEI lama/pengganti, tanggal, alasan, kondisi, persetujuan. |
| X18 | Retur Penjualan | Belum tersedia; halaman placeholder | Nomor/tanggal, customer, invoice asal, produk, IMEI, qty, kondisi masuk, gudang, nilai/pajak, alasan, credit note, status. |
| X19 | Refund Penjualan | Parsial | Payment Refund ada; alur retur/credit note ke pembayaran kembali customer belum lengkap. Customer, nota asal, nilai, metode, rekening, tanggal, referensi. |
| X20 | Pindah Barang | Ada/parsial | InventoryTransfer dengan Ship/Receive tersedia. Asal/tujuan, tanggal, produk, qty diminta/dikirim/diterima, status, catatan. |
| X21 | Nota Kas Debet-Kredit | Parsial/konfirmasi | Payment dan General Journal ada; belum ditemukan dokumen operasional khusus dengan nama/cakupan yang sama. Kandidat: nomor, tanggal, cabang, kas/bank, debit/kredit, akun lawan, partner, nilai, alasan, referensi. |
| X22 | Kirim ke Service C. | Parsial | Case/Work Order/Assignment tersedia. Pengiriman fisik unit ke service center belum ditemukan: service center, IMEI, kerusakan, kondisi, kelengkapan, tanggal kirim/kembali, resi, status, gudang service. |
| X23 | Penyesuaian Accessories | Ada/parsial | Adjustment/Reason/Count tersedia; form khusus accessories belum terlihat. Produk, gudang, qty sistem/fisik/selisih, unit cost, alasan, approval. |
| X24 | Pindah IMEI | Belum ditemukan sebagai proses unit | TransferLine hanya menyimpan Product/UOM/qty, belum StockLotSerialId/daftar unit. Kandidat: gudang/lokasi asal–tujuan, IMEI terpilih, tanggal, alasan, status, histori lokasi. Arti pindah antar produk perlu konfirmasi. |
| X25 | Ubah Kondisi IMEI | Belum ditemukan sebagai lifecycle khusus | StockLotSerial.Status dan adjustment type StatusChange ada, tetapi posting adjustment yang diperiksa baru mendukung perubahan quantity. Kandidat: IMEI, kondisi lama/baru, alasan, tanggal, user/approval, dampak jual/valuasi. |

## G. Usulan field inti untuk modul yang form-nya belum terlihat

Bagian ini seluruhnya **[U]**, perlu direvisi setelah screenshot lanjutan.

| Calon area | Field/relasi yang disarankan |
| --- | --- |
| Wilayah | Kode/nama provinsi; kota beserta provinsi; area beserta nama/cakupan; aktif. |
| Warna dan model/varian | Kode/nama warna; kode/nama model, merek, jenis/kelompok; relasi SKU dengan warna/atribut yang disepakati. |
| Status/kondisi unit | Kode/nama kondisi, kategori stok, boleh dijual, boleh dipindah, butuh approval, aktif; histori perubahan. |
| Salesman | Kode, nama, kontak, cabang, area, user opsional, aktif; penugasan customer bertanggal. |
| IMEI unit | Produk/SKU, serial, IMEI slot 1/2 melalui identifier, gudang/shelf, kondisi, ketersediaan, dokumen masuk/keluar, histori. IMEI disimpan sebagai teks; validasi format/duplikasi mengikuti kebutuhan perangkat. |
| Tukar IMEI | Dokumen header dan sumber, partner, produk, unit lama/pengganti, kondisi masing-masing, alasan, tanggal, status, approval. Pertahankan histori identitas unit. |
| Retur beli/jual | Header, dokumen asal, partner, gudang, alasan, status; detail produk/IMEI/qty/harga/diskon/pajak; nota koreksi; refund atau pemotongan tagihan. |
| Titipan | Partner, arah masuk/keluar, dokumen penerimaan/pembayaran, currency, nilai/saldo, allocation pemakaian, refund, histori. |
| Pencairan | Instrumen asal, bank/rekening, tanggal jadwal/aktual, status, hasil penolakan/biaya, payment/journal terkait. |
| Service center | Partner service center, produk/IMEI, dokumen sumber, keluhan, kondisi/kelengkapan, resi, jadwal, kirim/terima kembali, biaya, status, histori lokasi. |
| Perubahan harga | Price list/version, produk/UOM/tier, harga sebelum/sesudah, tanggal efektif, alasan, pengusul/persetujuan. Gunakan fondasi Price List yang tersedia. |
| Proses stok/min-max | Scope gudang/produk/periode, parameter, stok aktual/proyeksi, outstanding beli/jual, hasil/selisih, qty usulan, dokumen tindak lanjut. Arti Proses Stock lama belum disimpulkan. |

## H. Fungsi lintas form dan catatan kesetaraan

- **[T] Toolbar**: New, Save, Cancel, Find, Edit, Delete, View, Record Moving, Browse, History, Print, Verify, Close; Customer juga Point. SOP NEW sudah mempunyai create/edit/list/filter/sort/paging/audit dan print untuk beberapa dokumen. Jangan membuat gap hanya karena nama tombol berbeda atau autosave menggantikan Save.
- **[T] Verify**: makna verifikasi pada sistem lama belum terlihat. Approval transaksi SOP NEW belum otomatis setara dengan Verify master.
- **[T] History**: audit perubahan tersedia; histori mutasi IMEI, harga, stok, kredit, dan titipan merupakan kebutuhan domain yang perlu dinilai terpisah dari audit field.
- **[T] Pergerakan record**: list/overview sudah menyediakan navigasi. Kebutuhan tombol previous/next record perlu konfirmasi sebagai kenyamanan penggunaan, bukan field data.
- **[U] Default transaksi**: customer/supplier, group, harga, TOP, diskon, gudang, currency, dan pajak perlu aturan prioritas/default yang jelas.
- **[U] Nilai hasil hitung**: stok, HPP, piutang/hutang, titipan, plafon tersisa dan grand total berasal dari dokumen/ledger. Definisi periode dan status dokumen yang masuk perhitungan perlu disepakati.
- **[U] Snapshot**: hasil cetak transaksi lama perlu tetap dapat ditelusuri ke data/harga/pajak yang berlaku saat transaksi.
- **[U] Kode lama**: Product dan BusinessPartner belum mempunyai field referensi kode legacy tersendiri seperti beberapa master lain. Ini relevan jika nantinya kode otomatis baru harus dipakai bersama kode lama.

## I. Urutan backlog sementara

| Prioritas | ID backlog | Lingkup |
| --- | --- | --- |
| P1 — data dan transaksi inti | G01 | Pemetaan jenis/kelompok/model, warna/varian dan status/kondisi barang. |
| P1 | G02 | Field customer dasar yang hilang: cabang, wilayah, pemilik/kontak tambahan, identitas/alamat faktur, salesman dan blacklist. |
| P1 | G03 | Credit limit, TOP/diskon default/override, ringkasan piutang–bayar–titipan. |
| P1 | G04 | Input/scan/import IMEI saat penerimaan, pemilihan IMEI saat pengeluaran, dan konsistensi stock/serial/ledger. |
| P1 | G05 | Retur customer/supplier beserta detail, credit/debit note dan hubungan refund. |
| P1 | G06 | Kelengkapan pembelian: surat jalan, referensi/tanggal, diskon, pajak, total qty, dan breakdown total. PI menunggu konfirmasi. |
| P1 | G07 | Tukar IMEI, pindah IMEI dan ubah kondisi unit dengan histori. |
| P2 — kontrol dan efisiensi | G08 | Buku titipan dan lifecycle pencairan instrumen. |
| P2 | G09 | Ringkasan stok/HPP/outstanding order per gudang dan seluruh gudang. |
| P2 | G10 | Proses min-max menghasilkan usulan, panel konteks produk/supplier pada pembelian. |
| P2 | G11 | Pengiriman unit ke service center dan penerimaan kembali. |
| P3 — setelah rincian jelas | G12 | Membership/poin, foto customer/produk, shortcut cetak/navigasi, perubahan master massal dan Reset No. |

Prioritas ini usulan analisis, bukan keputusan pengguna. Kebutuhan form lanjutan dapat mengubah urutannya.

## J. Bukti kode utama

Path berikut relatif terhadap root repository. Dokumen kebutuhan/status dipakai sebagai konteks; source code menjadi dasar ketika dokumentasi belum mencakup perubahan terbaru.

| Area | Sumber |
| --- | --- |
| Produk/katalog/UOM/barcode | `SOPMODEL/Entities/MasterData/Product.cs`, `ProductCatalog.cs`; `SOP/Pages/MasterData/CreateProduct.cshtml`; `SOP/Pages/MasterData/Overview.cshtml.cs` |
| Customer/group | `SOPMODEL/Entities/MasterData/BusinessPartner.cs`; `SOP/Pages/MasterData/CreateBusinessPartner.cshtml`; `SOP/Pages/MasterData/Overview.cshtml.cs` |
| Bank/rekening | `SOPMODEL/Entities/MasterData/Banking.cs`; `SOP/Pages/PartnerBankAccounts` |
| Gudang/lokasi/stok/serial/reorder | `SOPMODEL/Entities/Core/Warehouse.cs`; `SOPMODEL/Entities/Inventory/InventoryModels.cs`; `SOP/Pages/Inventory`; `SOPDB/Inventory/InventoryPostingService.cs` |
| Purchasing | `SOPMODEL/Entities/Purchasing/PurchasingModels.cs`; `SOPDB/Purchasing/PurchasingService.cs`; `SOP/Pages/Purchasing/CreateReceipt.cshtml`, `CreateInvoice.cshtml`, `Overview.cshtml.cs` |
| Pengeluaran stok penjualan | `SOP/Pages/SalesOrders/CreateGoodsIssue.cshtml`; `SOPMODEL/Entities/Sales/SalesGoodsIssue.cs` |
| Retur placeholder | `SOP/Pages/CustomerReturns/Index.cshtml`; `SOP/Pages/SupplierReturns/Index.cshtml` |
| Payment/advance/refund/instrumen | `SOPMODEL/Entities/Finance/Payments.cs`; `SOPDB/Finance/PaymentService.cs`; `SOP/Pages/Payments` |
| HPP/jurnal operasional | `SOPMODEL/Entities/Finance/OperationalAccounting.cs`; `SOPDB/Finance/OperationalPostingProcessor.cs` |
| Service | `SOPMODEL/Entities/Service/ServiceCase.cs`, `WorkOrder.cs`, `WorkOrderLineItem.cs`; `SOP/Pages/Cases`, `WorkOrders` |
| Penomoran | `SOPDB/Services/TransactionNumberService.cs`; `SOPMODEL/Entities/TransactionSequence.cs` |
| Audit/print | `SOP/Pages/MasterData/Overview.cshtml`; `SOP/Pages/Purchasing/Overview.cshtml`; `SOPDB/Printing` |

## K. Screenshot lanjutan yang akan memperjelas daftar

Belum menjadi permintaan wajib; daftar ini mencatat sumber yang belum tersedia: form Supplier dan Salesman; master jenis/kelompok/type/status/warna; Proses Stock dan Min-Max; detail barang/IMEI pembelian; kedua retur dan refund; Single/Multi/Titipan/Pencairan; tukar/pindah/kondisi IMEI; service center; Nota Kas; perubahan harga/master; Reset No.; Utility serta rincian Report yang belum dikirim. Form penjualan, menu laporan stok/penjualan, dan filter Detail Penjualan sudah diterima pada Batch 02.

Batch berikutnya dapat melanjutkan ID G/T/M/X di atas dan memperbaiki pemetaan, tanpa menganggap usulan field pada batch ini sebagai hasil observasi screenshot.

## L. Pembaruan Batch 02

Empat screenshot tambahan telah dianalisis pada [Batch 02](sop-new-screenshot-gap-batch-02.md): field penjualan termasuk IMEI/No. Mesin/Kondisi/Keterangan, 10 kelompok Report, 22 laporan Stock, 16 laporan Penjualan, 21 kontrol filter yang terlihat dan 14 pilihan Group Report. Backlog dilanjutkan dengan G13–G20; G02/G03/G04/G05/G07/G09/G11 diperinci berdasarkan bukti baru. Total screenshot yang diterima menjadi 10. Ini tetap inventaris sementara tanpa perubahan kode aplikasi.
