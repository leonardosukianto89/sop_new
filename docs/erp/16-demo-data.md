# Demo Data

Dokumen ini mencatat cakupan, jumlah, relasi, dan cara mengaktifkan data demo ERP.
Data demo ditujukan untuk development, pengujian integrasi, demo UI, dan validasi
provider PostgreSQL atau MySQL. Data ini tidak ditujukan untuk database production.

## Keputusan implementasi

- Seed inti selalu memastikan company, administrator, role sistem, permission, dan
  system setting wajib tersedia.
- Seed demo berjalan jika konfigurasi `DemoData:Enabled` bernilai `true` atau jika
  database fresh diselesaikan melalui Setup Wizard dengan mode `Demo`.
- Default Development tidak lagi mengaktifkan seed demo otomatis; database baru
  akan meminta keputusan Production/Demo melalui `/Setup`. Untuk bootstrap headless,
  set `DemoData:Enabled=true` secara eksplisit via environment/config.
- Konfigurasi default non-Development menonaktifkan seed demo.
- Seeder dapat dijalankan ulang. Record dikenali melalui kode, nomor dokumen,
  username, atau urutan detail sehingga tidak dibuat ganda.
- Seluruh konfigurasi database dan seeder berada di project `SOPDB`; seluruh model
  entity berada di project `SOPMODEL`.
- Setup Wizard hanya memilih mode dan memicu seeder; demo dataset tetap terpusat di
  `DemoDataSeeder` agar idempotent dan mudah diuji.
- Implementasi mendukung provider PostgreSQL, MySQL, dan InMemory. InMemory hanya
  dipakai untuk development dan pengujian.

## Jumlah data

| Kelompok | Entity/tabel | Jumlah | Catatan |
|---|---|---:|---|
| Tenant | Company | 1 | Pengecualian karena aplikasi single-tenant |
| Master | Role | 10 | 3 role sistem dan 7 role demo |
| Master | User | 10 | 1 built-in administrator dan 9 user demo |
| Master | System setting | 14+ | Setting inti dan setting demo, termasuk `ui.list_page_size`, `sales.quotation_valid_days`, dan `sales.quotation_discount_approval_percent` |
| Master | Branch | 10 | Kode `BR0001` sampai `BR0010` |
| Master | Warehouse | 10 | Satu warehouse demo per branch |
| Master | Department | 10 | Kode `DP0001` sampai `DP0010` |
| Master | Position | 10 | Kode `POS0001` sampai `POS0010` |
| Turunan master | User Position | 30 | 3 user assignment per Position |
| Turunan master | Position Parent | 9 | Hierarchy bebas cycle |
| Master | Currency | 10 | Mata uang transaksi dan referensi |
| Master Finance Reference | Exchange Rate | 10 | Current rate manual terhadap Base Currency Company |
| Master Finance Reference | Sales Price List | 10 | Kode `SPL0001` sampai `SPL0010` |
| Master Finance Reference | Purchase Price List | 10 | Kode `PPL0001` sampai `PPL0010` |
| Master Finance Reference | Business Partner Group | 10 | 5 Customer Group `CG0001`-`CG0005` dan 5 Supplier Group `SG0001`-`SG0005` |
| Master Finance Reference | Bank | 10 | Kode `BNK0001` sampai `BNK0010` |
| Master Finance Reference | Payment Term | 10 | Kode `PTM0001` sampai `PTM0010` |
| Turunan master | Payment Term Installment | 30 | Tepat 3 line dan total 100% per term |
| Master Finance Reference | Payment Method | 10 | Kode `PM0001` sampai `PM0010` untuk cash, bank transfer, kartu, VA, giro, gateway, refund, write-off, clearing, dan wallet |
| Master Finance Reference | Finance Account Type | 5 | Fixed Asset/Liability/Equity/Revenue/Expense |
| Master Finance Reference | Finance Account Subtype | 10 | Extensible subtype dengan system behavior |
| Master Finance Reference | Chart of Accounts | 10 | Kode internal `ACC00001` sampai `ACC00010` |
| Turunan master | Finance Account Approval | 30 | Tepat 3 Approved history per account |
| Master Finance Reference | Tax Code | 10 | Kode `TAX0001` sampai `TAX0010` |
| Turunan master | Tax Rate Version | 30 | Tepat 3 version dan 1 Published per Tax Code |
| Master Finance Reference | Fiscal Year | 10 | Kode `FY0001` sampai `FY0010` |
| Turunan master | Fiscal Period | 120 | Tepat 12 period per Fiscal Year demo |
| Turunan master | Fiscal Module Lock | 480 | 4 module lock per period: Sales/Purchase/Inventory/Finance |
| Turunan master | Fiscal Reopen Request | 30 | 3 approved reopen history per Fiscal Year |
| Turunan master | Fiscal Closing Checklist | 30 | 3 checklist closing cleared per Fiscal Year |
| Turunan master | Fiscal Posting Exception | 30 | 3 SoftClosed override audit per Fiscal Year |
| Master | Holiday Calendar | 10 | 5 Company-level dan 5 Branch-level event `HLD0001` sampai `HLD0010` |
| Turunan master sensitif | Rekening Bank Business Partner | 30 | Tepat 3 rekening terenkripsi per Business Partner |
| Turunan master | Primary rekening | 20 | Receipt dan Payment pada account `Both` per partner |
| Turunan master | Sales Price List Version | 30 | 3 version per header: Superseded, Published, Draft |
| Turunan master | Purchase Price List Version | 30 | 3 version per header: Superseded, Published, Draft |
| Turunan master | Sales Price List Item | 90 | 3 tier item per version |
| Turunan master | Purchase Price List Item | 90 | 3 Supplier-Product/UOM tier per version |
| Master | Business partner | 10 | Customer/prospect demo |
| Master | Product | 10 | Produk untuk detail quotation dan sales order |
| Master | Product category | 10 | Klasifikasi hierarkis Product |
| Master | Product brand | 10 | Brand Product |
| Master | Product type | 10 | Klasifikasi bisnis dan default flag |
| Master | UOM category | 10 | Quantity, Weight, Time, Packaging, dan custom |
| Master | Unit of measure | 10 | Satuan dan global conversion |
| Master | Assignment group | 10 | Group reusable untuk assignment task |
| Turunan master | Assignment group member | 30 | 3 member aktif per group |
| Turunan master | Product UOM | 30 | 3 UOM/conversion per Product |
| Turunan master | Product identifier | 30 | 3 identifier per Product |
| Turunan master | Product supplier | 30 | 3 Supplier per Product |
| Master Inventory | Stock balance | 10 | Saldo per Product–Warehouse |
| Master Inventory | Lot/Serial | 10 | Identitas unit/lot dan lokasi |
| Turunan master | Serial identifier | 3 per serial | Serial/IMEI/IMEI2 |
| Master Inventory | Adjustment reason | 10 | Reason dan control policy |
| Master Inventory | Reorder policy | 10 | Policy Product–Warehouse |
| Turunan Inventory | Stock ledger | 30 | 3 movement demo per saldo |
| Konfigurasi | Master code sequence | 33 | Termasuk Product/catalog, Task, Position, Workflow, Form, Currency, Price List, Business Partner Group, Holiday Calendar, Bank, rekening, Payment Term, Payment Method, COA, Tax Code, Fiscal Calendar, Report Definition, Saved View, Dashboard, dan Report Schedule |
| Konfigurasi | Transaction sequence | 18 | Termasuk Sales Invoice, AR Open Item, Reservation, Transfer, Adjustment, Stock Count, General Journal, Payment, PRQ, PO, GR, Supplier Invoice, AP Open Item, Task, dan Report Execution |
| Konfigurasi | Field definition | 458+ | Registry field vertical slice, termasuk Task, Opportunity, Quotation, Sales Order, Sales Invoice, General Journal, Currency, Price List, Business Partner Group, Holiday Calendar, Bank, rekening sensitif, Payment Term, Payment Method, Payment, Purchasing, Reporting, COA, Tax Code, dan Fiscal Calendar |
| Konfigurasi | Role field access | per role/field | Dibentuk dari resource `VIEW` role |
| Konfigurasi | User role scope policy | per assignment/dimension | Branch, Warehouse, Department, dan Ownership |
| Konfigurasi | Custom field definition/version | 10 | Published dan otomatis terdaftar pada Field Definition |
| Turunan konfigurasi | Custom field typed index | 27 | 3 record per field indexable; Attachment tidak memakai typed index |
| Konfigurasi | Form definition | 16 | Company sampai Task plus Business Partner Group, Holiday Calendar, Payment Method, Payment, Purchasing, dan Reporting, context `All` |
| Turunan konfigurasi | Form version | 16 | Satu Published responsive version per definition |
| Konfigurasi Reporting | Report Definition | 10 | System Published report `RPT0001` sampai `RPT0010` |
| Konfigurasi Reporting | Saved View | 10 | Private default view `RV00001` sampai `RV00010` |
| Konfigurasi Reporting | Dashboard | 10 | Role dashboard `DB0001` sampai `DB0010` |
| Turunan konfigurasi | Dashboard Widget | 30 | 3 widget KPI/Table/Chart per Dashboard |
| Konfigurasi Reporting | Report Schedule | 10 | Schedule `RSC00001` sampai `RSC00010` dengan output CSV/XLSX/PDF |
| Transaksi Reporting | Report Execution | 5 | Execution demo `REX000001` sampai `REX000005` |
| Turunan transaksi | Report Export | 15 | 3 export CSV/XLSX/PDF per execution dengan masking dan secure expiry |
| Konfigurasi Integration | API Client | 10 | Client `demo-client-01` sampai `demo-client-10` dengan Role/scope dan secret hash |
| Konfigurasi Integration | Webhook Subscription | 10 | Subscription `WHDEMO001` sampai `WHDEMO010`, endpoint HTTPS demo, event allowlist, secret hash, dan encrypted signing secret |
| Transaksi Integration | Idempotency Key | 5 | Key `demo-idempotency-0001` sampai `demo-idempotency-0005` untuk create General Journal API |
| Transaksi Integration | Outbox Message | 5 | Event `demo-event-0001` sampai `demo-event-0005` untuk webhook/outbox |
| Transaksi Integration | Integration Log | 5 | Correlation `demo-integration-log-0001` sampai `demo-integration-log-0005` |
| Turunan transaksi | Webhook Delivery | 15 | 3 attempt per outbox demo sampai status sukses |
| Transaksi Service | Case | 10 | Nomor `DEMO-CASE-001` sampai `DEMO-CASE-010` dengan customer, owner, priority, origin, dan target resolution |
| Transaksi Service | Work Order | 21 | Nomor `DEMO-WO-*`; setiap Case memiliki 1–3 Work Order berdasarkan random seed deterministik |
| Turunan transaksi Service | Service Assignment | 35 | Setiap Work Order memiliki 1–2 Lead Technician/Technician assignment |
| Turunan transaksi Service | Work Order Line Item | 46 | Setiap Work Order memiliki 1–4 Material/Labor/Service/Expense line item |
| Transaksi | Opportunity | 5 | Nomor `OPP-2026-0001` sampai `OPP-2026-0005`, termasuk owner, source, lead score, stage, status, dan closed metadata untuk Won |
| Turunan transaksi | Opportunity activity | 15 | 3 activity per opportunity dengan type/status/due/note |
| Transaksi | Quotation | 5 | Nomor `QT-2026-0001` sampai `QT-2026-0005`, dari Opportunity demo dengan lifecycle metadata |
| Turunan transaksi | Quotation line | 15 | 3 line per quotation dengan Product, Sales UOM, base price, discount/tax percent, dan accepted quantity untuk status Accepted |
| Transaksi | Sales order | 5 | Nomor `SO-2026-0001` sampai `SO-2026-0005`, split dari Quotation Accepted demo |
| Turunan transaksi | Sales order line | 15 | 3 line per sales order, terhubung ke `QuotationLineId`, Product, Sales UOM, dan Warehouse |
| Transaksi Sales | Sales Invoice | 5 | Nomor `SI-2026-0001` sampai `SI-2026-0005`, status Approved dan menghasilkan AR Open Item |
| Turunan transaksi | Sales Invoice line | 15 | 3 line per sales invoice, terhubung ke Sales Order line, Product, Sales UOM, dan Warehouse |
| Transaksi Finance | Open Item | 25 | Nomor `OI00001` sampai `OI00015` untuk Payment demo, `OIAP00001` sampai `OIAP00005` dari Supplier Invoice approved, dan `OIAR-2026-0001` sampai `OIAR-2026-0005` dari Sales Invoice approved; 6 Open Item Payment demo berstatus `Settled` karena Payment demo Approved |
| Transaksi Finance | General Journal | 5 | Nomor `GL-2026-0001` sampai `GL-2026-0005`, status Draft/PendingApproval/Approved/Posted |
| Turunan transaksi | Journal Entry line | 15 | 3 line balance per General Journal dengan COA, Department, Business Partner, Product, dan Currency |
| Transaksi Finance | Payment | 5 | Nomor `PAY00001` sampai `PAY00005` |
| Turunan transaksi | Payment allocation | 15 | 3 allocation Open Item per Payment |
| Turunan transaksi | Payment instrument | 15 | 3 instrument/reference per Payment |
| Transaksi Purchasing | Purchase Request | 5 | Nomor `PRQ00001` sampai `PRQ00005` |
| Turunan transaksi | Purchase Request line | 15 | 3 line per PR |
| Transaksi Purchasing | Purchase Order | 5 | Nomor `PO00001` sampai `PO00005` |
| Turunan transaksi | Purchase Order line | 15 | 3 line per PO |
| Transaksi Purchasing | Purchase Receipt | 5 | Nomor `GR00001` sampai `GR00005` |
| Turunan transaksi | Purchase Receipt line | 15 | 3 line per receipt |
| Transaksi Purchasing | Supplier Invoice | 5 | Nomor `API00001` sampai `API00005`, status Approved dan menghasilkan AP Open Item |
| Turunan transaksi | Supplier Invoice line | 15 | 3 line per supplier invoice |
| Turunan transaksi | Three-way match | 15 | 3 match detail per supplier invoice |
| Transaksi Inventory | Reservation | 5 | Alokasi Product–Warehouse |
| Transaksi Inventory | Transfer | 5 | Nomor `TR00001` sampai `TR00005` |
| Turunan transaksi | Transfer line | 15 | 3 line per transfer |
| Transaksi Inventory | Adjustment | 5 | Nomor `ADJ00001` sampai `ADJ00005` |
| Turunan transaksi | Adjustment line | 15 | 3 line per adjustment |
| Transaksi Inventory | Stock count | 5 | Nomor `SC00001` sampai `SC00005` |
| Turunan transaksi | Stock count line | 15 | 3 line per stock count |
| Transaksi Workflow | Task | 35 | 5 task umum dan 30 fiscal closing task |
| Turunan transaksi | Task assignee | 105 | 3 assignee hasil snapshot per task |
| Turunan transaksi | Task checklist | 105 | 3 checklist per task |
| Turunan transaksi | Task comment | 105 | 3 komentar append-only per task |
| Turunan transaksi | Notification | 105 | Notifikasi assignment/closing per recipient |
| Konfigurasi Workflow | Workflow Definition | 10 | Kode `WF0001` sampai `WF0010` |
| Konfigurasi Workflow | Workflow Version | 10 | Satu Published version per definition |
| Turunan konfigurasi | Workflow Step | 30 | 3 safe conditional step per version |
| Transaksi Workflow | Workflow Instance | 5 | Merujuk 5 Quotation demo |
| Turunan transaksi | Approval Action | 15 | Minimal 3 action append-only per instance |
| Turunan transaksi | Approval Notification | 3+ | Pending instance per recipient |

Jumlah di atas adalah minimum yang divalidasi seeder setelah proses selesai.
Company sengaja tidak dibuat 10 karena keputusan kebutuhan menetapkan sistem
single-tenant.

## Relasi transaksi

Alur data demo mengikuti vertical slice CRM dan sales:

1. Business partner dan product menjadi master referensi transaksi.
2. Setiap opportunity memiliki tepat 3 opportunity activity. Opportunity demo
   mempunyai owner aktif, source, lead score, expected close date, dan satu data
   Won yang menyimpan `ClosedAt`, `ClosedBy`, serta `WonLostReason`.
3. Setiap quotation berasal dari Opportunity demo dan memiliki tepat 3 quotation
   line. Line menyimpan Product, Sales UOM, base price snapshot, discount percent,
   tax percent, alternative flag, dan accepted quantity untuk quotation Accepted.
4. Satu Quotation Accepted demo dikonversi menjadi 5 Sales Order untuk menguji
   split accepted quantity. Setiap Sales Order memiliki tepat 3 line yang menyimpan
   source `QuotationLineId`, Product, Sales UOM, Warehouse, base price snapshot,
   discount percent, tax percent, dan fulfillment quantity awal.
5. Quotation dan sales order memakai currency, business partner, dan product demo.
   Detail sales order juga mengacu ke warehouse yang terhubung ke branch demo.
6. Lima Sales Invoice demo berasal dari Sales Order non-Draft, masing-masing 3 line,
   menyimpan link ke Sales Order line, Product, Warehouse, dan membuat Open Item AR
   ketika status Approved. Seeder sengaja menyisakan sebagian qty SO agar create
   invoice masih bisa dicoba dari UI.
7. Setiap task mempunyai 3 assignee, 3 checklist, dan 3 komentar. Assignment group
   diekspansi menjadi snapshot individual sehingga perubahan membership berikutnya
   tidak mengubah task yang sudah ada.
8. Setiap Position mempunyai 3 User Position. Hierarchy Position mencegah cycle dan
   assignment primary tidak beririsan.
9. Setiap Workflow Definition mempunyai 3 step. Lima instance memakai Quotation demo
   dan masing-masing menyimpan minimal 3 Approval Action append-only.
10. Sepuluh Custom Field mencakup Text, Number, Date, DateTime, Boolean, Select,
   Reference, dan Attachment. Setiap field indexable memiliki 3 typed index record.
11. Enam belas Form Configuration mempunyai satu Published version valid. Quotation
     dan Sales Order mempunyai tab `Item`; Business Partner Group, Holiday Calendar,
     Payment Method, Payment, Purchasing, Reporting, dan form lain dimulai dari `Overview`.
     Halaman transaksi dedicated mengikuti standar list-first, overview relation
     clickable, dan tombol tambah pada tab relation parent.
12. Company memakai IDR melalui FK `BaseCurrencyId`. Sepuluh Exchange Rate
    current terdiri dari sembilan foreign Currency terhadap IDR dan satu rate USD
    pada tanggal lain untuk menguji pemilihan latest-prior.
13. Setiap Sales dan Purchase Price List memiliki V1 Superseded, V2 Published, dan
    V3 Draft. Setiap version mempunyai tepat 3 tier item; Purchase item selalu
    memakai Supplier-Product aktif dan Purchase UOM current.
14. Terdapat 10 Business Partner Group: lima Customer Group dengan Sales Price List
    aktif dan lima Supplier Group dengan Purchase Price List aktif. Payment Term group
    selalu cocok dengan arah dokumen, dan setiap Business Partner aktif mendapat
    assignment sesuai tipe Customer/Supplier/Both.
15. Terdapat 10 Bank dan setiap Business Partner memiliki tepat 3 rekening demo
    terenkripsi. Rekening `Both` menjadi primary Receipt dan Payment; nomor yang
    ditampilkan di UI/audit tetap masked.
16. Terdapat 10 Payment Term dan masing-masing mempunyai tepat 3 installment:
    `34% + 33% + 33% = 100%`, dengan variasi scope dan due basis.
17. Terdapat 5 system Account Type, 10 extensible Account Subtype, dan 10 Finance
    Account. Setiap account mempunyai tepat 3 Approved approval history; lima account
    header dan lima posting account membentuk hierarchy tanpa cycle.
18. Terdapat 10 Fiscal Year, masing-masing mempunyai 12 Fiscal Period dan 48 module
    lock. Tiga reopen history, tiga closing checklist, dan tiga posting exception
    dibuat per Fiscal Year untuk memvalidasi lifecycle close/reopen/override.
19. Terdapat 5 General Journal dan masing-masing memiliki 3 line balanced. Status
    demo mencakup Draft, PendingApproval, Approved, dan Posted; journal Posted
    menandai COA terkait sebagai pernah diposting untuk menguji immutability.
20. Terdapat 10 Holiday Calendar aktif: lima Company-level dan lima Branch-level,
    dengan tipe Public Holiday, Branch Holiday, dan Cut Off. Scope Branch wajib cocok
    dengan Company dan beberapa tanggal recurring yearly untuk menguji resolver.
21. Terdapat 10 Payment Method, 25 Open Item, 5 Payment, 15 Payment Allocation, dan
    15 Payment Instrument. Setiap Payment mempunyai tepat 3 allocation dan 3 instrument,
    dengan status campuran Draft, PendingApproval, dan Approved. Dua Payment demo yang
    sudah Approved men-settle total 6 Open Item; Payment Draft/Pending menyisakan Open
    Item tetap terbuka sebelum posting journal tersedia.
22. Terdapat 5 Purchase Request, 5 Purchase Order, 5 Purchase Receipt, 5 Supplier
    Invoice, dan masing-masing 15 line/detail. Supplier Invoice demo sudah Approved,
    three-way match berstatus Matched, dan membuat 5 Open Item AP `OIAP`.
23. Terdapat 10 Report Definition, 10 Saved View, 10 Dashboard, 10 Report Schedule,
    5 Report Execution, dan 15 Report Export. Setiap Dashboard mempunyai 3 widget,
    setiap Execution mempunyai export CSV/XLSX/PDF, dan metadata report selalu
    memakai dataset registry tanpa raw SQL/script.
24. Terdapat 10 API Client demo dengan Role dan scope, 10 Webhook Subscription,
    5 Idempotency Key, 5 Outbox Message, 5 Integration Log, dan 15 Webhook Delivery.
    Data ini menguji kontrak `/api/v1`, replay idempotency, event outbox, retry
    webhook, HMAC signing secret terenkripsi, dan masking integration log tanpa
    menyimpan plain secret. Metadata manual retry pada Outbox default `0`/kosong;
    skenario manual retry dead-letter divalidasi lewat automated test agar riwayat
    delivery tetap utuh dan cycle retry baru dimulai dari nol.

Scope demo saat ini mengikuti model yang sudah diimplementasikan pada prototype.
Ketika transaksi baru seperti posted sales invoice, landed cost, return, atau posted inventory movement
ditambahkan ke model dan database, seed transaksi tersebut harus mengikuti aturan
5 header dan 3 detail per header.

## Kredensial development

Built-in administrator:

- Email/username: `yuckzzzz89@gmail.com`
- Password awal: `Admin1234!`

User demo:

- Username: `demo.user01` sampai `demo.user09`
- Email: `demo.user01@example.co.id` sampai `demo.user09@example.co.id`
- Password awal: `Demo1234!` (khusus akun demo; tidak mengubah policy password production)

Password tersebut hanya untuk development/demo dan wajib diganti jika database
dipakai di lingkungan bersama.

## Cara mengaktifkan

Database baru akan masuk Setup Wizard karena konfigurasi tracked Development
memakai default berikut:

```json
{
  "DemoData": {
    "Enabled": false
  }
}
```

Jika membutuhkan bootstrap demo otomatis tanpa wizard, aktifkan secara eksplisit
melalui environment variable atau konfigurasi environment pengujian:

```powershell
$env:DemoData__Enabled = "true"
```

Seed rekening dan webhook signing secret memerlukan
`SettingSecrets:MasterKeyBase64` 256-bit dari environment, ignored local
configuration, atau secret manager. Nilai key tidak boleh disimpan pada dokumen
atau Git.

Untuk menonaktifkan:

```powershell
$env:DemoData__Enabled = "false"
```

Jangan mengaktifkan `DemoData:Enabled` pada production. Seeder bersifat idempotent,
tetapi record demo tetap merupakan data buatan dan tidak memiliki proses migrasi
otomatis menjadi data operasional.

Validasi seed wajib dibatasi pada kode demo eksak yang tercantum di dokumen ini,
misalnya `BP0001`-`BP0010`, `ACC00001`-`ACC00010`, dan master demo terkait.
Record operasional tambahan seperti `BP0011` atau `ACC00011` bukan bagian dari
dataset demo dan tidak boleh membuat bootstrap/debug startup gagal.

## Perbaikan akses operasional 1 November 2026

Upgrade `demo.access.20261101` hanya berjalan sekali pada setup Demo untuk role
bawaan yang masih memiliki kode/nama aslinya dan ditugaskan ke akun demo eksak.
Sales Manager/Representative mendapat akses Lead. Purchasing mendapat baca
Branch, Department, dan Warehouse; Warehouse Operator mendapat baca Branch dan
Warehouse. Akses baca master ini tetap mengikuti record scope.

Finance Manager (`demo.user05`) dapat membuat, mengedit, submit, membatalkan,
posting, dan reversal Payment/General Journal sesuai status serta validasi domain.
Upgrade tidak memberikan approval sendiri atau perubahan konfigurasi inti.
Untuk approval, gunakan akun yang ditampilkan pada penugasan **Approval Inbox**;
konfigurasi workflow yang telah dipublikasikan tidak ditulis ulang oleh upgrade.
Dashboard menampilkan username pembuat sesuai peran.

Perubahan permission dan scope awal dicatat dalam audit. Hanya policy NONE
versi 1 tanpa nilai pilihan yang diperlakukan sebagai default awal. Scope
SELECTED/OWN/TEAM maupun revisi administrator dipertahankan. Setelah marker
upgrade tercatat, startup berikutnya tidak menimpa perubahan permission atau
scope administrator. Setup Production tidak menerima upgrade ini. Dataset dan
transaksi existing tidak direset.
