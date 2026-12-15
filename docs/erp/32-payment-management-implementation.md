# Implementasi Payment Management

## Status

Payment Management menyediakan Payment Method, Open Item, Payment, Allocation,
Instrument, validasi server, UI list-first, demo data, automated test, serta migration
PostgreSQL/MySQL. Payment mengikuti `Draft → PendingApproval → Approved → Posted`.
Allocation Draft mereservasi outstanding; settlement Open Item dan jurnal kas/bank
dibentuk saat posting. Koreksi Payment yang sudah posted menggunakan reversal.

Entity berada di `SOPMODEL`, kontrak command berada di `SOPAPPLICATION`, sedangkan
service, DbContext mapping, guard, permission, seeding, dan migration berada di `SOPDB`.
Razor Pages hanya menangani presentasi dan navigasi.

Status cakupan lanjutan dan verifikasi deployment mengikuti daftar audit serta
catatan rilis, termasuk skenario withholding dan rekonsiliasi yang belum dituntaskan.

## Model dan ownership

Model baru:

- `PaymentMethod`: master metode pembayaran dengan generated code `PM0001`, tipe
  `Cash`, `BankTransfer`, `Card`, `VirtualAccount`, `ChequeGiro`, `PaymentGateway`,
  `Clearing`, `WriteOff`, `Refund`, atau `Other`.
- `OpenItem`: saldo terbuka AR/AP/advance/credit-debit note yang menjadi target
  settlement allocation. Pada slice ini demo Open Item dibuat oleh seeder; nanti dibuat
  dari posted invoice/note.
- `Payment`: header payment dengan nomor transaksi `PAY00001`, direction
  `Inbound/Outbound/Transfer/Refund/Advance`, Branch, Business Partner, Currency,
  Payment Method, Cash/Bank Account, amount, applied amount, status, audit, dan
  optimistic `Version`.
- `PaymentAllocation`: detail allocation ke Open Item. Satu payment dapat memiliki
  banyak allocation, dan satu Open Item dapat dialokasikan oleh beberapa payment selama
  tidak melebihi outstanding.
- `PaymentInstrument`: histori instrument seperti cek/giro/reference per payment.

Penghapusan Allocation hanya tersedia pada Payment `Draft` dan mengarsipkan baris,
actor, waktu, version, serta snapshot audit dalam transaksi yang sama dengan
perhitungan ulang applied amount dan biaya header. Arsip tidak mengurangi outstanding,
mereservasi saldo, atau masuk posting aktif; query lintas scope yang memakai
`IgnoreQueryFilters` tetap mengecualikan arsip secara eksplisit. Nomor baris historis
tidak dipakai ulang. Allocation pengganti untuk Open Item yang sama memakai ID baru
dan unique key `ArchiveKey`, sementara baris lama tidak dapat diubah atau dipulihkan.

## Lifecycle dan invariant

- Create Payment Method memakai permission `PAYMENT_METHOD:CREATE`.
- Create Payment memakai permission `PAYMENT:CREATE`.
- Add Allocation memakai permission `PAYMENT:EDIT`.
- Submit memakai `PAYMENT:SUBMIT`; Draft berubah menjadi PendingApproval.
- Approve memakai `PAYMENT:APPROVE`; PendingApproval berubah menjadi Approved.
- Cancel memakai `PAYMENT:CANCEL`; Draft/PendingApproval/Approved dapat dibatalkan.
- Post Payment membentuk settlement event, memperbarui `SettledAmount`/status Open Item,
  dan menyimpan jurnal kas/bank secara atomik. Approval belum melunasi tagihan.
- Cancel sebelum posting melepaskan reservasi allocation. Payment posted dikoreksi
  melalui reversal yang mempertahankan histori jurnal dan settlement.
- Delete fisik Payment, Payment Method, dan Open Item ditolak oleh `ApplicationDbContext`.
- Allocation hanya dapat diubah saat Payment masih Draft.
- Payment non-advance wajib memiliki minimal satu allocation sebelum Submit.
- Applied amount tidak boleh melebihi amount Payment.
- Allocation tidak boleh melebihi outstanding Open Item setelah memperhitungkan allocation
  aktif payment Draft/Pending/Approved lain dan settlement Posted yang sudah masuk
  `SettledAmount`.
- Open Item harus cocok dengan Branch, Business Partner, Currency, dan direction Payment.
- Posted/Reversed Payment bersifat immutable; koreksi memakai reversal.

Guard berjalan di service dan `SaveChanges`, sehingga mutation yang melewati UI tetap
ditolak.

## UI standar

- Sidebar menampilkan tree `Finance` dengan leaf `Payment` dan `Open Item`.
- `Payment Method` muncul di `Finance Reference`.
- Landing menampilkan list terlebih dahulu. Kode menuju Overview.
- List memakai filter, sorting, paging, dan ukuran halaman dari setting
  `ui.list_page_size`.
- Breadcrumb memakai pola `Payment > PAY00001` atau `Open Item > OI00001`.
- Overview Payment menampilkan relation link ke Branch, Business Partner, Currency,
  Payment Method, dan Cash/Bank Account.
- Draft Payment mempunyai kartu `Edit Draft` di Overview. Field header
  `direction`, Branch, Business Partner, Currency, Payment Method, Cash/Bank Account,
  Partner Bank Account, tanggal transaksi/value date, amount, exchange rate snapshot,
  reference number, dan catatan tersimpan otomatis melalui WebSocket/concurrent
  mutation tanpa tombol Save.
- Autosave Draft Payment memakai `PAYMENT:EDIT`, field access `PAYMENT`, optimistic
  `Version`, dan validasi domain yang sama dengan update transaksi: hanya Draft yang
  boleh diubah, value date tidak boleh mendahului transaction date, amount tidak boleh
  lebih kecil dari applied amount, serta Payment yang sudah punya allocation tidak boleh
  mengubah direction, Branch, Business Partner, atau Currency.
- Tab relation Payment:
  - `Allocation`: daftar Open Item terkait, kode bisa diklik ke overview Open Item;
  - `Instrument`: daftar instrument/payment reference.
- Payment Draft mempunyai action `Tambah Allocation` dari tab Allocation.
- Overview Open Item mempunyai tab `Payment` berisi payment yang mengalokasikan saldo.

## Demo data

Dengan `DemoData__Enabled=true`, seeder idempotent membuat:

- 10 Payment Method (`PM0001` sampai `PM0010`);
- 15 Open Item (`OI00001` sampai `OI00015`);
- 5 Payment (`PAY00001` sampai `PAY00005`);
- 15 Payment Allocation, tepat 3 allocation per Payment;
- 15 Payment Instrument, tepat 3 instrument per Payment;
- status Payment campuran Draft, PendingApproval, dan Approved;
- 6 Open Item demo menjadi `Settled` karena dialokasikan oleh 2 Payment demo berstatus
  Approved; Open Item pada Payment Draft/Pending tetap `Open`.

Seeder memvalidasi jumlah minimum, relasi partner/branch/currency, dan Field Definition
untuk `PAYMENT_METHOD` dan `PAYMENT`.

## Migration provider dan cara menjalankan manual

Migration increment:

| Provider | Migration |
| --- | --- |
| PostgreSQL | `20260728080119_PaymentManagement20260728` |
| MySQL | `20260728080142_PaymentManagement20260728` |

Migration membuat tabel `PaymentMethods`, `OpenItems`, `Payments`,
`PaymentAllocations`, dan `PaymentInstruments` beserta index, FK, custom data, audit
FK, dan concurrency `Version`. Migration tidak dijalankan otomatis oleh web application.

Periksa target dan pending migration tanpa mengubah database:

```powershell
$env:Database__Provider = "PostgreSQL"
$env:ConnectionStrings__DefaultConnection = "<connection-string-dari-secret-manager>"
dotnet run --project SOPMIGRATOR -- --status
```

Buat SQL offline untuk review:

```powershell
dotnet run --project SOPMIGRATOR -- --provider PostgreSQL --script artifacts/migrations/payment-management-postgresql.sql
dotnet run --project SOPMIGRATOR -- --provider MySQL --script artifacts/migrations/payment-management-mysql.sql
```

Setelah backup, target, provider, dan script diverifikasi:

```powershell
dotnet run --project SOPMIGRATOR -- --provider PostgreSQL --apply --yes
```

Gunakan provider `MySQL` untuk MySQL. Jangan menaruh password atau connection string di
Git, dokumentasi, log, atau command history bersama.

## Verifikasi

Gate increment:

```powershell
dotnet build SOP_NEW.sln --no-restore
dotnet test SOP.Tests/SOP.Tests.csproj --no-build --filter "FullyQualifiedName~PaymentServiceTests|FullyQualifiedName~DemoDataBootstrapTests"
dotnet ef migrations has-pending-model-changes --project SOPDB --startup-project SOPDB --context PostgreSqlMigrationDbContext --no-build
dotnet ef migrations has-pending-model-changes --project SOPDB --startup-project SOPDB --context MySqlMigrationDbContext --no-build
```

Automated test mencakup create payment, allocation, submit, approve, full settlement,
partial settlement, allocation lanjutan setelah settlement, cancel Approved yang melepas
Open Item, over-allocation rejection, wrong direction rejection, physical delete guard,
dan bootstrap demo.

Hasil verifikasi checkpoint pada 28 Juli 2026:

- build Debug `dotnet build SOP_NEW.sln --no-restore`: berhasil, 0 warning dan 0 error;
- targeted Payment + demo test: 5 lulus, 0 gagal;
- full test suite: 124 lulus, 0 gagal;
- pending model change PostgreSQL: tidak ada;
- pending model change MySQL: tidak ada;
- SQL offline migration PostgreSQL/MySQL berhasil dibuat di `artifacts/migrations/`
  dan folder tersebut diabaikan Git.

QA tidak menjalankan migration terhadap database remote. Apply tetap tindakan manual
setelah backup dan review script.

## Batas integrasi berikutnya

Slice ini belum menyelesaikan PAY secara penuh. Gap berikutnya:

- Open Item harus dibuat dari Posted Invoice/Credit Note/Debit Note/AP;
- Submit/Approve perlu tersambung ke Workflow Instance/unified Approval Inbox;
- Posted Payment dan Journal via Posting Profile belum tersedia; settlement Open Item
  sudah berjalan saat Payment Approved/Cancelled;
- reversal, refund, write-off tolerance approval, cek/giro lifecycle, reconciliation,
  cash forecast, AR/AP aging, dan report/export belum selesai;
- realtime autosave untuk Payment line/allocation/instrument belum diaktifkan; action
  status Submit/Approve/Cancel tetap transactional command sesuai DEC-269.
