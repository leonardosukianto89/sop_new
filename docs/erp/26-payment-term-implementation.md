# Implementasi Payment Term dan Installment Schedule

## Status

Vertical slice Payment Term diimplementasikan pada 27 Juli 2026 berdasarkan
`DEC-164` sampai `DEC-166` dan rancangan tabel bagian 44. Cakupan ini menyelesaikan
master header, installment percentage, kalkulasi schedule, realtime edit, UI standar,
permission, audit, demo data, dan migration PostgreSQL/MySQL.

Business Partner Group untuk assignment Customer/Supplier dicatat pada
`30-business-partner-group-implementation.md`, sedangkan Company/Branch Holiday Calendar
dicatat pada `31-holiday-calendar-implementation.md`. Invoice schedule snapshot belum
tersedia. Karena keputusan desain mewajibkan assignment melalui Group, implementasi ini
tidak menambahkan shortcut Payment Term langsung pada Business Partner.

## Lokasi arsitektur

- Entity `PaymentTerm` dan `PaymentTermLine` berada di
  `SOPMODEL/Entities/MasterData/PaymentTerms.cs`.
- Kontrak command dan schedule berada di
  `SOPAPPLICATION/MasterData/PaymentTermContracts.cs`.
- Rule, persistence command, dan calculator berada di
  `SOPDB/MasterData/PaymentTermService.cs`.
- Mapping, constraint, dan invariant SaveChanges berada di
  `SOPDB/Persistence/ApplicationDbContext.cs`.
- Halaman create/edit/header/line berada di `SOP/Pages/PaymentTerms`.

Web application tidak menjalankan migration relational otomatis.

## Model header

`PaymentTerm` mempunyai:

- generated internal code dan optional reference code unik;
- nama;
- `AppliesTo`: `Sales`, `Purchase`, atau `Both`;
- `BusinessDayAdjustment`: `NextBusinessDay`;
- deskripsi yang dapat dipakai dokumen;
- active flag, custom data, audit, soft delete, dan optimistic `Version`.

Resource permission adalah `PAYMENT_TERM` dengan Action Access `View`, `Create`,
`Edit`, dan `Delete`. Perubahan tidak memerlukan approval, tetapi create, autosave,
line mutation, dan archive diaudit.

## Model installment

`PaymentTermLine` menyimpan:

- FK header;
- sequence unik per header;
- percentage `decimal(7,4)`;
- due basis `InvoiceDate`, `EndOfMonth`, atau `NextMonthDay`;
- due days 0-3650;
- day of month 1-31 khusus `NextMonthDay`;
- deskripsi;
- audit, optimistic `Version`, serta `IsDeleted`, `DeletedAt`, dan `DeletedBy`.

Penghapusan installment mengarsipkan baris beserta actor/waktu dan menaikkan versi.
Arsip dan audit sebelum/sesudah disimpan dalam transaksi yang sama. Query aktif,
total persentase, serta kalkulasi jadwal mengecualikan installment terarsip. Record
dan nomor urut lama dipertahankan; nomor baru melanjutkan seluruh histori, termasuk
arsip. Database menolak physical delete, pemulihan langsung, atau perubahan isi
baris terarsip. Foreign key ke header menggunakan Restrict agar histori tidak
terhapus melalui cascade. Metadata arsip ditambahkan oleh migration
`PaymentTermLineArchive20261031` untuk PostgreSQL dan MySQL.

Line aktif harus berjumlah tepat 100%. Fixed amount dan early-payment discount tidak
termasuk scope awal.

### Aturan edit schedule

Payment Term dibuat dengan satu installment awal 100% sehingga langsung valid. Header
harus dinonaktifkan sebelum line ditambah, diubah, atau dihapus. Saat nonaktif, total
boleh sementara kurang dari 100% agar user dapat menyusun ulang schedule, tetapi:

- total tidak boleh melebihi 100%;
- term tidak dapat diaktifkan kembali sebelum total tepat 100%;
- line aktif tidak dapat diubah melalui service, realtime, maupun direct SaveChanges;
- DbContext melakukan change detection sebelum memeriksa invariant.

Pola ini mempertahankan autosave per field tanpa tombol Save dan tetap mencegah term
aktif berada dalam state schedule ambigu.

## Kalkulasi schedule

`BuildScheduleAsync` menerima term, document kind, invoice date, invoice amount,
minor-unit digit, dan kumpulan tanggal non-business.

Due date dihitung sebagai berikut:

| Basis | Perhitungan |
| --- | --- |
| `InvoiceDate` | invoice date + due days |
| `EndOfMonth` | hari terakhir bulan invoice + due days |
| `NextMonthDay` | day of month pada bulan berikutnya, di-cap ke akhir bulan, lalu + due days |

Sabtu, Minggu, dan tanggal pada `NonBusinessDates` digeser ke business day berikutnya.
Caller invoice kelak wajib memasok holiday Company/Branch dari operational calendar.
Holiday Company/Branch sekarang tersedia melalui `IHolidayCalendarService`; transaksi
invoice kelak wajib memanggil resolver tersebut dan menyimpan snapshot schedule.
Calculator tidak menganggap daftar holiday kosong sebagai calendar lengkap.

Amount tiap installment selain line terakhir dibulatkan menggunakan minor-unit digit
dan `AwayFromZero`. Line terakhir menerima selisih:

```text
last_amount = invoice_amount - sum(previous_rounded_amount)
```

Dengan demikian jumlah schedule selalu sama dengan invoice amount. Hasil membawa
percentage, basis, due rule, due date, amount, dan description agar invoice dapat
menyimpan snapshot immutable.

## Realtime dan concurrency

Header dan line memakai resource room `PAYMENT_TERM`.

- Header autosave mendukung reference code, nama, applies-to, business-day adjustment,
  description, active flag, dan internal note.
- Line autosave mendukung sequence, percentage, due basis, due days, day of month,
  dan description.
- Server memeriksa permission/Field Access, entity state, unique sequence/reference,
  total percentage, active lock, dan `base_version`.
- Accepted patch menaikkan version dan menulis audit.
- Create header, create/delete line, dan archive tetap command eksplisit karena mengubah
  struktur record.

## UI standar

- Finance Reference mempunyai leaf `Payment Term`.
- Landing membuka list Payment Term saja.
- List mendukung filter, sorting, paging, page size Setting, dan clickable code.
- Breadcrumb memakai `Payment Term > PTM0001`.
- Overview mempunyai tab `Installment`; code `I01` membuka halaman installment.
- Overview menampilkan `Tambah Installment` hanya ketika term nonaktif dan user
  memiliki permission Edit.
- Header dan line edit tidak mempunyai tombol Save.
- Line aktif tampil terkunci dengan penjelasan cara mengubahnya.
- Semua action destructive tetap memakai confirmation.

## Demo data

Seeder development membuat dan memvalidasi:

- 10 Payment Term (`PTM0001` sampai `PTM0010`);
- tepat 3 installment per term atau 30 line;
- percentage `34% + 33% + 33% = 100%`;
- variasi scope Sales/Purchase/Both;
- variasi ketiga due basis, due days, dan day of month;
- seluruh term aktif setelah schedule valid.

Seeder idempotent dan hanya memperbaiki dataset demo miliknya saat schedule tidak
sesuai. Data demo tidak boleh diaktifkan pada production.

## Migration provider dan cara menjalankan manual

| Provider | Migration |
| --- | --- |
| PostgreSQL | `20260727043918_PaymentTerm20260727` |
| MySQL | `20260727043944_PaymentTerm20260727` |

Migration membuat `PaymentTerms` dan `PaymentTermLines`, unique code/reference,
unique `(PaymentTermId, SequenceNo)`, precision percentage, FK user restrict, FK line
ke header cascade, serta concurrency column.

Periksa status tanpa mengubah database:

```powershell
$env:Database__Provider = "PostgreSQL"
$env:ConnectionStrings__DefaultConnection = "<connection-string-dari-secret-manager>"
dotnet run --project SOPMIGRATOR -- --status
```

Buat SQL offline:

```powershell
dotnet run --project SOPMIGRATOR -- --provider PostgreSQL --script artifacts/migrations/payment-term-postgresql.sql
dotnet run --project SOPMIGRATOR -- --provider MySQL --script artifacts/migrations/payment-term-mysql.sql
```

Setelah backup, target, provider, dan script diverifikasi:

```powershell
dotnet run --project SOPMIGRATOR -- --provider PostgreSQL --apply --yes
```

Gunakan provider `MySQL` untuk MySQL. Jangan menaruh password atau connection string
di Git. Increment ini tidak menjalankan migration terhadap database remote.

## Verifikasi 27 Juli 2026

- 78 automated test lulus, termasuk permission archive dan preservasi schedule history;
- build project model/application/database/test/web lulus tanpa warning atau error;
- snapshot PostgreSQL dan MySQL sesuai model;
- SQL offline kedua provider berhasil dibuat di `artifacts/migrations` yang diabaikan Git;
- bootstrap InMemory dengan 10 term dan 30 installment lulus serta health endpoint
  merespons HTTP 200;
- authenticated HTTP smoke test memverifikasi list demo, create action, overview,
  tiga related line, header autosave, total 100%, locked active line, dan create form;
- migration database remote tidak dijalankan.

## Batas integrasi berikutnya

- Customer Group dan Supplier Group beserta dependency lock saat term dipakai aktif;
- integrasi caller invoice/payment dengan `IHolidayCalendarService`;
- invoice/AP invoice schedule snapshot;
- reminder due date, payment allocation, aging, dan posting;
- export/API serta laporan penggunaan Payment Term.

Payment Term master selesai tidak berarti Payment Management atau Accounts
Receivable/Payable sudah selesai.
