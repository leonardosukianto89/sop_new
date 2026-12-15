# Implementasi Product dan Inventory

Dokumen ini mencatat vertical slice Product dan Inventory yang sudah tersedia pada
prototype, lokasi kode, batas lifecycle, data demo, dan cara upgrade database existing.

## Struktur project

- Entity Product, katalog, serta Inventory berada di `SOPMODEL/Entities`.
- `DbSet`, mapping, constraint, precision, transaction numbering, permission, dan seed
  berada di `SOPDB`.
- Razor Pages, menu tree, list, overview, relation, serta create flow berada di `SOP`.
- Provider yang didukung tetap PostgreSQL, MySQL, dan InMemory.

## Product

Menu Product merupakan tree tersendiri dan menyimpan status expand/collapse terakhir:

- Product
- Product Category
- Brand
- Product Type
- UOM Category
- Unit of Measure

Seluruh landing page memakai pola list-first, filter, sorting, paging dari
`ui.list_page_size`, kode yang dapat diklik, overview, serta tombol tambah sesuai
permission `PRODUCT:CREATE`.

Overview Product menampilkan klasifikasi, item kind, base UOM, tracking, valuation,
picking, harga, dan flag Sellable/Purchasable/Inventory Item. Tab turunannya:

- UOM & Konversi
- Identifier
- Supplier
- Stok per Warehouse
- Lot/Serial
- Stock Ledger
- Reorder Policy
- Quotation dan Sales Order yang sudah tersedia sebelumnya

UOM, Identifier, dan Supplier dapat ditambah langsung dari Product sehingga parent
otomatis terisi dan user kembali ke tab asal.

## Inventory

Menu Inventory merupakan tree tersendiri:

- Stock Balance
- Lot & Serial
- Stock Ledger
- Reservation
- Transfer
- Adjustment
- Adjustment Reason
- Stock Count
- Reorder Policy

Stock Balance, Lot/Serial, dan Ledger bersifat hasil/projection yang dibuka read-only.
Reservation, Transfer, Adjustment, Stock Count, Adjustment Reason, dan Reorder Policy
mempunyai create flow sesuai permission `INVENTORY:CREATE`.

Field referensi pada semua Overview memakai drill-down yang konsisten. Product menuju
Overview Product, Warehouse/Source Warehouse/Destination Warehouse menuju Overview
Warehouse, Lot/Serial menuju Overview Lot/Serial, dan Adjustment Reason menuju Overview
reason. Product pada item detail transaksi juga dapat dibuka dari nama item. Pola ini
menjadi standar untuk relasi baru dan bukan perilaku khusus Stock Balance.

Transfer, Adjustment, dan Stock Count dibuat sebagai header Draft dengan item detail.
Item tambahan dapat dibuat dari tab detail selama status masih Draft dan user mempunyai
permission `INVENTORY:EDIT`. Nomor Reservation, Transfer, Adjustment, dan Stock Count
berasal dari `TransactionSequence` dan dapat dikonfigurasi pada Setting.

Reservation dapat dibuat manual dari menu Inventory dan juga otomatis dari Sales Order
saat order menjadi Confirmed. Reservation otomatis memakai source `SalesOrder`, menambah
`SalesOrderLine.ReservedQuantity`, menambah `StockBalance.ReservedQuantity`, dan ditolak
jika warehouse line kosong, warehouse tidak aktif, atau product inventory tidak valid.
Jika stock available tidak cukup, line menjadi `PartiallyReserved` atau `Backordered`
dan sistem membuat task purchasing `SALES_ORDER_BACKORDER`. Cancel Sales Order yang
belum delivery/invoice akan melepas reservation aktif dan mengurangi reserved stock
kembali.

Versi ini menyediakan persistence, Draft authoring, navigation, validation dasar,
lookup, overview, demo data, serta service awal posting Inventory Adjustment. Adjustment
memiliki command Submit, Approve, dan Post dengan optimistic version, permission
`INVENTORY`, audit, validasi reason aktif, guard duplicate product/lot line, guard
negative stock sesuai flag Warehouse, update atomik `StockBalance`, dan append-only
`StockLedgerEntry`. Reason yang tidak membutuhkan approval langsung bergerak dari Draft
ke Approved saat Submit; reason yang membutuhkan approval bergerak Draft ->
PendingApproval -> Approved -> Posted.

Overview Inventory Adjustment menampilkan tombol Submit, Approve, dan Post sesuai status
serta permission. Tombol memakai hidden `BaseVersion` agar action UI mengikuti standar
optimistic concurrency dan mengembalikan pesan sukses/error setelah redirect.

Inventory Transfer memiliki command Ship dan Receive pada overview. Ship hanya berjalan
dari Draft, memakai permission `INVENTORY:POST`, optimistic `BaseVersion`, menurunkan
`StockBalance.OnHandQuantity` source warehouse, menaikkan `InTransitQuantity`
destination warehouse, mengisi `ShippedQuantity`, membuat ledger `TransferShip`, dan
mencatat audit. Receive hanya berjalan dari InTransit, menurunkan `InTransitQuantity`,
menaikkan `OnHandQuantity` destination sesuai `ReceivedQuantity` tersimpan atau default
sebesar shipped quantity, membuat ledger `TransferReceive`, mengisi `ReceivedQuantity`,
dan mencatat audit. Validasi menolak warehouse tidak aktif, product non-inventory,
quantity tidak valid, duplicate product line, stale version, dan stock negatif ketika
source warehouse tidak mengizinkan negative stock. Selisih penerimaan dicatat pada
perbedaan `ShippedQuantity` dan `ReceivedQuantity` line serta audit transition.

Inventory Stock Count memiliki command Post pada overview. Post berjalan dari Draft
dengan permission `INVENTORY:POST`, optimistic `BaseVersion`, validasi warehouse aktif,
product inventory aktif, duplicate product/lot line, counted quantity non-negatif, dan
snapshot `SystemQuantity` yang masih sama dengan Stock Balance atau Lot/Serial saat ini.
Variance menaikkan/menurunkan `StockBalance.OnHandQuantity`, memperbarui Lot/Serial bila
line memakai lot/serial, membuat ledger `StockCountIncrease` atau `StockCountDecrease`,
mengubah status ke Posted, dan mencatat audit. Stock Count tanpa variance tetap dapat
ditutup sebagai Posted tanpa membuat ledger movement.

Inventory Stock Count Draft juga memiliki command Recount pada overview. Recount memakai
permission `INVENTORY:EDIT`, optimistic `BaseVersion`, validasi line milik stock count
yang sama, counted quantity non-negatif, dan duplicate line guard. Command ini hanya
mengubah `CountedQuantity`, menaikkan `RecountNo` per line yang direcount, menaikkan
version header, dan mencatat audit `RECOUNT`; Stock Balance dan Ledger tidak berubah
sampai command Post dijalankan. Post selalu memakai counted quantity terakhir hasil
recount.

Purchase Receipt dari Purchasing sekarang menjadi salah satu source posting inventory.
Goods Receipt untuk line `Stock` menambah `StockBalance.OnHandQuantity` pada warehouse
PO dan membuat ledger append-only `PurchaseReceipt`. Receipt service/non-stock tidak
memengaruhi Stock Balance atau Ledger. Validasi menolak stock receipt tanpa warehouse
atau product inventory aktif agar projection inventory tidak masuk lokasi ambigu.

Posting quantity Adjustment saat ini mendukung tipe `Increase`, `InitialBalance`,
`Decrease`, dan `Disposal`. `StatusChange`, `Revaluation`, dan Reversal masih harus
diimplementasikan sebagai application service atomik sebelum dipakai sebagai posting
Inventory production. UI tidak
mengubah Stock Balance atau Ledger ketika hanya membuat Draft.

## Demo data

Seeder membuat minimum:

- 10 Product Category, Brand, Product Type, UOM Category, Unit of Measure,
  Stock Balance, Lot/Serial, Adjustment Reason, dan Reorder Policy;
- 3 Product UOM, Identifier, dan Supplier per Product;
- 30 Stock Ledger Entry;
- 5 Reservation, Transfer, Adjustment, dan Stock Count;
- 3 detail per Transfer, Adjustment, dan Stock Count;
- 3 identifier per unit Serial demo.

Seeder tetap idempotent dan validasi startup akan gagal jika minimum dataset tidak
terpenuhi.

## Upgrade database existing

Aplikasi tidak lagi menjalankan `EnsureCreated` untuk PostgreSQL/MySQL. Hentikan
aplikasi dan backup database sebelum menjalankan salah satu upgrade script legacy
berikut. Script ini ditujukan untuk database existing yang dibuat sebelum baseline
migration tersedia.

### PostgreSQL

```powershell
psql -h <database-host> -U <database-user> -d <database-name> `
  -f SOPDB/DatabaseScripts/20260723_product_inventory_postgresql.sql
```

Password dimasukkan melalui prompt `psql`; jangan menaruh password pada command history
atau file Git.

### MySQL

```powershell
mysql -h <database-host> -u <database-user> -p <database-name> `
  < SOPDB/DatabaseScripts/20260723_product_inventory_mysql.sql
```

Setelah script berhasil, jalankan aplikasi. `ConfigurationSeedData` akan menambahkan
permission definition, field definition, master sequence, dan transaction sequence
yang belum tersedia. Aktifkan `DemoData__Enabled=true` hanya untuk environment demo.

Sebelum aplikasi dinyalakan, adopsi baseline migration. Validator akan menolak adopsi
jika masih ada tabel atau kolom baseline yang belum tersedia:

```powershell
$env:Database__Provider = "PostgreSQL"
$env:ConnectionStrings__DefaultConnection = "<connection-string-dari-secret-manager>"
dotnet run --project SOPMIGRATOR -- --adopt-baseline --yes
dotnet run --project SOPMIGRATOR -- --status
```

Gunakan `--provider MySQL` untuk MySQL. Database baru yang benar-benar kosong tidak
memerlukan script legacy atau adopsi baseline; gunakan `--apply --yes`.
