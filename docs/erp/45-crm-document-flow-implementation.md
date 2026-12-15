# CRM dan document flow

Dokumen ini mencatat implementasi alur CRM, sales, purchasing, inventory, dan
payment yang saling terhubung.

## Relasi yang tersedia

| Sumber | Tujuan | Cardinality | Implementasi |
| --- | --- | --- | --- |
| Lead | Opportunity | satu conversion per Lead | `Lead.ConvertedOpportunityId` dan `Opportunity.LeadId` |
| Opportunity | Quotation | one-to-many | `Quotation.OpportunityId` |
| Quotation | Product | one-to-many | `QuotationLine` |
| Sales Order | Quotation | one-to-many | `SalesOrderQuotation`; satu Quotation hanya boleh berada pada satu Sales Order |
| Sales Order | Purchase Request | many-to-many | `SalesOrderPurchaseRequest` |
| Purchase Request | Purchase Order | many-to-many | `PurchaseRequestPurchaseOrder` |
| Purchase Order | Goods Receive | many-to-many | `PurchaseOrderReceipt`; Goods Receive memakai entity existing `PurchaseReceipt` |
| Purchase Order | Purchase Payment | many-to-many | `PurchaseOrderPayment` dengan `AllocatedAmount` |
| Sales Order | Order Delivery | many-to-many | `SalesOrderDelivery` dan `OrderDeliveryLine` |
| Order Delivery | Goods Issue | many-to-many | `OrderDeliveryGoodsIssue`; Goods Issue memakai entity existing `SalesGoodsIssue` |
| Sales Order | Sales Payment | many-to-many | `SalesOrderPayment` dengan `AllocatedAmount` |

`DocumentFlowService` memvalidasi status, customer/supplier, branch, currency,
quantity, duplicate link, dan batas allocation sebelum membuat relasi. Pembuatan
Purchase Request menerima beberapa Sales Order sekaligus. Pembuatan Payment dapat
langsung menerima allocation beberapa Purchase Order atau beberapa Sales Order.

Lead sekarang mempunyai halaman list, create, dan overview. Conversion Lead dapat
memakai Business Partner existing atau membuat Customer baru, lalu membuat
Opportunity dalam transaksi database yang sama.

## Migration

- PostgreSQL: `20260908094359_CrmDocumentFlow20260908`
- MySQL: `20260908094810_CrmDocumentFlowMySql20260908`

Migration melakukan backfill relasi existing untuk Sales Order–Quotation,
Purchase Request–Purchase Order, dan Purchase Order–Goods Receive.

## Automated test

`CrmDocumentFlowTests` mencakup seluruh baris pada tabel relasi di atas, termasuk
cardinality dari kedua arah dan create-from-source untuk Purchase Request serta
Payment. Test service lama untuk Opportunity, Quotation, Sales Order, Purchasing,
dan Payment tetap dijalankan sebagai regression coverage.
