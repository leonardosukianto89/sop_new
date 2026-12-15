# Implementasi Chart of Accounts

## Status

Vertical slice Chart of Accounts (COA) diimplementasikan pada 27 Juli 2026 berdasarkan
`DEC-170` sampai `DEC-172` dan rancangan tabel bagian 46. Cakupan ini menyelesaikan
system Account Type, extensible Account Subtype, hierarchy account, posting control,
fixed currency, draft/revision approval satu tingkat, realtime edit, UI standar,
permission, audit, demo data, serta migration PostgreSQL/MySQL.

Journal, subledger, period, Tax Code, dan posting engine belum tersedia. Marker
`HasPostedActivity` sudah disediakan agar posting engine berikutnya dapat mengunci
struktur account sejak posting pertama tanpa mengubah kontrak COA.

## Lokasi arsitektur

- Entity `FinanceAccountType`, `FinanceAccountSubtype`, `FinanceAccount`, dan
  `FinanceAccountChangeRequest` berada di
  `SOPMODEL/Entities/MasterData/FinanceAccounts.cs`.
- Kontrak command dan draft payload berada di
  `SOPAPPLICATION/MasterData/FinanceAccountContracts.cs`.
- Rule, approval, hierarchy validation, dan persistence command berada di
  `SOPDB/MasterData/FinanceAccountService.cs`.
- Mapping, FK, unique index, concurrency, dan invariant SaveChanges berada di
  `SOPDB/Persistence/ApplicationDbContext.cs`.
- Halaman create/edit account dan subtype berada di `SOP/Pages/FinanceAccounts`.

Web application tidak menjalankan migration relational otomatis.

## Account Type dan Account Subtype

Lima system type bersifat fixed:

| System Type | Normal Balance |
| --- | --- |
| Asset | Debit |
| Liability | Credit |
| Equity | Credit |
| Revenue | Credit |
| Expense | Debit |

Normal balance selalu derived dan read-only. `FinanceAccountSubtype` wajib menunjuk
Account Type dan mempunyai `SystemBehaviorKey` unik agar subtype custom tidak merusak
reporting atau posting.

Administrator dapat menambah subtype custom dari list `Account Subtype`. Metadata
subtype tersimpan realtime tanpa tombol Save. Type dan behavior key terkunci setelah
subtype dipakai account; system subtype juga tidak dapat diubah strukturnya. Subtype
yang sedang dipakai account aktif tidak dapat dinonaktifkan.

## Model account

`FinanceAccount` mempunyai:

- generated internal code terpisah dari Account Number manual unik global;
- optional reference code;
- nama dan parent hierarchy independen dari pola nomor;
- Account Type, Account Subtype, dan normal balance derived;
- header/postable flag;
- control account, manual-journal policy, dan reconciliation flag;
- optional fixed Currency; null berarti base/multi-currency;
- optional System Account Key unik;
- status `Draft`, `Active`, atau `Inactive`;
- custom data, audit, soft delete, dan optimistic `Version`;
- posting marker dan waktu posting pertama untuk structural lock.

Satu struktur ini digunakan seluruh Branch. Branch, Department, Warehouse, Cost Center,
Project, dan Ownership akan menjadi analytic dimension journal, bukan COA terpisah.

## Constraint hierarchy dan posting

- Parent harus account header aktif dan bukan posting account.
- Account tidak dapat menjadi parent dirinya sendiri atau membentuk cycle.
- Posting account tidak dapat mempunyai child aktif.
- Control account selalu `AllowManualJournal = false`.
- Fixed Currency wajib menunjuk Currency aktif.
- Account Number, internal code, reference code, dan System Account Key dijaga unik.
- Account inactive menolak pemakaian baru pada posting engine berikutnya, tetapi record
  tetap tersedia untuk history/reconciliation/reversal/closing.
- Account yang pernah diposting mengunci Account Number, Type, Subtype, Currency,
  Postable, Control, dan System Account Key.
- Account yang pernah diposting atau masih mempunyai child tidak dapat dihapus.

Validasi dijalankan lagi saat Submit dan Approve, sehingga draft realtime boleh berada
dalam keadaan transisi tanpa mengizinkan data tidak valid menjadi current approved data.

## Approval satu tingkat

Create, perubahan account, activation/inactivation, dan delete unused memakai
`FinanceAccountChangeRequest`.

```text
Create Account
  -> Account Draft
  -> Submit (Pending)
  -> Approve
  -> Account Active

Current Account
  -> Create Revision Draft
  -> realtime autosave ProposedData
  -> Submit (Pending)
  -> Approve
  -> apply atomik ke Current Account
```

- Creator boleh approve request sendiri bila mempunyai Action Access `Approve`.
- Request membawa revision number, change type, proposed snapshot, submitter, decision,
  note, timestamp, dan concurrency version.
- Revision tidak mengubah current account sebelum Approved.
- Reject mempertahankan current account.
- Delete baru melakukan soft delete ketika Approved.
- Semua create draft, autosave, submit, approve, reject, dan request delete diaudit.

Resource permission adalah `FINANCE_ACCOUNT`. Action Access yang dipakai adalah
`View`, `Create`, `Edit`, `Submit`, `Approve`, `Reject`, dan `Delete`.

## Realtime dan concurrency

Draft account, proposed revision, dan metadata Account Subtype memakai resource room
`FINANCE_ACCOUNT`.

- Draft account mendukung autosave Account Number, reference, nama, parent, type,
  subtype, posting/control flags, reconciliation, Currency, System Account Key, dan
  internal note.
- Revision juga mendukung target status Active/Inactive.
- Subtype mendukung autosave nama, type/behavior ketika belum terkunci, dan active flag.
- Server memeriksa Action Access, Field Access, entity state, reference validity,
  structural lock, dan `base_version`.
- Accepted patch menaikkan version, menulis append-only audit, lalu dibroadcast.
- Create Draft, Start Revision, Submit, Approve, Reject, dan Request Delete tetap
  command eksplisit karena mempunyai makna bisnis.

Form edit tidak mempunyai tombol Save.

## UI standar

- Sidebar `Finance Reference` mempunyai leaf `Chart of Accounts` dan
  `Account Subtype`.
- Landing membuka list resource yang dipilih saja.
- List mendukung filter, sorting, paging, page size Setting, dan clickable code.
- Kode yang ditampilkan untuk COA adalah Account Number; breadcrumb memakai
  `Chart of Accounts > 1100`.
- Overview account mempunyai tab `Child Account` dan `Approval History`.
- Header account menampilkan `Tambah Child Account`; overview subtype menampilkan
  tab Account dan action `Tambah Account`.
- Parent Account dan Fixed Currency ditampilkan sebagai relation link ke overview
  record terkait.
- Create menghasilkan Draft; field berikutnya autosave melalui socket.
- Pending request menampilkan command Setujui/Tolak tanpa tombol Save.

## Demo data

Seeder development membuat dan memvalidasi:

- tepat 5 fixed system Account Type;
- 10 Account Subtype dengan behavior key berbeda;
- 10 Finance Account (`ACC00001` sampai `ACC00010`);
- hierarchy lima header dan lima posting account;
- variasi seluruh system type, normal balance, control/manual-journal, reconciliation,
  fixed IDR, dan system account key;
- tepat 3 Approved approval history per account atau 30 detail;
- 20 system Field Definition untuk account dan subtype.

Seeder idempotent. Data demo tidak boleh diaktifkan pada production.

## Migration provider dan cara menjalankan manual

| Provider | Migration |
| --- | --- |
| PostgreSQL | `20260727051656_ChartOfAccounts20260727` |
| MySQL | `20260727051711_ChartOfAccounts20260727` |

Migration membuat empat tabel COA, seluruh FK restrict, unique code/number/behavior,
hierarchy index, approval revision index, dan concurrency column.

Periksa status tanpa mengubah database:

```powershell
$env:Database__Provider = "PostgreSQL"
$env:ConnectionStrings__DefaultConnection = "<connection-string-dari-secret-manager>"
dotnet run --project SOPMIGRATOR -- --status
```

Buat SQL offline:

```powershell
dotnet run --project SOPMIGRATOR -- --provider PostgreSQL --script artifacts/migrations/chart-of-accounts-postgresql.sql
dotnet run --project SOPMIGRATOR -- --provider MySQL --script artifacts/migrations/chart-of-accounts-mysql.sql
```

Setelah backup, target, provider, dan script diverifikasi:

```powershell
dotnet run --project SOPMIGRATOR -- --provider PostgreSQL --apply --yes
```

Gunakan provider `MySQL` untuk MySQL. Connection string/password tetap berasal dari
environment variable atau secret manager dan tidak boleh masuk Git. Increment ini
tidak menjalankan migration terhadap database remote.

## Verifikasi 27 Juli 2026

- 91 automated test lulus, termasuk approval lifecycle, revision isolation,
  hierarchy/cycle, control account, posted lock, delete protection, subtype extensibility,
  dan bootstrap demo lengkap;
- build seluruh solution Release lulus tanpa warning atau error;
- snapshot PostgreSQL dan MySQL sesuai model;
- SQL incremental kedua provider berhasil dibuat di `artifacts/migrations` yang
  diabaikan Git;
- bootstrap InMemory memvalidasi 5 type, 10 subtype, 10 account, 30 approval history,
  permission, sequence, dan field registry;
- authenticated HTTP smoke test memverifikasi health 200, dua list masing-masing
  10 record, create action, clickable Account Number, breadcrumb, child/approval tab,
  tiga approval history, relation link parent/Currency, approved revision action,
  create Draft, dan metadata subtype realtime;
- migration database remote tidak dijalankan.

## Batas integrasi berikutnya

- Account Type/Subtype seed Indonesia yang lebih lengkap sesuai kebijakan implementasi;
- binding pending COA request ke unified Approval Inbox dan notification;
- posting engine yang mengaktifkan marker first-posted secara atomik;
- analytic dimension, fiscal calendar/period, journal, subledger, reconciliation,
  opening balance, dan closing;
- Tax Code account mapping;
- renderer/save/query Custom Field pada seluruh halaman COA;
- export/API dan laporan penggunaan account.

Master COA selesai tidak berarti General Ledger atau financial statement sudah selesai.
