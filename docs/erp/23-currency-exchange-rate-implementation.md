# Implementasi Currency dan Exchange Rate

Dokumen ini mencatat vertical slice Currency dan Exchange Rate: model, aturan
domain, permission, UI list-first, data demo, migration PostgreSQL/MySQL, serta
kontrak yang harus dipakai transaksi multicurrency.

Entity berada di `SOPMODEL`, kontrak use case berada di `SOPAPPLICATION`, dan
persistence, validation, audit, code generation, serta seeder berada di `SOPDB`.
Project UI tidak menyimpan aturan atau akses database langsung.

## Currency

### Identitas dan katalog

- `Code` adalah kode internal immutable yang dibuat oleh sequence `CURRENCY`
  dengan default prefix `CUR` dan empat digit.
- `CurrencyCode` adalah kode bisnis unik. ISO Currency wajib sama dengan alpha
  code ISO 4217; custom currency boleh memakai 1–10 karakter uppercase
  alfanumerik, dash, atau underscore.
- Katalog sistem berisi 177 currency aktif dari ISO 4217 List One efektif
  1 Januari 2026. Referensi pemeliharaannya adalah
  [SIX ISO 4217 Maintenance Agency](https://www.six-group.com/en/products-services/financial-information/market-reference-data/data-standards.html).
- Pemilihan ISO pada form mengisi alpha code, numeric code, nama, minor unit,
  rounding increment, dan simbol awal. Custom currency tidak boleh membawa
  alpha/numeric ISO code.
- Metadata menyimpan reference code, nama, simbol, posisi simbol, minor unit
  digit, rounding increment, flag sales/purchase, flag aktif, dan catatan
  internal.

### Lifecycle dan proteksi

- Create, Edit, dan Delete diperiksa melalui permission server
  `CURRENCY.CREATE`, `CURRENCY.EDIT`, dan `CURRENCY.DELETE`.
- Currency memakai optimistic concurrency `Version`, audit before/after,
  actor/timestamp, dan soft delete.
- Currency Code, ISO Code, dan Reference Code unik.
- Setelah dipakai Opportunity, Quotation, Sales Order, Exchange Rate, Sales Price List,
  Purchase Price List, atau rekening Bank Business Partner,
  currency/ISO code, minor unit digit, dan rounding increment dikunci. Nama,
  simbol, flag penggunaan, dan catatan masih dapat diperbarui.
- Base Currency Company tidak dapat dinonaktifkan atau dihapus.
- Company menyimpan FK `BaseCurrencyId`, bukan string bebas. Autosave Company
  menerima Currency ISO/custom yang aktif dan tidak terhapus.

## Exchange Rate

### Makna rate dan resolusi

- Satu row menyatakan nilai satu unit foreign Currency dalam Base Currency
  Company pada `RateDate`.
- Rate positif dan disimpan dengan precision `decimal(28,12)`.
- Same-currency selalu menghasilkan rate `1` secara implicit dan tidak
  disimpan sebagai row.
- Resolver memilih current rate terbaru dengan `RateDate` yang tidak melebihi
  tanggal dokumen. Pemakaian tanggal lebih lama menghasilkan warning eksplisit.
- Konversi source ke target memakai Base Currency Company:
  `source-to-target = source-to-base / target-to-base`.
- Inverse dan cross-rate memakai source row yang sama; resolver mengembalikan ID
  dan tanggal rate sumber/target agar consumer dapat membuat snapshot yang dapat
  diaudit.
- Jika salah satu rate tidak tersedia, resolver gagal. Sistem tidak menebak rate
  dan tidak memakai tanggal masa depan.

### Koreksi immutable

- Kombinasi Currency, Base Currency, dan Rate Date hanya boleh mempunyai satu
  version current.
- Create menghasilkan version 1. Koreksi tidak mengubah nilai row lama:
  current lama ditutup, version baru dibuat, dan `SupersedesRateId` membentuk
  rantai history.
- Current key unik mencegah dua current version akibat race. Koreksi juga
  memeriksa optimistic concurrency.
- Exchange Rate tidak mempunyai operasi delete. Kesalahan diperbaiki melalui
  correction agar history tetap utuh.
- `ApplicationDbContext` menolak update/delete langsung terhadap Exchange Rate
  di luar transisi koreksi yang diizinkan service.

## UI dan standar relasi

- Landing Currency dan Exchange Rate selalu menampilkan list terlebih dahulu.
- List mempunyai filter dalam kartu tabel, sorting, paging, dan page size dari
  setting `ui.list_page_size`.
- Kode Currency dan identitas tanggal/version Exchange Rate dapat diklik menuju
  Overview.
- Overview Currency mempunyai tab `Exchange Rate` berisi list serta tombol tambah
  kontekstual yang otomatis memilih Currency tersebut.
- Foreign Currency dan Base Currency pada list/overview Exchange Rate berupa
  link menuju Overview Currency terkait.
- Overview Exchange Rate menampilkan status current, action `Koreksi`, serta
  seluruh version history. Tidak ada tombol edit-in-place untuk data immutable.
- Halaman Edit Currency tidak mempunyai tombol Save. Text memakai debounce
  1000 ms; select/checkbox/number tersimpan melalui WebSocket `entity.patch`
  dengan version conflict, presence, soft lock, status acknowledged, permission,
  dan Field Access server.
- Pemilihan ISO pada Edit menjadi satu mutation atomik untuk alpha/numeric code,
  minor digits, rounding default, dan flag ISO. Metadata keuangan yang sudah
  dipakai ditampilkan disabled; server tetap menjadi enforcement utama.
- Base Currency pada Company menggunakan dropdown Currency aktif dan tersimpan
  melalui WebSocket autosave seperti field Company lainnya.

## Custom Field dan keamanan

- Registry Field Definition mencakup field Currency dan Exchange Rate, termasuk
  reference `baseCurrencyId`.
- Reference Custom Field ke Currency hanya menerima record aktif dan tidak
  terhapus.
- Permission action tetap diperiksa di server; menyembunyikan tombol di UI bukan
  boundary keamanan.
- Seluruh mutation utama menulis structured audit tanpa memasukkan credential
  atau connection string.

## Demo data

Seeder development membuat dan memvalidasi:

- 10 ISO Currency aktif: IDR, USD, SGD, EUR, JPY, GBP, AUD, CNY, MYR, dan THB;
- Company demo memakai FK ke IDR sebagai Base Currency;
- 10 current Exchange Rate manual, terdiri dari rate sembilan foreign Currency
  ke IDR dan satu rate USD pada tanggal lain;
- sequence master `CURRENCY` dengan prefix `CUR` dan empat digit.

Seed bersifat idempotent. Currency dan Exchange Rate mengikuti minimum 10 record
untuk master/reference data. Exchange Rate bukan transaksi dokumen sehingga tidak
menggunakan aturan lima header dan tiga detail.

## Migration provider

Migration increment ini:

| Provider | Schema Currency/Exchange Rate | FK Base Currency Company |
| --- | --- | --- |
| PostgreSQL | `20260726025055_CurrencyExchangeRate20260726` | `20260726071650_CompanyBaseCurrencyReference20260726` |
| MySQL | `20260726025131_CurrencyExchangeRate20260726` | `20260726071727_CompanyBaseCurrencyReference20260726` |

Migration pertama memperluas Currency legacy, melakukan backfill kode/metadata,
menambah audit/concurrency/index, dan membuat Exchange Rate beserta constraint.
Migration kedua membuat Currency legacy yang belum ada, memindahkan
`Company.BaseCurrency` string ke FK `BaseCurrencyId`, lalu menambah index dan FK
restrict. Satu Currency legacy dibuat per kode sehingga beberapa Company dengan
kode yang sama tidak menghasilkan duplikat.

Periksa status tanpa mengubah database:

```powershell
$env:Database__Provider = "PostgreSQL"
$env:ConnectionStrings__DefaultConnection = "<connection-string-dari-secret-manager>"
dotnet run --project SOPMIGRATOR -- --status
```

Buat script offline untuk review:

```powershell
dotnet run --project SOPMIGRATOR -- --provider PostgreSQL --script artifacts/migrations/currency-postgresql.sql
dotnet run --project SOPMIGRATOR -- --provider MySQL --script artifacts/migrations/currency-mysql.sql
```

Apply manual hanya setelah backup, target, provider, dan daftar pending migration
diverifikasi:

```powershell
$env:Database__Provider = "PostgreSQL"
$env:ConnectionStrings__DefaultConnection = "<connection-string-dari-secret-manager>"
dotnet run --project SOPMIGRATOR -- --provider PostgreSQL --apply --yes
```

Untuk MySQL ubah provider menjadi `MySQL`. Credential wajib berasal dari
environment variable atau secret manager dan tidak disimpan dalam repository.
Database legacy tanpa migration history mengikuti prosedur `--adopt-baseline`
di README.

## Verifikasi

Gate increment:

```powershell
dotnet build SOP_NEW.sln --configuration Release
dotnet test SOP.Tests/SOP.Tests.csproj --configuration Release
dotnet ef migrations has-pending-model-changes --project SOPDB --startup-project SOPDB --context PostgreSqlMigrationDbContext
dotnet ef migrations has-pending-model-changes --project SOPDB --startup-project SOPDB --context MySqlMigrationDbContext
```

Automated test mencakup katalog ISO, generated internal code, proteksi Base
Currency, locking metadata setelah dipakai, permission, optimistic concurrency,
autosave ISO atomik, correction/version immutable, penolakan close tanpa
replacement, same/inverse/cross-rate, warning latest-prior, dan validasi FK Base
Currency pada autosave Company.

Build Release lulus tanpa warning, 53 automated test lulus, dan snapshot kedua
provider tidak mempunyai pending model changes. Smoke test InMemory memverifikasi
10 Currency, 10 Exchange Rate, list/overview/relation/create/correction, katalog
ISO, dropdown Base Currency Company, relation link, dan console browser tanpa
error JavaScript.

## Batas integrasi yang masih terbuka

Vertical slice master/reference ini selesai, tetapi implementasi multicurrency
end-to-end belum selesai sampai setiap dokumen transaksi:

- memanggil resolver pada tanggal dokumen;
- menyimpan snapshot rate, source rate ID, tanggal, dan arah formula pada header
  atau posting detail;
- menjalankan revaluation dan realized/unrealized gain/loss melalui posting
  engine Finance;
- menerapkan approval bila rate manual di luar tolerance;
- menyediakan scheduled/import provider rate bila bisnis mengaktifkannya;
- menangani currency pada bank account, tax, AP/AR, payment, journal,
  budget, consolidation, dan laporan.

Gap tersebut tetap tercatat pada `18-implementation-status.md`; adanya master
Exchange Rate tidak boleh dianggap sebagai Finance multicurrency yang lengkap.
