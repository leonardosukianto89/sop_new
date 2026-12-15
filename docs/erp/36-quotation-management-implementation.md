# Implementasi Quotation Management Foundation

Dokumen ini mencatat vertical slice awal Quotation untuk kebutuhan `QUO-001`
sampai `QUO-009` dan sebagian `QUO-011` sampai `QUO-017`. Statusnya **Parsial**:
Quotation sudah memiliki lifecycle command, pricing snapshot dasar, approval diskon,
partial acceptance di service, conversion foundation ke Sales Order, list-first UI,
overview relation clickable, migration, demo data, dan automated test. Realtime draft
multi-user, immutable quotation version table, print/PDF, dan revision penuh masih
menjadi gap.

## Scope yang diimplementasikan

- Entity `Quotation` dan `QuotationLine` diperkuat di `SOPMODEL/Entities/Sales`.
- Contract command berada di `SOPAPPLICATION/Sales`.
- Service dan business guard berada di `SOPDB/Sales/QuotationService.cs`.
- Mapping, FK, optimistic `Version`, dan guard invariants berada di `SOPDB`.
- UI berada di `SOP/Pages/Quotations`: list-first, create dari Opportunity,
  overview, add line, submit, approve, reject, cancel, dan accept-all shortcut
  untuk demo.
- Sidebar `CRM & Sales` sekarang membuka menu Quotation.
- Tab Quotation pada Opportunity memiliki tombol tambah dan nomor quotation clickable.
- Tab Sales Order pada Quotation Accepted memiliki tombol tambah dan nomor Sales
  Order clickable ke overview.
- Field registry `QUOTATION` memiliki 27 system field untuk action/field access.

## Lifecycle dan rule

- Quotation wajib dibuat dari Opportunity `Open` dan stage bukan `New`.
- Customer wajib Business Partner aktif dengan tipe `Customer` atau `Both`.
- Quotation menyimpan customer, currency, optional Sales Price List, optional Payment
  Term, tanggal, masa berlaku, kurs, notes, terms, status, revision, dan version.
- Line menyimpan Product sellable, optional Sales UOM, base unit price snapshot,
  discount percent/amount, tax percent/amount, alternative group, dan accepted quantity.
- Jika Sales Price List dipilih, line wajib memakai Sales UOM aktif dan harga diambil
  dari Published Sales Price List Version yang valid untuk tanggal dokumen.
- Tanpa Sales Price List, base price memakai `Product.UnitPrice`.
- Setting `sales.quotation_discount_approval_percent` menentukan batas diskon.
  Diskon line di atas batas akan membuat header `RequiresApproval`.
- Submit Draft langsung `Approved` jika tidak butuh approval; jika butuh approval
  menjadi `PendingApproval`.
- `PendingApproval` dapat `Approve` atau `Reject`.
- `Approved`/`Sent` dapat `Accept`, termasuk partial accepted quantity di service.
- `Accepted` dapat dikonversi menjadi Sales Order lewat service Sales Order dengan
  guard sisa accepted quantity.
- Status final `Accepted`, `Rejected`, dan `Cancelled` tidak dapat dicancel lagi.
- Semua command memakai optimistic version dan menolak stale update dengan pesan
  `VERSION_CONFLICT`.
- Service menulis audit untuk `CREATE`, `ADD_LINE`, `SUBMIT`, `APPROVE`,
  `REJECT`, `CANCEL`, dan `ACCEPT`.

## UI

- `/Quotations/Index`: filter textbox, sorting, paging dari setting
  `ui.list_page_size`, nomor clickable.
- `/Quotations/Create`: membuat Quotation dari Opportunity qualified/open; dropdown
  Price List difilter sesuai currency Opportunity jika Opportunity sudah dipilih.
- `/Quotations/Overview`: breadcrumb `Quotation > QTxxxx`, field relation clickable
  ke Opportunity, Customer, Currency, Sales Price List, Payment Term, dan Product line.
- `/Quotations/Overview` memakai tab standar seperti Purchasing: Overview untuk
  detail header/action lifecycle, tab `Line`, dan tab `Sales Order`.
- Tab relation memiliki filter, sort, paging dari `ui.list_page_size`, empty state,
  dan kode clickable. Action `Edit` untuk header Draft serta lifecycle action berada
  di kanan heading Overview dan membuka popup. Tombol tambah Line berada di kanan heading tab `Line` dan membuka popup;
  tombol tambah Sales Order berada di kanan heading tab `Sales Order` ketika
  Quotation berstatus `Accepted`.
- Tab Quotation di `/Opportunities/Overview` mengikuti standar related add:
  tombol tambah ada di parent dan nomor quotation membuka overview Quotation.

## Demo data

Seeder existing dipertahankan dan diperkuat:

| Kelompok | Jumlah | Catatan |
|---|---:|---|
| Quotation | 5 | `QT-2026-0001` sampai `QT-2026-0005`, dari Opportunity demo |
| Quotation Line | 15 | 3 line per Quotation, memakai Product, Sales UOM, base price, discount/tax percent |
| Accepted Quantity | 3 | Quotation Accepted memiliki accepted quantity pada seluruh line |

Seeder juga memastikan setting:

- `sales.quotation_valid_days`
- `sales.quotation_discount_approval_percent`

## Migration

- PostgreSQL: `20260728114135_QuotationManagementFoundation20260728`
- MySQL: `20260728114226_QuotationManagementFoundation20260728`

Migration melakukan backfill untuk database lama: `ExchangeRate = 1`,
`RevisionNumber = 1`, `Version = 1`, `UpdatedAt/UpdatedBy`, lifecycle audit dasar,
`BaseUnitPrice = UnitPrice`, discount/tax percent, accepted quantity, dan approval
flag dari diskon.

## Automated test

- `QuotationServiceTests` menguji create, add line, submit auto approve, discount
  approval, approve, partial accept, create guard dari Opportunity stage, stale version,
  dan DbContext guard base price.
- `SalesOrderServiceTests` menguji conversion foundation dari accepted Quotation ke
  Sales Order.
- `DemoDataBootstrapTests` diperbarui untuk memvalidasi Quotation demo dan field
  registry `QUOTATION`.

## Gap berikutnya

- Realtime multi-user draft Quotation memakai socket per field/line.
- Immutable `QuotationVersion`/revision snapshot dan revision request penuh.
- Print/PDF template dan email quotation.
- Hardening conversion terhadap approval perubahan Sales Order dari Quotation.
- Tax engine multi-tax dan snapshot tax component.
- Sales report production untuk quotation aging, win rate, dan conversion.
