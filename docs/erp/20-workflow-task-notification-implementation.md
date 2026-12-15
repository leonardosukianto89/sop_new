# Implementasi Task dan Notification

Dokumen ini mencatat vertical slice Task/Notification yang tersedia, struktur project,
data demo, dan cara menjalankan migration secara manual. Workflow approval,
custom field, dan form configuration dibahas sebagai increment terpisah.

## Cakupan

- Task manual atau otomatis dengan nomor dari configurable transaction sequence `TASK`.
- Source record optional untuk task manual dan wajib untuk task otomatis.
- Multi-assignee melalui pemilihan user atau reusable Assignment Group.
- Assignment Group diekspansi dan dideduplikasi menjadi snapshot individual saat task
  dibuat; perubahan member berikutnya tidak mengubah task existing.
- Status `ToDo`, `InProgress`, `Done`, `Cancelled`, dan `Overdue`.
- Checklist optional, flag Required, assignee per item, due date, serta gate Complete.
- Satu assignee aktif dapat menyelesaikan task bersama. `CompletedBy` dan
  `CompletedAt` selalu dicatat.
- Komentar append-only dan mention `@username`.
- Optimistic concurrency memakai `Version`; perubahan dengan version lama ditolak.
- Notification disimpan per recipient, dideduplikasi, mendukung preference,
  read/unread, dismiss tanpa delete, severity, snapshot message, dan deep-link.
- Event kritis approval, payment failure, security, dan system error tidak dapat
  dimatikan melalui preference.
- Sidebar Task, list-first dengan filter/sort/paging configured, overview bertab, dan
  pusat notifikasi melalui ikon lonceng.
- Attachment Task menggunakan encrypted object storage, MIME signature inspection,
  malware quarantine, deduplication, permission check, download audit, dan soft delete.

Reminder berulang dan eskalasi sudah mempunyai model konfigurasi `ReminderRule`, tetapi
background scheduler/worker belum diaktifkan pada increment ini. Status tersebut
sengaja tetap dicatat sebagai gap dan tidak diklaim selesai.

## Penempatan source

- Entity database-agnostic: `SOPMODEL/Entities/Workflow`.
- Kontrak use case: `SOPAPPLICATION/Workflow`.
- Persistence, mapping, service, seeding, dan migration: `SOPDB`.
- Razor Pages: `SOP/Pages/Tasks` dan `SOP/Pages/Notifications`.
- Automated test: `SOP.Tests/TaskNotificationServiceTests.cs`.

## Migration provider

Migration yang menambahkan struktur ini:

- PostgreSQL: `20260723140728_WorkflowTaskNotification20260723`
- MySQL: `20260723143118_WorkflowTaskNotification20260723`

Tabel yang ditambahkan meliputi `WorkTasks`, `TaskAssignees`, `TaskComments`,
`TaskChecklists`, `AssignmentGroups`, `AssignmentGroupMembers`, `Notifications`,
`NotificationPreferences`, dan `ReminderRules`.

### Periksa status tanpa perubahan

Connection string wajib berasal dari environment variable atau secret manager.
Jangan menaruh password dalam source control.

```powershell
$env:Database__Provider = "PostgreSQL"
$env:ConnectionStrings__DefaultConnection = "<connection-string>"
dotnet run --project SOPMIGRATOR -- --status
```

Untuk MySQL:

```powershell
$env:Database__Provider = "MySQL"
$env:Database__MySqlServerVersion = "8.0.36"
$env:ConnectionStrings__DefaultConnection = "<connection-string>"
dotnet run --project SOPMIGRATOR -- --status
```

### Buat SQL untuk review tanpa koneksi database

```powershell
$env:ConnectionStrings__DefaultConnection = "<placeholder-valid>"
dotnet run --project SOPMIGRATOR -- --provider PostgreSQL --script artifacts/migrations/postgresql.sql
dotnet run --project SOPMIGRATOR -- --provider MySQL --script artifacts/migrations/mysql.sql
```

### Terapkan setelah backup

Jalankan hanya setelah target provider, database, backup, dan daftar pending migration
diverifikasi:

```powershell
$env:Database__Provider = "PostgreSQL"
$env:ConnectionStrings__DefaultConnection = "<connection-string-dari-secret-manager>"
dotnet run --project SOPMIGRATOR -- --status
dotnet run --project SOPMIGRATOR -- --apply --yes
dotnet run --project SOPMIGRATOR -- --status
```

Ganti provider dan tambahkan `Database__MySqlServerVersion` untuk MySQL. Web tidak
menjalankan migration relational saat startup. Database remote yang diberikan pengguna
tidak disentuh selama pembuatan dan pengujian increment ini.

## Demo data

Dengan `DemoData__Enabled=true`, seeder idempotent membuat:

- 10 Assignment Group dengan 3 member aktif per group;
- 5 Task bernomor `TSK000001`–`TSK000005`;
- 3 assignee, 3 checklist, dan 3 komentar per Task;
- notification assignment per recipient;
- sequence `TASK` dengan prefix default `TSK` dan 6 digit.

Prefix dan jumlah digit dapat diubah melalui Setting seperti sequence transaksi lain.

## Verifikasi

Acceptance checks minimum:

1. Build web berhasil tanpa warning/error.
2. Automated test Task/Notification lulus.
3. Migration PostgreSQL dan MySQL dapat dikompilasi.
4. Script idempotent kedua provider dapat dihasilkan offline.
5. User tanpa permission Task tidak melihat menu dan menerima `Forbid` dari page.
6. User non-assignee tidak dapat mengubah status/checklist/comment.
7. Required checklist mencegah Complete.
8. Duplicate notification dengan recipient/key sama tidak dibuat ulang.
