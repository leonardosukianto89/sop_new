# Implementasi Opportunity Management Foundation

Dokumen ini mencatat vertical slice awal CRM Opportunity untuk kebutuhan
`CRM-001`, `CRM-004`, `CRM-005`, `CRM-007`, `CRM-009`, `CRM-010`, dan `CRM-011`.
Statusnya **Parsial**: Opportunity sudah memiliki command lifecycle, audit,
list-first UI, activity, owner transfer, migration, dan automated test; Lead,
pipeline configuration, quotation command, territory/team/quota/commission, dan
report CRM production masih menjadi gap.

## Scope yang diimplementasikan

- Entity `Opportunity` dan `OpportunityActivity` diperkuat di `SOPMODEL`.
- Contract command berada di `SOPAPPLICATION/Crm`.
- Service dan business guard berada di `SOPDB/Crm/OpportunityService.cs`.
- UI berada di `SOP/Pages/Opportunities`:
  list-first, create, overview, relation activity/quotation, action update stage,
  transfer owner, add activity, dan close Won/Lost.
- Sidebar menambahkan tree `CRM & Sales` dengan menu Opportunity.
- Field registry `OPPORTUNITY` memiliki 16 system field untuk form/field access;
  demo data juga menambahkan satu custom field Opportunity untuk attachment.

## Lifecycle dan rule

- Status Opportunity: `Open`, `Won`, `Lost`, `Cancelled`.
- Stage pipeline foundation: `New`, `Qualified`, `Proposal`, `Negotiation`,
  `Won`, `Lost`.
- Open Opportunity hanya boleh memakai stage aktif:
  `New`, `Qualified`, `Proposal`, atau `Negotiation`.
- Close Won otomatis mengubah stage ke `Won`, probability ke `100`, mencatat
  `ClosedAt`, `ClosedBy`, dan `WonLostReason`.
- Close Lost otomatis mengubah stage ke `Lost`, probability ke `0`, mencatat
  closed audit dan reason.
- Owner transfer tidak memerlukan approval, tetapi tetap membutuhkan permission
  edit dan menghasilkan audit `TRANSFER_OWNER`.
- Activity bersifat append-only pada slice ini dan memiliki sequence unik per
  Opportunity.
- Service memakai optimistic version (`Version`) dan menolak stale update dengan
  pesan `VERSION_CONFLICT`.
- Duplicate guard menolak Opportunity aktif dengan title sama untuk Business
  Partner yang sama.

## UI

- `/Opportunities/Index`:
  filter textbox, sorting, paging dari setting `ui.list_page_size`, kode clickable.
- `/Opportunities/Create`:
  membuat Opportunity untuk Business Partner customer/prospect aktif, owner user
  aktif, dan currency aktif.
- `/Opportunities/Overview`:
  breadcrumb `Opportunity > OPPxxxx`, tab standar seperti Purchasing dengan
  Overview untuk detail header/action pipeline, tab Activity, dan tab Quotation.
  Tombol Edit/Update Stage/Transfer Owner/Close berada di kanan heading Overview
  dan membuka popup action. Tombol Tambah Activity berada di kanan heading tab
  Activity dan membuka popup. Tombol Tambah Quotation berada di kanan heading tab
  Quotation. Relation list memiliki filter, sort, paging dari `ui.list_page_size`,
  empty state, serta kode quotation clickable ke overview.
- Menu `Lead` sudah ditambahkan sebagai placeholder aman di sidebar CRM & Sales.
  Entity, tabel, service, conversion, dan demo data Lead production masih menjadi
  gap berikutnya.

Catatan: Quotation relation ditampilkan karena requirement `CRM-009` menyatakan
Quotation berasal dari Opportunity. Setelah slice Quotation Management, tab ini
memiliki tombol tambah kontekstual dan nomor quotation clickable ke overview.

## Demo data

Seeder existing dipertahankan dan diperkuat:

| Kelompok | Jumlah | Catatan |
|---|---:|---|
| Opportunity | 5 | `OPP-2026-0001` sampai `OPP-2026-0005`, termasuk source, lead score, owner, stage, dan status |
| Opportunity Activity | 15 | 3 activity per Opportunity |
| Won Opportunity | 1 | Memiliki `ClosedAt`, `ClosedBy`, dan `WonLostReason` |

## Migration

- PostgreSQL: `20260728103131_OpportunityManagementFoundation20260728`
- MySQL: `20260728103146_OpportunityManagementFoundation20260728`

Migration melakukan backfill `Source`, `Version`, dan closed metadata untuk row
Opportunity lama yang sudah `Won`/`Lost`.

## Automated test

- `OpportunityServiceTests` menguji create, stage update, owner transfer,
  add activity, close won, duplicate guard, stale version, dan DbContext guard.
- `DemoDataBootstrapTests` menguji jumlah Opportunity, Activity, field registry,
  dan closed metadata demo.

## Gap berikutnya

- Lead/contact entity, qualification, conversion ke Business Partner, duplicate
  detection lintas lead/Business Partner.
- Pipeline stage configuration, mandatory fields per stage, territory, sales team,
  target/quota, commission, dan automatic assignment.
- Activity-to-task/notification berdasarkan konfigurasi.
- Campaign/source import, scoring rule, tagging, segmentasi, consent/preference.
- Realtime draft Quotation, immutable version/revision penuh, dan hardening
  Quote-to-Sales Order untuk approval perubahan/detail lanjutan.
- Funnel/conversion/pipeline aging/forecast report production.
