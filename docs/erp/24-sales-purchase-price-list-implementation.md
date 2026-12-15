# Implementasi Sales dan Purchase Price List

Dokumen ini mencatat vertical slice Sales Price List dan Purchase Price List sesuai
keputusan DEC-156 sampai DEC-161: model terpisah, version Draft/Publish tanpa approval,
quantity tier, immutable published history, bulk import tervalidasi, resolver harga,
permission, UI list-first, realtime autosave, demo data, serta migration PostgreSQL/MySQL.

Entity berada di `SOPMODEL`, kontrak application berada di `SOPAPPLICATION`, sedangkan
DbContext, mapping, validation, resolver, import parser, audit, permission, dan seeder
berada di `SOPDB`. Razor Pages hanya menangani presentasi dan orchestration UI.

## Model dan ownership

Sales dan Purchase tidak memakai inheritance atau satu tabel polymorphic:

| Area | Sales | Purchase |
| --- | --- | --- |
| Header | `SalesPriceList` | `PurchasePriceList` |
| Version | `SalesPriceListVersion` | `PurchasePriceListVersion` |
| Item | `SalesPriceListItem` | `PurchasePriceListItem` |
| Kunci item | Product + UOM + minimum quantity | Supplier-Product + UOM + minimum quantity |
| Resolver | `ResolveSalesPriceAsync` | `ResolvePurchasePriceAsync` |
| Permission resource | `SALES_PRICE_LIST` | `PURCHASE_PRICE_LIST` |

Header menyimpan kode internal, reference code, nama, Currency, optional Branch scope,
tax-inclusive flag, status aktif, catatan internal, custom data, soft-delete metadata,
audit actor/timestamp, dan optimistic concurrency `Version`.

Version menyimpan nomor urut, `ValidFrom`, `ValidTo`, status `Draft`, `Published`, atau
`Superseded`, source correction melalui `SupersedesVersionId`, publisher, timestamp,
dan concurrency version. Item menggunakan precision `decimal(19,6)` untuk minimum
quantity dan unit price.

Item Draft yang dihapus diarsipkan dengan `IsDeleted`, `DeletedAt`, `DeletedBy`, dan
`ArchiveKey`; nilai harga serta relasi historis tetap tersimpan. Arsip, kenaikan
version item/parent, dan audit sebelum/sesudah disimpan dalam transaksi yang sama.
Item arsip tidak ikut lookup harga, publish, copy version, atau daftar aktif dan
tidak dapat diubah maupun dipulihkan. Unique key tier memakai `ArchiveKey` kosong
untuk item aktif dan ID item untuk arsip, sehingga tier yang sama dapat dibuat
kembali dengan ID baru tanpa menghilangkan riwayat.

`PriceListImportBatch` menyimpan metadata preview, SHA-256 content hash, hasil validasi
per row dalam JSON, jumlah error/warning, actor, expiry dua jam, status, serta commit
metadata. Version ID pada batch bersifat polymorphic yang selalu dipasangkan dengan
`Kind`; validitas parent diperiksa application service karena satu FK tidak dapat
menunjuk dua tabel version yang terpisah.

## Lifecycle dan invariant

- Create header menghasilkan kode `SPL0001` atau `PPL0001` dari Code Sequence.
- Currency wajib aktif, tidak terhapus, dan mengaktifkan capability Sales/Purchase
  sesuai jenis Price List. Branch scope, bila diisi, wajib aktif.
- Hanya Draft yang dapat mengubah tanggal atau item.
- Publish tidak memakai approval, tetapi wajib memiliki minimal satu item.
- Published dan Superseded version serta seluruh item-nya immutable. DbContext guard
  menolak update/delete langsung, termasuk perubahan yang melewati UI/service.
- Periode Published pada satu header tidak boleh overlap.
- Koreksi hanya dapat dibuat dari Published version aktif, menyalin seluruh item ke
  Draft baru, dan satu source hanya boleh memiliki satu Draft koreksi aktif.
- Publish correction dan perubahan source dari Published menjadi Superseded dilakukan
  dalam satu `SaveChanges` dengan optimistic concurrency.
- `ValidFrom` tidak boleh melewati `ValidTo`.
- Minimum quantity dan unit price tidak boleh negatif serta maksimal enam digit
  desimal. Harga nol membutuhkan konfirmasi eksplisit saat create/import/publish.
- Tier duplikat dicegah oleh unique index per version, relation, UOM, dan minimum
  quantity.
- Header memakai soft delete; Published history tidak dihapus.
- Perubahan header/Draft version/Draft item memakai audit dan permission server.

## Resolusi harga

Resolver hanya memilih Published version yang periodenya mencakup tanggal dokumen.
Di dalam version tersebut dipilih tier dengan minimum quantity terbesar yang tidak
melebihi quantity dokumen.

Sales tidak mempunyai inheritance, priority, atau fallback. Jika tidak ada harga,
hasil error menyebut Product/SKU, UOM, Price List version, quantity, dan tanggal yang
gagal sehingga dokumen Sales wajib diblokir.

Purchase juga tidak menebak harga. Missing Purchase Price dilaporkan eksplisit;
RFQ tetap boleh dibuat tanpa harga karena RFQ digunakan untuk memperoleh penawaran.
Consumer Purchase selain RFQ harus menentukan kebijakan override melalui permission
transaksi, bukan mengubah Price List secara diam-diam.

Dokumen transaksi yang nanti memakai resolver wajib menyimpan snapshot minimal:
header/version/item ID, Currency, tax mode, Product/Supplier-Product, UOM, quantity,
minimum tier terpilih, unit price, dan tanggal resolusi. Perubahan Price List berikutnya
tidak boleh mengubah dokumen yang sudah disubmit/posted.

## Bulk import

Import hanya tersedia pada Draft version dan menerima CSV UTF-8 atau XLSX worksheet
pertama.

| Jenis | Header wajib |
| --- | --- |
| Sales | `ProductCode`, `UomCode`, `UnitPrice` |
| Purchase | `SupplierCode`, `ProductCode`, `UomCode`, `UnitPrice` |

`MinimumQuantity` dan `InternalNote` bersifat opsional. Alias header sederhana seperti
`SKU`, `UOM`, `Price`, dan `Harga` didukung setelah normalisasi.

Guard import:

- file maksimum 10 MB, hasil ekstraksi XLSX maksimum 50 MB;
- maksimum 10.000 data row dan 32 kolom;
- CSV mendukung delimiter comma, semicolon, atau tab dan quoted field;
- XLSX dibaca tanpa menjalankan formula atau macro;
- preview memvalidasi Product, Supplier, Product-UOM capability/current status,
  precision, harga nol, duplicate di file, serta duplicate dengan Draft;
- preview disimpan dua jam dan hanya dapat dicommit oleh pembuatnya;
- commit memeriksa permission, concurrency batch, Draft status, relation, angka, dan
  duplicate sekali lagi;
- seluruh item dan status batch disimpan dalam satu atomic `SaveChanges`; jika satu row
  gagal, tidak ada partial item yang tersimpan.

Template dapat diunduh dari halaman Import. Preview mempunyai filter, sorting, paging,
error/warning per row, dan checkbox konfirmasi harga nol sebelum commit.

## UI, relation, dan realtime

- Sidebar `Finance Reference` menampilkan node terpisah untuk Sales Price List dan
  Purchase Price List.
- Landing page selalu list-first. Filter berada di bawah judul tabel; sorting dan
  server paging memakai `ui.list_page_size`.
- Kode header menuju Overview. Breadcrumb memakai
  `Sales Price List > SPL0001` atau `Purchase Price List > PPL0001`.
- Overview mempunyai tab `Overview`, `Version`, dan `Audit`. Tab Version mempunyai
  tombol tambah dan kode version menuju version overview.
- Version overview mempunyai tab `Overview`, `Item`, dan `Import`. Product, Supplier,
  Currency, serta Branch ditampilkan sebagai relation link menuju Overview record.
- Overview Currency dan Branch mempunyai tab Sales/Purchase Price List serta tombol
  tambah kontekstual yang mem-prefill parent.
- Overview Product menampilkan tab Sales Price dan Purchase Price. Overview Supplier
  menampilkan Purchase Price. Kode tier mengarah ke Price List version terkait dan
  tombol tambah mengarahkan user memilih Draft owner terlebih dahulu.
- Pola ini menjadi standar: relation list harus mempunyai link ke owner overview dan
  action tambah bila permission serta lifecycle mengizinkan. Child tidak boleh dibuat
  tanpa parent owner yang valid.
- Edit header, tanggal Draft version, serta nilai Draft item memakai WebSocket
  `entity.patch`, optimistic concurrency, presence, soft lock, Field Access, dan audit.
  Tidak ada tombol Save.
- `Publish`, `Buat Koreksi`, `Set nol`, `Delete`, dan `Commit Import` tetap berupa tombol
  eksplisit karena merupakan business command, bukan field autosave.

## Permission dan Field Access

Resource `SALES_PRICE_LIST` dan `PURCHASE_PRICE_LIST` masing-masing menyediakan action
`VIEW`, `CREATE`, `EDIT`, dan `DELETE`. Server memeriksa action pada setiap handler dan
service; menyembunyikan menu atau tombol bukan security boundary.

System Field Definition mencakup header, tanggal version, minimum quantity, unit price,
serta internal note item. Realtime patch memeriksa Field Access untuk resource dan field
tersebut. Custom Field runtime/index/reference validation juga mengenali kedua resource.

## Demo data

Seeder development membuat dan memvalidasi:

- 10 Sales Price List (`SPL0001` sampai `SPL0010`);
- 10 Purchase Price List (`PPL0001` sampai `PPL0010`);
- tiga version per header: V1 Superseded, V2 Published, dan V3 Draft;
- tiga item per version, sehingga masing-masing jenis memiliki 30 version dan 90 item;
- Purchase item hanya memakai Supplier/Both Business Partner, Product purchasable,
  Supplier-Product aktif, dan Purchase UOM current;
- Code Sequence Sales/Purchase Price List meneruskan nomor sesudah data demo.

Dataset ini menguji immutable history, active published resolution, Draft editing,
quantity tier, global/Branch scope, Currency relation, Product relation, dan Supplier
relation. Seeder idempotent dan tidak boleh diaktifkan pada production.

## Migration provider dan cara menjalankan manual

Migration increment:

| Provider | Migration |
| --- | --- |
| PostgreSQL | `20260727031211_SalesPurchasePriceList20260727` |
| MySQL | `20260727031237_SalesPurchasePriceList20260727` |

Migration membuat tujuh tabel, FK restrict, unique tier/index lifecycle, unique
`SupersedesVersionId` untuk mencegah correction Draft ganda saat race, precision enam
desimal, concurrency column, soft-delete/audit column, dan import batch. Migration tidak
dijalankan otomatis oleh web application.

Periksa target dan pending migration tanpa mengubah database:

```powershell
$env:Database__Provider = "PostgreSQL"
$env:ConnectionStrings__DefaultConnection = "<connection-string-dari-secret-manager>"
dotnet run --project SOPMIGRATOR -- --status
```

Buat SQL offline untuk review:

```powershell
dotnet run --project SOPMIGRATOR -- --provider PostgreSQL --script artifacts/migrations/price-list-postgresql.sql
dotnet run --project SOPMIGRATOR -- --provider MySQL --script artifacts/migrations/price-list-mysql.sql
```

Setelah backup, provider, server, database, dan daftar pending migration diverifikasi,
apply manual:

```powershell
dotnet run --project SOPMIGRATOR -- --provider PostgreSQL --apply --yes
```

Untuk MySQL, ubah provider menjadi `MySQL`. Connection string wajib berasal dari
environment variable, `SOP/appsettings.Local.json` yang diabaikan Git, atau secret
manager. Password dan connection string tidak boleh dicatat dalam dokumentasi, commit,
log, atau command history bersama.

Error seperti `column r.Version does not exist` menunjukkan schema target belum setara
dengan model. Jalankan `--status`, review script, backup, lalu `--apply --yes`; jangan
mengubah tabel atau migration history secara manual tanpa review.

## Verifikasi

Gate increment:

```powershell
dotnet build SOP_NEW.sln --configuration Release
dotnet test SOP.Tests/SOP.Tests.csproj --configuration Release
dotnet ef migrations has-pending-model-changes --project SOPDB --startup-project SOPDB --context PostgreSqlMigrationDbContext --configuration Release
dotnet ef migrations has-pending-model-changes --project SOPDB --startup-project SOPDB --context MySqlMigrationDbContext --configuration Release
```

Automated test mencakup Draft/Publish/correction/immutability, duplicate correction,
quantity tier, missing-price contract, harga nol, CSV preview/atomic commit, XLSX
Purchase relation, Currency usage lock, realtime autosave, permission, Field Access,
version conflict, serta penolakan mutation Published.

Hasil verifikasi increment pada 27 Juli 2026:

- Release build: berhasil, 0 warning dan 0 error;
- automated test: 62 lulus, 0 gagal;
- pending model change PostgreSQL: tidak ada;
- pending model change MySQL: tidak ada;
- generator SQL offline SOPMIGRATOR: berhasil untuk PostgreSQL dan MySQL;
- QA browser: list/filter/sort/paging, tree sidebar, relation tab/link/add action,
  Draft autosave, Published immutability, correction, import preview invalid, dan
  purchase/sales navigation berhasil tanpa console error.

QA tidak menjalankan migration terhadap database remote. Apply tetap merupakan tindakan
manual setelah backup dan review script.

## Batas integrasi berikutnya

Master/reference Price List selesai, dan assignment Business Partner Group dicatat pada
`30-business-partner-group-implementation.md`. Integrasi end-to-end masih membutuhkan:

- resolver group dan immutable snapshot pada Quotation, Sales Order, RFQ, Purchase Order,
  invoice, credit/debit note, dan posting terkait;
- permission override Purchase Price pada dokumen non-RFQ;
- pricing discount/tax engine di atas Sales base price;
- API/import job observability dan load test untuk file batas maksimum.

Gap tersebut tetap dicatat di `18-implementation-status.md`. Tersedianya master Price
List tidak berarti lifecycle Quote-to-Cash atau Procure-to-Pay sudah selesai.
