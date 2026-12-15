# Implementasi Sales Order Management Foundation

Dokumen ini mencatat vertical slice awal Sales Order untuk kebutuhan `SOI-001`
sampai sebagian `SOI-003`, `SOI-007`, `SOI-010`, dan `SOI-016`, serta lanjutan
alur `SAL-001`. Statusnya **Parsial**: Sales Order sudah dapat dibuat dari
Quotation Accepted, menyimpan snapshot line, mendukung split accepted quantity ke
beberapa order, lifecycle awal, list-first UI, overview relation clickable, tab Sales
Invoice, migration, demo data, dan automated test. Sales Invoice foundation sudah
tersedia pada phase berikutnya; Delivery, credit note/return, posting, realtime draft,
dan approval perubahan detail masih menjadi gap production.

## Scope yang diimplementasikan

- Entity `SalesOrder` dan `SalesOrderLine` diperkuat di `SOPMODEL/Entities/Sales`.
- Contract command berada di `SOPAPPLICATION/Sales`.
- Service dan business guard berada di `SOPDB/Sales/SalesOrderService.cs`.
- Mapping, FK, optimistic `Version`, dan guard invariants berada di `SOPDB`.
- UI berada di `SOP/Pages/SalesOrders`: list-first, create dari Quotation Accepted,
  overview, submit, approve, cancel, dan close.
- Sidebar `CRM & Sales` sekarang membuka menu Sales Order.
- Tab `Sales Order` pada Quotation memiliki tombol tambah kontekstual dan nomor
  Sales Order clickable.
- Tab `Sales Invoice` pada Sales Order memiliki tombol tambah kontekstual dan nomor
  Sales Invoice clickable.
- Field registry `SALES_ORDER` memiliki 29 system field untuk action/field access.

## Lifecycle dan rule

- Sales Order wajib dibuat dari Quotation `Accepted` dan belum expired.
- Line Sales Order wajib bersumber dari `QuotationLine` yang memiliki
  `AcceptedQuantity`.
- Satu Quotation dapat menghasilkan beberapa Sales Order. Service menghitung sisa
  accepted quantity dari seluruh Sales Order aktif agar quantity tidak over-order.
- Sales Order menyimpan customer, currency, optional Sales Price List, optional
  Payment Term, exchange rate, notes, status, audit lifecycle, dan optimistic version.
- Line menyimpan `QuotationLineId`, Product, optional Sales UOM, optional Warehouse,
  base price snapshot, discount percent/amount, tax percent/amount, fulfillment
  status, reserved/delivered/invoiced/cancelled quantity.
- Submit Draft langsung `Confirmed` jika tidak membutuhkan approval; jika flag
  approval aktif, status menjadi `PendingApproval`.
- `PendingApproval` dapat `Approve` menjadi `Confirmed`.
- Saat status menjadi `Confirmed`, service membuat reservation stok atomik untuk line
  product inventory: warehouse wajib terisi, stock available dialokasikan ke
  `SalesOrderLine.ReservedQuantity`, `StockBalance.ReservedQuantity` bertambah, dan
  `InventoryReservation` dibuat dengan source `SalesOrder`. Product non-stock/service
  tidak membuat reservation.
- Jika available stock tidak cukup, order tetap `Confirmed`, line menjadi
  `PartiallyReserved` atau `Backordered`, dan service membuat `WorkTask` +
  notification `SALES_ORDER_BACKORDER` untuk user purchasing agar dibuat Purchase
  Request/replenishment.
- Cancel membutuhkan reason dan ditolak jika line sudah delivery/invoice.
- Cancel order yang belum delivery/invoice melepas reservation aktif, menurunkan
  `StockBalance.ReservedQuantity`, mengisi `ReleasedQuantity`, dan mengubah status
  reservation menjadi `Released`.
- Close membutuhkan reason dan hanya berlaku untuk order yang sudah Confirmed atau
  sedang fulfillment.
- Semua command memakai optimistic version dan menolak stale update dengan pesan
  `VERSION_CONFLICT`.
- Service menulis audit untuk `CREATE_FROM_QUOTATION`, `SUBMIT`, `APPROVE`,
  `CANCEL`, dan `CLOSE`.

## UI

- `/SalesOrders/Index`: filter textbox, sorting, paging dari setting
  `ui.list_page_size`, nomor clickable.
- `/SalesOrders/Create`: memilih Quotation Accepted, menampilkan accepted line,
  menghitung sisa quantity yang belum dibuat SO, optional warehouse default, dan
  membuat SO dari line yang dipilih.
- `/SalesOrders/Overview`: breadcrumb transaksi
  `Opportunity > Quotation > SOxxxx`, field relation clickable ke Quotation,
  Opportunity, Customer, Currency, Sales Price List, Payment Term, Product, dan
  Warehouse.
- `/SalesOrders/Overview` memakai tab standar seperti Purchasing: Overview untuk
  detail header/action lifecycle, tab `Line`, dan tab `Sales Invoice`.
- Tab relation memiliki filter, sort, paging dari `ui.list_page_size`, empty state,
  dan kode clickable. Action `Edit` untuk header Draft serta lifecycle action berada
  di kanan heading Overview dan membuka popup. Product dan Warehouse pada line adalah link ke overview master terkait.
  Tombol tambah Sales Invoice berada di kanan heading tab `Sales Invoice` ketika
  status Sales Order memungkinkan invoice.
- Tab `Sales Order` di `/Quotations/Overview` mengikuti standar related add:
  tombol tambah ada di parent dan nomor Sales Order membuka overview Sales Order.

## Demo data

Seeder existing dipertahankan dan diperkuat:

| Kelompok | Jumlah | Catatan |
|---|---:|---|
| Sales Order | 5 | `SO-2026-0001` sampai `SO-2026-0005`, seluruhnya berasal dari Quotation Accepted demo |
| Sales Order Line | 15 | 3 line per Sales Order, tersambung ke `QuotationLineId`, Product, Sales UOM, Warehouse, base price, discount/tax percent |
| Lifecycle audit | 4 | Semua Sales Order selain Draft memiliki submitted/confirmed audit |

## Migration

- PostgreSQL: `20260728133038_SalesOrderFoundation20260728`
- MySQL: `20260728133135_SalesOrderFoundation20260728`

Migration melakukan backfill untuk database lama: `ExchangeRate = 1`,
`Version = 1`, `UpdatedAt/UpdatedBy`, normalisasi status `Partially Fulfilled`
menjadi `PartiallyFulfilled`, lifecycle audit dasar untuk order Confirmed ke atas,
`BaseUnitPrice = UnitPrice`, serta discount/tax percent pada line.

## Automated test

- `SalesOrderServiceTests` menguji create dari accepted quotation, copy line,
  split remaining quantity, submit auto confirm beserta reservation stok,
  approve pending order yang baru membuat reservation, partial reservation +
  backorder task saat stock kurang, release reservation saat cancel, guard non-accepted
  quotation, stale version, cancel reason, dan DbContext guard base price.
- `DemoDataBootstrapTests` diperbarui untuk memvalidasi Sales Order demo,
  line source `QuotationLineId`, lifecycle audit, dan field registry `SALES_ORDER`.

## Gap berikutnya

- Draft realtime multi-user Sales Order memakai socket per field/line.
- Approval perubahan Sales Order jika berbeda dari Quotation sumber.
- Delivery/fulfillment multi-warehouse, partial fulfillment, backorder lifecycle
  lanjutan dari purchasing task, dan cancel sisa.
- Delivery-based invoicing, Credit Note/Return, down payment, milestone, dan recurring
  invoice lanjutan.
- Credit limit/overdue blocking dan override approval.
- Journal/subledger posting, reversal, audit state transition, dan laporan SO
  outstanding/fulfillment/backorder/margin.
