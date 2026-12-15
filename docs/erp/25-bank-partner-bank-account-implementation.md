# Implementasi Bank dan Rekening Bank Business Partner

Dokumen ini mencatat implementasi vertical slice `mdm.bank`,
`mdm.partner_bank_account`, dan `mdm.partner_bank_account_primary` berdasarkan
keputusan terkonfirmasi pada review tabel 24 dan 43. Bank adalah institusi; rekening
adalah data sensitif milik Business Partner. Keduanya tidak digabung menjadi satu
record.

## Cakupan

Slice ini menyediakan:

- master Bank dengan generated internal code, kode clearing, country, tipe, SWIFT/BIC,
  website, status, audit, soft delete, concurrency, dan Custom Data;
- unique normalized `(country_code, bank_code)` serta unique internal/reference code;
- confirmation saat nama Bank sama akan dibuat dengan clearing code berbeda;
- merge Bank atomik yang memindahkan seluruh rekening ke target, mengarsipkan source,
  menyimpan lineage `MergedIntoBankId`, dan menulis audit;
- rekening bank Business Partner dengan generated code, Bank, branch text, account
  holder, Currency, SWIFT/BIC, purpose, verification, audit, soft delete, concurrency,
  dan Custom Data;
- enkripsi nomor rekening, duplicate warning, masked display, controlled unmask,
  dan audit sensitif;
- primary mapping tepat satu per `(Business Partner, Currency, Direction)`;
- relation tab dua arah pada Business Partner, Bank, dan Currency;
- autosave WebSocket untuk metadata Bank dan rekening;
- command eksplisit untuk create, merge, ganti nomor, primary, verification, unmask,
  dan archive;
- permission/action access, Field Access, code sequence, demo data, automated test,
  serta migration PostgreSQL dan MySQL.

Company bank account/payment instrument belum dimodelkan dalam slice ini. Rekening
internal Company akan menjadi bagian Payment/Finance reference agar dapat membawa
cash/bank account mapping dan posting profile yang benar.

## Pemisahan project

- Entity dan enum berada di `SOPMODEL/Entities/MasterData/Banking.cs`.
- Command/result/interface berada di
  `SOPAPPLICATION/MasterData/BankingContracts.cs`.
- Service, crypto, validation, audit, seeder, mapping, dan migration berada di
  `SOPDB`.
- Razor Pages berada di `SOP/Pages/Banks` dan
  `SOP/Pages/PartnerBankAccounts`.

Tidak ada entity database di project web dan tidak ada implementasi persistence di
`SOPMODEL`.

## Model Bank

`Bank` menyimpan generated `Code`, optional `ReferenceCode`, `BankCode`, `Name`,
`ShortName`, `BankType`, ISO alpha-2 `CountryCode`, optional `SwiftBic`, `Website`,
`LogoAttachmentId`, optional `MergedIntoBankId`, status, Custom Data, audit,
soft-delete, dan concurrency `Version`.

Tipe terkontrol: `Commercial`, `Rural`, `Digital`, `Central`, dan `Other`. Service
menormalisasi country, kode Bank, serta SWIFT/BIC menjadi uppercase. Nama sama tidak
menjadi duplicate key karena institusi berbeda dapat mempunyai nama serupa; create
memerlukan checkbox confirmation bila nama yang sama ditemukan.

Bank inactive atau archived tidak dapat dipilih untuk rekening baru. Rekening existing
tetap menyimpan FK dan label Bank. Soft delete tidak menghapus atau mengubah rekening.

## Merge Bank

Merge memerlukan permission `Edit` dan `Delete` Bank.

1. Source dan target harus berbeda.
2. Target wajib aktif dan tidak archived.
3. `ExpectedSourceVersion` harus cocok.
4. Pada satu transaction database, seluruh `PartnerBankAccount.BankId` source
   dipindahkan ke target.
5. Source menjadi inactive/soft-deleted dan menyimpan `MergedIntoBankId`.
6. Audit mencatat source, target, jumlah rekening, actor, dan waktu.

Tidak ada hard delete. PostgreSQL/MySQL memakai transaction provider; InMemory hanya
digunakan oleh test dan development.

## Keamanan nomor rekening

Nomor rekening tidak disimpan sebagai plaintext.

- Input dikanonisasi menjadi uppercase alfanumerik; whitespace dan tanda hubung
  diabaikan.
- Panjang canonical wajib 4 sampai 64 karakter.
- Enkripsi memakai AES-256-GCM dengan random 96-bit nonce dan authentication tag.
- Encryption key diturunkan dari master key dengan context khusus rekening.
- Duplicate lookup memakai HMAC-SHA256 dengan derived hash key berbeda, bukan raw
  SHA-256.
- Database menyimpan authenticated ciphertext, HMAC hash, last four, dan encryption
  key reference.
- Audit snapshot tidak menyimpan ciphertext, hash, atau plaintext. Summary hanya
  memakai masked last four.
- `AuditService` meredaksi property yang mengandung account number/rekening bila
  object lain tidak sengaja mengirimkannya.

Master key berasal dari `SettingSecrets:MasterKeyBase64` melalui environment variable,
ignored local configuration, atau secret manager. Nilai key tidak boleh berada di
source control, dokumentasi, log, atau command history. Demo data yang memuat rekening
memerlukan key tersebut karena data demo juga benar-benar dienkripsi.

Unmask memerlukan permission `View` resource `PARTNER_BANK_ACCOUNT`, Field Access
`accountNumber` visible, dan `CanViewUnmasked`. Setiap unmask menulis audit sensitif.
Response unmask memakai `Cache-Control: no-store`; nomor lengkap tidak dibroadcast
melalui WebSocket.

Rotasi key rekening harus memakai controlled decrypt/re-encrypt job dengan old/new key
reference. Command rotasi massal belum termasuk slice ini dan tetap menjadi gap
security hardening sebelum production multi-key rotation.

## Duplicate warning

HMAC hash tidak memiliki unique constraint karena keputusan bisnis membolehkan rekening
yang sama dipakai oleh partner sama atau berbeda. Create dan ganti nomor:

- mencari hash sama pada rekening non-archived;
- tetap melakukan commit;
- mengembalikan warning berisi Partner code, account code, dan nomor masked;
- tidak pernah mengembalikan nomor lengkap rekening lain.

## Purpose, verification, dan primary

Purpose: `Receipt`, `Payment`, atau `Both`.

Verification: `Unverified`, `Pending`, `Verified`, atau `Rejected`. Verification
bersifat informatif dan memakai permission `Approve`; tidak menjadi blocker pemakaian.
Mengganti nomor selalu mereset verification ke `Unverified`.

Primary memakai tabel terpisah:

```text
Business Partner + Currency + Direction -> Partner Bank Account
```

Direction hanya `Receipt` atau `Payment`. Unique composite database menjamin satu
primary untuk kombinasi tersebut. Application guard memastikan rekening aktif, tidak
archived, milik Business Partner/Currency yang sama, dan purpose mendukung direction.
Archive rekening menghapus primary mapping pada transaction yang sama. Currency,
purpose, atau status aktif tidak dapat diubah realtime bila membuat mapping invalid.

## UI dan relation standard

- Sidebar Master mempunyai leaf `Bank`; klik membuka list Bank saja.
- List mendukung filter, sort, paging, page size Setting, dan clickable code.
- Breadcrumb Bank memakai `Bank > BNK0001`.
- Overview Bank, Business Partner, dan Currency mempunyai tab `Rekening Bank` serta
  tombol tambah kontekstual.
- Code rekening membuka Overview rekening.
- Business Partner, Bank, dan Currency menjadi link bila user memiliki permission View.
- Create rekening dari parent memprefill Business Partner, Bank, atau Currency.
- Metadata edit Bank dan rekening tidak memiliki tombol Save; field tersimpan realtime.
- Create, merge, ganti nomor, set primary, verification, unmask, dan archive tetap
  memakai tombol command karena mempunyai makna bisnis/security tersendiri.

Nomor rekening di list dan Overview selalu masked. Full number hanya muncul sesudah
command unmask yang lolos permission/Field Access dan tidak disimpan di browser
preference.

## Permission dan Field Access

Resource baru: `BANK` dan `PARTNER_BANK_ACCOUNT`. Role Action Access memakai
`View`, `Create`, `Edit`, `Delete`, serta `Approve` untuk verification rekening.

Field Definition Bank dan rekening diregistrasikan oleh `ConfigurationSeedData`.
`accountNumber` ditandai sensitive dan toggle `View Unmasked` tersedia pada tab Field
Access Role. Administrator memperoleh unmasked access saat registry pertama kali
dibuat; role lain harus dikonfigurasi eksplisit.

## Realtime dan concurrency

`Bank` dan `PartnerBankAccount` mempunyai concurrency token `Version`. Realtime patch:

- memvalidasi permission Edit dan Field Access;
- menggunakan room/presence/soft-lock yang sama dengan master lain;
- menolak stale `base_version`;
- memvalidasi FK aktif, enum, format, duplicate key, primary dependency, dan status;
- menulis audit untuk accepted operation;
- menandai audit rekening sebagai sensitif.

Nomor rekening, verification, primary, merge, dan archive tidak tersedia sebagai raw
patch agar guard command tidak dapat dilewati.

## Demo data

Seeder development membuat dan memvalidasi:

- 10 Bank (`BNK0001` sampai `BNK0010`);
- 30 rekening (`PBA00001` sampai `PBA00030`);
- tepat 3 rekening per Business Partner demo;
- 20 primary mapping: Receipt dan Payment pada rekening `Both` setiap partner;
- variasi purpose dan verification;
- Bank/Currency/reference valid dan nomor rekening demo terenkripsi.

Data demo bukan instruksi pembayaran dan tidak memakai rekening riil. Seeder idempotent,
melanjutkan sequence sesudah data demo, dan tidak boleh diaktifkan pada production.

## Migration provider dan cara menjalankan manual

Migration increment:

| Provider | Migration |
| --- | --- |
| PostgreSQL | `20260727034911_BankPartnerAccount20260727` |
| MySQL | `20260727034924_BankPartnerAccount20260727` |

Migration membuat tiga tabel dengan FK restrict, self-reference merge, unique Bank
identity, unique primary composite, concurrency/audit/soft-delete column, `bytea` untuk
PostgreSQL, dan `varbinary(256)` untuk MySQL. Web application tidak menjalankan
migration relational otomatis.

Periksa status tanpa mengubah database:

```powershell
$env:Database__Provider = "PostgreSQL"
$env:ConnectionStrings__DefaultConnection = "<connection-string-dari-secret-manager>"
dotnet run --project SOPMIGRATOR -- --status
```

Buat SQL offline:

```powershell
dotnet run --project SOPMIGRATOR -- --provider PostgreSQL --script artifacts/migrations/banking-postgresql.sql
dotnet run --project SOPMIGRATOR -- --provider MySQL --script artifacts/migrations/banking-mysql.sql
```

Setelah backup, target, provider, dan script diverifikasi:

```powershell
dotnet run --project SOPMIGRATOR -- --provider PostgreSQL --apply --yes
```

Gunakan provider `MySQL` untuk MySQL. Jangan menaruh password atau connection string
di Git. Increment ini tidak menjalankan migration terhadap database remote.

## Verifikasi automated

Test mencakup authenticated encryption, canonical HMAC, decrypt/tamper rejection,
create/duplicate confirmation/merge Bank, duplicate account warning, unmask audit,
primary/cleanup, verification reset, audit plaintext exclusion, realtime patch, dan
primary dependency.

Gate release:

```powershell
dotnet build SOP_NEW.sln --configuration Release
dotnet test SOP.Tests/SOP.Tests.csproj --configuration Release
dotnet ef migrations has-pending-model-changes --project SOPDB --startup-project SOPDB --context PostgreSqlMigrationDbContext --configuration Release
dotnet ef migrations has-pending-model-changes --project SOPDB --startup-project SOPDB --context MySqlMigrationDbContext --configuration Release
```

Hasil gate pada 27 Juli 2026:

- Release build berhasil dengan 0 warning dan 0 error;
- 71 automated test lulus, termasuk guard perubahan purpose yang tidak boleh
  menginvalidasi primary mapping;
- snapshot PostgreSQL dan MySQL sesuai dengan model terakhir;
- SQL offline kedua provider berhasil dibuat di folder `artifacts/migrations` yang
  diabaikan Git;
- bootstrap InMemory dengan demo data berhasil dan health endpoint merespons HTTP 200;
- authenticated HTTP smoke test memverifikasi list 10 Bank, aksi tambah, overview dan
  tab rekening, tepat 3 rekening terkait pada Bank demo, masked account number,
  autosave metadata, seluruh link relasi, serta contextual create prefill;
- tidak ada migration yang dijalankan ke database remote.

## Batas integrasi berikutnya

- Company/internal bank account dan cash/bank GL mapping;
- payment instrument serta immutable payment snapshot;
- API/export masking dan scoped integration contract;
- controlled multi-key rotation/re-encryption job;
- attachment logo Bank pada UI;
- data-residency, backup-restore, dan breach-response test untuk encrypted field.

Bank/rekening master selesai tidak berarti Payment Management atau bank reconciliation
sudah selesai. Bank reconciliation tetap di luar cakupan saat ini sesuai keputusan
produk.
