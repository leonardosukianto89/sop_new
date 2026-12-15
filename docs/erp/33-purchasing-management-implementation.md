# 33. Purchasing Management implementation

Tanggal implementasi: 28 Juli 2026.

Vertical slice ini mengubah requirement `PUR-001–PUR-020` dari `Belum`
menjadi `Parsial`. Scope yang tersedia adalah fondasi procure-to-pay:
Purchase Request, Purchase Order, Receipt, Supplier Invoice, three-way match,
dan AP Open Item untuk pembayaran supplier.

## Project placement

- Entity/domain model berada di `SOPMODEL/Entities/Purchasing`.
- Contract service berada di `SOPAPPLICATION/Purchasing`.
- Persistence, guard, service, permission, seeding, dan migration berada di
  `SOPDB`.
- UI Razor Pages berada di `SOP/Pages/Purchasing`.

## Model yang tersedia

Tabel baru:

- `PurchaseRequests`
- `PurchaseRequestLines`
- `PurchaseOrders`
- `PurchaseOrderLines`
- `PurchaseReceipts`
- `PurchaseReceiptLines`
- `SupplierInvoices`
- `SupplierInvoiceLines`
- `ThreeWayMatches`

Status utama:

- PR: `Draft`, `PendingApproval`, `Approved`, `PartiallySourced`,
  `FullySourced`, `Closed`, `Cancelled`, `Rejected`.
- PO: `Draft`, `PendingApproval`, `Approved`, `PartiallyReceived`,
  `Received`, `PartiallyInvoiced`, `Invoiced`, `Closed`, `Cancelled`.
- Receipt: `Draft`, `Posted`, `Cancelled`.
- Supplier Invoice: `Draft`, `Matched`, `PendingApproval`, `Approved`,
  `Posted`, `Cancelled`, `Reversed`.

## Service lifecycle

`IPurchasingService` menyediakan command:

1. Create Purchase Request.
2. Add Purchase Request Line.
3. Submit dan Approve Purchase Request.
4. Create Purchase Order dari PR line yang masih open.
5. Approve Purchase Order.
6. Create Receipt dari PO line yang belum diterima penuh.
7. Create Supplier Invoice dari quantity yang sudah diterima.
8. Approve Supplier Invoice dan otomatis membuat `OpenItem` tipe `Payable`.

Semua command memakai permission resource `PURCHASING`, idempotency key untuk
create header, version check untuk action approval, dan audit event.

Goods Receipt untuk line `Stock` yang accepted quantity-nya lebih dari 0 sekarang
memposting inventory secara atomik pada transaksi yang sama: `StockBalance.OnHandQuantity`
bertambah sesuai accepted quantity dan `StockLedgerEntry` append-only dibuat dengan
`MovementType`/`SourceType` = `PurchaseReceipt`. Receipt service/non-stock tidak
menyentuh inventory. Stock receipt ditolak jika PO tidak memiliki warehouse atau product
inventory tidak aktif/valid.

## Guard database

`ApplicationDbContext.SaveChanges` menolak:

- hard delete PR/PO/Receipt/Supplier Invoice;
- status transition yang tidak valid;
- quantity PR sourced melebihi requested;
- quantity PO received/cancelled melebihi ordered;
- quantity invoiced melebihi received;
- receipt line dengan accepted + rejected tidak sama dengan received;
- three-way match yang dimodifikasi atau dihapus pada slice ini.

## UI

Sidebar menambah tree `Purchasing`:

- Purchase Request
- Purchase Order
- Goods Receipt
- Supplier Invoice
- Retur Barang ke Supplier (placeholder aman sampai entity/service retur supplier
  production dibuat)

Setiap list mengikuti standar:

- list-first;
- kode bisa diklik ke overview;
- filter textbox;
- sort column;
- paging berdasarkan `ui.list_page_size`.

Overview memakai breadcrumb bisnis, contoh:

- `Purchase Request > PRQ00001`
- `Purchase Order > PO00001`
- `Supplier Invoice > API00001`

Tab relation mengikuti standar:

- PR: `Line`, `Purchase Order`;
- PO: `Line`, `Purchase Request`, `Receipt`, `Supplier Invoice`;
- Receipt: `Line`;
- Supplier Invoice: `Line`, `Three-way Match`.

Action tambah kontekstual tersedia dari tab relation:

- tambah PR line dari PR Draft;
- buat PO dari PR Approved/PartiallySourced;
- buat Receipt dari PO Approved/PartiallyReceived;
- buat Supplier Invoice dari PO yang sudah memiliki receipt.

Draft header PR dan PO memakai autosave realtime via WebSocket tanpa tombol
Save. Field yang sudah realtime untuk PR: Branch, Department, Warehouse,
Currency, Requester, Request Date, Required Date, Source Type, Source Reference,
dan Catatan. Field yang sudah realtime untuk PO: Supplier, Branch, Department,
Warehouse, Currency, Payment Term, Order Date, Required Date, Exchange Rate
Snapshot, Freight Amount, dan Catatan. Autosave memakai optimistic version,
field access, status Draft-only guard, validasi tanggal required tidak boleh
lebih awal dari tanggal dokumen, dan validasi referensi master aktif.

Tab `Line` pada Purchase Request Draft juga dapat diedit inline tanpa tombol
Save. Field PR Line yang sudah realtime: Product, Need Type, UOM, Requested
Quantity, Required Date, Suggested Supplier, Estimated Unit Price, dan Catatan.
Patch line dikunci pada header PR sehingga perubahan line memperbarui version
header, menjaga tombol Submit memakai snapshot terbaru, dan menghitung ulang
`EstimatedTotal`.

Tab `Line` pada Purchase Order Draft juga dapat diedit inline tanpa tombol
Save. Field PO Line yang sudah realtime: Ordered Quantity, Unit Price, Discount
Amount, Tax Amount, dan Catatan. Perubahan quantity PO Line menyesuaikan
`SourcedQuantity` pada PR Line asal, mencegah quantity PO melebihi sisa PR,
memperbarui version header PO, dan menghitung ulang subtotal, discount, tax,
line total, serta total PO.

Relasi foreign key seperti Branch, Department, Warehouse, Supplier, Currency,
Product, PO, dan Open Item AP ditampilkan sebagai link ke overview terkait.

## Demo data

Seeder membuat:

- 5 Purchase Request `PRQ00001`–`PRQ00005`;
- 15 Purchase Request Line;
- 5 Purchase Order `PO00001`–`PO00005`;
- 15 Purchase Order Line;
- 5 Purchase Receipt `GR00001`–`GR00005`;
- 15 Purchase Receipt Line;
- 5 Supplier Invoice `API00001`–`API00005`;
- 15 Supplier Invoice Line;
- 15 Three-way Match berstatus `Matched`;
- 5 AP Open Item `OIAP00001`–`OIAP00005`.

Supplier Invoice demo berstatus `Approved` dan terhubung ke AP Open Item agar
Payment supplier dapat memakai sumber hutang dari Purchasing.

## Sequence

Transaction sequence baru:

- `PURCHASE_REQUEST`: prefix `PRQ`, 5 digit;
- `PURCHASE_ORDER`: prefix `PO`, 5 digit;
- `PURCHASE_RECEIPT`: prefix `GR`, 5 digit;
- `SUPPLIER_INVOICE`: prefix `API`, 5 digit;
- `SUPPLIER_INVOICE_OPEN_ITEM`: prefix `OIAP`, 5 digit.

Prefix dan panjang digit dapat disesuaikan melalui setting sequence seperti
standar transaction sequence lain.

## Migration

Migration provider-specific dibuat untuk:

- PostgreSQL: `20260728090117_PurchasingManagement20260728`
- MySQL: `20260728090156_PurchasingManagement20260728`

Blok `Up()` hanya membuat 9 tabel baru dan index/FK terkait. Tidak ada
`DropTable`, `DropColumn`, `AlterColumn`, atau `Rename` pada `Up()`.

## Verifikasi

Automated test yang ditambahkan:

- lifecycle PR → PO → Receipt → Supplier Invoice → AP Open Item;
- reject receipt quantity melebihi sisa PO;
- receipt stock otomatis membuat `StockBalance` dan `StockLedgerEntry`;
- receipt service/non-stock tidak memposting inventory;
- stock receipt tanpa warehouse ditolak tanpa mutasi;
- reject supplier invoice quantity melebihi quantity received;
- reject hard delete Purchase Order;
- bootstrap demo data procurement;
- autosave realtime header Draft PR/PO, termasuk validasi tanggal dan Draft-only guard;
- autosave realtime PR Line Draft, termasuk recalculation `EstimatedTotal`;
- autosave realtime PO Line Draft, termasuk adjustment source PR dan recalculation total PO.

Targeted test:

```powershell
dotnet test SOP.Tests\SOP.Tests.csproj --no-build --filter "FullyQualifiedName~PurchasingServiceTests|FullyQualifiedName~Purchasing_purchase|FullyQualifiedName~DemoDataBootstrapTests"
```

## Gap berikutnya

Slice ini belum menyelesaikan Purchasing production penuh. Gap yang masih
tercatat:

- RFQ, supplier quotation, dan quotation comparison belum ada;
- budget commitment dan over-budget approval belum terhubung;
- tolerance configuration untuk price/quantity/amount belum dapat dikonfigurasi;
- partial close, revision, return supplier, dan debit note belum tersedia;
- landed cost belum mengubah inventory valuation;
- supplier invoice belum posting journal/subledger;
- reversal/correction setelah posting belum tersedia;
- autosave realtime Receipt/Supplier Invoice line-detail belum tersedia;
- report/export purchasing belum tersedia.
