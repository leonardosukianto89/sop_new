# Mockup UI ERP

Dokumen ini menampung acuan awal tampilan antarmuka berdasarkan hasil interview.
Mockup bersifat visual baseline; detail komponen tetap mengikuti Form Definition,
Role Field Access, permission, bahasa, dan responsive layout yang telah disetujui.

## Standar Navigasi Sidebar

- Sidebar desktop dapat diciutkan dan dibentangkan.
- Menu dikelompokkan sebagai tree. Contoh kelompok `Master` berisi `Company`, `Branch`,
  `Warehouse`, dan master lain yang dapat dilihat user.
- Status terakhir sidebar utama dan setiap node tree disimpan sebagai preferensi browser.
  Sidebar atau node yang ditutup tetap tertutup pada navigasi dan kunjungan berikutnya;
  halaman aktif tidak membuka node secara paksa.
- Saat sidebar sedang diciutkan, klik node tree akan membentangkan sidebar dan membuka
  node tersebut agar child menu dapat dipilih.
- Permission tetap menentukan kelompok dan child menu yang boleh ditampilkan.

## Standar Breadcrumb

- Breadcrumb memakai nama entitas dan identitas record, bukan label generik `Overview`.
- Master memakai pola `Company > CMP0001`, `Branch > BR0001`, dan seterusnya.
- Transaksi menampilkan lineage proses bila dokumen berasal dari transaksi sebelumnya.
  Contoh standar: `Opportunity > Quote > Q0001`.
- Setiap bagian sebelum record terakhir menjadi link kembali ke list atau parent terkait.

## Standar List, Filter, Sorting, dan Paging

- Judul list berada di dalam kartu tabel.
- Textbox filter berada tepat di bawah judul list dan di atas header tabel.
- Header kolom yang relevan dapat diklik untuk sorting ascending/descending dan menampilkan
  indikator arah.
- Semua list memakai paging. Jumlah maksimum record per halaman dibaca dari system setting
  `ui.list_page_size` pada kategori `Tampilan`, dengan rentang 5–100 dan default 10.
- Filter, sorting, dan page aktif mempertahankan query context jenis master/filter lain.
- List di relation tab mengikuti perilaku filter, sorting, paging, dan empty state yang sama.

## Form Sales Order — Desktop (standar terbaru)

![Mockup form Sales Order berbasis tab](assets/sales-order-form-mockup-v2.png)

### Standar layout seluruh form transaksi

Urutan vertikal form wajib konsisten:

1. Breadcrumb.
2. Judul, status, dan nomor dokumen.
3. Satu action bar untuk seluruh button/action halaman.
4. Navigasi tab.
5. Konten tab aktif.

- Seluruh action/button halaman berada tepat di bawah judul dan di atas tab.
- Tidak ada sticky action bar atau duplikasi action di bagian bawah form.
- Tab pertama selalu `Overview` dan berisi header serta ringkasan dokumen.
- Tab kedua berisi `Item`/detail line.
- Tab berikutnya disesuaikan proses, misalnya Pengiriman, Pembayaran, Catatan & Lampiran,
  dan Riwayat Approval.
- Action khusus per row tetap berada pada row terkait, bukan diduplikasi sebagai page action.

### Perilaku penting

- Sales Order menyimpan Product dan quantity, bukan mengetik bebas Serial/IMEI aktual.
- Product tracking Serial diberi indikator dan unit aktual dipilih saat Picking/Delivery.
- Product Service/NonStock tidak membuat Reservation atau Stock Ledger.
- Opportunity dan Customer wajib mengikuti alur CRM/Sales yang telah disetujui.
- Credit availability terlihat sebelum Submit Approval.
- Tombol, field, tab, dan action efektif tetap mengikuti Role/Field Access user.

## Form Sales Order — Tab Item

![Mockup tab Item Sales Order](assets/sales-order-item-tab-mockup-v1.png)

### Standar tab Item

- Action `Tambah Item` berada pada action bar di atas tab dan muncul ketika relevan dengan
  context/permission user.
- Konten tab hanya memuat detail line, indikator tracking Product, informasi stok, dan
  ringkasan nilai.
- Product Serial hanya diberi badge `SERIAL / IMEI`; nomor unit aktual tidak dimasukkan di
  Sales Order dan baru dipilih pada tab Pengiriman.
- Product Service diberi badge `SERVICE / NON-STOCK` dan tidak mempunyai stock quantity.
- Action khusus satu item menggunakan menu pada row terkait.
- Tidak ada page action atau button tambahan di bawah tabel.

### Arsip versi awal

Versi awal yang lebih padat tetap disimpan untuk histori perbandingan pada
`assets/sales-order-form-mockup-v1.png`, tetapi tidak menjadi standar UI aktif.

## Standar Form Master Data

Menu master selalu membuka daftar terlebih dahulu. User memilih row melalui action
`Lihat overview`; overview tidak menjadi landing page default master. Setelah row dipilih,
form master memakai struktur visual yang sama dengan form transaksi:

```text
Daftar Master -> pilih row
Breadcrumb
Judul + Kode + Status
Action Bar
Overview | Relation 1 | Relation 2 | ...
Konten Tab Aktif
```

### Aturan tab

- Landing page menampilkan list satu jenis master, search/filter, pagination, dan action
  per row sesuai permission. Navigasi antarjenis master berada di sidebar tree, bukan tab
  pada landing page. Direct edit dari menu/dashboard tidak melewati daftar.
- Kode pada setiap row menjadi link utama menuju Overview record. Kode pada list di tab
  relation juga menuju Overview record relation bila target overview tersedia.
- Setiap nilai field Overview yang mereferensikan record lain wajib menjadi link menuju
  Overview target ketika halaman target tersedia dan user mempunyai hak akses. Contoh:
  Product dan Warehouse pada Stock Balance, Company pada Branch/Department, Branch pada
  Warehouse, serta Category/Brand/UOM pada Product.
- Aturan link relasi berlaku untuk master, transaksi, dan detail turunannya. Nilai tetap
  ditampilkan sebagai teks biasa bila target belum mempunyai Overview atau tidak boleh
  dibuka oleh user; UI tidak membuat link palsu.
- Tab pertama selalu `Overview` dan hanya memuat field utama milik master tersebut.
- Semua relation ditampilkan setelah Overview sebagai tab terpisah menurut konteks master.
- Relation tidak dicampurkan ke Overview agar form tetap ringkas.
- Tab relation hanya tampil bila Resource/Relation aktif dan user mempunyai permission View.
- Jika jumlah tab terlalu banyak, tab sekunder ditempatkan pada overflow `Lainnya` tanpa
  menggabungkan isi relation yang berbeda.
- Setiap tab relation mempunyai table/list, filter, pagination, dan empty state sendiri.
- Page action relation seperti `Tambah Contact` atau `Tambah Supplier` muncul secara
  kontekstual pada action bar di atas tab.
- Action tambah relation hanya muncul untuk relation yang dapat menambah membership/child,
  seperti one-to-many atau many-to-many, dan tetap mengikuti permission `CREATE`.
- Parent otomatis terisi saat child dibuat dari relation tab. Setelah berhasil, user kembali
  ke tab relation parent yang sama.
- Standar ini berlaku untuk seluruh relation sekarang dan ke depan; create flow baru dianggap
  belum lengkap bila relation addable tidak mempunyai tombol tambah kontekstual.
- Halaman overview transaksi memakai pola tab yang sama: tab pertama `Overview` berisi
  detail header dan action lifecycle, lalu tab berikutnya berisi relation list seperti
  line/detail dan dokumen turunan/sumber. Relation list transaksi juga wajib memiliki
  filter, sort, paging dari `ui.list_page_size`, empty state, dan kode clickable ke
  overview target.
- Action header/lifecycle pada `Overview`, termasuk `Edit`, ditampilkan sebagai tombol eksplisit di kanan
  `table-card-heading` section Overview. Jika action membutuhkan input, tombol membuka
  popup/modal berisi form action tersebut; form action tidak ditampilkan permanen
  sebagai kartu besar di halaman Overview.
- Semua `input` data (teks, angka, tanggal, pencarian), `select`, dan `textarea` wajib
  menghasilkan class `form-control`. Tag Helper global menegakkan aturan ini pada
  halaman lama dan baru; hidden, checkbox, radio, dan button dikecualikan karena
  memakai styling strukturalnya sendiri.
- Tombol `Edit` hanya disembunyikan bila user tidak memiliki permission Edit, record
  bukan lagi Draft/editable, atau record merupakan projection/immutable seperti
  Stock Balance, Stock Ledger, histori Exchange Rate, execution log, dan dokumen Posted.
- Action relation seperti `Tambah Activity`, `Tambah Line`, atau `Tambah Quotation`
  ditampilkan di kanan `section-heading` tab relation yang bersangkutan. Jika action
  membutuhkan input inline, gunakan popup/modal; jika flow membuat dokumen penuh,
  tombol boleh menuju halaman create dengan parent otomatis terisi.
- Standar quote-to-cash saat ini: Opportunity memiliki tab `Activity` dan `Quotation`;
  Quotation memiliki tab `Line` dan `Sales Order`; Sales Order memiliki tab `Line`
  dan `Sales Invoice`; Sales Invoice memiliki tab `Line` dan `Sales Order`.
- Contoh implementasi: Company menyediakan Tambah Branch/Department/User; Branch menyediakan
  Tambah Warehouse/Department/User; Warehouse menyediakan Tambah User.
- List master juga menampilkan tombol tambah pada heading jika resource mendukung create.
  Contoh implementasi saat ini: Branch, Warehouse, Department, Business Partner, Product,
  dan Currency mempunyai tombol tambah pada list masing-masing. Branch otomatis memakai
  Company aktif.
- Edit/Delete satu relation row tetap berada pada menu row terkait.
- Saat membuat master baru, tab relation disabled sampai Overview pertama kali berhasil
  disimpan dan master memperoleh `id`; setelah itu relation dapat ditambahkan.
- Jumlah record relation dapat ditampilkan sebagai badge pada tab, misalnya `Contact (3)`.

### Contoh tab per master

| Master | Overview | Tab relation setelah Overview |
|---|---|---|
| Customer/Supplier | Identitas, group, status | Contact, Alamat, Rekening Bank, Sales/Buyer Assignment, Qualification/Evaluation, Transaksi, Lampiran, Audit |
| Product | Identitas, klasifikasi, tracking | Variant, Attribute, UOM & Konversi, Identifier, Supplier, Price List, Stok, Lot/Serial, Stock Ledger, Reorder Policy, Lampiran, Audit |
| Company | Identitas legal dan konfigurasi dasar | Branch, Department, User, Fiscal Period, Bank Account, Lampiran, Audit |
| Branch | Identitas dan alamat | Warehouse, Department, User/Position, Document Sequence, Lampiran, Audit |
| User | Profil dan status | Identity, Role & Scope, Position, Session, Task, Audit |

### Standar Product dan Inventory

- Product Catalog memakai tree Product dengan list terpisah untuk Product, Category, Brand,
  Product Type, UOM Category, dan Unit of Measure.
- Vertical slice saat ini mengaktifkan UOM & Konversi, Identifier, Supplier, Stok,
  Lot/Serial, Stock Ledger, Reorder Policy, Quotation, dan Sales Order. Variant,
  Attribute, Price List, Lampiran, serta Audit tetap menjadi tab standar pada tahap
  implementasi berikutnya dan tidak dihapus dari rancangan.
- Inventory memakai tree terpisah untuk Stock Balance, Lot/Serial, Ledger, Reservation,
  Transfer, Adjustment/Reason, Stock Count, dan Reorder Policy.
- Stock Balance dan Stock Ledger tidak mempunyai tombol tambah langsung karena keduanya
  merupakan projection/hasil posting, bukan input manual.
- Transfer, Adjustment, dan Stock Count dibuat sebagai Draft dengan tab item detail.
  Tab item menyediakan `Tambah Item` selama Draft dan permission Edit tersedia.
- Header Transfer, Adjustment, dan Stock Count Draft menyediakan tombol `Edit` di kanan
  heading Overview dan membuka modal berisi kontrol `form-control`. Adjustment Reason
  serta Reorder Policy juga dapat diedit dari Overview selama permission Edit tersedia.
- Pembuatan Draft tidak langsung mengubah saldo atau Ledger. Perubahan stok hanya boleh
  dilakukan command posting atomik dan idempotent.

### Label action Overview

- Tombol kembali menggunakan label ringkas `Kembali`.
- Tombol edit menggunakan label `Edit`; mekanisme autosave realtime tetap berjalan di
  halaman edit tanpa tombol Save.
- Kalimat bantuan generik bahwa Overview dibuka dari daftar tidak ditampilkan lagi.

### Standar sidebar collapse

- Sidebar desktop yang diciutkan menjadi rail icon; label menu utama tidak memakai ruang
  tambahan.
- Hover atau keyboard focus pada icon tree menampilkan flyout berisi judul group dan
  seluruh pilihan menu tree tanpa membentangkan sidebar.
- Klik icon ketika sidebar ciut menahan flyout melalui focus, bukan mengubah status tree
  atau membuka sidebar.
- Status sidebar ciut/bentang dan status open/closed setiap tree disimpan terpisah di
  browser. Hover/focus flyout tidak mengubah preferensi terakhir tersebut.
- Pada viewport mobile, sidebar tetap memakai drawer penuh agar tree dapat disentuh dan
  dibaca tanpa bergantung pada hover.

### Bulk access pada Role

- Bagian `Action Access` menyediakan `Select all` dan `Deselect all`.
- Tab `Field Access` menyediakan kontrol yang sama untuk seluruh checkbox yang dapat diedit.
- Checkbox disabled tidak diubah oleh bulk action.
- Pada halaman edit, setiap perubahan bulk tetap masuk ke antrean autosave realtime dan
  memperoleh version acknowledgement dari server.
