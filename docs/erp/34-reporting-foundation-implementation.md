# Implementasi Reporting Foundation

Dokumen ini mencatat vertical slice awal Reporting untuk kebutuhan `RPT-001`
sampai `RPT-008`. Statusnya **Parsial**: fondasi data, lifecycle, UI list-first,
audit, seed demo, dan migration sudah tersedia; renderer query/pivot/chart/PDF
production masih menjadi gap berikutnya.

## Scope yang diimplementasikan

- Entity reporting berada di `SOPMODEL/Entities/Reporting`:
  `ReportDefinition`, `ReportSavedView`, `Dashboard`, `DashboardWidget`,
  `ReportSchedule`, `ReportExecution`, dan `ReportExport`.
- Kontrak command berada di `SOPAPPLICATION/Reporting`.
- Persistence, mapping, guard, seed, permission, dan service berada di `SOPDB`.
- UI berada di `SOP/Pages/Reports` dengan pola standar:
  landing list-first, filter textbox di bawah judul, sorting, paging dari setting
  `ui.list_page_size`, kode clickable, dan overview dengan relation section.
- Sidebar menambahkan tree `Reporting` berisi Report Definition, Saved View,
  Dashboard, Schedule, dan Execution.

## Lifecycle dan kontrol

- `ReportDefinition` mendukung status `Draft`, `Tested`, `Published`, dan
  `Retired`.
- User-created report hanya boleh `Custom` atau `Clone`; `System` report hanya
  dibuat oleh seed/vendor.
- `Published` report immutable. Perubahan konfigurasi harus melalui clone atau
  retire.
- Builder metadata menyimpan JSON untuk column, filter, sort, group, aggregate,
  calculated field, dan visualization.
- JSON builder divalidasi sebagai object/array sesuai field dan menolak raw
  SQL/script token seperti `select`, `drop`, `exec`, `<script`, dan `javascript:`.
- Dataset report memakai approved dataset registry, bukan raw SQL:
  Company, Business Partner, Product, Inventory Stock, Opportunity Pipeline,
  Quotation, Sales Order, Purchasing, Payment, dan Finance Reference.
- Preview dan export selalu mengecek permission `REPORTING` dan permission `VIEW`
  terhadap resource dataset asal.
- Preview/export menghasilkan `ReportExecution` append-only berisi snapshot key,
  as-of date, row count, output format, dan permission scope hash.
- Export menghasilkan `ReportExport` dengan masking flag, sensitive suppressed flag,
  secure token hash, expiry, dan audit sensitive.
- Schedule memvalidasi frequency, timezone, custom cron, valid period, output
  format CSV/XLSX/PDF, active ERP recipients, retry, dan secure link expiry.

## UI

- `/Reports/Index` menampilkan list berdasarkan tipe:
  Report Definition, Saved View, Dashboard, Schedule, dan Execution.
- `/Reports/Create` membuat custom/clone report definition sebagai Draft.
- `/Reports/Overview` menampilkan breadcrumb bisnis seperti `Reporting > RPT0001`
  dan relation section:
  `Saved View`, `Dashboard`, `Schedule`, dan `Execution`.
- Pada definition Published, overview menyediakan:
  tambah Saved View, tambah Schedule, Preview, dan Export CSV/XLSX/PDF.
- Related row menggunakan kode clickable untuk masuk ke overview terkait.

## Demo data

Seeder membuat data minimum reporting berikut:

| Kelompok | Jumlah | Catatan |
|---|---:|---|
| Report Definition | 10 | System Published report `RPT0001` sampai `RPT0010` |
| Saved View | 10 | Private default view `RV00001` sampai `RV00010` |
| Dashboard | 10 | Role dashboard `DB0001` sampai `DB0010` |
| Dashboard Widget | 30 | 3 widget KPI/Table/Chart per dashboard |
| Report Schedule | 10 | Daily/Weekly/Monthly/Custom schedule `RSC00001` sampai `RSC00010` |
| Report Execution | 5 | Execution demo `REX000001` sampai `REX000005` |
| Report Export | 15 | CSV/XLSX/PDF per execution |

Field registry `REPORTING` memiliki 36 field, termasuk field sensitive untuk
recipient schedule dan snapshot key.

## Migration

- PostgreSQL: `20260728095005_ReportingFoundation20260728`
- MySQL: `20260728095021_ReportingFoundation20260728`

Kedua provider sudah dicek dengan `dotnet ef migrations has-pending-model-changes`
dan tidak memiliki pending model changes.

## Automated test

- `ReportingServiceTests` menguji create/test/publish, saved view, schedule,
  preview, export, raw SQL/script rejection, dataset permission, dan immutable
  Published report.
- `DemoDataBootstrapTests` menguji jumlah seed reporting, field registry, dan form
  configuration Published.

## Gap berikutnya

### Audit correction, 1 November 2026

- Test and Publish validate configured columns, filters, sorting, grouping and aggregates against the real dataset, including empty datasets. Invalid legacy Tested definitions cannot bypass this validation. Calculated fields currently return an explicit unsupported error; they are not silently ignored.
- The financial report page retains branch and department selections on rerun and export. Its options are scoped before querying; unavailable selections produce a validation error.
- Branch, warehouse and department master scopes use the master identity. Record scope filters are composed after entity configuration so allocation archive filtering also retains its parent payment access check.
- Newly queued exports retain company, base currency, period, dimensions, access scope, execution number and UTC snapshot time with their existing immutable result snapshot. PDF headers repeat this context on each page; footers include generation time and page count. Historical snapshots without context remain readable.
- Regression tests cover invalid definitions, scoped master options, allocation parent filtering, immutable export context, HTML encoding and multipage PDF rendering. Deployment/browser evidence is tracked in the audit artifacts; these changes alone do not certify the remaining reporting gaps below.

- Query executor production untuk mengambil kolom/filter/group/sort dari dataset
  registry secara aman.
- Pivot, chart renderer, subtotal/aggregate, dan formula engine yang fully tested.
- File writer fisik untuk CSV/XLSX/PDF dan secure download endpoint.
- Email scheduler worker, retry queue, timezone execution, dan per-recipient
  permission re-evaluation saat schedule berjalan.
- Dashboard runtime dengan layout drag/drop, widget refresh/cache, dan drill-down
  ke dokumen operasional lintas modul.
