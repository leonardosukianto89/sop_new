# Implementasi Holiday Calendar

## Status

Vertical slice Holiday Calendar diimplementasikan pada 28 Juli 2026 untuk menutup gap
Company/Branch holiday calendar pada MDM dan FIN. Scope ini menyediakan persistence
tanggal non-business operasional Company/Branch, resolver effective calendar, UI standar,
realtime autosave, demo data, automated test, dan migration PostgreSQL/MySQL.

Entity berada di `SOPMODEL`, kontrak command/resolver berada di `SOPAPPLICATION`,
sedangkan DbContext, mapping, guard, permission, realtime mutation, demo data, dan
migration berada di `SOPDB`. Razor Pages hanya menangani presentasi dan navigasi.

## Model dan ownership

`HolidayCalendarEvent` menyimpan:

- generated code `HLD0001` dari Code Sequence `HOLIDAY_CALENDAR`;
- optional `ReferenceCode`, nama, Company, optional Branch, tanggal holiday, tipe,
  flag recurring annual, status aktif, deskripsi, custom data, audit, soft delete, dan
  optimistic `Version`;
- `BranchId = null` berarti Company-level;
- `BranchId` terisi berarti holiday khusus Branch dan Branch wajib aktif serta berada
  pada Company yang sama.

Tipe awal:

- `PublicHoliday`
- `CompanyHoliday`
- `BranchHoliday`
- `CutOff`
- `Other`

## Lifecycle dan invariant

- Create memakai permission `HOLIDAY_CALENDAR:CREATE`.
- Edit memakai WebSocket autosave dan optimistic `Version`.
- Archive memakai command eksplisit `HOLIDAY_CALENDAR:DELETE`.
- Delete fisik ditolak oleh `ApplicationDbContext`; gunakan soft delete.
- Company wajib aktif/tidak terhapus.
- Branch, bila diisi, wajib aktif dan milik Company yang sama.
- `CompanyHoliday` tidak boleh memakai Branch.
- `BranchHoliday` wajib memilih Branch.
- Satu scope Company/Branch tidak boleh memiliki dua event aktif pada tanggal yang sama.

Guard ini berjalan di service dan `SaveChanges`, sehingga mutation yang melewati UI tetap
ditolak.

## Resolver non-business date

`IHolidayCalendarService.GetNonBusinessDatesAsync` menerima Company, optional Branch, dan
rentang tanggal. Hasilnya adalah union:

- holiday Company-level aktif; dan
- holiday Branch-level aktif untuk Branch yang dipilih.

Recurring annual diekspansi ke tahun pada rentang query. Tanggal ini dapat diberikan ke
`PaymentTermService.BuildScheduleAsync` melalui `NonBusinessDates`, sehingga due date
yang jatuh pada holiday Company/Branch digeser ke business day berikutnya sesuai
DEC-165. Resolver tidak memasukkan Sabtu/Minggu karena Payment Term calculator sudah
menangani weekend secara built-in.

## UI standar

- Sidebar Master mempunyai leaf `Holiday Calendar`.
- Landing membuka list Holiday Calendar saja.
- List mendukung filter, sorting, paging, dan ukuran halaman dari setting
  `ui.list_page_size`.
- Kode menuju Overview. Breadcrumb memakai `Holiday Calendar > HLD0001`.
- Overview menampilkan Company dan Branch sebagai relation link.
- Overview Company mempunyai tab `Holiday Calendar` dan tombol `Tambah Holiday`.
- Overview Branch mempunyai tab `Holiday Calendar` berisi effective holiday Company +
  Branch, dan tombol `Tambah Holiday` prefill Branch.
- Create memakai tombol eksplisit karena membuat record baru.
- Edit tidak memiliki tombol Save; field tersimpan realtime melalui socket.
- Archive tetap tombol eksplisit karena mengubah lifecycle record.

## Realtime, permission, dan Field Access

Resource permission adalah `HOLIDAY_CALENDAR`.

Field autosave:

- `referenceCode`
- `name`
- `companyId`
- `branchId`
- `holidayDate`
- `holidayType`
- `isRecurringAnnual`
- `isActive`
- `description`

Server memeriksa permission, Field Access, value type, branch-company invariant, duplicate
scope/date, unique reference, dan `base_version`.

## Demo data

Dengan `DemoData__Enabled=true`, seeder idempotent membuat:

- 10 Holiday Calendar event (`HLD0001` sampai `HLD0010`);
- 5 Company-level holiday;
- 5 Branch-level holiday;
- kombinasi Public Holiday, Cut Off, dan Branch Holiday;
- beberapa recurring annual untuk memvalidasi ekspansi tahun.

Seeder memvalidasi minimum 10 holiday aktif, scope Company/Branch valid, tipe valid,
serta Field Definition dan Form Configuration untuk resource `HOLIDAY_CALENDAR`.

## Migration provider dan cara menjalankan manual

Migration increment:

| Provider | Migration |
| --- | --- |
| PostgreSQL | `20260728072041_HolidayCalendar20260728` |
| MySQL | `20260728072050_HolidayCalendar20260728` |

Migration membuat tabel `HolidayCalendarEvents`, index code/reference/scope-date,
index lookup tanggal aktif, FK Company, optional FK Branch, FK audit User, soft delete,
custom data, dan concurrency `Version`. Migration tidak dijalankan otomatis oleh web
application.

Periksa target dan pending migration tanpa mengubah database:

```powershell
$env:Database__Provider = "PostgreSQL"
$env:ConnectionStrings__DefaultConnection = "<connection-string-dari-secret-manager>"
dotnet run --project SOPMIGRATOR -- --status
```

Buat SQL offline untuk review:

```powershell
dotnet run --project SOPMIGRATOR -- --provider PostgreSQL --script artifacts/migrations/holiday-calendar-postgresql.sql
dotnet run --project SOPMIGRATOR -- --provider MySQL --script artifacts/migrations/holiday-calendar-mysql.sql
```

Setelah backup, target, provider, dan script diverifikasi:

```powershell
dotnet run --project SOPMIGRATOR -- --provider PostgreSQL --apply --yes
```

Gunakan provider `MySQL` untuk MySQL. Jangan menaruh password atau connection string
di Git, dokumentasi, log, atau command history bersama.

## Verifikasi

Gate increment:

```powershell
dotnet build SOP_NEW.sln --no-restore
dotnet test SOP.Tests/SOP.Tests.csproj --no-build --filter "FullyQualifiedName~HolidayCalendarServiceTests|FullyQualifiedName~RealtimeMutationServiceTests.Holiday_calendar"
dotnet test SOP.Tests/SOP.Tests.csproj --no-build --filter "FullyQualifiedName~DemoDataBootstrapTests"
dotnet ef migrations has-pending-model-changes --project SOPDB --startup-project SOPDB --context PostgreSqlMigrationDbContext --no-build
dotnet ef migrations has-pending-model-changes --project SOPDB --startup-project SOPDB --context MySqlMigrationDbContext --no-build
```

Automated test mencakup create, duplicate scope/date, branch-company validation,
physical delete guard, recurring resolver, realtime patch, dan bootstrap demo.

Hasil verifikasi checkpoint pada 28 Juli 2026:

- build Debug `dotnet build SOP_NEW.sln --no-restore`: berhasil, 0 warning dan 0 error;
- targeted Holiday Calendar test: 5 lulus, 0 gagal;
- demo data bootstrap test: 1 lulus, 0 gagal;
- full test suite: 120 lulus, 0 gagal;
- pending model change PostgreSQL: tidak ada;
- pending model change MySQL: tidak ada;
- SQL offline migration PostgreSQL/MySQL berhasil dibuat di `artifacts/migrations/`
  dan folder tersebut diabaikan Git.

QA tidak menjalankan migration terhadap database remote. Apply tetap tindakan manual
setelah backup dan review script.

## Batas integrasi berikutnya

Holiday Calendar menyediakan sumber tanggal non-business, tetapi dokumen transaksi
end-to-end masih harus memanggil resolver ini saat membuat invoice/payment schedule dan
menyimpan snapshot schedule immutable. Integrasi lanjutan juga diperlukan pada payment,
posting, purchasing, sales document lifecycle, dan reporting.
