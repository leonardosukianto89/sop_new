# Implementasi Custom Field dan Form Configuration

Dokumen ini mencatat increment engine Custom Field dan Form Configuration,
termasuk lifecycle konfigurasi, keamanan Field Access, typed index, visual
designer, preview per Role, demo data, migration PostgreSQL/MySQL, dan batas
integrasi yang masih harus ditutup pada vertical slice berikutnya.

Entity dan metadata domain berada di `SOPMODEL`, kontrak use case berada di
`SOPAPPLICATION`, sedangkan persistence, validation, runtime, index worker, dan
seeder berada di `SOPDB`.

## Custom Field

### Lifecycle dan tipe data

- Definition mempunyai `Resource`, stable `FieldKey`, `DataType`, status aktif,
  version, dan audit actor/waktu.
- Version mengikuti lifecycle Draft, Published, dan Inactive. Draft dapat diedit
  atau diuji. Published immutable; perubahan metadata membuat Draft/version baru.
- `FieldKey` dan `DataType` tidak dapat diganti setelah dibuat.
- Tipe awal yang didukung: Text, Number, Date, DateTime, Boolean, Select,
  Reference, dan Attachment.
- Number mendukung precision/scale. Select wajib mempunyai option unik.
  Reference wajib menunjuk resource yang dikenal. Attachment dapat single atau
  multiple dan tetap tunduk pada attachment security.
- Default mendukung literal, current date, current datetime, current user,
  current branch, dan current warehouse sesuai tipe field.
- Field required yang disembunyikan wajib mempunyai default yang valid.

### Registry, akses, dan runtime

- Publish otomatis mendaftarkan field sebagai `custom.<fieldKey>` pada
  `FieldDefinition`.
- Standard dan custom field memakai sumber keamanan yang sama:
  `RoleFieldAccess`. Tidak adanya row access berarti field tersembunyi.
- Administrator memperoleh access awal saat publish; Role lain harus diberikan
  access secara eksplisit.
- Validasi tipe, required, default, reference permission/existence, attachment
  clean/link, unique, dan Field Access dijalankan di server.
- Inactive field tetap dapat dibaca sesuai permission dan nilai lama yang tidak
  berubah dipertahankan, tetapi input/perubahan baru ditolak.
- Projection runtime menghapus field tanpa access dan melakukan masking untuk
  field sensitive.
- Entity yang telah mempunyai kolom `CustomData` menyimpan JSON dengan default
  `{}`. Metadata dan index tidak diletakkan pada project UI.

### Typed index

- Field sortable, filterable, searchable, atau unique memakai
  `CustomFieldIndex`, bukan pencarian string mentah di JSON.
- Index menyediakan slot Text, Number, Date, DateTime, Boolean, Reference,
  normalized search value, dan cross-provider unique hash.
- Background worker memproses index berstatus Pending. Rebuild mencatat Running,
  Completed, atau Failed serta jumlah record dan warning data lama invalid.
- Kegagalan rebuild membersihkan perubahan index yang belum tersimpan sebelum
  status Failed ditulis, sehingga DbContext tidak tertinggal dalam state rusak.

## Form Configuration

### Lifecycle dan validator

- Form unik per `Resource` dan `Context` (`All`, `Create`, `Edit`, atau `View`).
- Version mengikuti Draft, Test, Published, dan Retired. Published/Retired
  immutable; publish version baru me-retire Published sebelumnya.
- Layout memakai declarative JSON dengan batas jumlah component, depth, panjang,
  stable ID, width responsive, dan safe condition.
- Component awal: Tab, Section, Accordion, Row, Column, Field, ChildTable, dan
  ActionArea.
- Validator menolak hierarchy cycle, conditional dependency cycle, parent tidak
  ada, duplicate editable field, required field tersembunyi tanpa default, dan
  lebih dari satu ActionArea.
- Tab/section pertama wajib `Overview`. Quotation dan Sales Order wajib memiliki
  tab kedua `Item`.

### Designer dan preview

- Landing `/FormConfigurations` mengikuti standar list-first, filter, sorting,
  paging, dan kode yang dapat diklik.
- Editor menyediakan palette unplaced field, drag/drop atau click-to-place,
  penambahan/reorder/penghapusan component, parent, width desktop/tablet,
  condition JSON, serta advanced JSON.
- Overview menyediakan tab Overview, Preview, Versions, dan Audit.
- Preview dapat memilih Role, mode, viewport Desktop/Tablet/Mobile, bahasa, serta
  sample record.
- Runtime selalu memakai Field Access sebagai otoritas keamanan. Layout tidak
  dapat membuat field tersembunyi menjadi terlihat atau editable.
- Component diproses berdasarkan kedalaman hierarchy. Jika parent tersembunyi
  oleh condition atau permission, seluruh turunannya juga dihapus.
- Mobile memakai effective width 12. Field read-only dan sensitive masking
  diproyeksikan ke effective layout.
- ChildTable hanya tampil jika user mempunyai permission View pada resource
  terkait.

## Demo data

Seeder development membuat dan memvalidasi:

- 10 Published Custom Field Definition dan 10 Published Version/registry;
- cakupan semua delapan tipe data awal;
- 3 typed index record pada setiap field yang memerlukan index, total 27 record;
- 10 Form Definition untuk Company, Branch, Warehouse, Department, Business
  Partner, Product, Opportunity, Quotation, Sales Order, dan Task;
- satu Published Form Version valid dan responsive per definition;
- sequence `FORM` dengan prefix `FRM` dan empat digit.

Seed bersifat idempotent. Custom Field dan Form Configuration ikut aturan minimum
10 master/configuration; typed index memakai minimum tiga record per field yang
indexable.

## Migration provider

Migration increment ini:

- PostgreSQL: `20260724020749_CustomFieldFormConfiguration20260724`
- MySQL: `20260724020823_CustomFieldFormConfiguration20260724`

Migration menambah definition/version/index Custom Field, definition/version Form,
relasi registry, seluruh `CustomData`, FK, unique/typed index, audit/concurrency
column, dan default JSON `{}`. Model snapshot kedua provider sudah diselaraskan.

Periksa status tanpa mengubah database:

```powershell
$env:Database__Provider = "PostgreSQL"
$env:ConnectionStrings__DefaultConnection = "<connection-string-dari-secret-manager>"
dotnet run --project SOPMIGRATOR -- --status
```

Buat script offline untuk review:

```powershell
dotnet run --project SOPMIGRATOR -- --provider PostgreSQL --script artifacts/migrations/custom-field-form-postgresql.sql
dotnet run --project SOPMIGRATOR -- --provider MySQL --script artifacts/migrations/custom-field-form-mysql.sql
```

Apply manual hanya setelah backup dan target/provider/pending migration diverifikasi:

```powershell
$env:Database__Provider = "PostgreSQL"
$env:ConnectionStrings__DefaultConnection = "<connection-string-dari-secret-manager>"
dotnet run --project SOPMIGRATOR -- --provider PostgreSQL --apply --yes
```

Untuk MySQL ubah provider menjadi `MySQL`. Database legacy tanpa
`__EFMigrationsHistory` harus mengikuti prosedur `--adopt-baseline` pada README.
Tool tidak pernah menerima credential hard-coded dari source control.

## Verifikasi

Gate increment:

```powershell
dotnet build SOP_NEW.sln --configuration Release
dotnet test SOP_NEW.sln --configuration Release
dotnet ef migrations has-pending-model-changes --project SOPDB --startup-project SOPDB --context PostgreSqlMigrationDbContext
dotnet ef migrations has-pending-model-changes --project SOPDB --startup-project SOPDB --context MySqlMigrationDbContext
```

Automated test mencakup registry/immutability, required-hidden default, unique
typed index, inactive value preservation, background rebuild, form lifecycle,
required placement, dependency cycle/duplicate field, preview Role/mobile, dan
propagasi hidden parent ke seluruh child.

Smoke test InMemory memverifikasi 10 Custom Field, typed index dan Field Access,
10 Form Configuration, visual designer, penempatan field, penambahan component,
breadcrumb/overview/version, serta console browser tanpa error JavaScript.

## Batas integrasi yang masih terbuka

Engine konfigurasi dan UI administrator sudah tersedia, tetapi status platform
tetap Parsial sampai seluruh vertical slice berikut memakai engine ini secara
end-to-end:

- renderer/input generic belum dipasang pada setiap halaman master dan transaksi
  hard-coded;
- save/autosave setiap resource belum seluruhnya memanggil
  `ValidateAndIndexAsync`;
- query list/report belum seluruhnya menggabungkan typed index untuk
  filter/sort/search custom field;
- public integration API belum mengekspos metadata, value, dan version contract;
- attachment custom field pada seluruh parent belum mempunyai UI upload/link;
- approval khusus Publish configuration belum menjadi dokumen workflow satu
  tingkat.

Gap tersebut dicatat pada `18-implementation-status.md` dan harus ditutup bersama
vertical slice pemilik resource, bukan dianggap selesai hanya karena metadata
engine sudah tersedia.
