# Desain Database ERP

## 1. Keputusan arsitektur

Database dirancang sebagai **single-tenant database**: satu database hanya menyimpan
data satu perusahaan pelanggan. Karena itu tabel transaksi tidak memakai `TenantId`.
Satu perusahaan tetap dapat memiliki banyak cabang dan satu cabang dapat memiliki
banyak gudang.

Desain menggunakan relational database dan dipisahkan secara logis per schema/domain.
Desain logis kompatibel dengan PostgreSQL maupun SQL Server; pemilihan engine fisik
belum dikunci.

Prinsip utamanya:

- Normalisasi untuk master dan transaksi inti.
- Dokumen transaksi memakai pola header/detail.
- Ledger inventory dan jurnal finance bersifat append-only setelah posting.
- Data master pada transaksi disimpan sebagai snapshot agar histori tidak berubah.
- Custom field menggunakan pola hybrid JSON + typed index, bukan pure EAV.
- Audit, workflow, task, notification, dan integration outbox menjadi layanan bersama.
- Master dinonaktifkan, bukan dihapus jika sudah pernah dipakai transaksi.
- Dokumen approved/posted dikoreksi melalui reversal/credit note, bukan edit langsung.

## 2. Pembagian schema

| Schema | Tanggung jawab |
|---|---|
| `core` | Perusahaan, cabang, user, role, permission, sequence, attachment |
| `mdm` | Business Partner, product, UOM, currency, price list, bank |
| `crm` | Lead, opportunity, pipeline, activity, campaign |
| `sales` | Quotation, Sales Order, delivery, invoice, retur/credit note |
| `proc` | PR, RFQ, supplier quotation, PO, receipt, supplier invoice |
| `inventory` | Ledger stok, saldo, reservation, transfer, count, landed cost |
| `finance` | COA, journal, period, open item, settlement, tax, budget |
| `workflow` | Definition/version, instance, approval, task, notification |
| `config` | Custom field, form layout, numbering, report metadata |
| `integration` | API client, webhook, outbox, delivery/retry log |
| `audit` | Audit event append-only dan export log |

## 3. Peta relasi tingkat tinggi

```mermaid
flowchart LR
    CORE["core<br/>Company · Branch · Warehouse<br/>User · Role · Permission"]
    MDM["mdm<br/>Business Partner · Product<br/>UOM · Currency · Price List"]
    CRM["crm<br/>Lead · Opportunity · Activity"]
    SALES["sales<br/>Quotation · Sales Order<br/>Delivery · Invoice"]
    PROC["proc<br/>PR · RFQ · PO<br/>Receipt · Supplier Invoice"]
    INV["inventory<br/>Stock Ledger · Balance<br/>Reservation · Count"]
    FIN["finance<br/>COA · Journal · Open Item<br/>Payment · Tax · Budget"]
    WF["workflow<br/>Approval · Task · Notification"]
    CFG["config<br/>Custom Field · Form<br/>Numbering · Report"]
    INT["integration / audit<br/>API · Webhook · Outbox · Audit"]

    CORE --> MDM
    MDM --> CRM
    CRM --> SALES
    MDM --> PROC
    SALES --> INV
    PROC --> INV
    SALES --> FIN
    PROC --> FIN
    INV --> FIN
    WF -. "melayani semua dokumen" .-> SALES
    WF -. "melayani semua dokumen" .-> PROC
    CFG -. "metadata" .-> MDM
    CFG -. "metadata" .-> SALES
    CFG -. "metadata" .-> PROC
    INT -. "event dan audit" .-> CORE
    INT -. "event dan audit" .-> SALES
    INT -. "event dan audit" .-> PROC
    INT -. "event dan audit" .-> FIN
```

## 4. Organisasi, user, dan permission

```mermaid
erDiagram
    COMPANY ||--o{ BRANCH : has
    BRANCH ||--o{ WAREHOUSE : has
    USER ||--o{ USER_ROLE : assigned
    ROLE ||--o{ USER_ROLE : contains
    USER ||--o{ USER_POSITION : holds
    POSITION ||--o{ USER_POSITION : assigned
    POSITION ||--o{ POSITION_PARENT : child
    POSITION ||--o{ POSITION_PARENT : parent
    RESOURCE ||--o{ ACTION_DEFINITION : defines
    ROLE ||--o{ ROLE_ACTION_ACCESS : grants
    ACTION_DEFINITION ||--o{ ROLE_ACTION_ACCESS : controls
    RESOURCE ||--o{ FIELD_DEFINITION : exposes
    ROLE ||--o{ ROLE_FIELD_ACCESS : configures
    FIELD_DEFINITION ||--o{ ROLE_FIELD_ACCESS : controls
    USER_ROLE ||--o{ USER_ROLE_SCOPE_POLICY : restricted_by
    USER_ROLE_SCOPE_POLICY ||--o{ USER_ROLE_SCOPE_VALUE : selects

    COMPANY {
      uuid id PK
      string code UK
      string legal_name
      uuid base_currency_id FK
      string timezone
    }
    BRANCH {
      uuid id PK
      uuid company_id FK
      string code UK
      string name
    }
    WAREHOUSE {
      uuid id PK
      uuid branch_id FK
      string code UK
      string name
    }
    USER {
      uuid id PK
      string username UK
      string email
      string email_canonical UK
      uuid last_acting_position_id FK
      boolean is_builtin_admin
      boolean is_active
    }
    ROLE {
      uuid id PK
      string code UK
      string name
    }
    POSITION {
      uuid id PK
      string code UK
      string name
      uuid department_id FK
    }
    RESOURCE {
      uuid id PK
      string code UK
      string name
    }
    ACTION_DEFINITION {
      uuid id PK
      uuid resource_id FK
      string action_code
      string action_name
    }
    ROLE_ACTION_ACCESS {
      uuid role_id FK
      uuid action_definition_id FK
      boolean is_allowed
    }
    FIELD_DEFINITION {
      uuid id PK
      uuid resource_id FK
      string field_key
      string field_name
    }
    ROLE_FIELD_ACCESS {
      uuid role_id FK
      uuid field_definition_id FK
      boolean table_visible
      int table_order
      boolean form_visible
      int form_order
      boolean is_read_only
    }
    USER_ROLE_SCOPE_POLICY {
      uuid id PK
      uuid user_role_id FK
      string dimension_type
      string scope_mode
    }
    USER_ROLE_SCOPE_VALUE {
      uuid id PK
      uuid scope_policy_id FK
      uuid scope_id
    }
```

`USER_ROLE_SCOPE_POLICY/VALUE` membatasi data ke cabang/gudang/department/own/team per
assignment role. Action dan field
access tetap
diperiksa di server dan API; menyembunyikan tombol di UI saja tidak dianggap aman.

Built-in administrator disimpan dengan `is_builtin_admin = true`. Database constraint
atau service rule menolak delete dan perubahan oleh user lain. Credential miliknya
sendiri tetap dapat diperbarui dan recovery memakai Google SSO.

## 5. Master data

```mermaid
erDiagram
    BUSINESS_PARTNER ||--o| CUSTOMER_PROFILE : customer
    BUSINESS_PARTNER ||--o| SUPPLIER_PROFILE : supplier
    BUSINESS_PARTNER ||--o{ BP_CONTACT : has
    BUSINESS_PARTNER ||--o{ BP_ADDRESS : has
    BUSINESS_PARTNER ||--o{ BP_BANK_ACCOUNT : has
    BUSINESS_PARTNER ||--o{ SUPPLIER_QUALIFICATION : qualified_by
    PRODUCT_CATEGORY ||--o{ PRODUCT : groups
    BRAND ||--o{ PRODUCT : brands
    PRODUCT_TYPE ||--o{ PRODUCT : types
    PRODUCT ||--o{ PRODUCT_UOM : uses
    UOM ||--o{ PRODUCT_UOM : converts
    PRODUCT ||--o{ PRODUCT_TRACKING_POLICY : tracks
    PRICE_LIST ||--o{ PRICE_LIST_ITEM : contains
    PRODUCT ||--o{ PRICE_LIST_ITEM : priced
    CURRENCY ||--o{ EXCHANGE_RATE : base
    CURRENCY ||--o{ PRICE_LIST : denominates

    BUSINESS_PARTNER {
      uuid id PK
      string code UK
      string reference_code
      string legal_name
      string tax_id
      string status
      json custom_data
    }
    CUSTOMER_PROFILE {
      uuid id PK
      uuid business_partner_id FK
      string status
      decimal credit_limit
      uuid receivable_account_id FK
    }
    SUPPLIER_PROFILE {
      uuid id PK
      uuid business_partner_id FK
      string status
      uuid payable_account_id FK
    }
    PRODUCT {
      uuid id PK
      string code UK
      string reference_code
      string name
      uuid base_uom_id FK
      string item_kind
      string valuation_method
      string picking_strategy
      boolean allow_negative_stock
      json custom_data
    }
    PRODUCT_UOM {
      uuid product_id FK
      uuid uom_id FK
      decimal conversion_factor
      boolean is_purchase_uom
      boolean is_sales_uom
    }
    EXCHANGE_RATE {
      uuid id PK
      uuid from_currency_id FK
      uuid to_currency_id FK
      date rate_date
      decimal rate
      string source
    }
```

Customer dan supplier tidak diduplikasi. Keduanya memakai `BUSINESS_PARTNER`; keberadaan
`CUSTOMER_PROFILE` dan/atau `SUPPLIER_PROFILE` menentukan fungsi bisnisnya. Profile tidak
berhubungan dengan role akses dan tidak memberikan login. Atribut khusus customer/supplier
ditempatkan pada tabel profile satu-ke-satu agar tabel utama tidak dipenuhi kolom nullable.

## 6. Order-to-cash

```mermaid
erDiagram
    BUSINESS_PARTNER ||--o{ OPPORTUNITY : customer
    OPPORTUNITY ||--o{ QUOTATION : produces
    QUOTATION ||--o{ QUOTATION_VERSION : revises
    QUOTATION_VERSION ||--o{ QUOTATION_LINE : contains
    QUOTATION_LINE ||--o{ SALES_ORDER_LINE : converted_to
    SALES_ORDER ||--o{ SALES_ORDER_LINE : contains
    SALES_ORDER_LINE ||--o{ RESERVATION : reserves
    SALES_ORDER_LINE ||--o{ DELIVERY_LINE : fulfilled_by
    DELIVERY ||--o{ DELIVERY_LINE : contains
    SALES_ORDER_LINE ||--o{ INVOICE_LINE : billed_by
    INVOICE ||--o{ INVOICE_LINE : contains
    INVOICE ||--|| OPEN_ITEM : creates
    CREDIT_NOTE ||--|| OPEN_ITEM : creates
    PAYMENT ||--o{ SETTLEMENT : allocates
    OPEN_ITEM ||--o{ SETTLEMENT : settled_by

    OPPORTUNITY {
      uuid id PK
      uuid business_partner_id FK
      uuid owner_user_id FK
      uuid pipeline_stage_id FK
      decimal expected_value
      date expected_close_date
      string status
    }
    QUOTATION {
      uuid id PK
      string document_no UK
      uuid opportunity_id FK
      string status
      int current_version
    }
    QUOTATION_VERSION {
      uuid id PK
      uuid quotation_id FK
      int version_no
      date valid_until
      uuid currency_id FK
      decimal exchange_rate
      decimal total_amount
      json terms_snapshot
    }
    SALES_ORDER {
      uuid id PK
      string document_no UK
      uuid customer_id FK
      uuid branch_id FK
      string status
      decimal total_amount
    }
    INVOICE {
      uuid id PK
      string document_no UK
      uuid customer_id FK
      uuid branch_id FK
      date invoice_date
      date due_date
      string status
      decimal total_amount
    }
    OPEN_ITEM {
      uuid id PK
      string party_type
      uuid party_id
      string source_type
      uuid source_id
      decimal original_amount
      decimal open_amount
      date due_date
    }
```

Relasi invoice dengan Sales Order berada di level line. Dengan pola ini satu Sales
Order dapat memiliki beberapa invoice dan satu invoice dapat menggabungkan beberapa
Sales Order pelanggan yang sama tanpa kolom multi-value.

`QUOTATION_VERSION` menyimpan revisi immutable. Sales Order line menyimpan referensi
quotation line sekaligus snapshot nama item, UOM, harga, diskon, pajak, dan kurs.

## 7. Procure-to-pay dan inventory

```mermaid
erDiagram
    PURCHASE_REQUEST ||--o{ PR_LINE : contains
    PR_LINE ||--o{ PR_PO_ALLOCATION : allocated
    PURCHASE_ORDER_LINE ||--o{ PR_PO_ALLOCATION : sources
    PURCHASE_ORDER ||--o{ PURCHASE_ORDER_LINE : contains
    PURCHASE_ORDER_LINE ||--o{ GOODS_RECEIPT_LINE : received_by
    GOODS_RECEIPT ||--o{ GOODS_RECEIPT_LINE : contains
    PURCHASE_ORDER_LINE ||--o{ SUPPLIER_INVOICE_LINE : billed_by
    SUPPLIER_INVOICE ||--o{ SUPPLIER_INVOICE_LINE : contains
    SUPPLIER_INVOICE_LINE ||--o{ MATCH_RESULT : matched
    GOODS_RECEIPT_LINE ||--o{ MATCH_RESULT : matched
    PURCHASE_ORDER_LINE ||--o{ MATCH_RESULT : matched
    GOODS_RECEIPT_LINE ||--o{ STOCK_LEDGER : posts
    PRODUCT ||--o{ STOCK_LEDGER : moves
    WAREHOUSE ||--o{ STOCK_LEDGER : stores
    PRODUCT ||--o{ STOCK_BALANCE : summarized
    WAREHOUSE ||--o{ STOCK_BALANCE : summarized
    PRODUCT ||--o{ STOCK_LOT : tracks
    STOCK_LOT ||--o{ STOCK_LEDGER : referenced_by

    PURCHASE_ORDER {
      uuid id PK
      string document_no UK
      uuid supplier_id FK
      uuid branch_id FK
      uuid currency_id FK
      decimal exchange_rate
      string status
      decimal total_amount
    }
    MATCH_RESULT {
      uuid id PK
      uuid po_line_id FK
      uuid receipt_line_id FK
      uuid invoice_line_id FK
      decimal quantity_variance
      decimal price_variance
      string tolerance_result
      uuid approval_instance_id FK
    }
    STOCK_LEDGER {
      uuid id PK
      datetime occurred_at
      uuid product_id FK
      uuid warehouse_id FK
      uuid lot_serial_id FK
      decimal quantity_delta
      decimal unit_cost
      decimal value_delta
      string source_type
      uuid source_line_id
    }
    STOCK_BALANCE {
      uuid product_id FK
      uuid warehouse_id FK
      uuid lot_serial_id FK
      decimal on_hand_qty
      decimal reserved_qty
      decimal in_transit_qty
      decimal inventory_value
      bigint version
    }
```

`STOCK_LEDGER` adalah sumber kebenaran pergerakan stok. `STOCK_BALANCE` adalah proyeksi
untuk query cepat dan dapat dibangun ulang dari ledger. Stok negatif tetap tercatat,
bukan dihilangkan oleh validasi.

Split/merge PR–PO diselesaikan melalui `PR_PO_ALLOCATION`. Three-way matching memakai
`MATCH_RESULT`; default toleransi 0 dan pelanggaran membuat approval.

Batch/serial disimpan sebagai `STOCK_LOT` dan direferensikan ledger. Transfer dua
langkah menghasilkan movement keluar ke In Transit dan movement masuk ketika diterima.

## 8. Finance

```mermaid
erDiagram
    ACCOUNT ||--o{ ACCOUNT : parent
    FISCAL_PERIOD ||--o{ JOURNAL_ENTRY : contains
    JOURNAL_ENTRY ||--o{ JOURNAL_LINE : contains
    ACCOUNT ||--o{ JOURNAL_LINE : posted_to
    JOURNAL_LINE ||--o{ JOURNAL_LINE_DIMENSION : analyzed_by
    ANALYTIC_DIMENSION ||--o{ JOURNAL_LINE_DIMENSION : defines
    BUDGET ||--o{ BUDGET_LINE : contains
    ACCOUNT ||--o{ BUDGET_LINE : budgets
    TAX_CODE ||--o{ TAX_COMPONENT : contains
    POSTING_PROFILE ||--o{ POSTING_RULE : maps
    ACCOUNT ||--o{ POSTING_RULE : target

    ACCOUNT {
      uuid id PK
      uuid parent_id FK
      string code UK
      string name
      string account_type
      uuid currency_id FK
      boolean allow_posting
    }
    JOURNAL_ENTRY {
      uuid id PK
      string journal_no UK
      date posting_date
      uuid fiscal_period_id FK
      string source_type
      uuid source_id
      string status
      uuid reversal_of_id FK
    }
    JOURNAL_LINE {
      uuid id PK
      uuid journal_entry_id FK
      uuid account_id FK
      decimal debit_base
      decimal credit_base
      decimal amount_currency
      uuid currency_id FK
      decimal exchange_rate
      uuid business_partner_id FK
    }
```

Jurnal wajib seimbang dalam base currency. Constraint/service validation menolak
posting jika total debit tidak sama dengan total credit. Journal posted append-only;
koreksi membuat journal reversal yang mereferensikan jurnal awal.

Subledger AR/AP memakai `OPEN_ITEM` dan `SETTLEMENT`. Payment, credit note, write-off,
withholding tax, refund, dan selisih kurs menjadi sumber settlement sehingga satu
pembayaran dapat melunasi banyak invoice dan sebaliknya.

## 9. Workflow, task, notification, dan audit

```mermaid
erDiagram
    WORKFLOW_DEFINITION ||--o{ WORKFLOW_VERSION : versions
    WORKFLOW_VERSION ||--o{ WORKFLOW_STEP : defines
    WORKFLOW_VERSION ||--o{ WORKFLOW_INSTANCE : executes
    WORKFLOW_INSTANCE ||--o{ APPROVAL_ACTION : records
    TASK ||--o{ TASK_ASSIGNEE : assigned
    USER ||--o{ TASK_ASSIGNEE : receives
    USER ||--o{ NOTIFICATION : receives
    AUDIT_EVENT }o--|| USER : performed_by
    OUTBOX_MESSAGE ||--o{ WEBHOOK_DELIVERY : delivers

    WORKFLOW_INSTANCE {
      uuid id PK
      uuid workflow_version_id FK
      string entity_type
      uuid entity_id
      string status
      int current_step
    }
    APPROVAL_ACTION {
      uuid id PK
      uuid workflow_instance_id FK
      uuid actor_user_id FK
      string action
      string reason
      datetime acted_at
    }
    TASK {
      uuid id PK
      string title
      string priority
      datetime due_at
      string status
      string entity_type
      uuid entity_id
      uuid completed_by_user_id FK
      datetime completed_at
    }
    NOTIFICATION {
      uuid id PK
      uuid user_id FK
      string event_type
      string entity_type
      uuid entity_id
      json payload
      datetime read_at
    }
    AUDIT_EVENT {
      uuid id PK
      datetime occurred_at
      uuid actor_user_id FK
      string action
      string entity_type
      uuid entity_id
      json before_data
      json after_data
      string correlation_id
    }
```

Workflow definition berversi. Dokumen yang sedang berjalan tetap menunjuk versi lama
agar publish/rollback konfigurasi tidak mengubah approval aktif.

Task multi-assignee selesai ketika salah satu assignee menandai Complete;
`completed_by_user_id` dan waktu wajib tersimpan. Notification payload menyimpan
snapshot informasi yang harus ditampilkan sehingga perubahan dokumen berikutnya tidak
mengubah isi notifikasi lama.

`OUTBOX_MESSAGE` ditulis dalam transaksi database yang sama dengan perubahan bisnis.
Worker kemudian mengirim webhook/notifikasi dengan retry dan idempotency.

## 10. Custom field dan form configurable

```mermaid
erDiagram
    CUSTOM_ENTITY ||--o{ CUSTOM_FIELD_DEFINITION : has
    CUSTOM_FIELD_DEFINITION ||--o{ CUSTOM_FIELD_VERSION : versions
    FORM_DEFINITION ||--o{ FORM_VERSION : versions
    CUSTOM_FIELD_DEFINITION ||--o{ CUSTOM_FIELD_INDEX : indexed

    CUSTOM_FIELD_DEFINITION {
      uuid id PK
      string entity_type
      string field_key
      string data_type
      boolean is_required
      boolean is_searchable
      string status
    }
    CUSTOM_FIELD_VERSION {
      uuid id PK
      uuid field_definition_id FK
      int version_no
      json validation_rules
      json option_source
      string lifecycle_status
    }
    CUSTOM_FIELD_INDEX {
      uuid id PK
      string entity_type
      uuid entity_id
      uuid field_definition_id FK
      string value_text
      decimal value_number
      date value_date
      boolean value_boolean
      uuid value_reference_id
    }
    FORM_VERSION {
      uuid id PK
      uuid form_definition_id FK
      int version_no
      json layout
      string lifecycle_status
    }
```

Setiap tabel extensible memiliki kolom `custom_data` bertipe JSON. Field yang perlu
dicari, difilter, atau dilaporkan juga diproyeksikan ke `CUSTOM_FIELD_INDEX` dengan
kolom typed. Ini menjaga fleksibilitas tanpa mengorbankan validasi dan indeks.

Konfigurasi mengikuti Draft → Test → Publish. Versi published immutable; rollback
mengaktifkan kembali versi sebelumnya dan menulis audit event.

## 11. Kolom standar

Tabel master umumnya memiliki:

```text
id, code, reference_code, is_active atau is_deleted,
created_at, created_by, updated_at, updated_by,
deleted_at, deleted_by, row_version, custom_data
```

Tabel dokumen umumnya memiliki:

```text
id, document_no, revision_no, branch_id, document_date, status,
currency_id, exchange_rate, subtotal, discount_total,
tax_total, grand_total, approval_instance_id,
approved_at, approved_by, posted_at,
created_at, created_by, updated_at, updated_by, row_version
```

Tabel line menyimpan reference dan snapshot:

```text
id, header_id, line_no, product_id, product_code_snapshot,
description_snapshot, uom_id, quantity, unit_price,
discount_amount, tax_code_id, tax_rate_snapshot,
line_total, source_line_id, custom_data
```

## 12. Tipe data dan aturan fisik

- ID: UUID dengan generation strategy yang menghindari random-index fragmentation.
- Nilai uang: `decimal(19,4)`; tidak memakai floating point.
- Quantity: `decimal(19,6)`.
- Exchange rate: `decimal(19,8)` atau precision lebih tinggi bila diperlukan.
- Waktu disimpan UTC; date-only tetap memakai tipe `date`.
- Currency selalu disimpan bersama amount; base amount disimpan saat posting.
- Optimistic concurrency menggunakan `row_version`.
- Unique index untuk code/document number sesuai company/branch/period.
- Foreign key diwajibkan; cascade delete hanya untuk draft child yang aman.
- Master menggunakan soft delete/deactivation sesuai hasil review; user tidak pernah
  boleh di-hard-delete. Transaksi yang
  sudah direferensikan tidak dihapus secara fisik.
- Index utama mengikuti `status`, `document_date`, `branch_id`, `warehouse_id`,
  `business_partner_id`, dan foreign key yang sering dipakai.
- Check constraint menjaga quantity/amount yang tidak boleh negatif, status valid,
  serta tepat satu typed value pada custom-field index.

## 13. Penomoran dokumen

### Master code sequence

`core.code_sequence` menyimpan pola kode per entity:

```text
entity_type, scope_type, scope_id,
prefix, numeric_length, next_number,
last_generated_at, row_version
```

Administrator menentukan `prefix` dan `numeric_length`; aplikasi menghasilkan nomor
belakang secara otomatis dan zero-padded. Contoh `prefix = BR`, `numeric_length = 4`
menghasilkan `BR0001` sampai `BR9999`. Nomor diambil dengan atomic update/locking agar
tidak duplikat pada request bersamaan. Starting number selalu 1 dan sequence bersifat
global per entity. Master sequence tidak pernah reset. Kode yang sudah diterbitkan
tidak berubah ketika konfigurasi berikutnya diubah dan kode soft-deleted tidak
digunakan ulang. Jika batas digit tercapai, create diblokir dan popup meminta
administrator memperbarui konfigurasi.

### Transaction code sequence

Kode internal transaksi menggunakan:

```text
prefix + yyMMdd + running_number
```

Running number dimulai dari 1 dan reset per hari berdasarkan business date. Panjang
running number dikonfigurasi administrator. Contoh tanpa separator: `JKT2607220001`.
Prefix bebas ditentukan administrator, `yyMMdd` berasal dari date record, dan nomor
dibuat ketika Draft dibuat. Setelah nomor terbit, date pembentuk nomor tidak dapat
diubah secara langsung. Nomor transaksi yang dibatalkan tetap tersimpan dan tidak
digunakan ulang.

### Document number sequence

Nomor dokumen tidak memiliki sequence sendiri. Formatnya:

```text
document_number = document_code + transaction_number
```

Contoh sementara: transaction number `JKT2607220001` dan document code `QUO`
menghasilkan document number `QUOJKT2607220001`. `document_code` berasal dari
konfigurasi jenis dokumen. Unique constraint diterapkan pada `document_number`, tetapi
tidak ada counter tambahan. Revisi dokumen tetap membawa nomor transaksi yang sama dan
dibedakan oleh `revision_no`. Hasil print wajib menampilkan document number dan revision
number. Reprint versi yang sama tidak menaikkan revision; setiap print dicatat di audit.

## 14. Konsistensi transaksi

Satu database transaction mencakup:

1. perubahan status dokumen;
2. ledger inventory atau journal bila event memerlukannya;
3. open item/subledger;
4. audit event; dan
5. outbox message.

Email, webhook, report berat, dan notifikasi fan-out dikerjakan asynchronous setelah
commit. Idempotency key mencegah posting ganda ketika API atau worker melakukan retry.

## 15. Realtime collaboration

Realtime collaboration memakai WebSocket endpoint di backend yang sama. Presence, room,
dan field soft lock tidak disimpan pada database karena bersifat ephemeral; deployment awal
menggunakan `InMemoryCollaborationStore` dan hanya boleh satu process/instance.

Accepted edit tetap disimpan pada current Draft record/line menggunakan `row_version`,
idempotency key, audit, serta database transaction. WebSocket handler wajib memanggil service
aplikasi yang sama dengan API, bukan menulis database secara langsung.

Draft Quotation bersifat mutable selama Draft. Submit menunggu pending operation, menjalankan
full validation, lalu membentuk immutable `sales.quotation_version`. Concurrent status command
memakai state validation dan transaction lock sehingga hanya satu yang berhasil.

Redis tidak digunakan pada tahap awal. `ICollaborationStore` disiapkan agar in-memory store
dapat diganti distributed store sebelum aplikasi menjalankan multiple process/instance.
Detail event, TTL, reconnect, conflict, UI, security, dan batas deployment berada pada
`15-realtime-collaboration.md`.

## 16. Keputusan yang masih diperlukan

1. Database engine fisik: PostgreSQL atau SQL Server.
2. Detail retention/partitioning audit event dan stock ledger.
3. Proses recall batch/serial.
4. Total Business Partner dan proyeksi pertumbuhan database.
5. Kebijakan deprecation/version compatibility API.
