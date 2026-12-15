# Implementasi Business Partner Group

## Status

Vertical slice Business Partner Group diimplementasikan pada 27 Juli 2026 untuk
menutup gap Customer/Supplier Group assignment ke default Sales/Purchase Price List
dan Payment Term. Implementasi ini mengikuti keputusan bahwa default komersial tidak
ditaruh langsung di Business Partner, tetapi melalui group yang reusable dan dapat
diaudit.

Entity berada di `SOPMODEL`, kontrak command/resolver berada di `SOPAPPLICATION`,
sedangkan DbContext, mapping, validation, permission, realtime mutation, demo data,
dan migration PostgreSQL/MySQL berada di `SOPDB`. Razor Pages hanya menangani
presentasi, navigasi, dan orchestration UI.

## Model dan ownership

`BusinessPartnerGroup` menyimpan:

- generated code dari Code Sequence: `CG0001` untuk Customer Group dan `SG0001`
  untuk Supplier Group;
- optional `ReferenceCode` unik, nama, `GroupKind`, active flag, catatan internal,
  custom data, audit actor/timestamp, soft delete, dan optimistic `Version`;
- `SalesPriceListId` khusus Customer Group;
- `PurchasePriceListId` khusus Supplier Group;
- optional `PaymentTermId` yang harus cocok dengan arah dokumen group.

`BusinessPartner` mendapat FK opsional `CustomerGroupId` dan `SupplierGroupId`.
Customer atau partner `Both` boleh memakai Customer Group. Supplier atau partner
`Both` boleh memakai Supplier Group. Partner dengan tipe lain ditolak oleh service
dan guard `SaveChanges`.

## Lifecycle dan invariant

- Create memakai permission `BUSINESS_PARTNER_GROUP:CREATE`.
- Update/archive/assignment memakai optimistic `Version`.
- Jenis group immutable setelah dibuat.
- Customer Group wajib memiliki Sales Price List aktif dan tidak boleh memiliki
  Purchase Price List.
- Supplier Group wajib memiliki Purchase Price List aktif dan tidak boleh memiliki
  Sales Price List.
- Payment Term, bila dipilih, wajib aktif dan mendukung `Sales` untuk Customer Group
  atau `Purchase` untuk Supplier Group.
- Archive hanya boleh dilakukan jika group belum dipakai Business Partner aktif.
- Direct persistence yang melewati service tetap dijaga oleh `ApplicationDbContext`:
  delete fisik ditolak, default komersial invalid ditolak, dan assignment partner yang
  tidak cocok dengan tipe partner ditolak.

## Resolver default komersial

`IBusinessPartnerGroupService.ResolveDefaultsAsync` mengembalikan default komersial
berdasarkan Business Partner dan jenis dokumen:

| Document kind | Field partner | Default wajib | Default opsional |
| --- | --- | --- | --- |
| `Sales` | `CustomerGroupId` | Sales Price List aktif | Payment Term Sales/Both |
| `Purchase` | `SupplierGroupId` | Purchase Price List aktif | Payment Term Purchase/Both |

Hasil resolver membawa ID/kode group, Price List, dan Payment Term agar transaksi
berikutnya dapat menyimpan snapshot immutable. Jika partner belum memiliki group,
group tidak aktif, Price List hilang, atau Payment Term tidak cocok, resolver
mengembalikan error eksplisit dan tidak membuat fallback diam-diam.

## UI standar

- Sidebar Master Data mempunyai leaf `Business Partner Group`.
- Landing membuka list Business Partner Group saja, bukan tab campuran.
- List mendukung filter, sorting, paging, dan ukuran halaman dari setting
  `ui.list_page_size`.
- Kode group menuju Overview. Breadcrumb memakai
  `Business Partner Group > CG0001`.
- Overview group menampilkan default Price List dan Payment Term sebagai relation
  link ke Overview record terkait.
- Overview group mempunyai tab `Business Partner` berisi list partner anggota, kode
  partner clickable, dan tombol `Tambah Partner` bila user memiliki permission edit.
- Overview Business Partner mempunyai field `Customer Group`/`Supplier Group` sebagai
  relation link, serta tab `Group Assignment` dengan tombol `Atur Group`.
- Pola relation ini menjadi standar untuk vertical slice berikutnya: setiap tab
  related one-to-many atau many-to-many yang dapat dibuat dari parent harus menyediakan
  action tambah kontekstual dan setiap kode/foreign key harus dapat diklik menuju
  Overview owner terkait.

Create memakai tombol eksplisit karena membuat record baru. Edit group memakai
WebSocket autosave tanpa tombol Save; tombol `Arsipkan` tetap command eksplisit karena
memiliki dampak lifecycle. Assignment partner juga command eksplisit karena mengubah
hubungan reusable antar-master.

## Realtime, permission, dan Field Access

Resource permission adalah `BUSINESS_PARTNER_GROUP` dengan action `VIEW`, `CREATE`,
`EDIT`, dan `DELETE`.

Autosave realtime mendukung field:

- `referenceCode`
- `name`
- `salesPriceListId`
- `purchasePriceListId`
- `paymentTermId`
- `isActive`
- `internalNote`

Server memeriksa permission, Field Access, value type, active/default invariant,
unique reference, dan `base_version`. Patch diterima menaikkan `Version`, mengisi audit
update, dan dibroadcast melalui room entity.

## Demo data

Dengan `DemoData__Enabled=true`, seeder idempotent membuat:

- 5 Customer Group (`CG0001` sampai `CG0005`);
- 5 Supplier Group (`SG0001` sampai `SG0005`);
- masing-masing group mengarah ke Price List aktif yang sesuai;
- masing-masing group memakai Payment Term yang cocok dengan arah dokumen;
- seluruh Business Partner demo aktif mendapat assignment sesuai `PartnerType`.

Seeder memvalidasi minimum 10 Business Partner Group, default komersial aktif/cocok,
dan assignment wajib untuk customer/supplier demo. Demo role Sales, Purchasing, dan
Finance mendapat permission group agar flow ini dapat diuji dari UI.

## Migration provider dan cara menjalankan manual

Migration increment:

| Provider | Migration |
| --- | --- |
| PostgreSQL | `20260727082538_BusinessPartnerGroup20260727` |
| MySQL | `20260727082536_BusinessPartnerGroup20260727` |

Migration menambah FK group dan audit/concurrency column pada `BusinessPartners`,
membuat tabel `BusinessPartnerGroups`, index lookup, unique code/reference, serta FK
ke Sales Price List, Purchase Price List, Payment Term, dan User audit. Migration tidak
dijalankan otomatis oleh web application.

Periksa target dan pending migration tanpa mengubah database:

```powershell
$env:Database__Provider = "PostgreSQL"
$env:ConnectionStrings__DefaultConnection = "<connection-string-dari-secret-manager>"
dotnet run --project SOPMIGRATOR -- --status
```

Buat SQL offline untuk review:

```powershell
dotnet run --project SOPMIGRATOR -- --provider PostgreSQL --script artifacts/migrations/business-partner-group-postgresql.sql
dotnet run --project SOPMIGRATOR -- --provider MySQL --script artifacts/migrations/business-partner-group-mysql.sql
```

Setelah backup, provider, server, database, dan daftar pending migration diverifikasi,
apply manual:

```powershell
dotnet run --project SOPMIGRATOR -- --provider PostgreSQL --apply --yes
```

Untuk MySQL, gunakan provider `MySQL`. Connection string wajib berasal dari environment
variable, `SOP/appsettings.Local.json` yang diabaikan Git, atau secret manager. Password
dan connection string tidak boleh dicatat dalam dokumentasi, commit, log, atau command
history bersama.

Error seperti `column r.Version does not exist` berarti schema target belum setara
dengan model. Jalankan `--status`, review script, backup, lalu `--apply --yes`; jangan
mengubah tabel atau migration history secara manual tanpa review.

## Verifikasi

Gate increment:

```powershell
dotnet build SOP_NEW.sln --no-restore
dotnet test SOP.Tests/SOP.Tests.csproj --no-build
dotnet ef migrations has-pending-model-changes --project SOPDB --startup-project SOPDB --context PostgreSqlMigrationDbContext --no-build
dotnet ef migrations has-pending-model-changes --project SOPDB --startup-project SOPDB --context MySqlMigrationDbContext --no-build
```

Automated test mencakup create/assign/resolve default Customer Group, validasi Supplier
Group, mismatch tipe partner, archive protection, DbContext invariant, realtime patch,
dan bootstrap demo data.

Hasil verifikasi checkpoint pada 28 Juli 2026:

- build Debug `dotnet build SOP_NEW.sln --no-restore`: berhasil, 0 warning dan 0 error;
- targeted BPG test: 6 lulus, 0 gagal;
- demo data bootstrap test: 1 lulus, 0 gagal;
- full test suite: 115 lulus, 0 gagal;
- pending model change PostgreSQL: tidak ada;
- pending model change MySQL: tidak ada;
- SQL offline migration PostgreSQL/MySQL berhasil dibuat di `artifacts/migrations/`
  dan folder tersebut diabaikan Git.

QA tidak menjalankan migration terhadap database remote. Apply tetap merupakan tindakan
manual setelah backup dan review script.

## Batas integrasi berikutnya

Business Partner Group menyediakan default komersial, tetapi transaksi end-to-end masih
harus memakai resolver ini saat create/submit dan menyimpan snapshot immutable Price
List, Payment Term, rate, tax, dan discount pada dokumen. Gap berikutnya tetap berada
di Quote-to-Cash, Procure-to-Pay, invoice, payment, journal/subledger, approval lintas
transaksi, dan reporting.
