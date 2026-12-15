# 39. General Journal foundation implementation

Tanggal implementasi: 29 Juli 2026.

Vertical slice ini menambah fondasi General Journal untuk requirement
`FIN-003`, `FIN-004`, dan `FIN-005`: jurnal manual, lifecycle Draft â†’
Approval â†’ Posting, posted lock, serta koreksi melalui reversal.

## Project placement

- Entity berada di `SOPMODEL/Entities/Finance/GeneralJournals.cs`.
- Contract service berada di `SOPAPPLICATION/Finance/GeneralJournalContracts.cs`.
- Persistence, guard, service, permission, sequence, dan demo seed berada di
  `SOPDB`.
- UI Razor Pages berada di `SOP/Pages/GeneralJournals`.

## Model yang tersedia

Tabel baru:

- `JournalEntries`
- `JournalEntryLines`

Status header:

- `Draft`
- `PendingApproval`
- `Approved`
- `Posted`
- `Cancelled`
- `Reversed`

Line menyimpan Finance Account, Department, Business Partner, Product, Currency,
debit/credit, exchange rate snapshot, base debit/credit, dan deskripsi. Field
relasi pada overview clickable ke overview master terkait.

## Service lifecycle

`IGeneralJournalService` menyediakan command:

1. Create header Draft.
2. Add line saat Draft.
3. Submit Draft menjadi PendingApproval setelah jurnal balance.
4. Approve menjadi Approved.
5. Post menjadi Posted dan menandai Finance Account `HasPostedActivity`.
6. Cancel sebelum posting.
7. Reverse journal Posted dengan membuat journal baru berstatus Posted dan line
   debit/credit terbalik.

Posting date divalidasi terhadap Fiscal Period module `Finance`. Period
`HardClosed` ditolak; `SoftClosed` membutuhkan `FiscalPostingException`.

## Guard database

`ApplicationDbContext.SaveChanges` menolak:

- hard delete `JournalEntry` dan `JournalEntryLine`;
- status transition di luar Draft â†’ PendingApproval â†’ Approved â†’ Posted,
  Cancelled sebelum posting, dan Posted â†’ Reversed;
- journal non-draft yang tidak balance;
- mutasi line ketika header bukan Draft;
- edit field business pada journal terminal selain metadata reversal.

## UI

Sidebar Finance menambah menu `General Journal`.

Setiap list mengikuti standar:

- list-first;
- kode dapat diklik ke overview;
- filter textbox;
- sort column;
- paging berdasarkan `ui.list_page_size`.

Overview memakai breadcrumb bisnis `General Journal > GL00001` dan tab:

- `Line`
- `Reversal`

Action tersedia sesuai status dan permission:

- tambah line dari tab Line saat Draft;
- Submit;
- Approve;
- Post;
- Cancel;
- Reverse.

## Demo data

Seeder membuat:

- 5 General Journal `GL-2026-0001`â€“`GL-2026-0005`;
- 15 Journal Entry Line;
- status demo mencakup Draft, PendingApproval, Approved, dan Posted.

Journal Posted demo menandai COA terkait sebagai pernah diposting sehingga
immutability account setelah aktivitas posted dapat diuji.

## Sequence

Transaction sequence baru:

- `GENERAL_JOURNAL`: prefix `GL`, 5 digit.

Prefix dan panjang digit dapat disesuaikan melalui Setting sequence seperti
standar transaction sequence lain.

## Migration

Migration provider-specific dibuat untuk:

- PostgreSQL: `20260728184438_GeneralJournalFoundation20260729`
- MySQL: `20260728184435_GeneralJournalFoundation20260729`

Blok `Up()` membuat 2 tabel baru dan index/FK terkait. Tidak ada
`DropTable`, `DropColumn`, `AlterColumn`, atau `Rename` pada `Up()`.

## Verifikasi

Automated test yang ditambahkan:

- create â†’ add line â†’ submit â†’ approve â†’ post;
- submit menolak jurnal tidak balance;
- reversal journal posted membuat journal reversal posted;
- DB guard menolak perubahan line setelah posted;
- fiscal period HardClosed menolak journal baru.

Targeted test:

```powershell
dotnet test SOP.Tests\SOP.Tests.csproj --no-build --filter GeneralJournalServiceTests
```

## Approval dan pembatalan — 1 November 2026

Submit Journal yang memiliki workflow Published membuat instance dan assignment
Approval Inbox. Selama instance tersebut Running, halaman dokumen menampilkan
akun approver dan tautan ke Inbox yang sesuai; tombol approval manual disembunyikan.
Jika tidak ada instance berjalan, jalur approval manual tetap mengikuti permission.

Cancel melalui command General Journal menutup instance SUBMIT yang terikat pada
dokumen, menambahkan keputusan Cancelled pada histori, membatalkan tugas workflow
yang belum selesai, menonaktifkan assignment tugas, dan menutup notifikasi lama.
Task yang telah Done dan histori assignment/keputusan tetap disimpan. Dokumen,
workflow, tugas, audit, dan notifikasi mengikuti transaksi domain yang sama.
Maintenance reminder berjalan dalam transaksi serializable, seperti command
approval/cancel, sehingga retry tidak meninggalkan pengingat aktif setelah cancel.

Cancel dari Inbox juga membatalkan Journal sumber, bukan mengembalikannya ke Draft.
Versi lama dan keputusan setelah terminal ditolak. Cancel ulang dengan versi
terkini dapat merekonsiliasi instance Running milik Journal yang sudah Cancelled
oleh versi aplikasi lama; tanggal, actor, dan versi pembatalan Journal lama tidak
ditulis ulang. Perbaikan historis ini memerlukan command berizin dan tercatat
di audit; startup tidak menjalankan reset atau koreksi otomatis.

## Gap historis pada slice awal

Slice ini belum menyelesaikan Finance production penuh. Gap yang masih tercatat:

- journal operational dari Sales/Purchasing/Payment/Inventory belum otomatis
  memakai posting engine ini;
- recurring journal, accrual automation, journal attachment/comment, dan import
  belum tersedia;
- subledger, reconciliation, revaluation, budget, consolidation, dan financial
  statements belum tersedia;
- integrasi Approval Inbox dan pembatalan atomik telah ditambahkan di atas;
  penerimaan seluruh skenario Finance tetap mengikuti daftar audit aktif;
- report/export journal production belum tersedia.
