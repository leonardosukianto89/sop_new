# Implementasi Workflow Approval dan Position

Dokumen ini mencatat increment Workflow Approval configurable, Approval Inbox,
Position organisasi, reminder/escalation worker, demo data, migration, dan cara
verifikasi manual. Entity tetap berada di `SOPMODEL`, kontrak use case di
`SOPAPPLICATION`, sedangkan persistence dan business service berada di `SOPDB`.

## Cakupan yang tersedia

### Position

- Master Position memakai generated code `POS` dan dipisahkan dari Role/permission.
- Landing menampilkan list lebih dahulu dengan filter, sorting, paging, dan kode
  yang dapat diklik.
- Overview memakai breadcrumb `Position > POS0001` dan tab Overview, User, Parent,
  Child, serta Audit.
- User dapat mempunyai beberapa Position dengan periode berlaku, tetapi hanya satu
  primary Position yang boleh beririsan pada periode yang sama.
- Position mendukung beberapa parent. Service menolak self-parent, lintas Company,
  periode tidak valid, duplicate period, stale version, dan cycle pada hierarchy.
- Relasi User, Parent, dan Child mempunyai action tambah kontekstual dengan pola UI
  related-record yang sama dengan master lain.
- Acting Position disimpan pada Approval Action. Pilihan terakhir user disimpan pada
  `ApplicationUser.LastActingPositionId` setelah action berhasil.

### Konfigurasi Workflow

- Workflow Definition mempunyai Resource/Event, effective period, safe match
  condition, dan version Draft/Test/Published/Retired.
- Draft dapat dibuat dan diedit; Test menjalankan validation; Published/Retired
  immutable pada `ApplicationDbContext`.
- Clone membuat Draft version baru. Rollback membuat Published version baru dari
  snapshot Published/Retired lama dan tidak menulis ulang histori.
- Satu Resource/Event boleh mempunyai beberapa workflow bersyarat, tetapi runtime
  mewajibkan tepat satu Published version match. Missing/ambiguous match memblokir
  submit dan membuat task serta notifikasi Administrator.
- Condition memakai declarative JSON (`field`, `operator`, `value`, `all`, `any`,
  `not`) dengan batas depth/clauses/path. Script dan executable expression tidak
  dijalankan.
- Approver source yang tersedia: User, Role, Position, Parent Position,
  Document Owner Manager, dan Reference Field dari context snapshot.
- Decision method yang tersedia: Any One, All, Minimum Count, dan Minimum Percentage.
- Step menyimpan due, reminder offset/repeat, escalation time, dan delegation flag.
- UI list-first tersedia pada `/Workflow`; overview menampilkan version, step,
  instance, dan audit. Draft editor dapat menambah/menghapus step secara dinamis
  tanpa duplicate datalist.

### Runtime dan Approval Inbox

- Instance menunjuk Published version secara immutable dan menyimpan context snapshot,
  revision number, cycle number, current step, status, serta optimistic row version.
- Start dan action memakai idempotency key. Unique index mencegah duplicate start
  dan duplicate action.
- Assignment disnapshot sebagai Approval Action append-only. Tidak ada user,
  termasuk Administrator, yang dapat mengubah atau menghapus action.
- Approve, Reject, Request Revision, Return, dan Cancel diperiksa ulang terhadap
  permission resource sumber. Komentar wajib untuk Reject, Revision, dan Return.
- Request Revision dapat di-resubmit pada instance yang sama dengan cycle baru.
- Approval Inbox menampilkan nomor/record, requester, ringkasan, nilai, reason,
  due date, workflow/step, acting Position, action, serta history append-only.
- Approval yang tidak dapat menemukan approver berhenti sebagai Failed; step tidak
  dilewati secara diam-diam.

### Reminder dan escalation

- Hosted worker berjalan per menit dan dapat dipanggil deterministik melalui
  `IWorkflowMaintenanceService` untuk pengujian.
- Reminder dibuat pada due time dikurangi offset dan dapat berulang sesuai interval.
  Deduplication bucket mencegah notifikasi ganda pada retry.
- Escalation mempertahankan assignment lama, menulis action `Escalated`, lalu
  menambahkan user pada parent Position sebagai assignment baru. Jika parent aktif
  tidak tersedia, built-in Administrator menjadi fallback.
- Task terbuka yang melewati due date otomatis menjadi Overdue dan mengirim reminder
  per assignee tanpa duplicate.
- Event approval/escalation bersifat mandatory; reminder informatif menghormati
  Notification Preference.

## Concurrency, keamanan, dan audit

- Workflow Definition, Workflow Version, Workflow Instance, Position, dan User memakai
  optimistic concurrency token.
- Published/Retired version dan Approval Action dijaga immutable di persistence
  boundary, bukan hanya dengan disabled button.
- Static approver divalidasi ketika pindah ke Test. Dynamic approver selalu
  di-resolve ulang saat step aktif.
- Permission Create/Edit/Test/Publish dan action sumber divalidasi server-side.
- Assignment berbasis Role/Position divalidasi ulang ketika actor bertindak.
- Create/edit/Test/Publish/clone/rollback/start/action/failure/escalation dan perubahan
  relasi Position ditulis ke audit trail.
- Connection string dan credential tidak ditulis ke repository. Gunakan
  `SOP/appsettings.Local.json` yang di-ignore atau environment variable/secret manager.

## Demo data

- 10 Position (`POS0001`–`POS0010`), masing-masing 3 User Position, dengan 9 relasi
  parent bebas cycle.
- 10 Workflow Definition (`WF0001`–`WF0010`), masing-masing 1 Published version dan
  3 step.
- 5 Workflow Instance yang merujuk Quotation demo, masing-masing minimal 3 Approval
  Action.
- Pending instance membuat notification dengan deep-link ke Approval Inbox.
- Sequence POSITION dan WORKFLOW dinaikkan ke nomor berikutnya agar create berikutnya
  tidak bertabrakan dengan seed.

Seeder memvalidasi minimum 10 master/configuration, 5 transaction, dan 3 detail per
parent. Rincian gabungan ada pada `16-demo-data.md`.

## Migration provider

Migration increment ini:

- PostgreSQL: `20260723152831_WorkflowApprovalPosition20260723`
- MySQL: `20260723152859_WorkflowApprovalPosition20260723`

Migration menambah `LastActingPositionId`, Position/UserPosition/PositionParent,
WorkflowDefinition/Version/Step/Instance, ApprovalAction, seluruh FK, unique index,
dan concurrency column. Model snapshot kedua provider sudah sinkron.

Periksa status tanpa mengubah database:

```powershell
$env:Database__Provider = "PostgreSQL"
$env:ConnectionStrings__DefaultConnection = "<connection-string-dari-secret-manager>"
dotnet run --project SOPMIGRATOR -- --status
```

Buat script offline untuk review:

```powershell
$env:ConnectionStrings__DefaultConnection = "Host=localhost;Database=sop_script;Username=sop;Password=sop"
dotnet run --project SOPMIGRATOR -- --provider PostgreSQL --script artifacts/migrations/postgresql.sql

$env:ConnectionStrings__DefaultConnection = "Server=localhost;Database=sop_script;User=sop;Password=sop"
dotnet run --project SOPMIGRATOR -- --provider MySQL --script artifacts/migrations/mysql.sql
```

Apply manual hanya setelah backup, target, provider, dan pending migration diverifikasi:

```powershell
$env:Database__Provider = "PostgreSQL"
$env:ConnectionStrings__DefaultConnection = "<connection-string-dari-secret-manager>"
dotnet run --project SOPMIGRATOR -- --provider PostgreSQL --apply --yes
```

Untuk MySQL ubah provider menjadi `MySQL`. Database legacy tanpa
`__EFMigrationsHistory` tidak boleh langsung menjalankan baseline; ikuti prosedur
`--adopt-baseline` pada README terlebih dahulu.

## Verifikasi

Verifikasi increment:

```powershell
dotnet build SOP/SOP.csproj --configuration Release --no-restore
dotnet test SOP.Tests/SOP.Tests.csproj --configuration Release --no-restore
dotnet ef migrations has-pending-model-changes --project SOPDB --startup-project SOPDB --context PostgreSqlMigrationDbContext
dotnet ef migrations has-pending-model-changes --project SOPDB --startup-project SOPDB --context MySqlMigrationDbContext
```

Smoke test InMemory memverifikasi:

- login administrator dan demo approver;
- list 10 Workflow dan 10 Position;
- overview Workflow/Position serta tab relation;
- panel tambah User Position;
- editor step dinamis dan hanya satu approver datalist;
- Approval Inbox berisi context snapshot dan acting Position;
- action Approve mengurangi pending count secara langsung.

## Batas increment yang masih terbuka

Workflow engine lintas resource sudah tersedia, tetapi beberapa requirement harus
ditutup bersama vertical slice dokumen sumber agar atomicity benar:

- perubahan status source document dan Workflow Instance dalam transaction database
  yang sama;
- reset cycle otomatis ketika material field pada dokumen berubah;
- delegation dengan periode berlaku dan UI delegatee;
- approval khusus Publish configuration sebagai dokumen satu tingkat, bukan hanya
  permission `PUBLISH`;
- attachment pada approval context dan routing deep-link khusus setiap resource.

Gap tersebut tetap berstatus Parsial pada `18-implementation-status.md` dan tidak
boleh dianggap selesai hanya karena tabel/runtime umum sudah tersedia.
