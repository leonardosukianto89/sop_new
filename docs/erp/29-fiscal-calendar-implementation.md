# Implementasi Fiscal Calendar

## Ringkasan

Fiscal Calendar mengimplementasikan requirement FIN period closing pada satu kalender
Company yang dipakai seluruh Branch. Implementasi berada sesuai batas project:

- Entity/model: `SOPMODEL/Entities/Finance/FiscalCalendar.cs`
- Kontrak application: `SOPAPPLICATION/Finance/FiscalCalendarContracts.cs`
- Persistence dan service: `SOPDB/Persistence/ApplicationDbContext.cs` dan
  `SOPDB/Finance/FiscalCalendarService.cs`
- UI Razor: `SOP/Pages/FiscalCalendar`

## Tabel dan lifecycle

Tabel yang ditambahkan:

| Tabel | Fungsi |
|---|---|
| `FiscalYears` | Header tahun fiskal, status `Draft/Open/Closed`, audit close/delete, version |
| `FiscalPeriods` | Period bernomor, tanggal start/end, effective status `Open/SoftClosed/HardClosed` |
| `FiscalPeriodModuleLocks` | Lock per module `Sales/Purchase/Inventory/Finance` |
| `FiscalPeriodReopenRequests` | Request reopen satu tingkat, wajib alasan dan approval Administrator |
| `FiscalClosingChecklistItems` | Issue checklist closing dan link ke `WorkTask` |
| `FiscalPostingExceptions` | Audit override posting pada period `SoftClosed` |

Alur:

1. Create Fiscal Year membuat period otomatis dari `Monthly`, `Period13`, `445`,
   atau `Custom`.
2. Period dapat diedit selama Fiscal Year masih `Draft`. `OpenYear` menolak gap,
   overlap, urutan salah, atau coverage yang tidak tepat menutup Fiscal Year.
3. Closing module bergerak satu arah ke status lebih restriktif. Sebelum close,
   service menjalankan checklist subledger/journal/reconciliation/inventory/
   depreciation/tax/unresolved task sesuai model yang sudah tersedia.
4. Jika checklist menemukan issue, service membuat `WorkTask`, `TaskChecklist`,
   assignee, notification, dan `FiscalClosingChecklistItem`; closing diblokir.
5. `SoftClosed` masih dapat menerima posting hanya bila caller memiliki permission
   `POST` pada `FISCAL_PERIOD` dan mengisi alasan. Override dicatat pada
   `FiscalPostingExceptions` dan audit.
6. `HardClosed` menolak seluruh posting.
7. Reopen membutuhkan request dengan alasan dan keputusan Administrator. Approval
   mengembalikan module lock ke `Open` dan mengupdate effective period status.
8. Fiscal Year hanya dapat `Closed` setelah seluruh module lock seluruh period
   `HardClosed`.

Penghapusan period hanya diperbolehkan saat Fiscal Year masih `Draft`. Period dan
empat module lock diarsipkan bersama dengan actor, waktu, version, dan audit
`DELETE_PERIOD` dalam satu transaksi database. Baris arsip tetap tersimpan dan
tidak dapat diubah atau dipulihkan. Query aktif, pemeriksaan coverage, dan resolver
posting mengecualikan period serta lock yang diarsipkan.

Period pengganti memakai nomor aktif pertama yang kosong sehingga coverage tetap
dapat dilengkapi sebelum `OpenYear`. Unique key `(FiscalYearId, PeriodNo, ArchiveKey)`
memakai `Guid.Empty` untuk period aktif dan ID period untuk arsip. Dengan demikian,
nomor historis tetap tersimpan dan dua period aktif dengan nomor sama tetap ditolak.

## UI standar

- Sidebar `Finance Reference > Fiscal Calendar` membuka list Fiscal Year terlebih dahulu.
- Kode Fiscal Year dapat diklik untuk masuk overview, contoh breadcrumb
  `Fiscal Calendar > FY0001`.
- Overview Fiscal Year memiliki tab `Overview | Period | Closing Task | Reopen History`.
- Kode Fiscal Period dapat diklik untuk masuk overview period, contoh breadcrumb
  `Fiscal Calendar > FY0001 > FY0001-P01`.
- Overview Fiscal Period memiliki tab `Overview | Module Lock | Reopen History |
  Closing Task | Posting Exception`.
- Related list memakai filter, sort, paging, dan page size dari setting
  `ui.list_page_size`.
- Tombol `Edit` memakai autosave realtime tanpa tombol Save. Command bisnis seperti
  Open, Close, Request Reopen, Approve, Reject, dan Archive tetap tombol eksplisit.

## Realtime dan permission

Resource permission baru: `FISCAL_PERIOD` dengan label `Fiscal Year & Period`.
Field registry mencakup header year, period, lock, reopen, dan posting exception.

Autosave realtime:

- Fiscal Year: `referenceCode`, `name`
- Fiscal Period Draft: `period.name`, `period.startDate`, `period.endDate`

Patch realtime memvalidasi permission `EDIT`, field access, `base_version`, status
entity, date range, dan overlap period. Status close/reopen/posting tidak dapat
dilewati lewat socket.

## Demo data

Seeder membuat:

- 10 Fiscal Year `FY0001` sampai `FY0010`
- 120 Fiscal Period
- 480 Fiscal Period Module Lock
- 30 Reopen Request history
- 30 Closing Checklist Item
- 30 Posting Exception
- 30 Fiscal closing WorkTask, masing-masing mempunyai 3 assignee, 3 checklist, dan
  3 komentar agar mengikuti standar turunan transaksi

Validasi bootstrap memastikan setiap Fiscal Year demo memiliki tepat 12 period dan
48 module lock.

## Migration

| Provider | Migration |
|---|---|
| PostgreSQL | `20260727073040_FiscalCalendar20260727` |
| MySQL | `20260727073111_FiscalCalendar20260727` |

Script offline incremental dibuat di:

- `artifacts/migrations/fiscal-calendar-postgresql.sql`
- `artifacts/migrations/fiscal-calendar-mysql.sql`

Folder `artifacts/` tetap ignored dan tidak ikut commit.

## Cara menjalankan migration manual

Gunakan `SOPMIGRATOR`, bukan web app, untuk database relational:

```powershell
dotnet run --project SOPMIGRATOR -- --status
dotnet run --project SOPMIGRATOR -- --apply
```

Untuk database existing yang sudah punya tabel baseline tetapi belum punya history EF,
gunakan alur adopt baseline sesuai dokumentasi migrator sebelum apply migration baru.
Jangan menjalankan seed demo pada production.
