# Katalog Tabel Awal

Dokumen ini adalah inventaris awal. Nama dan granularitas akhir ditetapkan ketika
masing-masing bounded context diimplementasikan.

## Core dan security

| Tabel | Fungsi utama |
|---|---|
| `core.company` | Satu legal company dalam database |
| `core.branch` | Cabang perusahaan |
| `core.warehouse` | Gudang milik cabang |
| `core.department` | Department organisasi |
| `core.user` | User lokal/Google SSO dan built-in admin |
| `core.user_identity` | Local/Google identity dan credential metadata |
| `core.password_reset_token` | One-time reset/set-password token hashed |
| `core.auth_session` | Sesi login dan revocation/security version |
| `core.refresh_token` | Refresh-token rotation/reuse detection |
| `core.role` | Role configurable |
| `core.position` | Jabatan organisasi, terpisah dari role akses |
| `core.user_position` | Penugasan jabatan ke user dan histori masa berlaku |
| `core.position_parent` | Relasi many-to-many parent position |
| `core.resource` | Daftar entity/menu yang dapat diberi akses |
| `core.action_definition` | View/Create/Edit/Delete/Print/Process/Convert/dll. |
| `core.field_definition` | Metadata field per resource |
| `core.user_role` | Penugasan role ke user |
| `core.role_action_access` | Checkbox CRUD/action per role |
| `core.role_field_access` | Visibility/order/view-only per field dan role |
| `core.user_role_scope_policy` | Mode scope data per assignment Role |
| `core.user_role_scope_value` | Branch/warehouse/department terpilih |
| `core.code_sequence` | Prefix dan digit sequence untuk master code |
| `core.transaction_sequence` | Prefix + tanggal + daily running transaksi |
| `core.document_type` | Kode dan konfigurasi jenis dokumen |
| `core.attachment_object` | Objek fisik attachment terenkripsi dan deduplikasi |
| `core.attachment` | Identitas file logis, status delete, dan retention |
| `core.attachment_link` | Relasi banyak attachment ke record/field bisnis |

## Master data

| Tabel | Fungsi utama |
|---|---|
| `mdm.business_partner` | Identitas customer/supplier terpadu |
| `mdm.customer_profile` | Credit limit, price list, sales terms |
| `mdm.customer_group` | Segmentasi dan nilai awal Customer Profile |
| `mdm.customer_salesperson` | Banyak salesperson customer dan primary assignment |
| `mdm.customer_sales_team` | Banyak sales team customer dan primary assignment |
| `mdm.supplier_profile` | Purchase terms dan status supplier |
| `mdm.supplier_group` | Segmentasi dan konfigurasi purchasing Supplier |
| `mdm.supplier_buyer` | Banyak buyer supplier dan primary assignment |
| `mdm.supplier_procurement_team` | Banyak procurement team supplier |
| `mdm.supplier_product` | Lead time dan minimum quantity per Supplier–Product |
| `mdm.partner_contact` | Banyak contact |
| `mdm.partner_contact_address` | Relasi contact ke satu atau beberapa alamat partner |
| `mdm.partner_address` | Banyak alamat |
| `mdm.partner_bank_account` | Rekening bank |
| `mdm.partner_bank_account_primary` | Rekening primary per direction dan currency |
| `mdm.supplier_qualification` | Onboarding/qualification |
| `mdm.supplier_qualification_type` | Jenis qualification configurable dan reminder |
| `mdm.supplier_evaluation` | Score dan periode evaluasi |
| `mdm.supplier_evaluation_scheme_version` | Versi bobot dan frekuensi evaluasi Supplier |
| `mdm.supplier_evaluation_grade` | Grade, rentang score, dan tindak lanjut |
| `mdm.product` | Barang/jasa/bundle/variant |
| `mdm.product_identifier` | Banyak identifier scan SKU per Product/UOM |
| `mdm.supplier_product_identifier` | Identifier Product dalam konteks Supplier |
| `mdm.product_template` | Induk data bersama untuk Product/SKU variant |
| `mdm.product_attribute` | Master sumbu variant Product |
| `mdm.product_attribute_value` | Nilai master setiap Product Attribute |
| `mdm.product_template_attribute` | Attribute dan urutan yang dipakai Template |
| `mdm.product_template_attribute_value` | Allowed value per Template |
| `mdm.product_variant_value` | Kombinasi Attribute Value milik SKU |
| `mdm.product_category` | Hierarki kategori |
| `mdm.brand` | Merek |
| `mdm.product_type` | Tipe produk |
| `mdm.uom` | Satuan |
| `mdm.uom_category` | Dimensi dan kelompok satuan |
| `mdm.product_uom` | Konversi satuan per produk |
| `mdm.currency` | Mata uang |
| `mdm.exchange_rate` | Kurs per tanggal |
| `mdm.sales_price_list` | Header daftar harga dasar Sales |
| `mdm.sales_price_list_version` | Version dan periode Sales Price List |
| `mdm.sales_price_list_item` | Harga dasar SKU/UOM Sales |
| `mdm.purchase_price_list` | Header daftar harga Purchasing |
| `mdm.purchase_price_list_version` | Version dan periode Purchase Price List |
| `mdm.purchase_price_list_item` | Harga Supplier–Product/UOM |
| `mdm.bank` | Master bank |
| `mdm.payment_term` | Header termin pembayaran Sales/Purchase |
| `mdm.payment_term_line` | Cicilan dan aturan jatuh tempo |
| `mdm.tax_code` | Identitas dan accounting mapping pajak |
| `mdm.tax_rate_version` | Rate pajak bertanggal dan Published history |

## CRM dan sales

| Tabel | Fungsi utama |
|---|---|
| `crm.lead` | Lead sebelum qualification |
| `crm.pipeline` | Definisi pipeline |
| `crm.pipeline_stage` | Stage configurable |
| `crm.opportunity` | Peluang penjualan dan owner |
| `crm.activity` | Call/meeting/note/follow-up |
| `crm.activity_participant` | Participant user/Lead/Partner Contact |
| `crm.campaign` | Source/campaign |
| `crm.campaign_member` | Audience dan response Campaign |
| `crm.sales_team` | Tim penjualan |
| `crm.sales_territory` | Hierarki wilayah/segment Sales |
| `crm.sales_team_member` | Membership user dan primary Team |
| `crm.sales_assignment_rule` | Rule auto-assignment dan round-robin |
| `crm.sales_target` | Target/quota |
| `crm.commission_rule` | Rule komisi |
| `crm.commission_run` | Execution calculation komisi |
| `crm.commission_result` | Hasil/adjustment komisi per source |
| `sales.quotation` | Root quotation |
| `sales.quotation_version` | Revisi quotation immutable |
| `sales.quotation_line` | Baris per versi |
| `sales.sales_order` | Sales Order header |
| `sales.sales_order_line` | Sales Order line + quote source |
| `sales.delivery` | Pengiriman header |
| `sales.delivery_line` | Pemenuhan SO line |
| `sales.sales_return` | Retur penjualan |
| `sales.sales_return_line` | Baris retur |
| `sales.invoice` | Invoice customer |
| `sales.invoice_line` | Invoice line + SO source |
| `sales.credit_note` | Credit note customer |

## Purchasing

| Tabel | Fungsi utama |
|---|---|
| `proc.purchase_request` | PR header |
| `proc.purchase_request_line` | PR line |
| `proc.rfq` | RFQ header |
| `proc.rfq_supplier` | Supplier peserta RFQ |
| `proc.supplier_quotation` | Penawaran supplier |
| `proc.supplier_quotation_line` | Baris penawaran |
| `proc.quotation_comparison` | Hasil perbandingan |
| `proc.purchase_order` | PO header |
| `proc.purchase_order_line` | PO line |
| `proc.pr_po_allocation` | Split/merge PR dan PO |
| `proc.goods_receipt` | Penerimaan barang |
| `proc.goods_receipt_line` | Baris penerimaan |
| `proc.service_receipt` | Penerimaan/progress jasa |
| `proc.service_receipt_line` | Baris progress jasa |
| `proc.supplier_invoice` | Tagihan supplier |
| `proc.supplier_invoice_line` | Baris tagihan |
| `proc.three_way_match` | Hasil matching/tolerance |
| `proc.purchase_return` | Retur supplier |
| `proc.purchase_return_line` | Baris retur |

## Inventory

| Tabel | Fungsi utama |
|---|---|
| `inventory.stock_ledger` | Sumber kebenaran pergerakan stok |
| `inventory.stock_balance` | Proyeksi saldo cepat |
| `inventory.valuation_layer` | Cost layer inbound dan saldo value |
| `inventory.valuation_consumption` | Pemakaian layer oleh outbound movement |
| `inventory.valuation_adjustment` | Delta landed cost/revaluation/backdate/negative settlement |
| `inventory.stock_lot_serial` | Batch/lot/serial/expiry |
| `inventory.stock_serial_identifier` | Serial Number, IMEI, dan identifier lain per unit stok |
| `inventory.reservation` | Reservasi Sales Order |
| `inventory.transfer` | Transfer header |
| `inventory.transfer_line` | Kirim/In Transit/terima |
| `inventory.adjustment` | Adjustment header |
| `inventory.adjustment_line` | Baris adjustment |
| `inventory.adjustment_reason` | Alasan dan policy adjustment/disposal |
| `inventory.stock_count` | Opname/cycle count |
| `inventory.stock_count_line` | Count/recount/variance |
| `inventory.stock_count_entry` | Hasil setiap counter/recount append-only |
| `inventory.landed_cost` | Header landed cost |
| `inventory.landed_cost_component` | Jenis/sumber biaya dan metode alokasi |
| `inventory.landed_cost_allocation` | Distribusi biaya ke receipt line |
| `inventory.reorder_policy` | Min/max/reorder/safety/lead time |
| `inventory.replenishment_run` | Execution planning dan input snapshot |
| `inventory.replenishment_proposal` | Hasil kebutuhan untuk PR/Transfer |

## Finance dan payment

| Tabel | Fungsi utama |
|---|---|
| `finance.account` | Chart of Accounts parent-child |
| `finance.account_type` | Lima tipe account dan normal balance system |
| `finance.account_subtype` | Subtype configurable dengan system behavior |
| `finance.fiscal_year` | Tahun fiskal |
| `finance.fiscal_period` | Open/Soft Close/Hard Close |
| `finance.fiscal_period_module_lock` | Lock posting per module dan period |
| `finance.journal_entry` | Header jurnal |
| `finance.journal_line` | Debit/credit line |
| `finance.analytic_dimension` | Cost center/department/project/custom |
| `finance.analytic_dimension_value` | Value custom/hierarchical analytic dimension |
| `finance.account_dimension_rule` | Required/Optional/Prohibited dimension per Account |
| `finance.journal_line_dimension` | Dimensi per journal line |
| `finance.posting_profile` | Mapping event ke akun |
| `finance.posting_rule` | Rule akun per kategori/master |
| `finance.open_item` | AR/AP dan credit item |
| `finance.payment` | Inbound/outbound payment |
| `finance.payment_instrument` | Cek/giro dan lifecycle pencairan |
| `finance.settlement` | Alokasi payment/credit/write-off |
| `finance.tax_component` | PPN/PPh/withholding component |
| `finance.tax_document` | Faktur/bukti potong |
| `finance.budget` | Header budget |
| `finance.budget_line` | Budget per account/dimension |
| `finance.budget_commitment` | Commitment dari PO |

## Workflow, configuration, reporting, dan integration

| Tabel | Fungsi utama |
|---|---|
| `workflow.definition` | Root workflow |
| `workflow.version` | Draft/Test/Published version |
| `workflow.step` | Step/condition/approver |
| `workflow.instance` | Workflow dokumen aktif |
| `workflow.approval_action` | Approve/reject/revise log |
| `workflow.task` | Task manual/otomatis |
| `workflow.assignment_group` | Grup reusable untuk pemilihan massal assignee |
| `workflow.assignment_group_member` | Anggota user Assignment Group |
| `workflow.task_assignee` | Multi-assignee |
| `workflow.task_comment` | Komentar task |
| `workflow.task_checklist` | Checklist task |
| `workflow.notification` | Notifikasi lonceng |
| `workflow.notification_preference` | Preferensi event/channel per user |
| `workflow.reminder_rule` | Reminder/eskalasi |
| `config.custom_field_definition` | Metadata custom field |
| `config.setting_definition` | Registry key/type/scope/validation konfigurasi |
| `config.setting_value` | Nilai setting versioned per scope/periode |
| `config.setting_secret` | Secret setting terenkripsi/rotatable |
| `config.feature_flag` | Fitur yang dikelola release/update vendor |
| `config.custom_field_version` | Version/validation/options |
| `config.custom_field_index` | Typed searchable values |
| `config.form_definition` | Root form layout |
| `config.form_version` | Draft/Test/Published layout |
| `config.document_template` | Template cetak per jenis dokumen/scope/bahasa |
| `config.document_template_version` | Version layout dokumen immutable |
| `config.document_print_event` | Histori render/print/download/email |
| `config.report_definition` | Self-service report |
| `config.dashboard` | Dashboard role/user |
| `config.saved_view` | Filter/view tersimpan |
| `config.report_schedule` | Scheduled report |
| `integration.api_client` | Integration principal/scopes |
| `integration.idempotency_key` | Pencegahan duplicate request |
| `integration.webhook_subscription` | Event subscription |
| `integration.outbox_message` | Reliable event queue |
| `integration.webhook_delivery` | Attempt/retry/status |
| `integration.integration_log` | Request/response/error metadata |
| `audit.audit_event` | Before/after append-only |
| `audit.export_event` | Audit ekspor data/laporan |
