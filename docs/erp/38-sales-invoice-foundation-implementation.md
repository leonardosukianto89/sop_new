# Implementasi Sales Invoice Foundation

Dokumen ini mencatat vertical slice awal Sales Invoice untuk kebutuhan `SOI-005`,
`SOI-006`, `SOI-012`, sebagian `SOI-013`, `SOI-014`, `SOI-015`, dan lanjutan
alur `SAL-001`. Statusnya **Parsial**: invoice sudah dapat dibuat dari Sales
Order, mendukung partial invoice dan multi-SO dengan customer/currency yang sama,
approve membuat Open Item AR, UI list-first/overview relation clickable tersedia,
migration PostgreSQL/MySQL dibuat, demo data tersedia, dan automated test lulus.
Delivery, credit note, tax component production, posting journal, reversal, dan
workflow approval production masih menjadi gap.

## Scope yang diimplementasikan

- Entity `SalesInvoice` dan `SalesInvoiceLine` berada di
  `SOPMODEL/Entities/Sales`.
- Contract command berada di `SOPAPPLICATION/Sales/SalesInvoiceContracts.cs`.
- Service dan business guard berada di `SOPDB/Sales/SalesInvoiceService.cs`.
- Mapping, FK, optimistic `Version`, dan invariant database berada di
  `SOPDB/Persistence/ApplicationDbContext.cs`.
- Permission resource baru: `SALES_INVOICE`.
- UI berada di `SOP/Pages/SalesInvoices`: list-first, create dari Sales Order,
  overview, approve, dan cancel Draft/PendingApproval.
- Tab `Sales Invoice` pada Sales Order memiliki tombol tambah kontekstual dan
  nomor invoice clickable.
- Field registry `SALES_INVOICE` memiliki 30 system field untuk action/field
  access.

## Lifecycle dan rule

- Sales Invoice wajib dibuat dari Sales Order berstatus `Confirmed`,
  `Processing`, atau `PartiallyFulfilled`.
- Satu Sales Invoice dapat mengambil beberapa line Sales Order selama semua source
  order memiliki customer dan currency yang sama.
- Quantity invoice tidak boleh melebihi sisa:
  `Quantity - CancelledQuantity - InvoicedQuantity`.
- Create menambah `InvoicedQuantity` pada Sales Order Line dan memperbarui status
  Sales Order menjadi `PartiallyFulfilled` atau `Completed` jika seluruh line sudah
  diinvoicing.
- Header menyimpan Branch, Customer, Currency, optional Payment Term, tanggal
  invoice/due date, exchange rate snapshot, subtotal, discount, tax, freight,
  total, status, idempotency key, notes, audit lifecycle, dan optimistic version.
- Line menyimpan link ke Sales Order, Sales Order Line, Product, optional UOM,
  optional Warehouse, price/discount/tax snapshot, quantity, line total, dan note.
- Approve Draft/PendingApproval mengunci invoice dan otomatis membuat Open Item AR
  (`OpenItemTypes.Receivable`) dengan source `SalesInvoice`.
- Cancel hanya tersedia untuk Draft/PendingApproval dan mengembalikan
  `InvoicedQuantity` pada Sales Order Line.
- Approved invoice bersifat final untuk perubahan business field; koreksi berikutnya
  harus melalui posting/reversal/credit note pada phase lanjutan.

## UI

- `/SalesInvoices/Index`: filter textbox, sorting, paging dari setting
  `ui.list_page_size`, nomor invoice clickable, dan Open Item AR clickable bila
  sudah approved.
- `/SalesInvoices/Create`: memilih source Sales Order yang masih memiliki sisa qty
  invoice, memilih Branch, invoice date, due date, freight, note, dan quantity per
  line.
- `/SalesInvoices/Overview`: breadcrumb transaksi dari Sales Order bila invoice
  hanya memiliki satu source order, field relation clickable ke Branch, Customer,
  Currency, Payment Term, Open Item AR, Sales Order, Product, dan Warehouse.
- `/SalesInvoices/Overview` memakai tab standar seperti Purchasing: Overview untuk
  detail header/action lifecycle, tab `Line`, dan tab `Sales Order`.
- Tab relation memiliki filter, sort, paging dari `ui.list_page_size`, empty state,
  dan kode clickable. Action `Edit` untuk header Draft serta lifecycle action berada
  di kanan heading Overview dan membuka popup. Kode relation membuka overview record terkait.
- `/SalesOrders/Overview` memiliki tab `Sales Invoice` dengan tombol tambah invoice
  dari Sales Order tersebut.
- Menu `Retur Barang dari Customer` sudah ditambahkan sebagai placeholder aman di
  sidebar CRM & Sales. Entity, tabel, service, posting, dan demo data retur customer
  production masih menjadi gap berikutnya.

## Demo data

| Kelompok | Jumlah | Catatan |
|---|---:|---|
| Sales Invoice | 5 | `SI-2026-0001` sampai `SI-2026-0005`, status Approved |
| Sales Invoice Line | 15 | 3 line per invoice, tersambung ke Sales Order Line, Product, UOM, dan Warehouse |
| Open Item AR | 5 | `OIAR-2026-0001` sampai `OIAR-2026-0005`, source `SalesInvoice` |

Seeder sengaja membuat invoice parsial sehingga sebagian quantity Sales Order tetap
tersedia untuk diuji manual dari UI.

## Migration

- PostgreSQL: `20260728162709_SalesInvoiceFoundation20260728`
- MySQL: `20260728162841_SalesInvoiceFoundation20260728`

Migration membuat tabel `SalesInvoices` dan `SalesInvoiceLines`, index nomor,
idempotency key, customer/status/tanggal, branch/status, line number per invoice,
serta FK ke Branch, Business Partner, Currency, Payment Term, Open Item, Sales Order,
Sales Order Line, Product, Unit of Measure, Warehouse, dan User audit.

## Automated test

- `SalesInvoiceServiceTests` menguji create dari beberapa Sales Order dengan
  customer/currency sama, approve otomatis membuat Open Item AR, reject mixed
  customer/currency, reject over-invoice, cancel Draft mengembalikan invoiced
  quantity, stale version, dan DbContext guard line invalid.
- `DemoDataBootstrapTests` memvalidasi 5 Sales Invoice demo, 15 line, 5 Open Item
  AR, dan field registry `SALES_INVOICE`.

## Gap berikutnya

- Draft realtime multi-user Sales Invoice memakai socket per field/line.
- Delivery-based invoicing dan multi-warehouse fulfillment.
- Down payment, milestone, recurring invoice, credit note, cancellation/correction
  untuk invoice approved/posted.
- Tax component production, rounding per currency/tax policy, dan print/PDF/email.
- Journal/subledger posting, reversal, allocation finalization, dan audit state
  transition production.
- Credit limit/overdue blocking dan override approval saat SO/invoice.
