# Review Tabel

Dokumen ini mencatat hasil review desain fisik tabel satu per satu.

## Status

- **Draft**: rancangan awal, belum dibahas.
- **Sedang direview**: pertanyaan sedang dijawab.
- **Disetujui**: kolom, constraint, relasi, dan index telah diterima.
- **Revisi**: perlu perubahan dan review ulang.

## Urutan review

| No. | Tabel | Status |
|---:|---|---|
| 1 | `core.company` | Disetujui |
| 2 | `core.branch` | Disetujui |
| 3 | `core.warehouse` | Disetujui |
| 4 | `core.department` | Disetujui |
| 5 | `core.user` | Disetujui |
| 6 | `core.role` | Disetujui |
| 7 | `core.position` | Disetujui |
| 8 | `core.resource` | Disetujui |
| 9 | `core.action_definition` | Disetujui |
| 10 | `core.role_action_access` | Disetujui |
| 11 | `core.field_definition` | Disetujui |
| 12 | `core.role_field_access` | Disetujui |
| 13 | `core.user_role` | Disetujui |
| 14 | `core.user_role_scope_policy/value` | Disetujui |
| 15 | `core.code_sequence` | Disetujui |
| 16 | `core.transaction_sequence` | Disetujui |
| 17 | `core.document_type` | Disetujui |
| 18 | `core.attachment_object`, `core.attachment`, dan `core.attachment_link` | Disetujui |
| 19 | `mdm.business_partner` | Disetujui |
| 20 | `mdm.customer_profile` dan sales assignment | Disetujui |
| 21 | `mdm.supplier_profile` dan procurement assignment | Disetujui |
| 22 | `mdm.partner_contact` dan relasi alamat | Disetujui |
| 23 | `mdm.partner_address` | Disetujui |
| 24 | `mdm.partner_bank_account` dan primary mapping | Disetujui |
| 25 | `mdm.supplier_qualification_type` dan `mdm.supplier_qualification` | Disetujui |
| 26 | `mdm.supplier_evaluation` dan konfigurasi scoring | Disetujui |
| 27 | `mdm.customer_group` | Disetujui |
| 28 | `mdm.supplier_group` | Disetujui |
| 29 | `mdm.supplier_product` | Disetujui |
| 30 | `mdm.product` | Disetujui |
| 31 | `mdm.product_identifier` dan Supplier identifier | Disetujui |
| 32 | `mdm.product_template` | Disetujui |
| 33 | Product Attribute dan Variant Value | Disetujui |
| 34 | `mdm.product_category` | Disetujui |
| 35 | `mdm.brand` | Disetujui |
| 36 | `mdm.product_type` | Disetujui |
| 37 | `mdm.uom_category` dan `mdm.uom` | Disetujui |
| 38 | `mdm.product_uom` | Disetujui |
| 39 | `mdm.currency` | Disetujui |
| 40 | `mdm.exchange_rate` (basic) | Disetujui |
| 41 | Sales/Purchase Price List dan version | Disetujui |
| 42 | Sales/Purchase Price List Item | Disetujui |
| 43 | `mdm.bank` | Disetujui |
| 44 | `mdm.payment_term` dan `mdm.payment_term_line` | Disetujui |
| 45 | `mdm.tax_code` dan `mdm.tax_rate_version` | Disetujui |
| 46 | `finance.account_type`, `finance.account_subtype`, dan `finance.account` | Disetujui |
| 47 | Fiscal Year, Period, dan Module Lock | Disetujui |
| 48 | `finance.journal_entry` dan `finance.journal_line` | Disetujui |
| 49 | Analytic Dimension dan Journal Line Dimension | Disetujui |
| 50 | `finance.posting_profile` dan `finance.posting_rule` | Disetujui |
| 51 | `finance.open_item` | Disetujui melalui standar Finance |
| 52 | `finance.payment`, payment instrument, dan `finance.settlement` | Disetujui melalui standar Finance |
| 53 | `finance.tax_component` dan `finance.tax_document` | Disetujui melalui standar Finance |
| 54 | `finance.budget`, `finance.budget_line`, dan `finance.budget_commitment` | Disetujui melalui standar Finance |
| 55 | Workflow Definition, Version, dan Step | Disetujui |
| 56 | `workflow.instance` dan `workflow.approval_action` | Disetujui |
| 57 | Task, Assignment Group, Assignee, Comment, dan Checklist | Disetujui |
| 58 | Notification, Preference, dan Reminder Rule | Disetujui |
| 59 | Custom Field Definition, Version, dan Typed Index | Disetujui |
| 60 | Form Definition dan Form Version | Disetujui |
| 61 | Report Definition, Dashboard, Saved View, dan Report Schedule | Disetujui |
| 62 | API Client, Idempotency, Webhook, Outbox, dan Integration Log | Disetujui |
| 63 | Audit Event dan Export Event | Disetujui |
| 64 | Purchase Request dan Purchase Request Line | Disetujui melalui standar Purchasing |
| 65 | Dokumen transaksi Purchasing standar | Disetujui melalui standar Purchasing |
| 66 | Dokumen transaksi Sales standar | Disetujui melalui standar Sales |
| 67 | Lot, Serial Number, dan IMEI unit stok | Disetujui |
| 68 | Stock Ledger dan Stock Balance | Disetujui |
| 69 | Inventory Reservation | Disetujui |
| 70 | Inventory Transfer dan Transfer Line | Disetujui |
| 71 | Inventory Adjustment, Adjustment Line, dan Reason | Disetujui |
| 72 | Stock Count, Count Line, dan Count Entry | Disetujui |
| 73 | Landed Cost, Component, dan Allocation | Disetujui |
| 74 | Reorder Policy, Replenishment Run, dan Proposal | Disetujui |
| 75 | CRM Lead, Pipeline, Stage, dan Opportunity | Disetujui |
| 76 | CRM Activity, Participant, Campaign, dan Member | Disetujui |
| 77 | Sales Territory, Team, Target, dan Commission | Disetujui |
| 78 | Document Template, Version, dan Print Event | Disetujui |
| 79 | Inventory Valuation Layer dan Consumption | Disetujui |
| 80 | User Identity, Password Reset, dan Auth Session | Disetujui |
| 81 | System Setting Definition, Value, Secret, dan Feature Flag | Disetujui |

**Status review:** seluruh 81 kelompok tabel telah disetujui pada 22 Juli 2026.
Purchasing, Sales, dan Finance menggunakan baseline standar ERP yang terdokumentasi;
customization berikutnya wajib masuk sebagai version/configuration baru tanpa mengubah
invariant audit, ledger, permission, dan histori yang telah disetujui.

## 1. `core.company`

### Tujuan

Menyimpan identitas dan konfigurasi dasar satu perusahaan yang menggunakan database.
Karena satu database hanya untuk satu perusahaan, secara normal tabel ini memiliki
tepat satu record aktif.

### Rancangan kolom

| Kolom | Tipe logis | Null | Aturan/keterangan | Status |
|---|---|---:|---|---|
| `id` | UUID | Tidak | Primary key, dibuat aplikasi | Usulan |
| `code` | varchar(30) | Tidak | Dibuat otomatis dari prefix + digit configured administrator | Terkonfirmasi |
| `reference_code` | varchar(100) | Ya | Kode perusahaan dari sistem lama | Usulan |
| `legal_name` | varchar(200) | Tidak | Nama legal sesuai dokumen perusahaan | Usulan |
| `display_name` | varchar(200) | Tidak | Nama tampilan yang dapat berbeda dari nama legal | Terkonfirmasi |
| `tax_id` | varchar(30) | Ya | NPWP perusahaan; simpan karakter ternormalisasi | Usulan |
| `registration_no` | varchar(100) | Ya | NIB/nomor registrasi lain | Usulan |
| `is_pkp` | boolean | Tidak | Default false | Terkonfirmasi |
| `pkp_number` | varchar(100) | Ya | Wajib jika `is_pkp = true` | Terkonfirmasi |
| `business_entity_type` | varchar(50) | Ya | PT, CV, Yayasan, dan lainnya | Terkonfirmasi |
| `base_currency_id` | UUID | Tidak | Dapat diubah sebelum transaksi pertama, lalu terkunci | Terkonfirmasi |
| `timezone` | varchar(50) | Tidak | Default `Asia/Jakarta` | Terkonfirmasi |
| `default_language` | varchar(10) | Tidak | `id-ID` atau `en-US`; default `id-ID` | Usulan |
| `fiscal_year_start_month` | smallint | Tidak | Default 1; terkunci setelah periode pertama dibuat | Terkonfirmasi |
| `app_logo_attachment_id` | UUID | Ya | Logo aplikasi | Terkonfirmasi |
| `document_logo_attachment_id` | UUID | Ya | Logo dokumen/cetakan | Terkonfirmasi |
| `address` | text | Ya | Alamat perusahaan dalam satu field | Terkonfirmasi |
| `phone` | varchar(50) | Ya | Nomor telepon utama | Usulan |
| `email` | varchar(254) | Ya | Email perusahaan | Usulan |
| `website` | varchar(500) | Ya | Website perusahaan | Usulan |
| `internal_note` | text | Ya | Catatan internal; tidak ditampilkan pada dokumen eksternal | Terkonfirmasi |
| `is_deleted` | boolean | Tidak | Default false; penanda soft delete | Terkonfirmasi |
| `deleted_at` | UTC datetime | Ya | Waktu soft delete | Terkonfirmasi |
| `deleted_by` | UUID | Ya | User yang melakukan soft delete | Terkonfirmasi |
| `custom_data` | JSON | Tidak | Default `{}` untuk custom field | Terkonfirmasi |
| `created_at` | UTC datetime | Tidak | Waktu dibuat | Terkonfirmasi |
| `created_by` | UUID | Ya | FK user; null saat initial bootstrap | Usulan |
| `updated_at` | UTC datetime | Tidak | Waktu perubahan terakhir | Terkonfirmasi |
| `updated_by` | UUID | Ya | FK user | Usulan |
| `row_version` | concurrency token | Tidak | Optimistic concurrency | Terkonfirmasi |

### Constraint dan index

- Primary key: `PK_company(id)`.
- Unique index: `UX_company_code(code)`.
- Optional unique filtered index: `UX_company_tax_id(tax_id)` jika `tax_id` terisi.
- Check: `fiscal_year_start_month BETWEEN 1 AND 12`.
- Check/application invariant: maksimal satu row dengan `is_deleted = false`.
- Delete dari aplikasi menggunakan soft delete; delete fisik tidak diperbolehkan.
- Unique index bisnis menggunakan filtered/partial index `WHERE is_deleted = false`
  agar record yang sudah dihapus tidak menghalangi penggunaan ulang kode bila diizinkan.
- `deleted_at` dan `deleted_by` wajib terisi ketika `is_deleted = true`.
- Perubahan `base_currency_id` setelah ada jurnal posted harus ditolak.

### Relasi keluar

- `core.branch.company_id → core.company.id`.
- `core.company.base_currency_id → mdm.currency.id`.
- `core.company.app_logo_attachment_id → core.attachment.id`.
- `core.company.document_logo_attachment_id → core.attachment.id`.
- Audit `created_by/updated_by/deleted_by → core.user.id` setelah bootstrap selesai.

### Keputusan yang perlu dijawab

Tidak ada keputusan struktur yang terbuka. Permission soft delete/restore mengikuti
role permission dan hanya tersedia bagi administrator yang diberi hak eksplisit.

### Hasil review sementara

| No. | Keputusan | Status |
|---:|---|---|
| 1 | Penghapusan company menggunakan soft delete | Terkonfirmasi |
| 2 | Alamat disimpan pada satu kolom teks `address`, bukan JSON | Terkonfirmasi |
| 3 | Tambahkan `internal_note` untuk catatan internal | Terkonfirmasi |
| 4 | Soft-deleted company dapat di-restore | Terkonfirmasi |
| 5 | Administrator menentukan prefix/digit; kode dibuat otomatis | Terkonfirmasi |
| 6 | `legal_name` dan `display_name` dipisahkan | Terkonfirmasi |
| 7 | Tambahkan status/nomor PKP dan jenis badan usaha | Terkonfirmasi |
| 8 | Base currency terkunci setelah transaksi pertama | Terkonfirmasi |
| 9 | Tahun fiskal default Januari dan terkunci setelah periode dibuat | Terkonfirmasi |
| 10 | Logo aplikasi dan logo dokumen dipisahkan | Terkonfirmasi |

## 2. `core.branch`

### Tujuan

Menyimpan unit cabang di bawah satu perusahaan. Transaksi operasional membawa
`branch_id` untuk permission, penomoran, posting, dan laporan per cabang.

### Rancangan kolom

| Kolom | Tipe logis | Null | Aturan/keterangan | Status |
|---|---|---:|---|---|
| `id` | UUID | Tidak | Primary key | Usulan |
| `company_id` | UUID | Tidak | FK ke `core.company` | Terkonfirmasi |
| `code` | varchar(30) | Tidak | Otomatis dari prefix/digit; unik dalam perusahaan | Terkonfirmasi |
| `reference_code` | varchar(100) | Ya | Kode dari sistem lama | Usulan |
| `name` | varchar(200) | Tidak | Nama cabang | Usulan |
| `is_head_office` | boolean | Tidak | Tepat satu branch wajib menjadi kantor pusat | Terkonfirmasi |
| `nitku` | varchar(30) | Ya | Identitas tempat kegiatan usaha; optional | Terkonfirmasi |
| `tax_id` | varchar(30) | Ya | NPWP cabang bila digunakan | Terkonfirmasi |
| `is_pkp` | boolean | Ya | Status PKP cabang bila digunakan | Terkonfirmasi |
| `pkp_number` | varchar(100) | Ya | Nomor PKP cabang bila digunakan | Terkonfirmasi |
| `address` | text | Ya | Alamat cabang dalam satu field | Terkonfirmasi |
| `phone` | varchar(50) | Ya | Nomor telepon utama | Usulan |
| `email` | varchar(254) | Ya | Email utama | Usulan |
| `manager_user_id` | UUID | Ya | Kepala/penanggung jawab cabang; optional | Terkonfirmasi |
| `internal_note` | text | Ya | Catatan internal | Usulan |
| `is_deleted` | boolean | Tidak | Default false; soft delete | Usulan |
| `deleted_at` | UTC datetime | Ya | Waktu soft delete | Usulan |
| `deleted_by` | UUID | Ya | Pelaku soft delete | Usulan |
| `custom_data` | JSON | Tidak | Default `{}` | Terkonfirmasi |
| `created_at` | UTC datetime | Tidak | Waktu dibuat | Terkonfirmasi |
| `created_by` | UUID | Tidak | Pembuat | Usulan |
| `updated_at` | UTC datetime | Tidak | Waktu perubahan | Terkonfirmasi |
| `updated_by` | UUID | Tidak | Pengubah terakhir | Usulan |
| `row_version` | concurrency token | Tidak | Optimistic concurrency | Terkonfirmasi |

### Constraint dan index

- Primary key `PK_branch(id)`.
- Unique filtered index `(company_id, code) WHERE is_deleted = false`.
- Optional unique filtered index `(company_id, nitku) WHERE nitku IS NOT NULL AND
  is_deleted = false`.
- Maksimal satu branch non-deleted dengan `is_head_office = true`.
- Delete dari aplikasi dapat dilakukan kapan saja menggunakan soft delete; tidak
  cascade ke gudang/transaksi.
- Branch yang soft-deleted tidak dapat dipakai pada transaksi baru. Gudang anak ikut
  tidak tersedia secara efektif selama parent branch terhapus, tanpa mengubah row-nya.
- Branch yang sudah memiliki transaksi tidak dapat dipindahkan ke company lain.

### Relasi

- `company_id → core.company.id`.
- `manager_user_id → core.user.id`.
- Satu branch memiliki banyak `core.warehouse`.
- Banyak dokumen operasional mereferensikan `branch_id`.

### Hasil review

| No. | Keputusan | Status |
|---:|---|---|
| 1 | Prefix/digit cabang ditentukan admin; kode dibuat otomatis | Terkonfirmasi |
| 2 | Tepat satu Head Office wajib tersedia | Terkonfirmasi |
| 3 | NITKU, NPWP, dan PKP tersedia tetapi optional | Terkonfirmasi |
| 4 | Alamat menggunakan satu kolom teks | Terkonfirmasi |
| 5 | Timezone dan bahasa mengikuti company | Terkonfirmasi |
| 6 | Logo mengikuti company | Terkonfirmasi |
| 7 | Manager optional | Terkonfirmasi |
| 8 | Soft delete dapat dilakukan kapan saja | Terkonfirmasi |

## 3. `core.warehouse`

### Tujuan

Menyimpan gudang milik satu cabang. Saldo inventory dicatat sampai tingkat gudang;
tidak ada lokasi/bin di bawah gudang. Warehouse dipakai pada receipt, issue, transfer,
reservation, stock count, dan laporan stok.

### Rancangan kolom

| Kolom | Tipe logis | Null | Aturan/keterangan | Status |
|---|---|---:|---|---|
| `id` | UUID | Tidak | Primary key | Usulan |
| `branch_id` | UUID | Tidak | FK ke `core.branch` | Terkonfirmasi |
| `code` | varchar(30) | Tidak | Otomatis dari prefix/digit; unik dalam branch | Terkonfirmasi |
| `reference_code` | varchar(100) | Ya | Kode sistem lama | Usulan |
| `name` | varchar(200) | Tidak | Nama gudang | Usulan |
| `warehouse_type` | varchar(30) | Tidak | Physical/Transit/Returns/Quarantine/Virtual | Terkonfirmasi |
| `is_default_receipt` | boolean | Tidak | Default penerimaan per branch | Terkonfirmasi |
| `is_default_issue` | boolean | Tidak | Default pengeluaran per branch; boleh sama dengan receipt | Terkonfirmasi |
| `allow_negative_stock` | boolean | Tidak | Configurable per gudang | Terkonfirmasi |
| `address` | text | Tidak | Alamat utama gudang | Terkonfirmasi |
| `phone` | varchar(50) | Ya | Kontak gudang; optional | Terkonfirmasi |
| `email` | varchar(254) | Ya | Email gudang; optional | Terkonfirmasi |
| `manager_user_id` | UUID | Ya | Penanggung jawab gudang; optional | Terkonfirmasi |
| `internal_note` | text | Ya | Catatan internal | Usulan |
| `is_deleted` | boolean | Tidak | Default false; soft delete | Usulan |
| `deleted_at` | UTC datetime | Ya | Waktu soft delete | Usulan |
| `deleted_by` | UUID | Ya | Pelaku soft delete | Usulan |
| `custom_data` | JSON | Tidak | Default `{}` | Terkonfirmasi |
| `created_at` | UTC datetime | Tidak | Waktu dibuat | Terkonfirmasi |
| `created_by` | UUID | Tidak | Pembuat | Usulan |
| `updated_at` | UTC datetime | Tidak | Waktu perubahan | Terkonfirmasi |
| `updated_by` | UUID | Tidak | Pengubah terakhir | Usulan |
| `row_version` | concurrency token | Tidak | Optimistic concurrency | Terkonfirmasi |

### Constraint dan index

- Primary key `PK_warehouse(id)`.
- Unique filtered index `(branch_id, code) WHERE is_deleted = false`.
- Setiap branch non-deleted wajib memiliki minimal satu warehouse Physical non-deleted.
- Maksimal satu default receipt dan satu default issue per branch; keduanya boleh
  menunjuk warehouse yang sama.
- Semua tipe warehouse dibuat manual oleh administrator; tidak ada warehouse otomatis.
- Warehouse boleh di-soft-delete. Warehouse yang soft-deleted tidak dapat dipakai pada transaksi baru; histori dan
  stock ledger tetap mereferensikannya.
- Soft delete warehouse Physical terakhir pada branch aktif ditolak.
- `branch_id` tidak dapat diubah setelah warehouse memiliki stock ledger.

### Relasi

- `branch_id → core.branch.id`.
- `manager_user_id → core.user.id`.
- Direferensikan oleh stock ledger, balance, receipt, issue, transfer, reservation,
  stock count, Sales Order fulfillment, dan Purchase Order receipt.

### Hasil review

| No. | Keputusan | Status |
|---:|---|---|
| 1 | Prefix/digit gudang ditentukan admin; kode dibuat otomatis | Terkonfirmasi |
| 2 | Semua tipe gudang tersedia | Terkonfirmasi |
| 3 | Setiap branch wajib memiliki minimal satu Physical warehouse | Terkonfirmasi |
| 4 | Default receipt dan issue boleh sama | Terkonfirmasi |
| 5 | Stok negatif configurable per gudang | Terkonfirmasi |
| 6 | Address wajib; phone/email optional | Terkonfirmasi |
| 7 | Manager optional | Terkonfirmasi |
| 8 | Warehouse tidak dibuat otomatis | Terkonfirmasi |
| 9 | Warehouse menggunakan soft delete | Terkonfirmasi |

## 4. `core.department`

### Tujuan

Menyimpan struktur department untuk scope permission, owner transaksi, approval,
budget, cost allocation, dan reporting. Department tidak menggantikan branch: branch
adalah lokasi organisasi, sedangkan department adalah fungsi kerja.

### Rancangan kolom

| Kolom | Tipe logis | Null | Aturan/keterangan | Status |
|---|---|---:|---|---|
| `id` | UUID | Tidak | Primary key | Usulan |
| `company_id` | UUID | Tidak | FK ke company | Terkonfirmasi |
| `branch_id` | UUID | Ya | Null jika company-wide; terisi jika khusus branch | Terkonfirmasi |
| `parent_department_id` | UUID | Ya | Hierarki department | Terkonfirmasi |
| `code` | varchar(30) | Tidak | Otomatis dari prefix/digit configured administrator | Terkonfirmasi |
| `reference_code` | varchar(100) | Ya | Kode sistem lama | Usulan |
| `name` | varchar(200) | Tidak | Nama department | Usulan |
| `manager_user_id` | UUID | Ya | Kepala department; optional | Terkonfirmasi |
| `internal_note` | text | Ya | Catatan internal | Usulan |
| `is_deleted` | boolean | Tidak | Default false; soft delete | Usulan |
| `deleted_at` | UTC datetime | Ya | Waktu soft delete | Usulan |
| `deleted_by` | UUID | Ya | Pelaku soft delete | Usulan |
| `custom_data` | JSON | Tidak | Default `{}` | Terkonfirmasi |
| `created_at` | UTC datetime | Tidak | Waktu dibuat | Terkonfirmasi |
| `created_by` | UUID | Tidak | Pembuat | Usulan |
| `updated_at` | UTC datetime | Tidak | Waktu perubahan | Terkonfirmasi |
| `updated_by` | UUID | Tidak | Pengubah terakhir | Usulan |
| `row_version` | concurrency token | Tidak | Optimistic concurrency | Terkonfirmasi |

### Tabel pendamping yang diusulkan

`core.user_department(user_id, department_id, is_primary, valid_from, valid_to)`
memungkinkan satu user berada di beberapa department tetapi tetap memiliki satu
department utama pada suatu waktu. **Status: Terkonfirmasi.**

### Constraint dan index

- Primary key `PK_department(id)`.
- Unique filtered index `(company_id, code) WHERE is_deleted = false`.
- Parent wajib berada pada company yang sama dan tidak boleh membentuk cycle.
- Jika `branch_id` terisi, branch wajib milik company yang sama.
- Department yang soft-deleted tidak dapat dipakai pada transaksi/user assignment baru.
- Histori transaksi dan assignment lama tetap dipertahankan.
- Setiap company dan branch aktif wajib memiliki minimal satu department yang tersedia.
- Soft delete department terakhir yang memenuhi kewajiban tersebut ditolak.

### Hasil review

| No. | Keputusan | Status |
|---:|---|---|
| 1 | Mendukung company-wide dan branch-specific department | Terkonfirmasi |
| 2 | Hierarki parent-child diperlukan | Terkonfirmasi |
| 3 | Prefix/digit department ditentukan admin; kode dibuat otomatis | Terkonfirmasi |
| 4 | Manager optional | Terkonfirmasi |
| 5 | Tidak ada mapping default cost center | Terkonfirmasi |
| 6 | User dapat berada di beberapa department dengan satu primary | Terkonfirmasi |
| 7 | Department menggunakan soft delete | Terkonfirmasi |
| 8 | Company/branch wajib memiliki department | Terkonfirmasi |

## 5. `core.user`

### Tujuan

Menyimpan profil dan status akun pengguna. User dibuat dari menu User; tidak ada
self-registration. Authentication mendukung local credential dan Google SSO.

### Rancangan kolom

| Kolom | Tipe logis | Null | Aturan/keterangan | Status |
|---|---|---:|---|---|
| `id` | UUID | Tidak | Primary key | Usulan |
| `username` | varchar(100) | Tidak | Wajib, unik case-insensitive, dapat dipakai login | Terkonfirmasi |
| `email` | varchar(254) | Tidak | Email asli untuk tampilan/pengiriman | Terkonfirmasi |
| `email_canonical` | varchar(254) | Tidak | Hasil normalisasi; unik dan dipakai login/dedup | Terkonfirmasi |
| `full_name` | varchar(200) | Tidak | Nama lengkap dalam satu field | Terkonfirmasi |
| `phone` | varchar(50) | Ya | Nomor telepon | Terkonfirmasi |
| `profile_photo_attachment_id` | UUID | Ya | Foto profil | Terkonfirmasi |
| `default_branch_id` | UUID | Ya | Branch awal; optional | Terkonfirmasi |
| `default_warehouse_id` | UUID | Ya | Warehouse awal; optional dan harus dalam default branch jika keduanya terisi | Terkonfirmasi |
| `preferred_language` | varchar(10) | Ya | Null mengikuti company; dapat dipilih user | Terkonfirmasi |
| `preferred_timezone` | varchar(50) | Ya | IANA timezone; null mengikuti company | Terkonfirmasi |
| `status` | varchar(20) | Tidak | Invited/Active/Locked/Disabled | Terkonfirmasi |
| `is_builtin_admin` | boolean | Tidak | Melindungi akun administrator bawaan | Terkonfirmasi |
| `must_change_password` | boolean | Tidak | Default false; perubahan login pertama tidak wajib | Terkonfirmasi |
| `failed_login_count` | int | Tidak | Counter login gagal | Usulan |
| `lockout_until` | UTC datetime | Ya | Lockout sementara | Usulan |
| `last_login_at` | UTC datetime | Ya | Login berhasil terakhir | Usulan |
| `password_changed_at` | UTC datetime | Ya | Perubahan password terakhir | Usulan |
| `internal_note` | text | Ya | Catatan administrator | Terkonfirmasi |
| `is_deleted` | boolean | Tidak | Soft delete sesuai permission role; built-in admin selalu false | Terkonfirmasi |
| `deleted_at` | UTC datetime | Ya | Waktu soft delete | Usulan |
| `deleted_by` | UUID | Ya | Pelaku soft delete | Usulan |
| `custom_data` | JSON | Tidak | Default `{}` | Terkonfirmasi |
| `created_at` | UTC datetime | Tidak | Waktu dibuat | Terkonfirmasi |
| `created_by` | UUID | Ya | Null hanya untuk bootstrap admin | Usulan |
| `updated_at` | UTC datetime | Tidak | Waktu perubahan | Terkonfirmasi |
| `updated_by` | UUID | Ya | Pengubah terakhir | Usulan |
| `row_version` | concurrency token | Tidak | Optimistic concurrency | Terkonfirmasi |

### Tabel credential pendamping yang diusulkan

`core.user_identity`:

| Kolom | Fungsi |
|---|---|
| `id` | Primary key |
| `user_id` | FK user |
| `provider` | Local/Google |
| `provider_subject` | Google subject ID; null untuk local |
| `provider_email` | Email dari identity provider |
| `password_hash` | Hanya untuk provider Local |
| `is_verified` | Status verifikasi identity |
| `last_used_at` | Terakhir dipakai login |

Satu user wajib dapat memiliki local credential dan Google identity tanpa membuat dua akun.
Token forgot-password disimpan hashed pada tabel terpisah dengan expiry dan one-time use.

### Aturan normalisasi email

Simpan dua bentuk email:

- `email`: input asli yang telah di-trim untuk tampilan dan pengiriman.
- `email_canonical`: bentuk pembanding untuk unique constraint dan login.

Algoritme:

1. Trim whitespace, validasi struktur, lowercase domain dan canonical comparison.
2. Untuk domain `gmail.com` atau `googlemail.com`: lowercase local-part, hapus bagian
   mulai tanda `+`, hapus seluruh titik dari local-part, dan ubah domain menjadi
   `gmail.com`.
3. Untuk domain lain, termasuk Google Workspace custom domain: jangan menghapus titik
   atau alias provider-specific; hanya normalisasi umum yang aman.
4. Google SSO ditautkan menggunakan `provider_subject` yang verified. Email saja tidak
   cukup untuk mengambil alih atau menautkan akun.

Contoh berikut menghasilkan canonical email yang sama:

```text
yuckzzzz.89@gmail.com
yuckzzzz89@gmail.com
y.u.c.k.z.z.z.z.8.9+erp@googlemail.com
→ yuckzzzz89@gmail.com
```

### Constraint dan index

- Unique filtered/normalized index pada `username` dan `email_canonical` untuk user
  non-deleted.
- Unique `(provider, provider_subject)` pada `user_identity`.
- Built-in administrator tidak dapat dihapus dan tidak dapat diubah oleh user lain.
- User yang Disabled/Deleted tidak dapat login dan tidak menjadi assignee baru.
- Default warehouse wajib berada pada default branch dan user harus memiliki scope-nya.
- Delete menggunakan soft delete; histori actor pada audit/transaksi tetap dipertahankan.
- Credential secret tidak pernah ditulis ke audit log.
- Semua datetime autentikasi disimpan UTC. UI mengonversi ke IANA timezone user,
  misalnya `Asia/Jakarta` (WIB), `Asia/Makassar` (WITA), atau `Asia/Jayapura` (WIT).
- Admin dapat mengirim link set-password atau menetapkan password awal.
- Hard delete user tidak pernah diperbolehkan, termasuk untuk administrator.

### Hasil review

| No. | Keputusan | Status |
|---:|---|---|
| 1 | Username dan email wajib serta dapat dipakai login | Terkonfirmasi |
| 2 | Satu user mendukung local login dan Google SSO | Terkonfirmasi |
| 3 | Gmail email memakai provider-aware canonicalization | Terkonfirmasi |
| 4 | Nama menggunakan satu field `full_name` | Terkonfirmasi |
| 5 | Default branch/warehouse optional | Terkonfirmasi |
| 6 | Language/timezone dapat di-override user dan waktu disimpan UTC | Terkonfirmasi |
| 7 | Status Invited/Active/Locked/Disabled cukup | Terkonfirmasi |
| 8 | Setup password mendukung password awal dan email link | Terkonfirmasi |
| 9 | Perubahan password pada login pertama tidak wajib | Terkonfirmasi |
| 10 | Phone, profile photo, dan internal note diperlukan | Terkonfirmasi |
| 11 | Soft delete mengikuti permission role; hard delete user tidak pernah diperbolehkan | Terkonfirmasi |

## 6. `core.role`

### Tujuan

Menyimpan kelompok hak akses yang dapat dibuat administrator dan ditugaskan kepada
user. Role mendefinisikan kemampuan; scope cabang/gudang/department/own/team diterapkan
pada assignment user-role agar satu user dapat memiliki scope berbeda untuk setiap role.

### Rancangan kolom

| Kolom | Tipe logis | Null | Aturan/keterangan | Status |
|---|---|---:|---|---|
| `id` | UUID | Tidak | Primary key | Usulan |
| `code` | varchar(50) | Tidak | Otomatis dari prefix/digit configured administrator | Terkonfirmasi |
| `reference_code` | varchar(100) | Ya | Kode dari sistem lama | Usulan |
| `name` | varchar(150) | Tidak | Nama role | Usulan |
| `description` | text | Ya | Penjelasan fungsi role | Usulan |
| `is_system` | boolean | Tidak | Administrator/Standard User/Guest | Terkonfirmasi |
| `is_default` | boolean | Tidak | Guest menjadi default user baru | Terkonfirmasi |
| `priority` | int | Tidak | Kandidat resolver multi-role/layout | Terbuka |
| `internal_note` | text | Ya | Catatan administrator | Usulan |
| `is_deleted` | boolean | Tidak | Soft delete | Usulan |
| `deleted_at` | UTC datetime | Ya | Waktu soft delete | Usulan |
| `deleted_by` | UUID | Ya | Pelaku soft delete | Usulan |
| `custom_data` | JSON | Tidak | Default `{}` | Terkonfirmasi |
| `created_at` | UTC datetime | Tidak | Waktu dibuat | Terkonfirmasi |
| `created_by` | UUID | Tidak | Pembuat | Usulan |
| `updated_at` | UTC datetime | Tidak | Waktu perubahan | Terkonfirmasi |
| `updated_by` | UUID | Tidak | Pengubah terakhir | Usulan |
| `row_version` | concurrency token | Tidak | Optimistic concurrency | Terkonfirmasi |

### Constraint dan index

- Primary key `PK_role(id)`.
- Unique filtered index `code WHERE is_deleted = false`.
- Maksimal satu role non-deleted dengan `is_default = true` jika default role dipakai.
- Role system tidak dapat dihapus, tetapi permission-nya boleh diubah.
- Role yang soft-deleted tidak dapat ditugaskan; assignment historis tetap tersimpan.
- Role dapat di-clone beserta action/field access-nya.
- Soft delete role langsung mencabut assignment aktif. User yang tidak memiliki role
  aktif lain otomatis diberi Guest.
- Perubahan role dan permission selalu ditulis ke audit trail tanpa approval.

### Relasi

- `core.user_role.role_id → core.role.id`.
- `core.role_action_access.role_id → core.role.id`.
- `core.role_field_access.role_id → core.role.id`.
- Scope assignment akan direview pada `core.user_scope`/`core.user_role_scope`.

### Hasil review header

| Aturan | Keputusan |
|---|---|
| Multi-role | Satu user boleh memiliki beberapa role |
| Inheritance | Tidak digunakan; role berbeda dari jabatan |
| System role | Administrator, Standard User, Guest |
| System permission | Boleh diubah |
| Default role | Guest |
| Clone role | Diperlukan |
| Soft delete | Cabut assignment; pastikan user memiliki Guest |
| Audit/approval | Audit wajib, approval tidak perlu |

### Desain akses 1 — CRUD dan action

Database menggunakan:

```text
core.resource
core.action_definition
core.role_action_access
```

`action_definition` berisi action standar `VIEW`, `CREATE`, `EDIT`, `DELETE` serta
action dinamis seperti `PRINT`, `PROCESS`, `CONVERT`, `APPROVE`, `POST`, atau action
lain. Tampilan mem-pivot action menjadi checkbox:

| Nama | View | Create | Edit | Delete | Print | Process | Convert |
|---|---:|---:|---:|---:|---:|---:|---:|
| Company | ☑ | ☑ | ☑ | ☐ | ☑ | ☐ | ☐ |
| Branch | ☑ | ☑ | ☑ | ☑ | ☑ | ☐ | ☐ |

Action yang tidak berlaku untuk resource tertentu tidak ditampilkan.

### Desain akses 2 — Field access

Database menggunakan:

```text
core.field_definition
core.role_field_access
```

| Field | Table visibility | Table order | Form visibility | Form order | View only |
|---|---:|---:|---:|---:|---:|
| Name | true | 1 | true | 1 | true |
| Address | true | 2 | true | 2 | true |
| Status | true | 3 | true | 3 | false |

Field access diperiksa pada response/query dan command server, bukan hanya UI. Field
yang tidak visible tidak dikirim bila permission melarang; view-only menolak perubahan
melalui UI maupun API.

### Keputusan multi-role

- Action access memakai **allow wins**.
- Field access dan layout mengikuti **primary role**.
- Tepat satu assignment `user_role.is_primary = true` per user aktif.
- Guest hanya diberikan kepada user baru atau user tanpa role aktif.
- Role inheritance tidak digunakan.
- Field form-visible dan view-only tetap tampil read-only pada Create.

## 7. `core.position`

### Tujuan

Menyimpan jabatan organisasi secara terpisah dari Role. Position menggambarkan fungsi
atau kedudukan user dalam department dan dapat dipakai sebagai referensi approver,
atasan, task escalation, dan laporan organisasi. Position tidak memberikan permission.

### Rancangan kolom

| Kolom | Tipe logis | Null | Aturan/keterangan | Status |
|---|---|---:|---|---|
| `id` | UUID | Tidak | Primary key | Usulan |
| `company_id` | UUID | Tidak | FK company | Terkonfirmasi |
| `department_id` | UUID | Ya | Department pemilik; null jika company-wide | Terkonfirmasi |
| `code` | varchar(30) | Tidak | Otomatis dari prefix/digit master sequence | Terkonfirmasi |
| `reference_code` | varchar(100) | Ya | Kode sistem lama | Usulan |
| `name` | varchar(150) | Tidak | Nama jabatan | Usulan |
| `description` | text | Ya | Deskripsi jabatan | Usulan |
| `level` | int | Ya | Level/grade numerik | Terkonfirmasi |
| `is_managerial` | boolean | Tidak | Penanda jabatan manajerial | Terkonfirmasi |
| `internal_note` | text | Ya | Catatan internal | Usulan |
| `is_deleted` | boolean | Tidak | Soft delete | Usulan |
| `deleted_at` | UTC datetime | Ya | Waktu soft delete | Usulan |
| `deleted_by` | UUID | Ya | Pelaku soft delete | Usulan |
| `custom_data` | JSON | Tidak | Default `{}` | Terkonfirmasi |
| `created_at` | UTC datetime | Tidak | Waktu dibuat | Terkonfirmasi |
| `created_by` | UUID | Tidak | Pembuat | Usulan |
| `updated_at` | UTC datetime | Tidak | Waktu perubahan | Terkonfirmasi |
| `updated_by` | UUID | Tidak | Pengubah terakhir | Usulan |
| `row_version` | concurrency token | Tidak | Optimistic concurrency | Terkonfirmasi |

### Tabel pendamping

`core.user_position`:

| Kolom | Fungsi |
|---|---|
| `id` | Primary key |
| `user_id` | User pemegang jabatan |
| `position_id` | Jabatan |
| `department_id` | Department assignment |
| `is_primary` | Jabatan utama user |
| `valid_from` | Mulai berlaku |
| `valid_to` | Akhir berlaku; default `9999-12-31` |
| `is_primary` | Default acting position user |

`core.position_parent`:

| Kolom | Fungsi |
|---|---|
| `child_position_id` | Position bawahan |
| `parent_position_id` | Position atasan |
| `valid_from` | Mulai berlaku relasi |
| `valid_to` | Default `9999-12-31` |

### Constraint dan index

- Unique active `code` dalam company.
- Relasi many-to-many pada `position_parent` tidak boleh membentuk cycle.
- Position tidak memiliki relasi ke role/permission.
- Assignment dengan `valid_to` lampau tetap disimpan sebagai histori.
- Position soft-deleted tidak dapat dipakai assignment baru; histori tetap tersedia.
- User dapat memilih acting position hanya dari assignment yang aktif pada tanggal saat
  itu. Approval menyimpan snapshot `acted_as_position_id`.

### Hasil review sementara

| Aturan | Keputusan |
|---|---|
| Scope | Company-wide dan department-specific |
| Hierarki | Satu position dapat memiliki beberapa parent |
| User assignment | Multi-position dengan satu primary; acting position dapat dipilih |
| Level/managerial | Keduanya diperlukan |
| Masa berlaku | `valid_from`/`valid_to`; default valid-to `9999-12-31` |
| Hubungan Role | Tidak ada |
| Delete | Soft delete diperbolehkan |

### Keputusan final

- Acting position terakhir disimpan sebagai default pilihan user berikutnya.
- Default hanya digunakan jika assignment position masih aktif.
- Semua parent position setara dan tidak memiliki priority.
- Approval salah satu parent cukup menyelesaikan step; request parent lain ditutup.

## 8. `core.resource`

### Tujuan

Mendefinisikan objek yang muncul sebagai baris pada matrix permission, misalnya Company,
Branch, Product, Quotation, Purchase Order, Invoice, report, atau configuration page.
Resource adalah metadata aplikasi dan bukan master bisnis.

### Rancangan kolom

| Kolom | Tipe logis | Null | Aturan/keterangan | Status |
|---|---|---:|---|---|
| `id` | UUID | Tidak | Primary key | Usulan |
| `module_code` | varchar(50) | Tidak | CORE/MDM/CRM/SALES/PROC/INV/FIN/RPT/CFG | Usulan |
| `code` | varchar(100) | Tidak | Stable key, contoh `COMPANY`, `BRANCH`, `QUOTATION` | Usulan |
| `name` | varchar(150) | Tidak | Label; dapat diubah administrator | Terkonfirmasi |
| `resource_type` | varchar(30) | Tidak | Master/Transaction/Report/Configuration/System | Terkonfirmasi |
| `parent_resource_id` | UUID | Ya | Group/submenu hierarchy | Terkonfirmasi |
| `route` | varchar(300) | Ya | Stable route UI; tidak dapat diubah administrator | Terkonfirmasi |
| `api_resource` | varchar(200) | Ya | Stable API authorization key | Terkonfirmasi |
| `icon_key` | varchar(100) | Ya | Icon menu; dapat diubah administrator | Terkonfirmasi |
| `menu_order` | int | Tidak | Urutan menu; dapat diubah administrator | Terkonfirmasi |
| `is_menu_visible` | boolean | Tidak | Mendukung API-only resource | Terkonfirmasi |
| `is_system` | boolean | Tidak | Metadata bawaan vendor | Terkonfirmasi |
| `is_active` | boolean | Tidak | Disable UI dan API | Terkonfirmasi |
| `created_at` | UTC datetime | Tidak | Waktu dibuat | Usulan |
| `created_by` | UUID | Ya | Null untuk seed vendor | Usulan |
| `updated_at` | UTC datetime | Tidak | Waktu perubahan | Usulan |
| `updated_by` | UUID | Ya | Pengubah terakhir | Usulan |
| `row_version` | concurrency token | Tidak | Optimistic concurrency | Terkonfirmasi |

### Constraint dan index

- `code` unik global dan tidak berubah setelah digunakan pada policy/audit.
- Parent tidak boleh membentuk cycle.
- `module_code`, `code`, dan `api_resource` memakai stable machine key, bukan nomor
  master sequence.
- Resource system tidak di-hard-delete. Inactive resource tidak muncul di menu/matrix
  assignment baru, tetapi histori permission tetap tersedia.
- Authorization UI dan API menggunakan `code` yang sama agar tidak terjadi perbedaan akses.

### Relasi

- Satu resource memiliki banyak `core.action_definition`.
- Satu resource memiliki banyak `core.field_definition`.
- `parent_resource_id → core.resource.id` untuk menu/group hierarchy.

### Hasil review

- Mencakup semua menu, master, transaksi, report, configuration, system, dan API-only.
- `module_code` cukup; tidak membuat tabel Module terpisah saat ini.
- Code, route, dan API key dibuat vendor melalui migration/seed dan immutable.
- Parent-child resource digunakan untuk menu/group hierarchy.
- Administrator dapat mengubah label, icon, menu order, dan status aktif.
- Disable resource memblokir UI serta API.
- Administrator otomatis mendapat action access penuh untuk resource baru.
- Standard User, Guest, dan custom role default tidak mendapat akses resource baru.
- Resource tidak di-hard-delete.

## 9. `core.action_definition`

### Tujuan

Mendefinisikan action yang tersedia pada setiap resource. Action menjadi kolom dinamis
pada matrix CRUD dan Action Role. Hanya action yang relevan untuk resource tersebut
yang dibuat.

Contoh:

```text
COMPANY: VIEW, CREATE, EDIT, DELETE, PRINT
QUOTATION: VIEW, CREATE, EDIT, DELETE, PRINT, SUBMIT, APPROVE, CONVERT
INVOICE: VIEW, CREATE, EDIT, DELETE, PRINT, APPROVE, POST, CANCEL
```

### Rancangan kolom

| Kolom | Tipe logis | Null | Aturan/keterangan | Status |
|---|---|---:|---|---|
| `id` | UUID | Tidak | Primary key | Usulan |
| `resource_id` | UUID | Tidak | FK resource | Terkonfirmasi |
| `code` | varchar(80) | Tidak | Stable key: VIEW/CREATE/EDIT/PRINT/dll. | Usulan |
| `name` | varchar(150) | Tidak | Label action pada matrix/button | Usulan |
| `action_type` | varchar(30) | Tidak | CRUD/Workflow/Output/Process/Integration | Usulan |
| `display_order` | int | Tidak | Urutan kolom/action | Usulan |
| `icon_key` | varchar(100) | Ya | Icon tombol | Usulan |
| `is_bulk_action` | boolean | Tidak | Dapat dijalankan untuk banyak record | Usulan |
| `is_destructive` | boolean | Tidak | Action berisiko mengubah/membatalkan data | Usulan |
| `requires_confirmation` | boolean | Tidak | UI wajib confirmation dialog | Usulan |
| `requires_reason` | boolean | Tidak | User wajib memberi alasan | Usulan |
| `is_system` | boolean | Tidak | Action bawaan vendor | Usulan |
| `is_active` | boolean | Tidak | Disable action di UI dan API | Usulan |
| `created_at` | UTC datetime | Tidak | Waktu dibuat | Usulan |
| `created_by` | UUID | Ya | Null untuk seed vendor | Usulan |
| `updated_at` | UTC datetime | Tidak | Waktu perubahan | Usulan |
| `updated_by` | UUID | Ya | Pengubah terakhir | Usulan |
| `row_version` | concurrency token | Tidak | Optimistic concurrency | Terkonfirmasi |

### Constraint dan perilaku

- Unique `(resource_id, code)`.
- Action code dan resource tidak dapat diubah setelah digunakan pada role/audit.
- Action baru dibuat melalui migration/seed vendor.
- Administrator role otomatis mendapat access; role lain default deny.
- Administrator dapat mengubah label, icon, order, confirmation/reason flag, dan active.
- Action inactive ditolak pada UI dan API.
- Availability berdasarkan status dokumen tetap divalidasi business/workflow rule;
  memiliki permission tidak berarti action selalu valid pada setiap status.
- Setiap resource selalu mempunyai CRUD dasar: VIEW, CREATE, EDIT, dan DELETE.
- Action tambahan mengikuti kebutuhan resource pada versi aplikasi.

### Hasil review

- CRUD dasar selalu tersedia; action lainnya mengikuti aplikasi.
- Action hanya ditambah melalui update aplikasi.
- Administrator dapat mengubah presentation/confirmation metadata, bukan code/resource.
- Bulk action diperlukan.
- Destructive, confirmation, dan required reason diperlukan.
- Action baru auto-grant ke Administrator; role lain default deny.
- Action inactive ditolak UI dan API.

## 10. `core.role_action_access`

### Tujuan

Menyimpan nilai checkbox CRUD/action untuk kombinasi Role dan Action. UI melakukan
pivot berdasarkan Resource sehingga user melihat satu baris per Resource dan satu
kolom per Action.

### Rancangan kolom

| Kolom | Tipe logis | Null | Aturan/keterangan | Status |
|---|---|---:|---|---|
| `id` | UUID | Tidak | Primary key | Usulan |
| `role_id` | UUID | Tidak | FK Role | Terkonfirmasi |
| `action_definition_id` | UUID | Tidak | FK Action | Terkonfirmasi |
| `is_allowed` | boolean | Tidak | Nilai checkbox; default false | Usulan |
| `created_at` | UTC datetime | Tidak | Waktu row dibuat | Usulan |
| `created_by` | UUID | Tidak | Pembuat | Usulan |
| `updated_at` | UTC datetime | Tidak | Perubahan terakhir | Usulan |
| `updated_by` | UUID | Tidak | Pengubah terakhir | Usulan |
| `row_version` | concurrency token | Tidak | Mencegah overwrite matrix bersamaan | Terkonfirmasi |

### Constraint dan perilaku

- Unique `(role_id, action_definition_id)`.
- Hanya row true yang disimpan; missing row berarti tidak memiliki akses.
- Effective action untuk multi-role memakai allow-wins: cukup satu role memiliki
  `is_allowed = true`.
- Action/resource inactive selalu ditolak walaupun checkbox true.
- Administrator role mendapat true otomatis saat resource/action baru dirilis.
- Role lain mendapat false/default deny.
- Save matrix dilakukan dalam satu database transaction dan menulis audit before/after.
- Tidak menggunakan soft delete; checkbox diubah menjadi false dan histori ada di audit.
- Uncheck menghapus row access, bukan menyimpan false.
- Save berlaku langsung dan menaikkan security/session version user terdampak sehingga
  mereka wajib login ulang.
- Built-in administrator selalu bypass matrix; bypass tetap diaudit.
- UI mendukung Select All per resource, per action, dan seluruh matrix.
- Tidak ada export/import matrix; Clone Role menyalin action/field access.

### Hasil review

- Hanya row true; missing row berarti false.
- Berlaku langsung setelah Save.
- User terkait wajib login ulang.
- Built-in administrator bypass permission.
- Select All baris/kolom/seluruh matrix diperlukan.
- Export/import tidak perlu; gunakan Clone Role.

## 11. `core.field_definition`

### Tujuan

Mendaftarkan semua field yang dapat diatur pada Access Field untuk setiap Resource.
Field standard diregistrasikan vendor melalui migration/seed. Custom field otomatis
diregistrasikan ketika versi custom field dipublish.

### Rancangan kolom

| Kolom | Tipe logis | Null | Aturan/keterangan | Status |
|---|---|---:|---|---|
| `id` | UUID | Tidak | Primary key | Usulan |
| `resource_id` | UUID | Tidak | FK Resource | Terkonfirmasi |
| `field_key` | varchar(150) | Tidak | Stable key/property path | Usulan |
| `name` | varchar(150) | Tidak | Label default field | Usulan |
| `data_type` | varchar(30) | Tidak | Text/Number/Date/DateTime/Boolean/Select/Reference/Attachment | Usulan |
| `number_precision` | int | Ya | Total digit untuk Number/Decimal | Terkonfirmasi |
| `number_scale` | int | Ya | Digit pecahan untuk Number/Decimal | Terkonfirmasi |
| `default_value` | text/JSON | Ya | Nilai default literal | Terkonfirmasi |
| `default_expression` | varchar(300) | Ya | Default terkontrol seperti current date/user | Terkonfirmasi |
| `custom_field_definition_id` | UUID | Ya | Terisi untuk custom field | Usulan |
| `is_system` | boolean | Tidak | Field bawaan aplikasi | Usulan |
| `is_required_system` | boolean | Tidak | Field wajib; boleh hidden hanya jika ada default | Terkonfirmasi |
| `supports_table` | boolean | Tidak | Dapat ditampilkan pada list/table | Usulan |
| `supports_form` | boolean | Tidak | Dapat ditampilkan pada form | Usulan |
| `is_sortable` | boolean | Tidak | Mendukung sorting | Usulan |
| `is_filterable` | boolean | Tidak | Mendukung filter | Usulan |
| `is_searchable` | boolean | Tidak | Masuk pencarian | Usulan |
| `is_exportable` | boolean | Tidak | Dapat diekspor jika role mengizinkan | Usulan |
| `is_sensitive` | boolean | Tidak | Field perlu masking/control tambahan | Usulan |
| `default_table_visible` | boolean | Tidak | Default role baru | Usulan |
| `default_table_order` | int | Tidak | Urutan default list | Usulan |
| `default_form_visible` | boolean | Tidak | Default role baru | Usulan |
| `default_form_order` | int | Tidak | Urutan default form | Usulan |
| `default_read_only` | boolean | Tidak | Default mode field | Usulan |
| `is_active` | boolean | Tidak | Inactive tidak tersedia pada role baru | Usulan |
| `created_at` | UTC datetime | Tidak | Waktu dibuat | Usulan |
| `created_by` | UUID | Ya | Null untuk seed vendor | Usulan |
| `updated_at` | UTC datetime | Tidak | Waktu perubahan | Usulan |
| `updated_by` | UUID | Ya | Pengubah terakhir | Usulan |
| `row_version` | concurrency token | Tidak | Optimistic concurrency | Terkonfirmasi |

### Constraint dan perilaku

- Unique `(resource_id, field_key)`.
- Field key/resource system immutable setelah digunakan.
- Core field dibuat hanya melalui update aplikasi.
- Custom field dibuat melalui configuration engine dan otomatis masuk registry ini.
- Required system field boleh disembunyikan hanya jika effective default value/expression
  tersedia; konfigurasi role ditolak bila syarat ini tidak terpenuhi.
- Field inactive tidak muncul pada matrix baru tetapi histori access tetap tersedia.
- Built-in Administrator dapat mengakses semua field; sensitive field tetap mengikuti
  masking rules yang berlaku.

### Hasil review

- Seluruh standard/custom field muncul pada Access Field.
- Standard field hanya dari vendor; custom field masuk setelah Publish.
- Number mendukung decimal dengan configurable precision/scale.
- Administrator dapat mengubah label, bukan key/type.
- Sort/filter/search/export metadata diperlukan.
- Sensitive flag/masking diperlukan.
- Field baru: Administrator visible/editable, role lain hidden.
- Required field boleh hidden bila memiliki default.
- Inactive field menolak input baru; data lama tetap tersedia bagi user berizin.

## 12. `core.role_field_access`

### Tujuan

Menyimpan konfigurasi Access Field untuk kombinasi Role dan Field. Karena field access
dan layout mengikuti primary role, hanya assignment primary role yang dipakai untuk
menghasilkan tampilan dan command field user.

### Rancangan kolom

| Kolom | Tipe logis | Null | Aturan/keterangan | Status |
|---|---|---:|---|---|
| `id` | UUID | Tidak | Primary key | Usulan |
| `role_id` | UUID | Tidak | FK Role | Terkonfirmasi |
| `field_definition_id` | UUID | Tidak | FK Field | Terkonfirmasi |
| `table_visible` | boolean | Tidak | Tampil pada list/table | Terkonfirmasi |
| `table_order` | int | Tidak | 0 jika hidden; mulai 1 jika visible | Terkonfirmasi |
| `form_visible` | boolean | Tidak | Tampil pada form/detail | Terkonfirmasi |
| `form_order` | int | Tidak | 0 jika hidden; mulai 1 jika visible | Terkonfirmasi |
| `is_read_only` | boolean | Tidak | View-only pada Create/Edit dan API write | Terkonfirmasi |
| `can_view_unmasked` | boolean | Tidak | Default false; melihat nilai sensitif asli | Terkonfirmasi |
| `created_at` | UTC datetime | Tidak | Waktu dibuat | Usulan |
| `created_by` | UUID | Tidak | Pembuat | Usulan |
| `updated_at` | UTC datetime | Tidak | Perubahan terakhir | Usulan |
| `updated_by` | UUID | Tidak | Pengubah terakhir | Usulan |
| `row_version` | concurrency token | Tidak | Mencegah overwrite bersamaan | Terkonfirmasi |

### Constraint dan perilaku

- Unique `(role_id, field_definition_id)`.
- Missing row berarti field hidden untuk non-built-in Administrator.
- `table_order = 0` jika table hidden; `form_order = 0` jika form hidden.
- Visible order harus positif dan dinormalisasi agar tidak duplikat dalam resource/role.
- Primary role menjadi satu-satunya sumber field visibility/order/read-only.
- View-only menolak write dari UI dan API. Pada Create field tetap tampil dengan default.
- Required hidden field wajib memiliki effective default.
- Field inactive selalu ditolak untuk write.
- Save berlaku langsung, diaudit, dan user dengan role terkait wajib login ulang.
- Clone Role menyalin seluruh row field access.
- Drag-and-drop menormalkan visible order menjadi 1,2,3,... secara atomik.
- Table/form order wajib unik dalam satu Role + Resource.
- Export hanya memuat field `table_visible = true` dan field definition exportable.
- Sensitive field default masked. `can_view_unmasked = true` membuka nilai asli;
  built-in Administrator selalu bypass dan aktivitas unmask diaudit.
- UI mendukung Select All visibility dan view-only per resource.

### Hasil review

- Missing row hidden.
- Drag-and-drop dengan normalized order.
- Export hanya field table-visible + exportable.
- Tambahkan View Unmasked; default masked; built-in Administrator bypass.
- Select All visibility/view-only diperlukan.
- Table/Form order unik per Role + Resource.

## 13. `core.user_role`

### Tujuan

Menyimpan assignment banyak Role ke satu User. Tepat satu assignment aktif menjadi
primary role dan menentukan field layout/access. Action access tetap merupakan union
allow-wins dari seluruh role aktif.

### Rancangan kolom

| Kolom | Tipe logis | Null | Aturan/keterangan | Status |
|---|---|---:|---|---|
| `id` | UUID | Tidak | Primary key | Usulan |
| `user_id` | UUID | Tidak | FK User | Terkonfirmasi |
| `role_id` | UUID | Tidak | FK Role | Terkonfirmasi |
| `is_primary` | boolean | Tidak | Tepat satu pada assignment aktif | Terkonfirmasi |
| `assignment_source` | varchar(20) | Tidak | Manual/AutoGuest/CloneSetup | Usulan |
| `valid_from` | UTC datetime | Tidak | Mulai assignment | Usulan |
| `valid_to` | UTC datetime | Tidak | Default `9999-12-31` | Usulan |
| `assigned_at` | UTC datetime | Tidak | Waktu assignment dibuat | Usulan |
| `assigned_by` | UUID | Ya | Null untuk bootstrap/AutoGuest | Usulan |
| `revoked_at` | UTC datetime | Ya | Waktu dicabut lebih awal | Usulan |
| `revoked_by` | UUID | Ya | User yang mencabut | Usulan |
| `revoke_reason` | text | Ya | Alasan pencabutan; optional | Terkonfirmasi |
| `row_version` | concurrency token | Tidak | Optimistic concurrency | Terkonfirmasi |

### Constraint dan perilaku

- Satu user dapat memiliki banyak role aktif.
- Unique active `(user_id, role_id)`.
- Tepat satu `is_primary = true` untuk user yang memiliki role aktif.
- Action access adalah union allow-wins seluruh role aktif.
- Field access/layout hanya dari primary role.
- Guest otomatis diberikan saat user dibuat atau tidak memiliki role aktif lain.
- Ketika role non-Guest diberikan, assignment AutoGuest dicabut.
- Assignment tidak di-hard-delete; pencabutan mengisi revoked/valid-to untuk histori.
- Perubahan assignment/expiry menaikkan security version dan mewajibkan login ulang.
- User dapat mengubah primary role sendiri. Perubahan primary me-refresh security context
  dan layout tanpa meminta password ulang serta tetap diaudit.

### Hasil review

- `valid_from/valid_to` wajib; default valid-to `9999-12-31`.
- Assignment/revoke oleh administrator tanpa approval.
- Guest otomatis dikelola.
- User boleh memilih primary role sendiri.
- Revoke reason tidak wajib.
- Role expired otomatis tidak berlaku dan user wajib login ulang.
- Histori assignment tidak pernah di-hard-delete.

## 14. `core.user_role_scope_policy` dan `core.user_role_scope_value`

### Tujuan

Membatasi data yang dapat diakses oleh satu assignment User–Role. Scope ditempatkan pada
assignment, bukan langsung pada User atau Role, sehingga user yang sama dapat menjadi
Sales untuk Branch A dan Warehouse Operator untuk Branch B.

### `core.user_role_scope_policy`

| Kolom | Tipe logis | Null | Aturan/keterangan | Status |
|---|---|---:|---|---|
| `id` | UUID | Tidak | Primary key | Usulan |
| `user_role_id` | UUID | Tidak | FK assignment User–Role | Terkonfirmasi |
| `dimension_type` | varchar(30) | Tidak | BRANCH/WAREHOUSE/DEPARTMENT/OWNERSHIP | Usulan |
| `scope_mode` | varchar(20) | Tidak | NONE/ALL/SELECTED/OWN/TEAM | Usulan |
| `created_at` | UTC datetime | Tidak | Waktu dibuat | Usulan |
| `created_by` | UUID | Tidak | Pembuat | Usulan |
| `updated_at` | UTC datetime | Tidak | Perubahan terakhir | Usulan |
| `updated_by` | UUID | Tidak | Pengubah terakhir | Usulan |
| `row_version` | concurrency token | Tidak | Optimistic concurrency | Terkonfirmasi |

### `core.user_role_scope_value`

| Kolom | Tipe logis | Null | Aturan/keterangan | Status |
|---|---|---:|---|---|
| `id` | UUID | Tidak | Primary key | Usulan |
| `scope_policy_id` | UUID | Tidak | FK policy | Terkonfirmasi |
| `scope_id` | UUID | Tidak | ID Branch/Warehouse/Department terpilih | Usulan |
| `created_at` | UTC datetime | Tidak | Waktu dipilih | Usulan |
| `created_by` | UUID | Tidak | Pemilih | Usulan |

### Perilaku yang diusulkan

- `ALL`: seluruh nilai dimension.
- `SELECTED`: hanya ID pada scope value.
- `OWN`: record dengan owner user tersebut.
- `TEAM`: record milik anggota team user.
- `NONE`: tidak ada akses pada dimension tersebut.
- Effective data access dari beberapa role menggunakan union/allow-wins.
- Built-in Administrator bypass scope.
- Resource menentukan dimension apa yang relevan; resource global seperti Company tidak
  memerlukan seluruh dimension.
- Perubahan scope mewajibkan login ulang dan diaudit.
- Branch SELECTED dengan Warehouse policy tidak terisi memberikan seluruh warehouse
  anak dari branch tersebut.
- User dapat memilih current Branch/Warehouse dari effective scope untuk konteks/filter
  kerja tanpa mengubah permission.
- Negative/exclusion scope tidak digunakan.

### Hasil review

- Scope per assignment User–Role.
- Dimension Branch/Warehouse/Department/Ownership cukup.
- Mode NONE/ALL/SELECTED/OWN/TEAM cukup.
- Warehouse mewarisi selected Branch jika tidak diatur khusus.
- Multi-role scope menggunakan union.
- Assignment baru NONE; Administrator ALL.
- User dapat memilih current Branch/Warehouse dalam effective scope.
- Exclusion tidak diperlukan.

## 18. `core.attachment_object`, `core.attachment`, dan `core.attachment_link`

### Tujuan

`core.attachment_object` menyimpan objek fisik terenkripsi dan memungkinkan deduplikasi.
`core.attachment` menyimpan identitas file logis yang dilihat user. `core.attachment_link`
menghubungkan file logis ke record/field bisnis. Pemisahan ini memungkinkan satu record
atau satu attachment field memiliki beberapa file, tanpa membuat penghapusan satu
attachment merusak attachment lain yang memakai objek fisik identik.

### `core.attachment_object`

| Kolom | Tipe logis | Null | Aturan/keterangan | Status |
|---|---|---:|---|---|
| `id` | UUID | Tidak | Primary key | Terkonfirmasi |
| `storage_provider` | varchar(30) | Tidak | Provider dari konfigurasi aplikasi aktif, bukan pilihan saat upload | Terkonfirmasi |
| `storage_key` | varchar(500) | Tidak | Lokasi internal random; tidak diekspos langsung | Terkonfirmasi |
| `size_bytes` | bigint | Tidak | Maksimum tetap 25 MB per file | Terkonfirmasi |
| `sha256_hash` | char(64) | Tidak | Deteksi file identik dan integrity check | Terkonfirmasi |
| `detected_mime_type` | varchar(150) | Tidak | MIME berdasarkan signature server | Terkonfirmasi |
| `malware_scan_status` | varchar(20) | Tidak | Pending/Clean/Infected/Failed | Terkonfirmasi |
| `malware_scanned_at` | UTC datetime | Ya | Waktu hasil scan terakhir | Terkonfirmasi |
| `encryption_key_ref` | varchar(200) | Ya | Referensi key untuk encryption at rest | Terkonfirmasi |
| `created_at` | UTC datetime | Tidak | Waktu objek disimpan | Terkonfirmasi |
| `purged_at` | UTC datetime | Ya | Terisi bila objek fisik telah dipurge | Terkonfirmasi |
| `row_version` | concurrency token | Tidak | Optimistic concurrency | Terkonfirmasi |

### `core.attachment`

| Kolom | Tipe logis | Null | Aturan/keterangan | Status |
|---|---|---:|---|---|
| `id` | UUID | Tidak | Primary key | Terkonfirmasi |
| `attachment_object_id` | UUID | Tidak | FK objek fisik; beberapa attachment boleh memakai objek yang sama | Terkonfirmasi |
| `original_file_name` | varchar(255) | Tidak | Nama upload yang telah disanitasi | Terkonfirmasi |
| `file_extension` | varchar(20) | Tidak | Lowercase extension yang telah divalidasi | Terkonfirmasi |
| `uploaded_at` | UTC datetime | Tidak | Waktu upload | Terkonfirmasi |
| `uploaded_by` | UUID | Tidak | User uploader | Terkonfirmasi |
| `is_deleted` | boolean | Tidak | Soft delete file logis | Terkonfirmasi |
| `deleted_at` | UTC datetime | Ya | Waktu delete | Terkonfirmasi |
| `deleted_by` | UUID | Ya | Pelaku delete | Terkonfirmasi |
| `purge_eligible_at` | UTC datetime | Ya | Waktu paling awal Administrator boleh physical purge setelah retention | Terkonfirmasi |
| `row_version` | concurrency token | Tidak | Optimistic concurrency | Terkonfirmasi |

### `core.attachment_link`

| Kolom | Tipe logis | Null | Aturan/keterangan | Status |
|---|---|---:|---|---|
| `id` | UUID | Tidak | Primary key | Terkonfirmasi |
| `attachment_id` | UUID | Tidak | FK attachment | Terkonfirmasi |
| `resource_id` | UUID | Tidak | Jenis parent entity | Terkonfirmasi |
| `entity_id` | UUID | Tidak | ID record parent | Terkonfirmasi |
| `field_definition_id` | UUID | Ya | Terisi bila berasal dari attachment custom field | Terkonfirmasi |
| `category` | varchar(50) | Ya | Contract/Tax/Photo/Supporting/dll. | Terkonfirmasi |
| `display_name` | varchar(255) | Ya | Nama tampilan | Terkonfirmasi |
| `sort_order` | int | Tidak | Urutan attachment | Terkonfirmasi |
| `is_internal` | boolean | Tidak | Tidak masuk print/share eksternal | Terkonfirmasi |
| `created_at` | UTC datetime | Tidak | Waktu link dibuat | Terkonfirmasi |
| `created_by` | UUID | Tidak | Pembuat link | Terkonfirmasi |

### Constraint dan keamanan

- Whitelist awal: PDF, Microsoft Office, gambar, text/CSV, dan ZIP.
- Batas maksimum tetap 25 MB per file dan tidak dapat diubah per jenis file.
- Provider penyimpanan mengikuti konfigurasi aplikasi saat upload; user tidak memilih
  local/on-premise atau object storage/cloud pada form upload.
- File tidak dapat diunduh melalui public storage URL; request melewati authorization.
- Permission parent Resource, data scope, dan field access diperiksa saat download.
- File hanya dapat diakses setelah malware scan berstatus Clean; Pending, Failed, atau
  Infected dikarantina.
- Extension, MIME signature, ukuran, dan malware scan semuanya divalidasi.
- Seluruh upload, download, soft delete, dan physical purge dicatat dalam audit.
- Storage key random dan tidak memakai original file name.
- File encrypted at rest dan transport memakai TLS.
- Unique candidate objek fisik adalah `(sha256_hash, size_bytes)` dan MIME/signature tetap
  diverifikasi sebelum memakai objek yang sudah ada.
- Physical purge hanya boleh dilakukan authorized Administrator setelah retention, dan
  objek fisik hanya boleh dihapus bila tidak ada attachment aktif maupun attachment dalam
  retention yang masih mereferensikannya.
- Replacement/versioning file tidak digunakan. User mengunggah attachment baru bila file
  perlu diganti; histori perubahan tetap terlihat dari audit.

### Hasil review

- PDF, Microsoft Office, gambar, text/CSV, dan ZIP diperbolehkan.
- Satu record atau attachment field dapat memiliki banyak file.
- Replacement/versioning tidak diperlukan.
- Storage mengikuti konfigurasi aplikasi, bukan pilihan pada upload.
- File dikarantina sampai malware scan Clean.
- SHA-256 digunakan untuk deteksi dan file identik boleh berbagi objek fisik.
- Permission mengikuti parent dan seluruh download diaudit.
- Administrator boleh physical purge setelah retention dan pemeriksaan reference.
- Batas tetap 25 MB per file, tidak configurable per jenis file.
- `is_internal` diperlukan untuk mengecualikan file dari print/share eksternal.

## 19. `mdm.business_partner`

### Tujuan

`mdm.business_partner` menjadi satu master identitas untuk pelanggan, supplier, atau
keduanya. Keberadaan `mdm.customer_profile` dan `mdm.supplier_profile` menentukan fungsi
bisnis partner tanpa menggunakan role akses maupun tabel klasifikasi tambahan.

### `mdm.business_partner`

| Kolom | Tipe logis | Null | Aturan/keterangan | Status |
|---|---|---:|---|---|
| `id` | UUID | Tidak | Primary key | Terkonfirmasi |
| `code` | varchar(50) | Tidak | Kode master generated dari konfigurasi | Terkonfirmasi |
| `reference_code` | varchar(100) | Ya | Kode lama/customer reference; tidak harus unik | Terkonfirmasi |
| `legal_name` | varchar(200) | Tidak | Nama legal partner | Terkonfirmasi |
| `display_name` | varchar(200) | Tidak | Nama yang tampil di transaksi | Terkonfirmasi |
| `partner_kind` | varchar(20) | Tidak | Company/Individual/Government | Terkonfirmasi |
| `tax_id` | varchar(30) | Tidak | NPWP asli untuk tampilan/dokumen | Terkonfirmasi |
| `tax_id_normalized` | varchar(30) | Tidak | Hanya digit; diindeks tetapi tidak unique | Terkonfirmasi |
| `identity_no` | varchar(50) | Ya | NIK/passport/identitas lain untuk individual | Terkonfirmasi |
| `email` | varchar(254) | Ya | Email utama | Terkonfirmasi |
| `phone` | varchar(50) | Ya | Telepon utama | Terkonfirmasi |
| `website` | varchar(255) | Ya | Situs partner | Terkonfirmasi |
| `language_code` | varchar(10) | Ya | Bahasa komunikasi/dokumen | Terkonfirmasi |
| `status` | varchar(20) | Tidak | Active/Inactive pada identitas bersama | Terkonfirmasi |
| `merged_into_partner_id` | UUID | Ya | Target kanonis bila partner sumber di-merge | Terkonfirmasi |
| `merged_at` | UTC datetime | Ya | Waktu merge | Terkonfirmasi |
| `merged_by` | UUID | Ya | Pelaku merge | Terkonfirmasi |
| `internal_note` | text | Ya | Catatan internal | Terkonfirmasi |
| `custom_data` | JSON | Tidak | Default `{}` | Terkonfirmasi |
| `is_deleted` | boolean | Tidak | Soft delete | Terkonfirmasi |
| `deleted_at` | UTC datetime | Ya | Waktu soft delete | Terkonfirmasi |
| `deleted_by` | UUID | Ya | Pelaku soft delete | Terkonfirmasi |
| `created_at` | UTC datetime | Tidak | Audit create | Terkonfirmasi |
| `created_by` | UUID | Tidak | Pembuat | Terkonfirmasi |
| `updated_at` | UTC datetime | Tidak | Audit update | Terkonfirmasi |
| `updated_by` | UUID | Tidak | Pengubah terakhir | Terkonfirmasi |
| `row_version` | concurrency token | Tidak | Optimistic concurrency | Terkonfirmasi |

### Constraint awal

- `code` berasal dari satu rangkaian kode Business Partner, unik, dan tidak pernah dipakai
  ulang, termasuk setelah soft delete.
- Satu partner dapat sekaligus Customer dan Supplier dengan satu code dan identitas.
  Fungsi tersebut ditentukan oleh profile yang tersedia, bukan role akses.
- NPWP wajib diisi tetapi tidak unique. Bila `tax_id_normalized` sudah digunakan, UI
  menampilkan warning dan daftar account code yang memakai NPWP tersebut tanpa memblokir Save.
- Pemblokiran dilakukan per profile: Customer Blocked tidak otomatis memblokir Supplier,
  dan sebaliknya. Pembuatan profile tidak memerlukan approval tetapi tetap diaudit.
- Partner boleh di-soft-delete walaupun memiliki saldo atau transaksi belum selesai.
  Partner tidak dapat dipilih untuk transaksi baru, tetapi settlement, return, closing,
  dan penyelesaian transaksi lama tetap dapat dilakukan oleh user berizin.
- Merge adalah operasi terkontrol dan diaudit. Source diarahkan ke target kanonis, tidak
  dapat dipilih lagi, lalu di-soft-delete. Referensi operasional dipindahkan secara atomik;
  snapshot nama, NPWP, alamat, dan nomor partner pada dokumen yang sudah terbit tidak diubah.
- Partner dan histori merge tidak pernah di-hard-delete.

### Hasil review

- Partner mendukung Company, Individual, dan Government.
- Customer dan Supplier memakai satu sequence, code, dan identitas Business Partner.
- Legal name dan display name dipisahkan.
- NPWP wajib, tidak unique, dan duplikat menghasilkan warning berisi account terkait.
- Status Active/Blocked/Inactive berlaku terpisah pada Customer/Supplier profile.
- Tidak ada `mdm.business_partner_role`; keberadaan profile menentukan fungsi partner.
- Duplicate partner dapat di-merge secara terkontrol dan diaudit.
- Soft delete diperbolehkan walaupun masih ada saldo/transaksi berjalan.

## 20. `mdm.customer_profile`

### Tujuan

Menyimpan atribut yang hanya berlaku ketika Business Partner digunakan sebagai Customer.
Identitas, NPWP, kontak, dan alamat tetap berada pada master Business Partner terkait.

Customer dan Supplier adalah pihak eksternal yang hanya menjadi master data ERP. Mereka
tidak mempunyai akun, role, menu, atau akses langsung ke aplikasi ini. Bila di kemudian
hari dibutuhkan portal Customer/Supplier, portal dibuat sebagai project terpisah dan
berintegrasi melalui API ERP.

### `mdm.supplier_evaluation`

| Kolom | Tipe logis | Null | Aturan/keterangan | Status |
|---|---|---:|---|---|
| `id` | UUID | Tidak | Primary key | Terkonfirmasi |
| `business_partner_id` | UUID | Tidak | FK unik; adanya row ini menandakan partner adalah Customer | Terkonfirmasi |
| `status` | varchar(20) | Tidak | Active/Blocked/Inactive | Terkonfirmasi |
| `customer_since` | date | Tidak | Otomatis saat profile dibuat; dapat diubah user berizin | Terkonfirmasi |
| `customer_group_id` | UUID | Tidak | Tepat satu customer group | Terkonfirmasi |
| `tax_status` | varchar(20) | Tidak | PKP/NonPKP | Terkonfirmasi |
| `is_vat_collector` | boolean | Tidak | Customer adalah Pemungut PPN/WAPU | Terkonfirmasi |
| `send_invoice_email` | boolean | Tidak | Invoice dikirim melalui email | Terkonfirmasi |
| `print_invoice` | boolean | Tidak | Invoice disiapkan untuk print | Terkonfirmasi |
| `internal_note` | text | Ya | Catatan internal khusus customer | Terkonfirmasi |
| `custom_data` | JSON | Tidak | Default `{}` | Terkonfirmasi |
| `created_at` | UTC datetime | Tidak | Audit create | Terkonfirmasi |
| `created_by` | UUID | Tidak | Pembuat | Terkonfirmasi |
| `updated_at` | UTC datetime | Tidak | Audit update | Terkonfirmasi |
| `updated_by` | UUID | Tidak | Pengubah terakhir | Terkonfirmasi |
| `row_version` | concurrency token | Tidak | Optimistic concurrency | Terkonfirmasi |

### Sales assignment

`mdm.customer_salesperson` menyimpan banyak salesperson per customer:

| Kolom | Aturan utama |
|---|---|
| `customer_profile_id` | FK Customer Profile |
| `user_id` | FK user internal |
| `is_primary` | Tepat satu salesperson primary bila assignment tersedia |
| `valid_from`, `valid_to` | Masa assignment; default akhir `9999-12-31` |

`mdm.customer_sales_team` menggunakan struktur yang sama dengan `sales_team_id` dan
tepat satu tim primary bila assignment tersedia. Periode aktif tidak boleh overlap untuk
customer dan salesperson/tim yang sama.

### Credit exposure

```text
credit_exposure =
    outstanding_sales_order
  + delivered_not_invoiced
  + outstanding_invoice
  + uncleared_cheque_or_giro
```

- Seluruh nilai dikonversi ke base currency menggunakan kurs yang berlaku sesuai policy.
- `available_credit = customer_group.credit_limit - credit_exposure`.
- Currency, price list, payment term, credit policy, dan receivable account dibaca live
  dari Customer Group dan tidak dapat dioverride pada Customer Profile.
- Nilai tersebut dapat dioverride pada dokumen oleh user yang memiliki field/action
  permission; dokumen menyimpan snapshot saat dibuat.
- Saat limit terlampaui, Warning/Approval/Block mengikuti konfigurasi group. Approval
  harus selesai sebelum dokumen melanjutkan proses.
- Customer Blocked tidak dapat dipilih untuk transaksi baru, tetapi pembayaran, credit
  note, retur, dan penyelesaian transaksi lama tetap diperbolehkan.
- Minimal salah satu dari `send_invoice_email` atau `print_invoice` harus true; keduanya
  dapat aktif bersamaan.

### Hasil review

- Satu customer memiliki tepat satu customer group.
- Customer profile menggantikan kebutuhan Business Partner role dan tidak memberikan login.
- `customer_since` otomatis saat profile dibuat dan dapat diubah user berizin.
- Currency, price list, payment term, credit policy, dan account piutang diwarisi live dari
  Customer Group tanpa override pada Customer Profile.
- Default transaksi dapat dioverride berdasarkan permission.
- Credit limit dan seluruh exposure dihitung dalam base currency.
- Credit control Warning/Approval/Block configurable per customer.
- Customer dapat memiliki banyak salesperson/tim dengan satu primary.
- Pajak mendukung PKP, Non-PKP, dan Pemungut PPN/WAPU.
- Invoice menggunakan Email dan Print secara kombinasi.
- Customer Blocked tetap dapat menyelesaikan transaksi lama.

## 21. `mdm.supplier_profile`

### Tujuan

Menyimpan atribut yang hanya berlaku ketika Business Partner digunakan sebagai Supplier.
Adanya satu row profile menandakan fungsi Supplier dan tidak memberikan akses login.

### Rancangan basic

| Kolom | Tipe logis | Null | Aturan/keterangan | Status |
|---|---|---:|---|---|
| `id` | UUID | Tidak | Primary key | Terkonfirmasi |
| `business_partner_id` | UUID | Tidak | FK unik; adanya row menandakan partner adalah Supplier | Terkonfirmasi |
| `status` | varchar(20) | Tidak | Active/Blocked/Inactive | Terkonfirmasi |
| `supplier_since` | date | Tidak | Diisi manual saat create lalu dikunci | Terkonfirmasi |
| `supplier_group_id` | UUID | Tidak | Tepat satu supplier group | Terkonfirmasi |
| `tax_status` | varchar(20) | Tidak | PKP/NonPKP | Terkonfirmasi |
| `withholding_tax_code_id` | UUID | Ya | Default PPh pemotongan | Terkonfirmasi |
| `qualification_status` | varchar(20) | Tidak | Pending/Qualified/Rejected/Expired | Terkonfirmasi |
| `internal_note` | text | Ya | Catatan internal khusus supplier | Terkonfirmasi |
| `custom_data` | JSON | Tidak | Default `{}` | Terkonfirmasi |
| `created_at` | UTC datetime | Tidak | Audit create | Terkonfirmasi |
| `created_by` | UUID | Tidak | Pembuat | Terkonfirmasi |
| `updated_at` | UTC datetime | Tidak | Audit update | Terkonfirmasi |
| `updated_by` | UUID | Tidak | Pengubah terakhir | Terkonfirmasi |
| `row_version` | concurrency token | Tidak | Optimistic concurrency | Terkonfirmasi |

### Procurement assignment dan aturan

- `mdm.supplier_buyer` menyimpan banyak procurement user per Supplier Profile, masa berlaku,
  dan tepat satu primary bila assignment tersedia.
- `mdm.supplier_procurement_team` menyimpan banyak procurement team dengan aturan primary
  dan masa berlaku yang sama.
- Currency, payment term, purchase price list, payable account, lead time, dan minimum
  nominal dibaca live dari Supplier Group tanpa override pada Supplier Profile.
- Nilai default dapat dioverride pada RFQ/PO oleh user yang memiliki permission terkait;
  dokumen menyimpan snapshot.
- Lead time group dapat dioverride pada `mdm.supplier_product`; minimum quantity juga
  disimpan per Supplier–Product.
- Supplier baru berstatus Pending dan tidak dapat dipakai pada RFQ/PO sampai seluruh jenis
  qualification aktif berstatus Qualified. Rejected/Expired menolak RFQ/PO baru. Expired
  juga menghasilkan warning tetapi tidak mengubah status Supplier menjadi Blocked.
- Perubahan status dan qualification tidak memerlukan approval, tetapi wajib diaudit.
- Supplier Blocked tidak dapat dipakai pada transaksi pembelian baru, tetapi pembayaran
  hutang, purchase return, debit note, dan penyelesaian transaksi lama tetap diperbolehkan.

### Hasil review

- Satu Supplier memiliki tepat satu Supplier Group.
- `supplier_since` diisi manual saat create dan kemudian dikunci.
- Currency, payment term, purchase price list, payable account, lead time, dan minimum
  nominal diwarisi live dari Supplier Group.
- Nilai default transaksi dapat dioverride sesuai permission.
- Banyak buyer/tim didukung dengan satu primary.
- Lead time wajib dan dapat dioverride per Supplier–Product.
- Minimum nominal Supplier dan minimum quantity per Product didukung.
- Pajak mendukung PKP/Non-PKP dan default PPh pemotongan.
- Semua qualification aktif wajib Qualified untuk RFQ/PO; expiry memberi warning dan
  menolak RFQ/PO baru tanpa mengubah Supplier menjadi Blocked.
- Blocked tetap dapat menyelesaikan transaksi lama.
- Perubahan status/qualification tidak memerlukan approval.

## 22. `mdm.partner_contact`

### Tujuan

Menyimpan banyak contact person milik Business Partner untuk kebutuhan Sales, Purchasing,
Billing, Shipping, dan komunikasi operasional. Contact tidak mempunyai akun login ERP.

### Rancangan kolom awal

| Kolom | Tipe logis | Null | Aturan/keterangan | Status |
|---|---|---:|---|---|
| `id` | UUID | Tidak | Primary key | Terkonfirmasi |
| `business_partner_id` | UUID | Tidak | FK Business Partner | Terkonfirmasi |
| `code` | varchar(50) | Tidak | Kode master generated | Terkonfirmasi |
| `reference_code` | varchar(100) | Ya | Kode lama/reference eksternal | Terkonfirmasi |
| `full_name` | varchar(200) | Tidak | Nama lengkap contact | Terkonfirmasi |
| `job_title` | varchar(100) | Ya | Jabatan pada organisasi partner | Terkonfirmasi |
| `department_name` | varchar(100) | Ya | Department pada organisasi partner | Terkonfirmasi |
| `email` | varchar(254) | Ya | Satu email; validasi format tanpa normalisasi/duplicate warning | Terkonfirmasi |
| `phone` | varchar(50) | Tidak | Satu telepon utama; wajib | Terkonfirmasi |
| `mobile_phone` | varchar(50) | Ya | Satu nomor seluler | Terkonfirmasi |
| `whatsapp_phone` | varchar(50) | Ya | Nomor WhatsApp terpisah | Terkonfirmasi |
| `language_code` | varchar(10) | Ya | Bahasa komunikasi pilihan | Terkonfirmasi |
| `timezone_id` | varchar(100) | Ya | Timezone contact | Terkonfirmasi |
| `is_primary` | boolean | Tidak | Maksimal satu contact utama per partner | Terkonfirmasi |
| `is_sales_contact` | boolean | Tidak | Dapat dipakai untuk komunikasi Sales | Terkonfirmasi |
| `is_purchasing_contact` | boolean | Tidak | Dapat dipakai untuk Purchasing | Terkonfirmasi |
| `is_billing_contact` | boolean | Tidak | Dapat dipakai untuk Billing | Terkonfirmasi |
| `is_shipping_contact` | boolean | Tidak | Dapat dipakai untuk Shipping | Terkonfirmasi |
| `receive_quotation` | boolean | Tidak | Penerima Quotation | Terkonfirmasi |
| `receive_purchase_order` | boolean | Tidak | Penerima Purchase Order | Terkonfirmasi |
| `receive_invoice` | boolean | Tidak | Penerima Invoice | Terkonfirmasi |
| `receive_payment_notice` | boolean | Tidak | Penerima pemberitahuan pembayaran | Terkonfirmasi |
| `receive_other` | boolean | Tidak | Penerima komunikasi lain | Terkonfirmasi |
| `is_active` | boolean | Tidak | Dapat dipilih untuk komunikasi baru | Terkonfirmasi |
| `internal_note` | text | Ya | Catatan internal | Terkonfirmasi |
| `custom_data` | JSON | Tidak | Default `{}` | Terkonfirmasi |
| `is_deleted` | boolean | Tidak | Soft delete | Terkonfirmasi |
| `deleted_at` | UTC datetime | Ya | Waktu soft delete | Terkonfirmasi |
| `deleted_by` | UUID | Ya | Pelaku soft delete | Terkonfirmasi |
| `created_at` | UTC datetime | Tidak | Audit create | Terkonfirmasi |
| `created_by` | UUID | Tidak | Pembuat | Terkonfirmasi |
| `updated_at` | UTC datetime | Tidak | Audit update | Terkonfirmasi |
| `updated_by` | UUID | Tidak | Pengubah terakhir | Terkonfirmasi |
| `row_version` | concurrency token | Tidak | Optimistic concurrency | Terkonfirmasi |

### Relasi, constraint, dan hasil review

- Setiap Business Partner wajib mempunyai minimal satu contact aktif. Penonaktifan atau
  soft delete contact aktif terakhir ditolak.
- Maksimal satu contact primary per Business Partner. Primary boleh dinonaktifkan tanpa
  pengganti selama masih ada contact aktif lain; akibatnya partner boleh sementara tanpa
  primary contact.
- Satu contact dapat sekaligus berfungsi untuk Sales, Purchasing, Billing, dan Shipping.
- `mdm.partner_contact_address(contact_id, partner_address_id)` menghubungkan satu contact
  dengan satu atau beberapa alamat milik Business Partner yang sama.
- Email tidak dinormalisasi dan duplikat tidak menghasilkan warning; hanya format email
  yang divalidasi bila diisi.
- Contact inactive/soft-deleted tidak muncul pada list/picker normal. Snapshot contact pada
  dokumen lama tetap tampil dan raw history hanya tersedia melalui audit/user berizin.
- Contact menggunakan code generated dan reference code sesuai aturan kode master.
- Satu field email, phone, mobile, dan WhatsApp cukup; phone wajib dan WhatsApp terpisah.
- Preference penerima Quotation, PO, Invoice, Payment Notice, dan komunikasi lain disimpan
  independen agar satu contact dapat menerima beberapa jenis komunikasi.

## 23. `mdm.partner_address`

### Tujuan

Menyimpan banyak alamat Business Partner dan menentukan penggunaannya sebagai Legal,
Billing, Shipping, Return, Pickup, atau fungsi lainnya.

### `mdm.partner_address`

| Kolom | Tipe logis | Null | Aturan/keterangan | Status |
|---|---|---:|---|---|
| `id` | UUID | Tidak | Primary key | Terkonfirmasi |
| `business_partner_id` | UUID | Tidak | FK Business Partner | Terkonfirmasi |
| `code` | varchar(50) | Tidak | Kode master generated | Terkonfirmasi |
| `reference_code` | varchar(100) | Ya | Kode lama/reference eksternal | Terkonfirmasi |
| `label` | varchar(100) | Tidak | Contoh Kantor Pusat/Gudang Surabaya | Terkonfirmasi |
| `purpose` | varchar(20) | Tidak | Legal/Billing/Shipping/Return/Pickup/Other | Terkonfirmasi |
| `is_default` | boolean | Tidak | Default partner untuk purpose alamat | Terkonfirmasi |
| `address` | text | Tidak | Alamat utama untuk tampilan dan dokumen | Terkonfirmasi |
| `country_code` | char(2) | Tidak | ISO country; default ID | Terkonfirmasi |
| `province` | varchar(100) | Ya | Provinsi; structured support | Terkonfirmasi |
| `city_regency` | varchar(100) | Ya | Kota/kabupaten; structured support | Terkonfirmasi |
| `district` | varchar(100) | Ya | Kecamatan; structured support | Terkonfirmasi |
| `subdistrict` | varchar(100) | Ya | Kelurahan/desa; structured support | Terkonfirmasi |
| `rt` | varchar(5) | Ya | RT optional | Terkonfirmasi |
| `rw` | varchar(5) | Ya | RW optional | Terkonfirmasi |
| `postal_code` | varchar(20) | Ya | Kode pos optional | Terkonfirmasi |
| `latitude` | decimal(10,7) | Ya | Optional; -90 sampai 90 | Terkonfirmasi |
| `longitude` | decimal(10,7) | Ya | Optional; -180 sampai 180 | Terkonfirmasi |
| `branch_tax_id` | varchar(30) | Ya | NPWP lokasi/cabang partner | Terkonfirmasi |
| `branch_tax_id_normalized` | varchar(30) | Ya | NPWP lokasi hanya digit | Terkonfirmasi |
| `nitku` | varchar(30) | Ya | NITKU lokasi/cabang partner | Terkonfirmasi |
| `delivery_instruction` | text | Ya | Instruksi pengiriman/pickup | Terkonfirmasi |
| `is_active` | boolean | Tidak | Dapat dipilih pada transaksi baru | Terkonfirmasi |
| `internal_note` | text | Ya | Catatan internal | Terkonfirmasi |
| `custom_data` | JSON | Tidak | Default `{}` | Terkonfirmasi |
| `is_deleted` | boolean | Tidak | Soft delete | Terkonfirmasi |
| `deleted_at` | UTC datetime | Ya | Waktu soft delete | Terkonfirmasi |
| `deleted_by` | UUID | Ya | Pelaku soft delete | Terkonfirmasi |
| `created_at` | UTC datetime | Tidak | Audit create | Terkonfirmasi |
| `created_by` | UUID | Tidak | Pembuat | Terkonfirmasi |
| `updated_at` | UTC datetime | Tidak | Audit update | Terkonfirmasi |
| `updated_by` | UUID | Tidak | Pengubah terakhir | Terkonfirmasi |
| `row_version` | concurrency token | Tidak | Optimistic concurrency | Terkonfirmasi |

### Constraint dan hasil review

- Setiap Business Partner wajib memiliki minimal satu alamat aktif.
- Satu alamat hanya mempunyai satu purpose; tabel penghubung purpose tidak digunakan.
- Purpose awal: Legal, Billing, Shipping, Return, Pickup, dan Other.
- Setiap purpose yang mempunyai alamat aktif harus tepat satu default. Filtered unique index
  mencegah lebih dari satu default aktif per `(business_partner_id, purpose)`.
- Default boleh dinonaktifkan tanpa penggantian manual. Sistem memilih alamat aktif lain
  untuk purpose yang sama; bila tidak ada, purpose tersebut tidak lagi tersedia.
- Code generated dan reference code mengikuti aturan kode master.
- `address` wajib dan menjadi teks utama. Komponen lokasi terstruktur boleh kosong sebagian.
- RT/RW dan geolocation optional. Latitude/longitude dapat diisi manual atau map picker.
- NPWP cabang/lokasi dan NITKU dapat disimpan terpisah pada alamat.
- Alamat inactive/soft-deleted tidak tampil pada list/picker normal. Snapshot alamat pada
  dokumen lama tetap dipertahankan.

## 24. `mdm.partner_bank_account`

### Tujuan

Menyimpan rekening bank Business Partner untuk penerimaan dari Customer dan pembayaran
kepada Supplier. Data rekening bersifat sensitif dan tidak memberikan akses aplikasi.

### Rancangan kolom awal

| Kolom | Tipe logis | Null | Aturan/keterangan | Status |
|---|---|---:|---|---|
| `id` | UUID | Tidak | Primary key | Terkonfirmasi |
| `business_partner_id` | UUID | Tidak | FK Business Partner | Terkonfirmasi |
| `code` | varchar(50) | Tidak | Kode master generated | Terkonfirmasi |
| `reference_code` | varchar(100) | Ya | Kode lama/reference eksternal | Terkonfirmasi |
| `bank_id` | UUID | Tidak | FK master bank | Terkonfirmasi |
| `bank_branch_name` | varchar(150) | Ya | Nama cabang bank | Terkonfirmasi |
| `account_number_encrypted` | encrypted text | Tidak | Nomor rekening terenkripsi | Terkonfirmasi |
| `account_number_hash` | char(64) | Tidak | Exact-match/duplicate detection | Terkonfirmasi |
| `account_number_last4` | varchar(4) | Tidak | Tampilan masked | Terkonfirmasi |
| `account_holder_name` | varchar(200) | Tidak | Nama pemilik rekening | Terkonfirmasi |
| `currency_id` | UUID | Tidak | Mata uang rekening | Terkonfirmasi |
| `swift_bic` | varchar(20) | Ya | SWIFT/BIC untuk transfer internasional | Terkonfirmasi |
| `purpose` | varchar(20) | Tidak | Receipt/Payment/Both | Terkonfirmasi |
| `verification_status` | varchar(20) | Tidak | Unverified/Pending/Verified/Rejected | Terkonfirmasi |
| `verified_at` | UTC datetime | Ya | Waktu verifikasi | Terkonfirmasi |
| `verified_by` | UUID | Ya | User verifier | Terkonfirmasi |
| `is_active` | boolean | Tidak | Dapat dipilih pada transaksi baru | Terkonfirmasi |
| `internal_note` | text | Ya | Catatan internal | Terkonfirmasi |
| `custom_data` | JSON | Tidak | Default `{}` | Terkonfirmasi |
| `is_deleted` | boolean | Tidak | Soft delete | Terkonfirmasi |
| `deleted_at` | UTC datetime | Ya | Waktu soft delete | Terkonfirmasi |
| `deleted_by` | UUID | Ya | Pelaku soft delete | Terkonfirmasi |
| `created_at` | UTC datetime | Tidak | Audit create | Terkonfirmasi |
| `created_by` | UUID | Tidak | Pembuat | Terkonfirmasi |
| `updated_at` | UTC datetime | Tidak | Audit update | Terkonfirmasi |
| `updated_by` | UUID | Tidak | Pengubah terakhir | Terkonfirmasi |
| `row_version` | concurrency token | Tidak | Optimistic concurrency | Terkonfirmasi |

### Primary mapping, constraint, dan hasil review

`mdm.partner_bank_account_primary`:

| Kolom | Aturan utama |
|---|---|
| `business_partner_id` | FK Business Partner |
| `currency_id` | Currency pemilihan default |
| `direction` | Receipt/Payment |
| `partner_bank_account_id` | Harus account aktif dengan purpose yang mendukung direction |

- Unique `(business_partner_id, currency_id, direction)` menjamin tepat satu primary untuk
  setiap kombinasi aktif. Account purpose Both dapat direferensikan oleh dua direction.
- Satu partner dapat memiliki banyak rekening dan rekening yang sama dapat digunakan untuk
  Receipt serta Payment.
- Bank, nomor rekening, account holder, dan currency wajib. Code generated dan reference
  code mengikuti aturan kode master.
- Nomor lengkap terenkripsi dan masked secara default. Hanya role dengan `View Unmasked`
  yang dapat melihatnya dan setiap unmask diaudit.
- Duplicate hash pada partner sama atau berbeda menghasilkan warning yang menampilkan
  partner/account code secara masked, tetapi tidak memblokir Save.
- Verification bersifat informatif dan tidak wajib sebelum rekening digunakan.
- Verifikasi atau perubahan rekening tidak memerlukan approval; permission dan audit wajib.
- Attachment bukti rekening tidak diwajibkan.
- Inactive/soft-deleted tidak muncul di picker; snapshot rekening pada transaksi lama tetap
  dipertahankan. Primary mapping ke account tersebut dihapus atau dipindahkan otomatis.

## 25. `mdm.supplier_qualification_type` dan `mdm.supplier_qualification`

### Tujuan

Menyimpan jenis qualification configurable dan histori onboarding Supplier. Seluruh jenis
aktif harus memiliki record Qualified yang masih berlaku sebelum Supplier dapat digunakan
pada RFQ/PO baru.

### `mdm.supplier_qualification_type`

| Kolom | Tipe logis | Null | Aturan/keterangan | Status |
|---|---|---:|---|---|
| `id` | UUID | Tidak | Primary key | Terkonfirmasi |
| `code` | varchar(50) | Tidak | Kode master generated | Terkonfirmasi |
| `name` | varchar(150) | Tidak | Nama jenis qualification | Terkonfirmasi |
| `description` | text | Ya | Penjelasan persyaratan | Terkonfirmasi |
| `expiry_reminder_days` | int | Tidak | Configurable per jenis, minimal 0 | Terkonfirmasi |
| `is_active` | boolean | Tidak | Jenis aktif menjadi syarat eligibility RFQ/PO | Terkonfirmasi |
| `created_at` | UTC datetime | Tidak | Audit create | Terkonfirmasi |
| `created_by` | UUID | Tidak | Pembuat | Terkonfirmasi |
| `updated_at` | UTC datetime | Tidak | Audit update | Terkonfirmasi |
| `updated_by` | UUID | Tidak | Pengubah terakhir | Terkonfirmasi |
| `row_version` | concurrency token | Tidak | Optimistic concurrency | Terkonfirmasi |

### Rancangan kolom awal

| Kolom | Tipe logis | Null | Aturan/keterangan | Status |
|---|---|---:|---|---|
| `id` | UUID | Tidak | Primary key | Terkonfirmasi |
| `supplier_profile_id` | UUID | Tidak | FK Supplier Profile | Terkonfirmasi |
| `qualification_type_id` | UUID | Tidak | FK jenis configurable | Terkonfirmasi |
| `code` | varchar(50) | Tidak | Kode master generated | Terkonfirmasi |
| `reference_code` | varchar(100) | Ya | Nomor qualification lama/eksternal | Terkonfirmasi |
| `status` | varchar(20) | Tidak | Draft/Pending/Qualified/Rejected/Expired | Terkonfirmasi |
| `assessment_date` | date | Tidak | Tanggal penilaian | Terkonfirmasi |
| `valid_from` | date | Ya | Optional; awal masa qualification | Terkonfirmasi |
| `valid_to` | date | Ya | Optional; null berarti tanpa expiry | Terkonfirmasi |
| `qualified_by` | UUID | Ya | User berizin yang menetapkan Qualified manual | Terkonfirmasi |
| `qualified_at` | UTC datetime | Ya | Waktu status Qualified | Terkonfirmasi |
| `rejection_reason` | text | Ya | Wajib ketika Rejected | Terkonfirmasi |
| `internal_note` | text | Ya | Catatan internal | Terkonfirmasi |
| `custom_data` | JSON | Tidak | Default `{}` | Terkonfirmasi |
| `created_at` | UTC datetime | Tidak | Audit create | Terkonfirmasi |
| `created_by` | UUID | Tidak | Pembuat | Terkonfirmasi |
| `updated_at` | UTC datetime | Tidak | Audit update | Terkonfirmasi |
| `updated_by` | UUID | Tidak | Pengubah terakhir | Terkonfirmasi |
| `row_version` | concurrency token | Tidak | Optimistic concurrency | Terkonfirmasi |

### Constraint dan hasil review

- Satu Supplier menyimpan banyak qualification record sebagai histori.
- Jenis qualification dikonfigurasi Administrator tanpa template kriteria, bobot, atau skor.
- Qualified ditetapkan manual oleh user berizin dan tidak memerlukan approval workflow.
- `valid_from`/`valid_to` optional. Qualified tanpa `valid_to` berlaku tanpa batas.
- Attachment pendukung optional melalui `core.attachment_link`.
- Alur status: Draft, Pending, Qualified, Rejected, dan Expired. Rejection reason wajib.
- Task dan notifikasi expiry dibuat berdasarkan `expiry_reminder_days` jenis qualification.
- Renewal membuat record baru. Record terminal Qualified/Rejected/Expired immutable; koreksi
  dilakukan melalui record baru dan seluruh perubahan diaudit.
- Supplier eligible untuk RFQ/PO hanya bila setiap jenis aktif memiliki current record
  Qualified dan belum melewati `valid_to`. Missing, Pending, Rejected, atau Expired menolak
  transaksi baru serta menampilkan alasan yang jelas.
- Expiry tidak mengubah status Supplier menjadi Blocked dan tidak menghambat penyelesaian
  transaksi lama.

## 26. `mdm.supplier_evaluation`

### Tujuan

Menilai performa Supplier secara periodik atau ad hoc berdasarkan kualitas, ketepatan
pengiriman, harga, layanan, dan kepatuhan. Evaluation tidak menggantikan qualification.

### Rancangan kolom awal

| Kolom | Tipe logis | Null | Aturan/keterangan | Status |
|---|---|---:|---|---|
| `id` | UUID | Tidak | Primary key | Terkonfirmasi |
| `supplier_profile_id` | UUID | Tidak | FK Supplier Profile | Terkonfirmasi |
| `scheme_version_id` | UUID | Tidak | FK konfigurasi scoring immutable | Terkonfirmasi |
| `code` | varchar(50) | Tidak | Kode master generated | Terkonfirmasi |
| `reference_code` | varchar(100) | Ya | Reference evaluasi lama | Terkonfirmasi |
| `evaluation_type` | varchar(20) | Tidak | Periodic/AdHoc | Terkonfirmasi |
| `period_start` | date | Tidak | Awal periode data | Terkonfirmasi |
| `period_end` | date | Tidak | Akhir periode data | Terkonfirmasi |
| `status` | varchar(20) | Tidak | Draft/PendingApproval/Finalized/Superseded/Rejected/Cancelled | Terkonfirmasi |
| `quality_score` | decimal(5,2) | Tidak | 0–100; dihitung otomatis | Terkonfirmasi |
| `delivery_score` | decimal(5,2) | Tidak | 0–100; dihitung otomatis | Terkonfirmasi |
| `price_score` | decimal(5,2) | Tidak | 0–100; manual | Terkonfirmasi |
| `service_score` | decimal(5,2) | Tidak | 0–100; manual | Terkonfirmasi |
| `compliance_score` | decimal(5,2) | Tidak | 0–100; manual | Terkonfirmasi |
| `calculation_source_snapshot` | JSON | Tidak | Metric receipt/inspection/return/PO yang dipakai | Terkonfirmasi |
| `final_score` | decimal(5,2) | Tidak | Weighted result 0–100 | Terkonfirmasi |
| `rating_grade` | varchar(20) | Tidak | Grade hasil berdasarkan scheme | Terkonfirmasi |
| `evaluated_by` | UUID | Tidak | User evaluator | Terkonfirmasi |
| `finalized_at` | UTC datetime | Ya | Setelah approval selesai | Terkonfirmasi |
| `corrects_evaluation_id` | UUID | Ya | Evaluation Finalized yang dikoreksi | Terkonfirmasi |
| `revision_no` | int | Tidak | Mulai 1 | Terkonfirmasi |
| `recommendation` | text | Ya | Rekomendasi tindak lanjut | Terkonfirmasi |
| `internal_note` | text | Ya | Catatan internal | Terkonfirmasi |
| `custom_data` | JSON | Tidak | Default `{}` | Terkonfirmasi |
| `created_at` | UTC datetime | Tidak | Audit create | Terkonfirmasi |
| `created_by` | UUID | Tidak | Pembuat | Terkonfirmasi |
| `updated_at` | UTC datetime | Tidak | Audit update | Terkonfirmasi |
| `updated_by` | UUID | Tidak | Pengubah terakhir | Terkonfirmasi |
| `row_version` | concurrency token | Tidak | Optimistic concurrency | Terkonfirmasi |

### Konfigurasi scoring dan constraint

- `mdm.supplier_evaluation_scheme_version` menyimpan frekuensi Monthly/Quarterly/Semester/
  Yearly, lima bobot dimensi, dan versi Published. Total bobot wajib tepat 100%.
- `mdm.supplier_evaluation_grade` menyimpan grade A/B/C/D, rentang nilai tanpa overlap,
  serta action configurable: None/Warning/CreateTask/BlockSupplier.
- Periodic dan AdHoc didukung. Hanya satu evaluation Finalized per Supplier dan rentang
  periode yang sama.
- Quality dihitung dari inspection/return; Delivery dari ketepatan receipt terhadap PO.
  Input dan formula source disnapshot. Price, Service, dan Compliance diisi manual.
- Finalisasi wajib melewati workflow approval. Hanya hasil approved menjadi Finalized,
  memperbarui latest score/grade Supplier, dan menjalankan grade action.
- Action BlockSupplier mengubah status Supplier menjadi Blocked dan mencatat sumber
  evaluation; Warning/CreateTask tidak memblokir.
- Konten Finalized immutable. Koreksi membuat revision record baru yang menunjuk evaluation
  lama; setelah revisi disetujui, record lama berubah sistem-only menjadi Superseded sehingga
  tetap hanya satu Finalized untuk Supplier dan periode yang sama.
- Score dan grade latest ditampilkan pada Supplier picker dan perbandingan RFQ.

### Hasil review

- Periodic dan AdHoc didukung dengan frekuensi configurable.
- Dimensi tetap Quality, Delivery, Price, Service, dan Compliance; bobot total 100%.
- Score 0–100 dan grade A/B/C/D memiliki batas configurable.
- Quality/Delivery otomatis; tiga dimensi lain manual.
- Finalisasi memerlukan approval dan record Finalized immutable.
- Hasil buruk dapat warning, task, atau otomatis Block Supplier sesuai grade.
- Score/grade tampil saat pemilihan Supplier dan perbandingan RFQ.

## 27. `mdm.customer_group`

### Tujuan

Mengelompokkan Customer untuk segmentasi, filter laporan, dan menyediakan nilai awal saat
Customer Profile dibuat. Setiap Customer memiliki tepat satu Customer Group.

### Rancangan kolom awal

| Kolom | Tipe logis | Null | Aturan/keterangan | Status |
|---|---|---:|---|---|
| `id` | UUID | Tidak | Primary key | Terkonfirmasi |
| `code` | varchar(50) | Tidak | Kode master generated | Terkonfirmasi |
| `reference_code` | varchar(100) | Ya | Kode lama/reference eksternal | Terkonfirmasi |
| `name` | varchar(150) | Tidak | Nama group | Terkonfirmasi |
| `description` | text | Ya | Penjelasan segmentasi | Terkonfirmasi |
| `parent_group_id` | UUID | Ya | Hierarki group; cycle dilarang | Terkonfirmasi |
| `default_currency_id` | UUID | Tidak | Default transaksi seluruh anggota | Terkonfirmasi |
| `default_sales_price_list_id` | UUID | Tidak | Default Sales Price List seluruh anggota | Terkonfirmasi |
| `default_payment_term_id` | UUID | Tidak | Default transaksi seluruh anggota | Terkonfirmasi |
| `allow_credit` | boolean | Tidak | Kebijakan kredit seluruh anggota | Terkonfirmasi |
| `credit_limit` | decimal(19,4) | Tidak | Dalam base currency; berlaku per Customer anggota | Terkonfirmasi |
| `credit_control_action` | varchar(20) | Tidak | Warning/Approval/Block | Terkonfirmasi |
| `receivable_account_id` | UUID | Tidak | Account piutang seluruh anggota | Terkonfirmasi |
| `is_default` | boolean | Tidak | Tepat satu default group aktif | Terkonfirmasi |
| `is_active` | boolean | Tidak | Dapat dipilih | Terkonfirmasi |
| `internal_note` | text | Ya | Catatan internal | Terkonfirmasi |
| `custom_data` | JSON | Tidak | Default `{}` | Terkonfirmasi |
| `is_deleted` | boolean | Tidak | Soft delete | Terkonfirmasi |
| `deleted_at` | UTC datetime | Ya | Waktu soft delete | Terkonfirmasi |
| `deleted_by` | UUID | Ya | Pelaku soft delete | Terkonfirmasi |
| `created_at` | UTC datetime | Tidak | Audit create | Terkonfirmasi |
| `created_by` | UUID | Tidak | Pembuat | Terkonfirmasi |
| `updated_at` | UTC datetime | Tidak | Audit update | Terkonfirmasi |
| `updated_by` | UUID | Tidak | Pengubah terakhir | Terkonfirmasi |
| `row_version` | concurrency token | Tidak | Optimistic concurrency | Terkonfirmasi |

### Inheritance, constraint, dan hasil review

- Data general Business Partner disimpan satu kali dan dibaca langsung oleh Customer maupun
  Supplier Profile. Perubahan general segera terlihat pada keduanya tanpa duplikasi row.
- Customer Group memakai code generated/reference code, mendukung hierarchy, dan tepat satu
  default group aktif. Hierarchy wajib mencegah cycle.
- Currency, sales price list, sales payment term, allow credit, credit limit/action, dan
  receivable account wajib di group dan berlaku live untuk seluruh Customer anggotanya.
- Customer Profile tidak menyimpan override nilai group. Perubahan konfigurasi group berlaku
  ke seluruh anggota untuk transaksi baru; dokumen existing mempertahankan snapshot.
- Pemindahan Customer ke group baru langsung mengubah effective defaults untuk transaksi
  baru, bukan sekadar segmentasi.
- Perubahan group tidak memerlukan approval tetapi diaudit.
- Inactive/soft-deleted group tidak dapat dipilih untuk assignment baru. Customer existing
  boleh tetap mereferensikannya dan tidak wajib dipindahkan sebelum soft delete; konfigurasi
  lama tetap readable untuk penyelesaian transaksi dan histori.

## 28. `mdm.supplier_group`

### Tujuan

Mengelompokkan Supplier dan menjadi sumber konfigurasi purchasing yang diwarisi live oleh
seluruh Supplier anggota. Data khusus Supplier tetap terpisah dari Customer Group.

### Rancangan kolom awal

| Kolom | Tipe logis | Null | Aturan/keterangan | Status |
|---|---|---:|---|---|
| `id` | UUID | Tidak | Primary key | Terkonfirmasi |
| `code` | varchar(50) | Tidak | Kode master generated | Terkonfirmasi |
| `reference_code` | varchar(100) | Ya | Kode lama/reference eksternal | Terkonfirmasi |
| `name` | varchar(150) | Tidak | Nama group | Terkonfirmasi |
| `description` | text | Ya | Penjelasan segmentasi | Terkonfirmasi |
| `parent_group_id` | UUID | Ya | Hierarki group; cycle dilarang | Terkonfirmasi |
| `default_currency_id` | UUID | Tidak | Default purchasing seluruh anggota | Terkonfirmasi |
| `default_purchase_price_list_id` | UUID | Tidak | Purchase price list seluruh anggota | Terkonfirmasi |
| `default_payment_term_id` | UUID | Tidak | Purchase payment term seluruh anggota | Terkonfirmasi |
| `payable_account_id` | UUID | Tidak | Account hutang seluruh anggota | Terkonfirmasi |
| `default_lead_time_days` | int | Tidak | Fallback lead time seluruh anggota | Terkonfirmasi |
| `minimum_order_amount` | decimal(19,4) | Tidak | Minimum nominal dalam default currency | Terkonfirmasi |
| `is_default` | boolean | Tidak | Tepat satu default group aktif | Terkonfirmasi |
| `is_active` | boolean | Tidak | Dapat dipilih | Terkonfirmasi |
| `internal_note` | text | Ya | Catatan internal | Terkonfirmasi |
| `custom_data` | JSON | Tidak | Default `{}` | Terkonfirmasi |
| `is_deleted` | boolean | Tidak | Soft delete | Terkonfirmasi |
| `deleted_at` | UTC datetime | Ya | Waktu soft delete | Terkonfirmasi |
| `deleted_by` | UUID | Ya | Pelaku soft delete | Terkonfirmasi |
| `created_at` | UTC datetime | Tidak | Audit create | Terkonfirmasi |
| `created_by` | UUID | Tidak | Pembuat | Terkonfirmasi |
| `updated_at` | UTC datetime | Tidak | Audit update | Terkonfirmasi |
| `updated_by` | UUID | Tidak | Pengubah terakhir | Terkonfirmasi |
| `row_version` | concurrency token | Tidak | Optimistic concurrency | Terkonfirmasi |

### Inheritance, constraint, dan hasil review

- Code generated/reference code, hierarchy parent-child, dan tepat satu default group aktif
  didukung. Hierarchy wajib mencegah cycle.
- Currency, purchase price list, purchase payment term, payable account, lead time, dan
  minimum nominal wajib disimpan pada group dan diwarisi live tanpa Supplier override.
- Perubahan group berlaku untuk RFQ/PO baru; dokumen existing mempertahankan snapshot.
- Pemindahan Supplier langsung mengganti effective defaults ke group baru.
- Lead time Supplier–Product boleh mengoverride group; minimum quantity Product tetap
  terpisah dari minimum nominal group.
- Perubahan tidak memerlukan approval tetapi wajib diaudit.
- Inactive/soft-deleted tidak dapat dipilih untuk assignment baru. Supplier existing boleh
  tetap mereferensikannya tanpa dipindahkan dan konfigurasi lama tetap readable.

## 29. `mdm.supplier_product`

### Tujuan

Menghubungkan banyak Supplier dengan banyak Product dan menyimpan identitas produk versi
Supplier, purchasing UOM, lead time override, minimum quantity, serta prioritas sumber.

### Rancangan kolom awal

| Kolom | Tipe logis | Null | Aturan/keterangan | Status |
|---|---|---:|---|---|
| `id` | UUID | Tidak | Primary key | Terkonfirmasi |
| `code` | varchar(50) | Tidak | Kode master generated untuk relasi | Terkonfirmasi |
| `reference_code` | varchar(100) | Ya | Reference lama | Terkonfirmasi |
| `supplier_profile_id` | UUID | Tidak | FK Supplier Profile | Terkonfirmasi |
| `product_id` | UUID | Tidak | FK Product | Terkonfirmasi |
| `supplier_product_code` | varchar(100) | Ya | SKU/part number milik Supplier | Terkonfirmasi |
| `supplier_product_name` | varchar(200) | Ya | Nama produk menurut Supplier | Terkonfirmasi |
| `purchase_uom_id` | UUID | Tidak | UOM pembelian yang valid untuk Product | Terkonfirmasi |
| `lead_time_days_override` | int | Ya | Null memakai Supplier Group; minimal 0 | Terkonfirmasi |
| `minimum_order_quantity` | decimal(19,6) | Tidak | Dalam purchase UOM; default 0 | Terkonfirmasi |
| `order_multiple_quantity` | decimal(19,6) | Tidak | Kelipatan pemesanan; default 1 | Terkonfirmasi |
| `is_preferred` | boolean | Tidak | Preferred source untuk Product | Terkonfirmasi |
| `priority` | int | Tidak | Urutan rekomendasi Supplier | Terkonfirmasi |
| `is_active` | boolean | Tidak | Dapat dipilih untuk purchasing baru | Terkonfirmasi |
| `internal_note` | text | Ya | Catatan internal | Terkonfirmasi |
| `custom_data` | JSON | Tidak | Default `{}` | Terkonfirmasi |
| `is_deleted` | boolean | Tidak | Soft delete | Terkonfirmasi |
| `deleted_at` | UTC datetime | Ya | Waktu soft delete | Terkonfirmasi |
| `deleted_by` | UUID | Ya | Pelaku soft delete | Terkonfirmasi |
| `created_at` | UTC datetime | Tidak | Audit create | Terkonfirmasi |
| `created_by` | UUID | Tidak | Pembuat | Terkonfirmasi |
| `updated_at` | UTC datetime | Tidak | Audit update | Terkonfirmasi |
| `updated_by` | UUID | Tidak | Pengubah terakhir | Terkonfirmasi |
| `row_version` | concurrency token | Tidak | Optimistic concurrency | Terkonfirmasi |

### Constraint dan hasil review

- Relasi many-to-many: satu Product banyak Supplier dan satu Supplier banyak Product.
- Unique active `(supplier_profile_id, product_id)`; code generated dan reference code tetap
  tersedia selain Supplier Product Code yang optional.
- Purchase UOM wajib berasal dari UOM conversion Product. Quantity mendukung decimal sesuai
  precision UOM.
- Lead time override optional; null memakai Supplier Group.
- Minimum order quantity dan order multiple quantity wajib dengan validasi quantity terhadap
  keduanya pada RFQ/PO.
- Product purchasable yang mempunyai minimal satu Supplier aktif harus tepat satu Preferred
  Supplier. Priority mengurutkan seluruh alternatif dan wajib unik per Product aktif.
- Tidak memakai valid dates; active/inactive dan soft delete cukup.
- Harga tidak disimpan di relasi dan selalu berasal dari Purchase Price List.
- Inactive/soft-deleted tidak tampil pada purchasing baru; histori PO memakai FK dan snapshot.

## 30. `mdm.product`

### Tujuan

Menyimpan master barang, jasa, non-stock item, bundle, dan SKU variant yang dipakai seluruh
modul Sales, Purchasing, Inventory, dan Finance.

### Rancangan kolom awal

| Kolom | Tipe logis | Null | Aturan/keterangan | Status |
|---|---|---:|---|---|
| `id` | UUID | Tidak | Primary key | Terkonfirmasi |
| `product_template_id` | UUID | Tidak | Setiap SKU wajib mempunyai Template | Terkonfirmasi |
| `code` | varchar(50) | Tidak | Kode master generated per SKU | Terkonfirmasi |
| `reference_code` | varchar(100) | Ya | Kode lama/customer reference | Terkonfirmasi |
| `variant_combination_hash` | char(64) | Tidak | Hash kanonis Attribute Value; empty-combination untuk non-variant | Terkonfirmasi |
| `is_default_sku` | boolean | Tidak | Tepat satu default SKU aktif per Template | Terkonfirmasi |
| `weight` | decimal(19,6) | Ya | Berat per base UOM | Terkonfirmasi |
| `weight_uom_id` | UUID | Ya | UOM berat | Terkonfirmasi |
| `length` | decimal(19,6) | Ya | Dimensi fisik | Terkonfirmasi |
| `width` | decimal(19,6) | Ya | Dimensi fisik | Terkonfirmasi |
| `height` | decimal(19,6) | Ya | Dimensi fisik | Terkonfirmasi |
| `dimension_uom_id` | UUID | Ya | UOM panjang | Terkonfirmasi |
| `image_attachment_id` | UUID | Ya | Gambar khusus SKU; null memakai Template | Terkonfirmasi |
| `status` | varchar(20) | Tidak | Draft/Active/Inactive | Terkonfirmasi |
| `internal_note` | text | Ya | Catatan internal | Terkonfirmasi |
| `custom_data` | JSON | Tidak | Default `{}` | Terkonfirmasi |
| `is_deleted` | boolean | Tidak | Soft delete | Terkonfirmasi |
| `deleted_at` | UTC datetime | Ya | Waktu soft delete | Terkonfirmasi |
| `deleted_by` | UUID | Ya | Pelaku soft delete | Terkonfirmasi |
| `created_at` | UTC datetime | Tidak | Audit create | Terkonfirmasi |
| `created_by` | UUID | Tidak | Pembuat | Terkonfirmasi |
| `updated_at` | UTC datetime | Tidak | Audit update | Terkonfirmasi |
| `updated_by` | UUID | Tidak | Pengubah terakhir | Terkonfirmasi |
| `row_version` | concurrency token | Tidak | Optimistic concurrency | Terkonfirmasi |

### Constraint dan hasil review

- Setiap Product/SKU wajib mempunyai Product Template, termasuk Product tanpa variant.
  Product tanpa variant memiliki satu default SKU tanpa attribute value.
- Nama efektif SKU dibentuk dari Template Name + ordered Attribute Values dan tidak diedit
  bebas. Setiap SKU memiliki generated code sendiri.
- Field bersama hanya dibaca dari Template dan tidak diduplikasi pada SKU.
- Banyak identifier scan per Product/UOM disimpan pada `mdm.product_identifier`.
- Tracking None/Lot/Serial dan expiry dikonfigurasi pada Template.
- Inventory Item Template wajib mempunyai valuation method dan picking strategy. Default valuation
  FIFO; picking default dari konfigurasi aplikasi.
- FEFO hanya valid bila expiry tracking aktif. Specific Identification membutuhkan Lot
  atau Serial. Product non-inventory tidak memiliki valuation/picking dan tidak menulis ledger.
- Berat, dimensi, serta gambar utama optional.
- Inactive/soft-deleted ditolak pada transaksi baru. Stock, settlement, return, dan histori
  transaksi lama tetap dapat dilihat/diselesaikan.

## 31. `mdm.product_identifier`

### Tujuan

Menyimpan banyak identifier SKU per Product dan UOM agar scanning dapat menentukan Product,
unit transaksi, serta conversion quantity yang benar. Identifier ini sama untuk seluruh
unit dari SKU yang sama dan berbeda dari IMEI/serial unik stock unit pada modul Inventory.

### Rancangan kolom awal

| Kolom | Tipe logis | Null | Aturan/keterangan | Status |
|---|---|---:|---|---|
| `id` | UUID | Tidak | Primary key | Terkonfirmasi |
| `product_id` | UUID | Tidak | FK Product/SKU | Terkonfirmasi |
| `uom_id` | UUID | Tidak | FK UOM conversion Product | Terkonfirmasi |
| `identifier_value` | varchar(100) | Tidak | Nilai identifier hasil normalisasi | Terkonfirmasi |
| `identifier_type` | varchar(20) | Tidak | EAN13/UPC/GTIN/Code128/QR/GS1/Internal/Other | Terkonfirmasi |
| `is_system_generated` | boolean | Tidak | Manual atau dibuat sistem | Terkonfirmasi |
| `is_primary` | boolean | Tidak | Primary identifier per Product/UOM | Terkonfirmasi |
| `is_active` | boolean | Tidak | Dapat digunakan saat scan | Terkonfirmasi |
| `internal_note` | text | Ya | Catatan internal | Terkonfirmasi |
| `is_deleted` | boolean | Tidak | Soft delete | Terkonfirmasi |
| `deleted_at` | UTC datetime | Ya | Waktu soft delete | Terkonfirmasi |
| `deleted_by` | UUID | Ya | Pelaku soft delete | Terkonfirmasi |
| `created_at` | UTC datetime | Tidak | Audit create | Terkonfirmasi |
| `created_by` | UUID | Tidak | Pembuat | Terkonfirmasi |
| `updated_at` | UTC datetime | Tidak | Audit update | Terkonfirmasi |
| `updated_by` | UUID | Tidak | Pengubah terakhir | Terkonfirmasi |
| `row_version` | concurrency token | Tidak | Optimistic concurrency | Terkonfirmasi |

### Supplier identifier dan constraint

`mdm.supplier_product_identifier` menyimpan `supplier_product_id`, `uom_id`,
`identifier_type`, `identifier_value`, `is_primary`, dan soft-delete metadata.

- `identifier_value` aktif pada Product Identifier wajib unik global tanpa membedakan type,
  sehingga satu scan selalu menentukan tepat satu Product dan UOM.
- Supplier Product Identifier hanya unik dalam satu Supplier. Nilai yang sama boleh dipakai
  Supplier lain dan lookup membutuhkan konteks Supplier.
- Type yang didukung: EAN13, UPC, GTIN, Code128, QR, GS1, Internal, Other.
- Input manual dan system-generated didukung. Format/sequence system-generated dikonfigurasi
  Administrator dan tidak memakai master code/reference code tambahan.
- Jika satu Product–UOM memiliki identifier, tepat satu harus primary.
- Scan otomatis memilih Product, UOM, dan conversion quantity.
- EAN/UPC wajib lolos panjang serta check-digit validation.
- Variable-weight/price menggunakan pattern configurable yang memisahkan prefix, Product,
  value, decimal position, dan checksum; bukan row exact identifier biasa.
- IMEI/Lot/Serial tidak berada di master ini dan dibuat pada transaksi Inventory.
- Inactive/soft-deleted tidak dapat discan; histori transaksi tetap utuh.

## 32. `mdm.product_template`

### Tujuan

Menjadi induk data bersama untuk satu atau banyak Product/SKU variant. Product Template
tidak dapat dipakai langsung pada transaksi; transaksi selalu menunjuk SKU `mdm.product`.

### Rancangan kolom awal

| Kolom | Tipe logis | Null | Aturan/keterangan | Status |
|---|---|---:|---|---|
| `id` | UUID | Tidak | Primary key | Terkonfirmasi |
| `code` | varchar(50) | Tidak | Kode master generated untuk template | Terkonfirmasi |
| `reference_code` | varchar(100) | Ya | Reference lama | Terkonfirmasi |
| `name` | varchar(200) | Tidak | Nama dasar seluruh variant | Terkonfirmasi |
| `short_description` | varchar(500) | Ya | Deskripsi ringkas bersama | Terkonfirmasi |
| `description` | text | Ya | Deskripsi lengkap bersama | Terkonfirmasi |
| `item_kind` | varchar(20) | Tidak | Stock/NonStock/Service/Bundle | Terkonfirmasi |
| `product_category_id` | UUID | Tidak | Category bersama | Terkonfirmasi |
| `brand_id` | UUID | Ya | Brand bersama | Terkonfirmasi |
| `product_type_id` | UUID | Tidak | Product Type bersama | Terkonfirmasi |
| `base_uom_id` | UUID | Tidak | Base UOM bersama | Terkonfirmasi |
| `default_sales_uom_id` | UUID | Tidak | Sales UOM bersama | Terkonfirmasi |
| `is_sellable` | boolean | Tidak | Aturan seluruh SKU | Terkonfirmasi |
| `is_purchasable` | boolean | Tidak | Aturan seluruh SKU | Terkonfirmasi |
| `is_inventory_item` | boolean | Tidak | Aturan seluruh SKU | Terkonfirmasi |
| `tracking_mode` | varchar(20) | Tidak | None/Lot/Serial | Terkonfirmasi |
| `track_expiry` | boolean | Tidak | Expiry tracking bersama | Terkonfirmasi |
| `shelf_life_days` | int | Ya | Default expiry receipt/production | Terkonfirmasi |
| `valuation_method` | varchar(30) | Ya | Valuation inventory bersama | Terkonfirmasi |
| `picking_strategy` | varchar(20) | Ya | Picking inventory bersama | Terkonfirmasi |
| `sales_tax_code_id` | UUID | Tidak | Sales tax bersama | Terkonfirmasi |
| `purchase_tax_code_id` | UUID | Tidak | Purchase tax bersama | Terkonfirmasi |
| `image_attachment_id` | UUID | Ya | Gambar default template | Terkonfirmasi |
| `status` | varchar(20) | Tidak | Draft/Active/Inactive | Terkonfirmasi |
| `internal_note` | text | Ya | Catatan internal | Terkonfirmasi |
| `custom_data` | JSON | Tidak | Default `{}` | Terkonfirmasi |
| `is_deleted` | boolean | Tidak | Soft delete | Terkonfirmasi |
| `deleted_at` | UTC datetime | Ya | Waktu soft delete | Terkonfirmasi |
| `deleted_by` | UUID | Ya | Pelaku soft delete | Terkonfirmasi |
| `created_at` | UTC datetime | Tidak | Audit create | Terkonfirmasi |
| `created_by` | UUID | Tidak | Pembuat | Terkonfirmasi |
| `updated_at` | UTC datetime | Tidak | Audit update | Terkonfirmasi |
| `updated_by` | UUID | Tidak | Pengubah terakhir | Terkonfirmasi |
| `row_version` | concurrency token | Tidak | Optimistic concurrency | Terkonfirmasi |

### Inheritance, constraint, dan hasil review

- Setiap Product wajib memiliki Template. Template memakai generated code/reference code dan
  tidak pernah dapat dipilih pada transaksi.
- Name/description/kind/category/brand/type/UOM/flags/tracking/valuation/picking/tax serta
  Template custom field diwarisi live tanpa override oleh SKU.
- SKU hanya berbeda pada generated code, attribute combination, identifier, optional image,
  weight/dimensions, Supplier, price, stock, dan SKU custom field.
- Nama SKU dihasilkan dari `Template Name + ordered Attribute Values` dan read-only. Product
  tanpa variant memakai Template Name.
- Template Draft boleh tanpa SKU. Template Active wajib minimal satu SKU aktif dan tepat satu
  default SKU aktif.
- Template Inactive/soft-deleted membuat seluruh SKU tidak tersedia untuk transaksi baru
  tanpa mengubah atau menghapus row SKU.
- Perubahan Template berlaku live untuk transaksi baru; dokumen existing memakai snapshot.
- SKU dan stock/histori tidak ikut soft-delete ketika Template di-soft-delete.

## 33. Product Attribute dan Variant Value

### Tujuan

Mendefinisikan sumbu variant seperti Color, Size, Storage, atau Material; nilai yang boleh
dipakai suatu Template; dan kombinasi nilai yang membentuk SKU Product.

### Tabel yang diusulkan

| Tabel | Fungsi utama |
|---|---|
| `mdm.product_attribute` | Master attribute configurable |
| `mdm.product_attribute_value` | Nilai seperti Red, Blue, 128 GB, XL |
| `mdm.product_template_attribute` | Attribute dan urutan nama pada Template |
| `mdm.product_template_attribute_value` | Nilai yang diizinkan pada Template |
| `mdm.product_variant_value` | Kombinasi nilai milik satu SKU Product |

### Kolom inti

`mdm.product_attribute`:

| Kolom | Aturan awal |
|---|---|
| `id`, `code`, `reference_code`, `name` | Master code generated |
| `display_type` | Select/Color/Button |
| `sort_order`, `is_active` | Urutan dan status |

`mdm.product_attribute_value`:

| Kolom | Aturan awal |
|---|---|
| `attribute_id` | FK Attribute |
| `code`, `reference_code`, `value`, `display_label` | Identitas nilai |
| `color_hex` | Optional untuk Color |
| `sort_order`, `is_active` | Urutan dan status |

### Constraint dan hasil review

- Attribute/Value dikonfigurasi Administrator, memakai generated code/reference code, dan
  display type Select/Color/Button. Text bebas menggunakan Custom Field, bukan variant axis.
- Attribute serta Value memiliki drag-and-drop order yang dinormalisasi 1, 2, 3, ...
- Setiap Template memilih Attribute, order nama, serta allowed values sendiri.
- SKU dibuat selektif. Tombol Generate Combinations menampilkan preview, jumlah SKU yang akan
  dibuat, exhaustion code sequence, dan meminta konfirmasi sebelum menyimpan.
- Setiap SKU wajib tepat satu Value untuk setiap Attribute Template. Unique
  `(product_template_id, variant_combination_hash)` menolak duplicate combination.
- Nama efektif SKU mengikuti Template Name dan ordered Value labels. Perubahan label berlaku
  live pada UI/transaksi baru; dokumen existing mempertahankan snapshot.
- Attribute/Value yang pernah dipakai tidak pernah hard-delete. Inactive mencegah pemakaian
  pada Template baru tetapi tidak merusak Template/SKU existing.
- Melepas allowed value dari Template menampilkan preview SKU terdampak. SKU tetap disimpan
  tetapi effective-inactive untuk transaksi baru; stock dan histori tetap tersedia.
- Perubahan Attribute Template wajib menjamin default SKU masih merupakan kombinasi valid;
  jika tidak, Administrator harus memilih default SKU baru saat Save.

## 34. `mdm.product_category`

### Tujuan

Mengelompokkan Product Template secara hierarkis untuk pencarian, reporting, policy, dan
penyediaan default saat Template baru dibuat.

### Rancangan kolom awal

| Kolom | Tipe logis | Null | Aturan/keterangan | Status |
|---|---|---:|---|---|
| `id` | UUID | Tidak | Primary key | Terkonfirmasi |
| `code` | varchar(50) | Tidak | Kode master generated | Terkonfirmasi |
| `reference_code` | varchar(100) | Ya | Reference lama | Terkonfirmasi |
| `name` | varchar(150) | Tidak | Unik dalam parent yang sama | Terkonfirmasi |
| `description` | text | Ya | Deskripsi | Terkonfirmasi |
| `parent_category_id` | UUID | Ya | Hierarki parent-child; banyak root | Terkonfirmasi |
| `allowed_item_kind` | varchar(20) | Ya | Optional pembatas Stock/NonStock/Service/Bundle | Terkonfirmasi |
| `default_product_type_id` | UUID | Ya | Nilai awal Template | Terkonfirmasi |
| `default_base_uom_id` | UUID | Ya | Nilai awal Template | Terkonfirmasi |
| `default_sales_uom_id` | UUID | Ya | Nilai awal Template | Terkonfirmasi |
| `default_sales_tax_code_id` | UUID | Ya | Nilai awal Template | Terkonfirmasi |
| `default_purchase_tax_code_id` | UUID | Ya | Nilai awal Template | Terkonfirmasi |
| `default_valuation_method` | varchar(30) | Ya | Nilai awal inventory Template | Terkonfirmasi |
| `default_picking_strategy` | varchar(20) | Ya | Nilai awal inventory Template | Terkonfirmasi |
| `image_attachment_id` | UUID | Ya | Gambar/icon category | Terkonfirmasi |
| `sort_order` | int | Tidak | Drag-and-drop order pada tree/picker | Terkonfirmasi |
| `is_active` | boolean | Tidak | Dapat dipilih Template baru | Terkonfirmasi |
| `internal_note` | text | Ya | Catatan internal | Terkonfirmasi |
| `custom_data` | JSON | Tidak | Default `{}` | Terkonfirmasi |
| `is_deleted` | boolean | Tidak | Soft delete | Terkonfirmasi |
| `deleted_at` | UTC datetime | Ya | Waktu soft delete | Terkonfirmasi |
| `deleted_by` | UUID | Ya | Pelaku soft delete | Terkonfirmasi |
| `created_at` | UTC datetime | Tidak | Audit create | Terkonfirmasi |
| `created_by` | UUID | Tidak | Pembuat | Terkonfirmasi |
| `updated_at` | UTC datetime | Tidak | Audit update | Terkonfirmasi |
| `updated_by` | UUID | Tidak | Pengubah terakhir | Terkonfirmasi |
| `row_version` | concurrency token | Tidak | Optimistic concurrency | Terkonfirmasi |

### Constraint dan hasil review

- Category memakai generated code/reference code dan hierarchy bebas cycle dengan banyak root.
- Nama unik case-insensitive dalam parent yang sama; root memakai scope parent null.
- Allowed item kind optional membatasi Template baru atau pemindahan Template.
- Category dapat menyediakan initial Product Type, base/sales UOM, sales/purchase tax,
  valuation, dan picking. Nilai disalin saat Template dibuat dan dapat diubah pada Template.
- Perubahan default Category tidak mengubah Template existing. Pemindahan Template juga tidak
  mengubah konfigurasi Template otomatis.
- Tree order mendukung drag-and-drop dan normalized order.
- Perubahan tidak memerlukan approval tetapi wajib diaudit.
- Inactive/soft-deleted Category ditolak untuk assignment baru. Template existing tetap
  mereferensikannya dan dapat menyelesaikan transaksi lama.
- Soft delete tidak mewajibkan pemindahan child/Template. Child aktif tetap dapat dipilih dan
  UI mempertahankan breadcrumb archived parent untuk user berizin agar hierarchy tidak rancu.

## 35. `mdm.brand`

### Tujuan

Menyimpan merek Product Template. Brand bersifat optional pada Template dan berbeda dari
Supplier maupun perusahaan pemilik/manufacturer merek.

### Rancangan kolom awal

| Kolom | Tipe logis | Null | Aturan/keterangan | Status |
|---|---|---:|---|---|
| `id` | UUID | Tidak | Primary key | Terkonfirmasi |
| `code` | varchar(50) | Tidak | Kode master generated | Terkonfirmasi |
| `reference_code` | varchar(100) | Ya | Reference lama | Terkonfirmasi |
| `name` | varchar(150) | Tidak | Unik global case-insensitive | Terkonfirmasi |
| `legal_owner_name` | varchar(200) | Ya | Nama legal pemilik merek | Terkonfirmasi |
| `owner_business_partner_id` | UUID | Ya | Optional link Business Partner owner/manufacturer | Terkonfirmasi |
| `country_code` | char(2) | Ya | Negara asal Brand | Terkonfirmasi |
| `website` | varchar(255) | Ya | Website Brand | Terkonfirmasi |
| `logo_attachment_id` | UUID | Ya | Logo Brand | Terkonfirmasi |
| `description` | text | Ya | Deskripsi | Terkonfirmasi |
| `merged_into_brand_id` | UUID | Ya | Target kanonis hasil merge | Terkonfirmasi |
| `is_active` | boolean | Tidak | Dapat dipilih Template baru | Terkonfirmasi |
| `internal_note` | text | Ya | Catatan internal | Terkonfirmasi |
| `custom_data` | JSON | Tidak | Default `{}` | Terkonfirmasi |
| `is_deleted` | boolean | Tidak | Soft delete | Terkonfirmasi |
| `deleted_at` | UTC datetime | Ya | Waktu soft delete | Terkonfirmasi |
| `deleted_by` | UUID | Ya | Pelaku soft delete | Terkonfirmasi |
| `created_at` | UTC datetime | Tidak | Audit create | Terkonfirmasi |
| `created_by` | UUID | Tidak | Pembuat | Terkonfirmasi |
| `updated_at` | UTC datetime | Tidak | Audit update | Terkonfirmasi |
| `updated_by` | UUID | Tidak | Pengubah terakhir | Terkonfirmasi |
| `row_version` | concurrency token | Tidak | Optimistic concurrency | Terkonfirmasi |

### Constraint dan hasil review

- Brand memakai generated code/reference code dan tidak mempunyai hierarchy.
- Nama unik global case-insensitive. Legal owner dipisahkan dari display name.
- Owner/manufacturer Business Partner, country, website, logo, dan description optional.
- Satu Product Template maksimal satu Brand.
- Merge memindahkan Template ke Brand target secara atomik, source di-soft-delete, mapping
  kanonis serta before/after diaudit, dan snapshot dokumen existing tidak berubah.
- Perubahan tidak memerlukan approval tetapi wajib diaudit.
- Inactive/soft-deleted tidak dapat dipilih baru. Template existing tetap mereferensikannya;
  Brand boleh di-soft-delete tanpa pemindahan terlebih dahulu.
- Perubahan nama/logo berlaku live untuk Template/transaksi baru; dokumen existing memakai snapshot.

## 36. `mdm.product_type`

### Tujuan

Memberi satu klasifikasi bisnis wajib pada Product Template, misalnya Raw Material,
Finished Goods, Merchandise, Spare Part, Asset, atau Consumable. Product Type berbeda dari
Category karena Type tidak digunakan sebagai tree navigasi.

### Rancangan kolom awal

| Kolom | Tipe logis | Null | Aturan/keterangan | Status |
|---|---|---:|---|---|
| `id` | UUID | Tidak | Primary key | Terkonfirmasi |
| `code` | varchar(50) | Tidak | Kode master generated | Terkonfirmasi |
| `reference_code` | varchar(100) | Ya | Reference lama | Terkonfirmasi |
| `name` | varchar(150) | Tidak | Unik global case-insensitive | Terkonfirmasi |
| `description` | text | Ya | Deskripsi/kriteria penggunaan | Terkonfirmasi |
| `allowed_item_kind` | varchar(20) | Ya | Optional Stock/NonStock/Service/Bundle | Terkonfirmasi |
| `default_is_sellable` | boolean | Ya | Optional nilai awal Template | Terkonfirmasi |
| `default_is_purchasable` | boolean | Ya | Optional nilai awal Template | Terkonfirmasi |
| `default_is_inventory_item` | boolean | Ya | Optional nilai awal Template | Terkonfirmasi |
| `default_tracking_mode` | varchar(20) | Ya | Optional nilai awal Template | Terkonfirmasi |
| `default_valuation_method` | varchar(30) | Ya | Optional nilai awal Template | Terkonfirmasi |
| `default_picking_strategy` | varchar(20) | Ya | Optional nilai awal Template | Terkonfirmasi |
| `sort_order` | int | Tidak | Drag-and-drop order | Terkonfirmasi |
| `is_active` | boolean | Tidak | Dapat dipilih Template baru | Terkonfirmasi |
| `internal_note` | text | Ya | Catatan internal | Terkonfirmasi |
| `custom_data` | JSON | Tidak | Default `{}` | Terkonfirmasi |
| `is_deleted` | boolean | Tidak | Soft delete | Terkonfirmasi |
| `deleted_at` | UTC datetime | Ya | Waktu soft delete | Terkonfirmasi |
| `deleted_by` | UUID | Ya | Pelaku soft delete | Terkonfirmasi |
| `created_at` | UTC datetime | Tidak | Audit create | Terkonfirmasi |
| `created_by` | UUID | Tidak | Pembuat | Terkonfirmasi |
| `updated_at` | UTC datetime | Tidak | Audit update | Terkonfirmasi |
| `updated_by` | UUID | Tidak | Pengubah terakhir | Terkonfirmasi |
| `row_version` | concurrency token | Tidak | Optimistic concurrency | Terkonfirmasi |

### Constraint dan hasil review

- Type memakai generated code/reference code, flat tanpa hierarchy, dan nama unik global
  case-insensitive.
- Setiap Template tepat satu Type; satu Type dapat dipakai lintas Category.
- Allowed item kind optional membatasi Template baru atau perubahan Type.
- Type menyediakan initial flags Sellable/Purchasable/Inventory, tracking, valuation, dan
  picking. Nilai disalin saat Template dibuat dan selanjutnya dapat diubah pada Template.
- Perubahan default Type tidak mengubah Template existing.
- Drag-and-drop order didukung dan dinormalisasi.
- Perubahan tidak memerlukan approval tetapi wajib diaudit.
- Inactive/soft-deleted tidak dapat dipilih baru; Template existing tetap mempertahankan
  reference tanpa wajib dipindahkan.

## 37. `mdm.uom_category` dan `mdm.uom`

### Tujuan

Mendefinisikan satuan ukuran dan dimensinya agar quantity, conversion, rounding, inventory,
harga, serta laporan menggunakan aturan yang konsisten.

### `mdm.uom_category`

| Kolom | Tipe logis | Null | Aturan/keterangan | Status |
|---|---|---:|---|---|
| `id` | UUID | Tidak | Primary key | Terkonfirmasi |
| `code` | varchar(50) | Tidak | Kode master generated | Terkonfirmasi |
| `reference_code` | varchar(100) | Ya | Reference lama | Terkonfirmasi |
| `name` | varchar(100) | Tidak | Quantity/Weight/Length/Volume/Area/Time/Custom | Terkonfirmasi |
| `is_system` | boolean | Tidak | Category bawaan atau custom | Terkonfirmasi |
| `is_active` | boolean | Tidak | Dapat digunakan UOM baru | Terkonfirmasi |
| `internal_note` | text | Ya | Catatan internal | Terkonfirmasi |
| `is_deleted` | boolean | Tidak | Soft delete | Terkonfirmasi |
| `created_at`, `created_by` | audit | Tidak | Audit create | Terkonfirmasi |
| `updated_at`, `updated_by` | audit | Tidak | Audit update | Terkonfirmasi |
| `row_version` | concurrency token | Tidak | Optimistic concurrency | Terkonfirmasi |

### `mdm.uom`

| Kolom | Tipe logis | Null | Aturan/keterangan | Status |
|---|---|---:|---|---|
| `id` | UUID | Tidak | Primary key | Terkonfirmasi |
| `uom_category_id` | UUID | Tidak | FK UOM Category | Terkonfirmasi |
| `code` | varchar(50) | Tidak | Kode master generated | Terkonfirmasi |
| `reference_code` | varchar(100) | Ya | Reference lama | Terkonfirmasi |
| `name` | varchar(100) | Tidak | Nama satuan | Terkonfirmasi |
| `symbol` | varchar(20) | Tidak | pcs, kg, m, L, dll. | Terkonfirmasi |
| `unece_code` | varchar(10) | Ya | Standard code integrasi/e-invoice | Terkonfirmasi |
| `decimal_precision` | int | Tidak | Jumlah digit pecahan quantity | Terkonfirmasi |
| `rounding_increment` | decimal(19,9) | Tidak | Kelipatan pembulatan minimum | Terkonfirmasi |
| `rounding_method` | varchar(20) | Tidak | HalfUp/HalfEven/Up/Down | Terkonfirmasi |
| `allow_fraction` | boolean | Tidak | Apakah quantity pecahan diizinkan | Terkonfirmasi |
| `is_reference_uom` | boolean | Tidak | Satu reference UOM per Category | Terkonfirmasi |
| `factor_to_reference` | decimal(28,12) | Ya | Global standard; reference=1, packaging=null | Terkonfirmasi |
| `is_active` | boolean | Tidak | Dapat dipilih baru | Terkonfirmasi |
| `internal_note` | text | Ya | Catatan internal | Terkonfirmasi |
| `custom_data` | JSON | Tidak | Default `{}` | Terkonfirmasi |
| `is_deleted` | boolean | Tidak | Soft delete | Terkonfirmasi |
| `created_at`, `created_by` | audit | Tidak | Audit create | Terkonfirmasi |
| `updated_at`, `updated_by` | audit | Tidak | Audit update | Terkonfirmasi |
| `row_version` | concurrency token | Tidak | Optimistic concurrency | Terkonfirmasi |

### Constraint dan hasil review

- Category/UOM memakai generated code/reference code. Category bawaan: Quantity, Weight,
  Length, Volume, Area, Time, Custom; Administrator dapat menambah custom category.
- Setiap Category tepat satu reference UOM. Name dan symbol unik case-insensitive dalam Category.
- Decimal precision, fraction policy, rounding increment, dan HalfUp/HalfEven/Up/Down
  dikonfigurasi per UOM. UNECE code optional.
- Global standard conversion menggunakan `factor_to_reference`; reference wajib 1. Packaging
  Product-specific memiliki factor null pada master UOM dan dikonversi melalui Product UOM.
- Setelah dipakai transaksi, Category, reference status, factor, precision, fraction, dan
  rounding terkunci. Koreksi dilakukan dengan UOM baru agar makna histori stabil.
- Perubahan tidak memerlukan approval tetapi wajib diaudit.
- Inactive/soft-deleted tidak dapat dipilih baru; Product/transaksi existing mempertahankan
  reference dan snapshot.

## 38. `mdm.product_uom`

### Tujuan

Menentukan UOM yang valid untuk setiap SKU Product dan conversion ke base UOM Template,
terutama packaging Product-specific seperti Box, Carton, Pack, Roll, atau Pallet.

### Rancangan kolom awal

| Kolom | Tipe logis | Null | Aturan/keterangan | Status |
|---|---|---:|---|---|
| `id` | UUID | Tidak | Primary key | Terkonfirmasi |
| `product_id` | UUID | Tidak | FK SKU Product | Terkonfirmasi |
| `uom_id` | UUID | Tidak | FK UOM dalam Category yang kompatibel | Terkonfirmasi |
| `conversion_factor_to_base` | decimal(28,12) | Tidak | 1 UOM = factor × base UOM | Terkonfirmasi |
| `is_base_uom` | boolean | Tidak | Tepat satu, harus sama dengan Template base UOM | Terkonfirmasi |
| `is_sales_uom` | boolean | Tidak | Boleh digunakan Sales | Terkonfirmasi |
| `is_purchase_uom` | boolean | Tidak | Boleh digunakan Purchasing | Terkonfirmasi |
| `is_inventory_uom` | boolean | Tidak | Boleh digunakan operasi Inventory | Terkonfirmasi |
| `version_no` | int | Tidak | Versi conversion, mulai 1 | Terkonfirmasi |
| `effective_from` | UTC datetime | Tidak | Awal berlaku conversion | Terkonfirmasi |
| `is_current` | boolean | Tidak | Versi aktif Product–UOM | Terkonfirmasi |
| `is_active` | boolean | Tidak | Dapat dipilih pada transaksi baru | Terkonfirmasi |
| `internal_note` | text | Ya | Catatan internal | Terkonfirmasi |
| `created_at`, `created_by` | audit | Tidak | Audit create | Terkonfirmasi |
| `updated_at`, `updated_by` | audit | Tidak | Audit update draft/unreferenced | Terkonfirmasi |
| `row_version` | concurrency token | Tidak | Optimistic concurrency | Terkonfirmasi |

### Constraint dan hasil review

- Setiap SKU otomatis memiliki base Product UOM factor 1 yang sama dengan Template base UOM.
- Formula final: `quantity_base = quantity_selected × conversion_factor_to_base`.
- Factor mendukung 12 digit decimal dan harus lebih besar dari 0.
- Satu current conversion per `(product_id, uom_id)` dan tepat satu base UOM per Product.
- UOM dapat sekaligus Sales/Purchase/Inventory. Template default Sales UOM wajib aktif pada
  seluruh SKU; Supplier–Product UOM wajib aktif sebagai Purchase UOM.
- Global standard factor wajib digunakan tanpa override. Packaging yang global factor-nya
  null wajib mempunyai Product conversion.
- Setelah digunakan, conversion immutable. Perubahan membuat versi baru dan effective time;
  versi lama menjadi non-current tetapi tetap tersimpan.
- Perubahan tidak memerlukan approval tetapi wajib diaudit.
- Inactive conversion ditolak untuk transaksi baru; stock/transaksi existing memakai
  conversion version/snapshot lama.

## 39. `mdm.currency`

### Tujuan

Menyimpan mata uang transaksi dan metadata presisi/formatnya. Base currency dipilih pada
Company, bukan ditandai langsung pada master Currency.

### Rancangan kolom awal

| Kolom | Tipe logis | Null | Aturan/keterangan | Status |
|---|---|---:|---|---|
| `id` | UUID | Tidak | Primary key | Terkonfirmasi |
| `code` | varchar(50) | Tidak | Internal master code generated | Terkonfirmasi |
| `reference_code` | varchar(100) | Ya | Reference lama | Terkonfirmasi |
| `currency_code` | varchar(10) | Tidak | Unique uppercase: IDR/USD/custom | Terkonfirmasi |
| `iso_code` | char(3) | Ya | ISO 4217 alpha; null untuk custom | Terkonfirmasi |
| `iso_numeric_code` | char(3) | Ya | ISO 4217 numeric code | Terkonfirmasi |
| `name` | varchar(100) | Tidak | Nama mata uang | Terkonfirmasi |
| `symbol` | varchar(20) | Tidak | Rp/$/S$/dll. | Terkonfirmasi |
| `minor_unit_digits` | int | Tidak | Decimal digits amount | Terkonfirmasi |
| `rounding_increment` | decimal(19,9) | Tidak | Monetary rounding minimum | Terkonfirmasi |
| `symbol_position` | varchar(10) | Tidak | Before/After | Terkonfirmasi |
| `is_iso_currency` | boolean | Tidak | ISO resmi atau custom | Terkonfirmasi |
| `is_sales_enabled` | boolean | Tidak | Dapat dipakai transaksi Sales | Terkonfirmasi |
| `is_purchase_enabled` | boolean | Tidak | Dapat dipakai transaksi Purchasing | Terkonfirmasi |
| `is_active` | boolean | Tidak | Status global seluruh modul | Terkonfirmasi |
| `internal_note` | text | Ya | Catatan internal | Terkonfirmasi |
| `custom_data` | JSON | Tidak | Default `{}` | Terkonfirmasi |
| `is_deleted` | boolean | Tidak | Soft delete | Terkonfirmasi |
| `deleted_at` | UTC datetime | Ya | Waktu soft delete | Terkonfirmasi |
| `deleted_by` | UUID | Ya | Pelaku soft delete | Terkonfirmasi |
| `created_at`, `created_by` | audit | Tidak | Audit create | Terkonfirmasi |
| `updated_at`, `updated_by` | audit | Tidak | Audit update | Terkonfirmasi |
| `row_version` | concurrency token | Tidak | Optimistic concurrency | Terkonfirmasi |

### Constraint dan hasil review

- Internal generated code/reference code tetap digunakan. Daftar ISO 4217 disediakan sistem
  dan Administrator mengaktifkan mata uang yang diperlukan.
- `currency_code` unik uppercase untuk ISO/custom. `iso_code` unik bila terisi.
- Custom/non-ISO didukung. Name, symbol, digits, rounding, dan symbol position wajib.
- Minor digits default mengikuti ISO dan dapat diubah sebelum penggunaan pertama. Setelah
  transaksi, currency/ISO code, digits, dan rounding terkunci.
- Base currency hanya ditentukan pada Company.
- Global active ditambah Sales/Purchase enabled agar availability dapat dibatasi per modul.
- Perubahan tidak memerlukan approval tetapi wajib diaudit.
- Inactive/soft-deleted ditolak untuk transaksi baru; histori mempertahankan reference/snapshot.
- Currency base Company atau yang direferensikan konfigurasi aktif tidak dapat dinonaktifkan
  atau di-soft-delete sampai dependency dilepas.

## 40. `mdm.exchange_rate`

### Tujuan

Menyimpan kurs bertanggal dan berversi untuk konversi transaksi, accounting, pembayaran,
valuation, dan reporting multi-currency.

### Rancangan kolom awal

| Kolom | Tipe logis | Null | Aturan/keterangan | Status |
|---|---|---:|---|---|
| `id` | UUID | Tidak | Primary key | Terkonfirmasi |
| `currency_id` | UUID | Tidak | Foreign/custom Currency | Terkonfirmasi |
| `base_currency_id` | UUID | Tidak | Snapshot Company base Currency | Terkonfirmasi |
| `rate_date` | date | Tidak | Business date kurs | Terkonfirmasi |
| `rate` | decimal(28,12) | Tidak | 1 Currency = rate × base Currency | Terkonfirmasi |
| `source_type` | varchar(20) | Tidak | Basic: Manual | Terkonfirmasi |
| `version_no` | int | Tidak | Versi Currency/date, mulai 1 | Terkonfirmasi |
| `effective_at` | UTC datetime | Tidak | Waktu versi menjadi current | Terkonfirmasi |
| `is_current` | boolean | Tidak | Current version untuk Currency/date | Terkonfirmasi |
| `supersedes_rate_id` | UUID | Ya | Versi sebelumnya yang dikoreksi | Terkonfirmasi |
| `internal_note` | text | Ya | Catatan internal | Terkonfirmasi |
| `created_at`, `created_by` | audit | Tidak | Audit create | Terkonfirmasi |
| `row_version` | concurrency token | Tidak | Optimistic concurrency | Terkonfirmasi |

### Aturan basic

- Hanya satu standard rate terhadap Company base currency; Buy/Sell/Middle/Accounting belum
  dipisahkan pada versi awal.
- Formula: `amount_base = amount_currency × rate` dengan presisi 12 decimal.
- Sumber awal hanya Manual oleh user berizin; tidak ada approval, BI feed, API, atau import.
- Unique current `(currency_id, base_currency_id, rate_date)`.
- Dokumen mencari current rate terbaru dengan `rate_date <= document_date`. Jika tanggal rate
  lebih lama, UI menampilkan source date dengan warning tetapi tetap dapat melanjutkan.
- Dokumen menyimpan `exchange_rate_id`, rate, rate date, foreign amount, dan base amount
  sebagai snapshot.
- Rate yang sudah disimpan immutable. Koreksi selalu membuat versi baru, menandai versi lama
  non-current, dan seluruh perubahan diaudit.
- Same-currency rate adalah 1 secara implicit. Inverse/cross currency dihitung melalui base
  dan tidak disimpan sebagai row duplikat.
- Exchange Rate tidak memakai soft delete. Semua versi dipertahankan permanen.

## 41. Sales/Purchase Price List dan version

### Tujuan

Menyimpan identitas dan versi daftar harga Sales/Purchasing secara terpisah. Customer Group
mereferensikan Sales Price List dan Supplier Group mereferensikan Purchase Price List.

### Header terpisah

Tabel `mdm.sales_price_list` dan `mdm.purchase_price_list` menggunakan struktur yang sama:

| Kolom | Tipe logis | Null | Aturan/keterangan | Status |
|---|---|---:|---|---|
| `id` | UUID | Tidak | Primary key | Terkonfirmasi |
| `code` | varchar(50) | Tidak | Kode master generated | Terkonfirmasi |
| `reference_code` | varchar(100) | Ya | Reference lama | Terkonfirmasi |
| `name` | varchar(150) | Tidak | Nama Price List | Terkonfirmasi |
| `currency_id` | UUID | Tidak | Satu Currency per Price List | Terkonfirmasi |
| `branch_id` | UUID | Ya | Null global; terisi untuk branch-specific | Terkonfirmasi |
| `tax_inclusive` | boolean | Tidak | Harga sudah termasuk pajak | Terkonfirmasi |
| `is_active` | boolean | Tidak | Dapat di-assign/dipakai baru | Terkonfirmasi |
| `internal_note` | text | Ya | Catatan internal | Terkonfirmasi |
| `custom_data` | JSON | Tidak | Default `{}` | Terkonfirmasi |
| `is_deleted` | boolean | Tidak | Soft delete | Terkonfirmasi |
| `deleted_at` | UTC datetime | Ya | Waktu soft delete | Terkonfirmasi |
| `deleted_by` | UUID | Ya | Pelaku soft delete | Terkonfirmasi |
| `created_at`, `created_by` | audit | Tidak | Audit create | Terkonfirmasi |
| `updated_at`, `updated_by` | audit | Tidak | Audit update header | Terkonfirmasi |
| `row_version` | concurrency token | Tidak | Optimistic concurrency | Terkonfirmasi |

### Version terpisah

`mdm.sales_price_list_version` dan `mdm.purchase_price_list_version`:

| Kolom | Aturan utama |
|---|---|
| `id`, `price_list_id`, `version_no` | Unique version per header |
| `valid_from`, `valid_to` | Wajib; valid-to default `9999-12-31` |
| `status` | Draft/Published/Superseded |
| `published_at`, `published_by` | Audit Publish |
| `created_at`, `created_by`, `row_version` | Audit/concurrency |

### Constraint dan hasil review

- Sales/Purchase dipisahkan menjadi tabel header, version, dan item masing-masing.
- Generated code/reference code, satu Currency, Company-global/Branch-specific, serta
  tax-inclusive/tax-exclusive didukung.
- Tidak ada base Price List inheritance, markup/discount derivation, priority, atau fallback.
- Sales Price List adalah sumber base selling price. Discount transaksi diproses terpisah.
- Assignment default hanya melalui Customer Group/Supplier Group, bukan langsung Business Partner.
- Version memakai Draft → Publish tanpa approval. Period Published dalam satu header tidak
  boleh overlap. Published immutable; perubahan membuat Draft version baru.
- Inactive/soft-deleted tidak dapat di-assign/dipilih baru. Transaksi existing menyimpan
  header/version, currency, tax mode, unit price, discount, tax, dan net price snapshot.

## 42. Sales/Purchase Price List Item

### Tujuan

Menyimpan base selling price per SKU/UOM dan reference purchase price per Supplier–Product/UOM
pada version Price List yang immutable setelah Publish.

### Rancangan awal

`mdm.sales_price_list_item`:

| Kolom | Tipe logis | Null | Aturan/keterangan | Status |
|---|---|---:|---|---|
| `id` | UUID | Tidak | Primary key | Terkonfirmasi |
| `sales_price_list_version_id` | UUID | Tidak | FK Sales version | Terkonfirmasi |
| `product_id` | UUID | Tidak | FK SKU Product | Terkonfirmasi |
| `uom_id` | UUID | Tidak | Active Sales Product UOM | Terkonfirmasi |
| `minimum_quantity` | decimal(19,6) | Tidak | Quantity tier, default 0 | Terkonfirmasi |
| `unit_price` | decimal(19,6) | Tidak | Dalam Currency header | Terkonfirmasi |
| `internal_note` | text | Ya | Catatan internal | Terkonfirmasi |

`mdm.purchase_price_list_item`:

| Kolom | Tipe logis | Null | Aturan/keterangan | Status |
|---|---|---:|---|---|
| `id` | UUID | Tidak | Primary key | Terkonfirmasi |
| `purchase_price_list_version_id` | UUID | Tidak | FK Purchase version | Terkonfirmasi |
| `supplier_product_id` | UUID | Tidak | Supplier dan SKU sumber | Terkonfirmasi |
| `uom_id` | UUID | Tidak | Active Purchase Product UOM | Terkonfirmasi |
| `minimum_quantity` | decimal(19,6) | Tidak | Quantity tier, default 0 | Terkonfirmasi |
| `unit_price` | decimal(19,6) | Tidak | Dalam Currency header | Terkonfirmasi |
| `internal_note` | text | Ya | Catatan internal | Terkonfirmasi |

Kedua item memiliki `created_at`, `created_by`, `updated_at`, `updated_by`, dan `row_version`.
Published item tidak memakai soft delete; histori version dipertahankan permanen.

### Constraint dan hasil review

- Sales Price per SKU; Purchase Price per Supplier–Product. UOM wajib aktif pada Product UOM
  dan diizinkan untuk proses Sales/Purchase terkait.
- Quantity tier berlaku untuk keduanya. Unique version + Product/SupplierProduct + UOM +
  minimum quantity; tier yang paling besar namun `<= document quantity` dipilih.
- Quantity dan unit price mendukung 6 decimal. Negative price ditolak. Zero price diperbolehkan
  dengan warning, explicit confirmation, dan audit user pembuat/publisher.
- Missing Sales item memblokir Quotation/SO karena tidak ada fallback. Pesan menyebut SKU,
  UOM, Price List version, quantity, dan tanggal yang gagal.
- RFQ dapat dibuat tanpa Purchase price. Supplier quotation atau input manual user berizin
  dapat menjadi harga; PO wajib memiliki final price.
- Sales base price tidak dapat dioverride pada dokumen; perubahan menggunakan discount.
  Purchase price dapat dioverride sesuai permission tanpa mengubah Price List.
- Bulk import Excel/CSV wajib menyediakan validation preview, duplicate/error rows, dan
  atomic commit agar publish tidak menghasilkan data parsial.
- Published item immutable dan tidak di-soft-delete. Koreksi selalu melalui Draft version baru.

## 43. `mdm.bank`

### Tujuan

Menyimpan institusi bank yang dipakai rekening Company dan Business Partner. Bank berbeda
dari rekening; satu Bank dapat direferensikan banyak rekening.

### Rancangan kolom awal

| Kolom | Tipe logis | Null | Aturan/keterangan | Status |
|---|---|---:|---|---|
| `id` | UUID | Tidak | Primary key | Terkonfirmasi |
| `code` | varchar(50) | Tidak | Internal master code generated | Terkonfirmasi |
| `reference_code` | varchar(100) | Ya | Reference lama | Terkonfirmasi |
| `bank_code` | varchar(30) | Tidak | Kode bank lokal/clearing | Terkonfirmasi |
| `name` | varchar(200) | Tidak | Nama resmi bank | Terkonfirmasi |
| `short_name` | varchar(100) | Ya | Nama singkat untuk picker | Terkonfirmasi |
| `bank_type` | varchar(30) | Tidak | Commercial/Rural/Digital/Central/Other | Terkonfirmasi |
| `country_code` | char(2) | Tidak | Negara institusi bank | Terkonfirmasi |
| `swift_bic` | varchar(20) | Ya | Default SWIFT/BIC | Terkonfirmasi |
| `website` | varchar(255) | Ya | Website bank | Terkonfirmasi |
| `logo_attachment_id` | UUID | Ya | Logo bank | Terkonfirmasi |
| `merged_into_bank_id` | UUID | Ya | Target kanonis hasil merge | Terkonfirmasi |
| `is_active` | boolean | Tidak | Dapat dipilih rekening baru | Terkonfirmasi |
| `internal_note` | text | Ya | Catatan internal | Terkonfirmasi |
| `custom_data` | JSON | Tidak | Default `{}` | Terkonfirmasi |
| `is_deleted` | boolean | Tidak | Soft delete | Terkonfirmasi |
| `deleted_at` | UTC datetime | Ya | Waktu soft delete | Terkonfirmasi |
| `deleted_by` | UUID | Ya | Pelaku soft delete | Terkonfirmasi |
| `created_at`, `created_by` | audit | Tidak | Audit create | Terkonfirmasi |
| `updated_at`, `updated_by` | audit | Tidak | Audit update | Terkonfirmasi |
| `row_version` | concurrency token | Tidak | Optimistic concurrency | Terkonfirmasi |

### Constraint dan hasil review

- Internal generated code/reference code tetap ada selain bank code. Daftar bank Indonesia
  disediakan sistem dan Administrator dapat menambah Bank domestik/asing.
- Unique case-insensitive `(country_code, bank_code)`. Nama sama dengan code berbeda boleh
  disimpan setelah warning dan confirmation.
- Type Commercial, Rural/BPR, Digital, Central, Other cukup.
- Country wajib; short name, SWIFT/BIC, website, dan logo optional.
- Bank Branch tidak menjadi master; branch name disimpan sebagai text pada rekening.
- Merge memindahkan reference rekening secara atomik, source di-soft-delete, dan diaudit.
- Perubahan/merge tidak memerlukan approval tetapi wajib diaudit.
- Inactive/soft-deleted tidak dapat dipilih rekening baru. Rekening existing tetap memiliki
  reference; Bank boleh di-soft-delete tanpa memindahkan rekening lebih dulu.
- Perubahan nama/logo berlaku live untuk picker/transaksi baru; payment lama memakai snapshot.

## 44. `mdm.payment_term` dan `mdm.payment_term_line`

### Tujuan

Mendefinisikan jadwal jatuh tempo satu kali atau cicilan untuk invoice Customer dan Supplier.
Dokumen menyimpan schedule snapshot agar perubahan master tidak mengubah piutang/hutang lama.

### `mdm.payment_term`

| Kolom | Tipe logis | Null | Aturan/keterangan | Status |
|---|---|---:|---|---|
| `id` | UUID | Tidak | Primary key | Terkonfirmasi |
| `code` | varchar(50) | Tidak | Kode master generated | Terkonfirmasi |
| `reference_code` | varchar(100) | Ya | Reference lama | Terkonfirmasi |
| `name` | varchar(150) | Tidak | Nama Payment Term | Terkonfirmasi |
| `applies_to` | varchar(20) | Tidak | Sales/Purchase/Both | Terkonfirmasi |
| `business_day_adjustment` | varchar(20) | Tidak | NextBusinessDay | Terkonfirmasi |
| `description` | text | Ya | Deskripsi yang dapat tampil di dokumen | Terkonfirmasi |
| `is_active` | boolean | Tidak | Dapat dipilih Group/dokumen baru | Terkonfirmasi |
| `internal_note` | text | Ya | Catatan internal | Terkonfirmasi |
| `custom_data` | JSON | Tidak | Default `{}` | Terkonfirmasi |
| `is_deleted` | boolean | Tidak | Soft delete | Terkonfirmasi |
| `deleted_at` | UTC datetime | Ya | Waktu soft delete | Terkonfirmasi |
| `deleted_by` | UUID | Ya | Pelaku soft delete | Terkonfirmasi |
| `created_at`, `created_by` | audit | Tidak | Audit create | Terkonfirmasi |
| `updated_at`, `updated_by` | audit | Tidak | Audit update | Terkonfirmasi |
| `row_version` | concurrency token | Tidak | Optimistic concurrency | Terkonfirmasi |

### `mdm.payment_term_line`

| Kolom | Tipe logis | Null | Aturan/keterangan | Status |
|---|---|---:|---|---|
| `id` | UUID | Tidak | Primary key | Terkonfirmasi |
| `payment_term_id` | UUID | Tidak | FK header | Terkonfirmasi |
| `sequence_no` | int | Tidak | Urutan installment | Terkonfirmasi |
| `percentage` | decimal(7,4) | Tidak | Persentase invoice | Terkonfirmasi |
| `due_basis` | varchar(30) | Tidak | InvoiceDate/EndOfMonth/NextMonthDay | Terkonfirmasi |
| `due_days` | int | Tidak | Tambahan hari, minimal 0 | Terkonfirmasi |
| `day_of_month` | int | Ya | 1–31 untuk NextMonthDay | Terkonfirmasi |
| `description` | varchar(255) | Ya | Label installment | Terkonfirmasi |

### Constraint dan hasil review

- Satu master berlaku untuk Sales/Purchase/Both dan memakai generated code/reference code.
- Satu kali due date maupun banyak installment didukung. Basis InvoiceDate/EndOfMonth/
  NextMonthDay cukup.
- Line hanya percentage dan total wajib tepat 100%. Rounding difference dialokasikan pada
  installment terakhir agar total schedule sama dengan invoice amount.
- Due date non-business day digeser ke hari kerja berikutnya menurut calendar Company/Branch.
- Fixed amount dan early-payment discount tidak termasuk scope awal.
- Perubahan tidak memerlukan approval tetapi wajib diaudit dan hanya berlaku ke dokumen baru.
  Invoice existing menyimpan schedule amount, percentage, basis, dan due date snapshot.
- Inactive/soft-deleted tidak dapat dipilih baru; histori tetap mereferensikan term.
- Term yang dipakai Customer/Supplier Group aktif tidak dapat dinonaktifkan/soft-delete sampai
  dependency diganti.

## 45. `mdm.tax_code` dan `mdm.tax_rate_version`

### Tujuan

Mendefinisikan pajak Indonesia dan pajak custom untuk Sales/Purchase dengan rate bertanggal,
account mapping, withholding, serta snapshot transaksi yang dapat diaudit.

### `mdm.tax_code`

| Kolom | Tipe logis | Null | Aturan/keterangan | Status |
|---|---|---:|---|---|
| `id` | UUID | Tidak | Primary key | Terkonfirmasi |
| `code` | varchar(50) | Tidak | Internal master code generated | Terkonfirmasi |
| `reference_code` | varchar(100) | Ya | Reference lama | Terkonfirmasi |
| `government_code` | varchar(50) | Ya | Kode pajak resmi/integrasi | Terkonfirmasi |
| `name` | varchar(150) | Tidak | Nama pajak | Terkonfirmasi |
| `tax_type` | varchar(20) | Tidak | PPN/PPnBM/PPh/Other | Terkonfirmasi |
| `applies_to` | varchar(20) | Tidak | Sales/Purchase/Both | Terkonfirmasi |
| `calculation_method` | varchar(20) | Tidak | Percentage/FixedAmount | Terkonfirmasi |
| `rounding_level` | varchar(20) | Tidak | Line/Document | Terkonfirmasi |
| `calculation_sequence` | int | Tidak | Urutan tampil/hitung; base tetap sama | Terkonfirmasi |
| `is_withholding` | boolean | Tidak | Dipotong/dipungut dari pembayaran | Terkonfirmasi |
| `is_recoverable` | boolean | Tidak | Pajak masukan dapat dikreditkan | Terkonfirmasi |
| `input_tax_account_id` | UUID | Ya | Account pajak masukan | Terkonfirmasi |
| `output_tax_account_id` | UUID | Ya | Account pajak keluaran | Terkonfirmasi |
| `payable_account_id` | UUID | Ya | Account hutang pajak/withholding | Terkonfirmasi |
| `receivable_account_id` | UUID | Ya | Account piutang pajak | Terkonfirmasi |
| `is_active` | boolean | Tidak | Dapat dipilih transaksi baru | Terkonfirmasi |
| `internal_note` | text | Ya | Catatan internal | Terkonfirmasi |
| `custom_data` | JSON | Tidak | Default `{}` | Terkonfirmasi |
| `is_deleted` | boolean | Tidak | Soft delete | Terkonfirmasi |
| `deleted_at`, `deleted_by` | audit | Ya | Soft-delete audit | Terkonfirmasi |
| `created_at`, `created_by` | audit | Tidak | Audit create | Terkonfirmasi |
| `updated_at`, `updated_by` | audit | Tidak | Audit update | Terkonfirmasi |
| `row_version` | concurrency token | Tidak | Optimistic concurrency | Terkonfirmasi |

### `mdm.tax_rate_version`

| Kolom | Tipe logis | Null | Aturan/keterangan | Status |
|---|---|---:|---|---|
| `id` | UUID | Tidak | Primary key | Terkonfirmasi |
| `tax_code_id` | UUID | Tidak | FK Tax Code | Terkonfirmasi |
| `version_no` | int | Tidak | Versi rate | Terkonfirmasi |
| `rate_percentage` | decimal(9,6) | Ya | Untuk Percentage | Terkonfirmasi |
| `fixed_amount` | decimal(19,6) | Ya | Untuk FixedAmount | Terkonfirmasi |
| `valid_from` | date | Tidak | Awal berlaku | Terkonfirmasi |
| `valid_to` | date | Tidak | Default `9999-12-31` | Terkonfirmasi |
| `status` | varchar(20) | Tidak | Draft/PendingApproval/Published/Rejected/Superseded | Terkonfirmasi |
| `submitted_at`, `submitted_by` | audit | Ya | Submit approval | Terkonfirmasi |
| `published_at`, `published_by` | audit | Ya | Approval/Publish audit | Terkonfirmasi |
| `created_at`, `created_by` | audit | Tidak | Create audit | Terkonfirmasi |
| `row_version` | concurrency token | Tidak | Optimistic concurrency | Terkonfirmasi |

### Constraint dan hasil review

- Type PPN/PPnBM/PPh/Other dan applicability Sales/Purchase/Both cukup.
- Internal generated code/reference code serta optional government code digunakan.
- Rate versioned dengan valid dates default max; periode Published tidak boleh overlap.
- Percentage dan FixedAmount didukung. Satu line dapat memakai beberapa Tax Code.
- Compound/tax-on-tax belum digunakan; seluruh tax code pada line memakai taxable base yang sama.
- Inclusive/exclusive berasal dari Price List/dokumen sehingga satu Tax Code dapat dipakai keduanya.
- Input/output/payable/receivable account mapping dikonfigurasi per Tax Code dan divalidasi
  sesuai applies-to/withholding/recoverable.
- Rounding level configurable Line/Document; default Line. Document adjustment disimpan jelas.
- Rate Draft wajib approval satu tingkat sebelum Published. Creator boleh approve sendiri;
  approval actor/time dan version diaudit.
- Seed pajak Indonesia disediakan. Inactive/deleted tidak dapat dipilih baru; dokumen existing
  menyimpan Tax Code, rate version, taxable base, calculated tax, rounding, dan account snapshot.

## 46. `finance.account` (Chart of Account)

### Tujuan

Menyimpan satu struktur Chart of Account Company yang digunakan bersama seluruh Branch,
dengan hierarchy, account type, posting control, multi-currency, dan perlindungan histori.

### Rancangan kolom awal

| Kolom | Tipe logis | Null | Aturan/keterangan | Status |
|---|---|---:|---|---|
| `id` | UUID | Tidak | Primary key | Terkonfirmasi |
| `code` | varchar(50) | Tidak | Internal master code generated | Terkonfirmasi |
| `reference_code` | varchar(100) | Ya | Reference lama | Terkonfirmasi |
| `account_number` | varchar(50) | Tidak | Unique global; ditentukan Administrator | Terkonfirmasi |
| `name` | varchar(200) | Tidak | Nama account | Terkonfirmasi |
| `parent_account_id` | UUID | Ya | Hierarki bebas cycle; independen dari nomor | Terkonfirmasi |
| `account_type_id` | UUID | Tidak | Asset/Liability/Equity/Revenue/Expense | Terkonfirmasi |
| `account_subtype_id` | UUID | Tidak | Configurable subtype dengan system behavior | Terkonfirmasi |
| `normal_balance` | varchar(10) | Tidak | Derived Debit/Credit dari Type; read-only | Terkonfirmasi |
| `is_postable` | boolean | Tidak | Header atau posting account | Terkonfirmasi |
| `is_control_account` | boolean | Tidak | Dikendalikan subledger | Terkonfirmasi |
| `allow_manual_journal` | boolean | Tidak | False wajib untuk control account | Terkonfirmasi |
| `requires_reconciliation` | boolean | Tidak | Open-item reconciliation | Terkonfirmasi |
| `currency_id` | UUID | Ya | Null multi/base; terisi fixed foreign currency | Terkonfirmasi |
| `system_account_key` | varchar(50) | Ya | AR/AP/Inventory/RetainedEarnings/dll. | Terkonfirmasi |
| `status` | varchar(20) | Tidak | Draft/Active/Inactive | Terkonfirmasi |
| `internal_note` | text | Ya | Catatan internal | Terkonfirmasi |
| `custom_data` | JSON | Tidak | Default `{}` | Terkonfirmasi |
| `is_deleted` | boolean | Tidak | Hanya unused account setelah approval | Terkonfirmasi |
| `deleted_at`, `deleted_by` | audit | Ya | Soft-delete audit | Terkonfirmasi |
| `created_at`, `created_by` | audit | Tidak | Audit create | Terkonfirmasi |
| `updated_at`, `updated_by` | audit | Tidak | Audit update | Terkonfirmasi |
| `row_version` | concurrency token | Tidak | Optimistic concurrency | Terkonfirmasi |

### Type/subtype, constraint, dan hasil review

- Satu COA Company digunakan seluruh Branch. Branch/Department/Cost Center menjadi journal
  dimension, bukan COA terpisah.
- `finance.account_type` menyediakan lima system type dan normal balance fixed: Asset/Expense
  Debit; Liability/Equity/Revenue Credit.
- `finance.account_subtype` dapat ditambah Administrator tetapi wajib menunjuk system behavior
  key agar reporting/posting tetap konsisten.
- Internal generated code/reference code terpisah dari account number manual yang unik global.
- Hierarchy bebas cycle dan tidak wajib mengikuti pola nomor. Header tidak postable; posting
  account tidak boleh mempunyai child aktif.
- Control account AR/AP/Inventory/Tax menolak manual journal dan diposting hanya oleh subledger.
- Currency null berarti base/multi-currency; Currency terisi membatasi transaction currency.
- Create, perubahan struktural, activation/inactivation, dan delete unused account memerlukan
  approval satu tingkat. Creator boleh approve sendiri dan seluruh before/after diaudit.
- Setelah pernah diposting, account number/type/subtype/currency/postable/control/system key
  terkunci. Name dan status tetap dapat berubah melalui approval.
- Account used tidak pernah soft/hard delete. Inactive menolak posting baru tetapi histori,
  reconciliation, reversal, dan closing tetap dapat diproses.

## 47. `finance.fiscal_year` dan `finance.fiscal_period`

### Tujuan

Mendefinisikan kalender accounting Company dan mengontrol kapan transaksi/subledger/journal
dapat diposting, dikoreksi, atau ditutup.

### `finance.fiscal_year`

| Kolom | Tipe logis | Null | Aturan/keterangan | Status |
|---|---|---:|---|---|
| `id` | UUID | Tidak | Primary key | Terkonfirmasi |
| `code` | varchar(50) | Tidak | Internal generated code | Terkonfirmasi |
| `reference_code` | varchar(100) | Ya | Reference lama | Terkonfirmasi |
| `name` | varchar(100) | Tidak | Contoh FY2026 | Terkonfirmasi |
| `calendar_type` | varchar(20) | Tidak | Monthly/Period13/445/Custom | Terkonfirmasi |
| `start_date` | date | Tidak | Awal tahun fiskal | Terkonfirmasi |
| `end_date` | date | Tidak | Akhir tahun fiskal | Terkonfirmasi |
| `status` | varchar(20) | Tidak | Draft/Open/Closed | Terkonfirmasi |
| `closed_at`, `closed_by` | audit | Ya | Audit close | Terkonfirmasi |
| `created_at`, `created_by` | audit | Tidak | Audit create | Terkonfirmasi |
| `row_version` | concurrency token | Tidak | Optimistic concurrency | Terkonfirmasi |

### `finance.fiscal_period`

| Kolom | Tipe logis | Null | Aturan/keterangan | Status |
|---|---|---:|---|---|
| `id` | UUID | Tidak | Primary key | Terkonfirmasi |
| `fiscal_year_id` | UUID | Tidak | FK Fiscal Year | Terkonfirmasi |
| `period_no` | int | Tidak | Urutan period | Terkonfirmasi |
| `name` | varchar(100) | Tidak | Nama period | Terkonfirmasi |
| `start_date` | date | Tidak | Awal period | Terkonfirmasi |
| `end_date` | date | Tidak | Akhir period | Terkonfirmasi |
| `status` | varchar(20) | Tidak | Open/SoftClosed/HardClosed; derived module locks | Terkonfirmasi |
| `soft_closed_at`, `soft_closed_by` | audit | Ya | Audit soft close | Terkonfirmasi |
| `hard_closed_at`, `hard_closed_by` | audit | Ya | Audit hard close | Terkonfirmasi |
| `close_note` | text | Ya | Catatan closing/reopen | Terkonfirmasi |
| `row_version` | concurrency token | Tidak | Optimistic concurrency | Terkonfirmasi |

### Module lock, constraint, dan hasil review

- Satu calendar Company digunakan seluruh Branch. Internal generated code/reference code.
- Default Monthly 12; Period13, 4-4-5, dan Custom didukung. Period dibuat otomatis dari
  fiscal start Company dan dapat disesuaikan sebelum Fiscal Year dibuka.
- Period wajib berurutan tanpa gap/overlap dan tepat menutup seluruh Fiscal Year.
- `finance.fiscal_period_module_lock` menyimpan module Sales/Purchase/Inventory/Finance dan
  status Open/SoftClosed/HardClosed. Header period menampilkan effective most-restrictive status.
- SoftClosed hanya menerima posting oleh role/action khusus dan alasan wajib. Setiap exception
  posting diaudit dan dinotifikasi.
- HardClosed menolak seluruh posting. Reopen hanya Administrator melalui approval satu tingkat,
  alasan wajib, audit, dan notifikasi user terkait.
- Closing checklist memvalidasi subledger posted, balanced journals, reconciliation/open item,
  inventory close, depreciation, tax, dan unresolved exception tasks.
- Sistem membuat assigned closing tasks, deadline, reminder, dan bell notification.
- Fiscal Year/Period used tidak pernah soft/hard delete. Draft yang belum direferensikan dapat
  di-soft-delete oleh Administrator dan selalu diaudit.

## 48. `finance.journal_entry` dan `finance.journal_line`

### Tujuan

Menyimpan double-entry journal dari transaksi otomatis maupun manual. Journal Posted bersifat
append-only; koreksi dilakukan dengan reversal dan journal pengganti.

### `finance.journal_entry`

| Kolom | Tipe logis | Null | Aturan/keterangan | Status |
|---|---|---:|---|---|
| `id` | UUID | Tidak | Primary key | Terkonfirmasi |
| `transaction_number` | varchar(50) | Tidak | Prefix + record date + daily running | Terkonfirmasi |
| `document_number` | varchar(70) | Tidak | Document code + transaction number | Terkonfirmasi |
| `journal_date` | date | Tidak | Record date dan period posting | Terkonfirmasi |
| `fiscal_period_id` | UUID | Tidak | Period sesuai journal date | Terkonfirmasi |
| `branch_id` | UUID | Tidak | Branch pemilik journal | Terkonfirmasi |
| `source_type` | varchar(20) | Tidak | Manual/Automatic | Terkonfirmasi |
| `source_resource_id` | UUID | Ya | Wajib untuk Automatic | Terkonfirmasi |
| `source_entity_id` | UUID | Ya | Wajib untuk Automatic | Terkonfirmasi |
| `idempotency_key` | varchar(150) | Ya | Unique untuk Automatic posting event | Terkonfirmasi |
| `description` | varchar(500) | Tidak | Narasi header | Terkonfirmasi |
| `external_reference` | varchar(100) | Ya | Nomor dokumen eksternal | Terkonfirmasi |
| `status` | varchar(20) | Tidak | Draft/PendingApproval/Posted/Reversed/Cancelled | Terkonfirmasi |
| `reversal_of_entry_id` | UUID | Ya | Journal yang dibalik | Terkonfirmasi |
| `reversal_entry_id` | UUID | Ya | Journal reversal | Terkonfirmasi |
| `posted_at`, `posted_by` | audit | Ya | Audit posting | Terkonfirmasi |
| `internal_note` | text | Ya | Catatan internal | Terkonfirmasi |
| `custom_data` | JSON | Tidak | Default `{}` | Terkonfirmasi |
| `created_at`, `created_by` | audit | Tidak | Audit create | Terkonfirmasi |
| `updated_at`, `updated_by` | audit | Tidak | Draft-only update | Terkonfirmasi |
| `row_version` | concurrency token | Tidak | Optimistic concurrency | Terkonfirmasi |

### `finance.journal_line`

| Kolom | Tipe logis | Null | Aturan/keterangan | Status |
|---|---|---:|---|---|
| `id` | UUID | Tidak | Primary key | Terkonfirmasi |
| `journal_entry_id` | UUID | Tidak | FK header | Terkonfirmasi |
| `line_no` | int | Tidak | Urutan line | Terkonfirmasi |
| `account_id` | UUID | Tidak | Active postable Account | Terkonfirmasi |
| `business_partner_id` | UUID | Ya | Subledger partner | Terkonfirmasi |
| `currency_id` | UUID | Tidak | Transaction currency | Terkonfirmasi |
| `exchange_rate_id` | UUID | Ya | Rate source bila foreign | Terkonfirmasi |
| `exchange_rate_snapshot` | decimal(28,12) | Tidak | 1 untuk base currency | Terkonfirmasi |
| `amount_currency` | decimal(19,4) | Tidak | Signed: debit positif, credit negatif | Terkonfirmasi |
| `debit_base` | decimal(19,4) | Tidak | Debit base currency, default 0 | Terkonfirmasi |
| `credit_base` | decimal(19,4) | Tidak | Credit base currency, default 0 | Terkonfirmasi |
| `description` | varchar(500) | Ya | Narasi line | Terkonfirmasi |
| `source_line_id` | UUID | Ya | Line transaksi sumber | Terkonfirmasi |
| `requires_reconciliation` | boolean | Tidak | Snapshot account policy | Terkonfirmasi |
| `custom_data` | JSON | Tidak | Default `{}` | Terkonfirmasi |

### Constraint dan hasil review

- Manual/Automatic memakai tabel yang sama. Nomor transaksi/dokumen dibuat saat Draft dan
  tidak pernah digunakan ulang.
- Posted wajib minimal dua line dan `SUM(debit_base) = SUM(credit_base)` tepat setelah rounding.
  Setiap line hanya salah satu debit/credit yang positif; sisi lain wajib 0.
- Multi-currency menyimpan Currency, signed amount, rate FK/snapshot, dan base amount.
- Manual wajib approval satu tingkat; creator boleh approve sendiri. Automatic mengikuti
  approval source dan auto-post melalui transactional outbox/idempotent consumer.
- SoftClosed memerlukan role/action khusus dan alasan; HardClosed selalu menolak posting.
- Automatic wajib source resource/entity/idempotency key; unique key mencegah double posting.
- Posted immutable. Reversal membuat Journal baru dengan line terbalik dan link dua arah;
  replacement Journal terpisah bila koreksi nilai/account diperlukan.
- Attachment menggunakan `core.attachment_link`; internal note tersedia.
- Draft dapat Cancelled. Journal yang pernah Posted/Reversed tidak pernah soft/hard delete.

## 49. Analytic Dimension dan Journal Line Dimension

### Tujuan

Menyimpan dimensi analitik pada journal line agar laporan dapat dianalisis per Branch,
Department, Warehouse, Cost Center, Project, Ownership, dan dimensi custom tanpa menduplikasi COA.

### Tabel yang diusulkan

| Tabel | Fungsi utama |
|---|---|
| `finance.analytic_dimension` | Definisi dimension dan sumber value |
| `finance.analytic_dimension_value` | Value custom/hierarchical |
| `finance.account_dimension_rule` | Required/Optional/Prohibited per Account |
| `finance.journal_line_dimension` | Value dimension snapshot per journal line |

### Kolom inti `finance.analytic_dimension`

| Kolom | Aturan awal |
|---|---|
| `id`, `code`, `reference_code`, `name` | Internal generated master code |
| `source_type` | Branch/Department/Warehouse/CostCenter/Project/Ownership/Custom |
| `allows_hierarchy` | Apakah custom values parent-child |
| `is_active` | Dapat dipakai rule/posting baru |

### Kolom inti `finance.journal_line_dimension`

| Kolom | Aturan awal |
|---|---|
| `journal_line_id`, `analytic_dimension_id` | Unique satu value per dimension |
| `source_entity_id` | ID Branch/Department/Warehouse atau custom value |
| `value_code_snapshot`, `value_name_snapshot` | Snapshot untuk histori laporan |

### Hasil keputusan

- Dimension standar adalah Branch, Department, Warehouse, Cost Center, Project,
  Ownership, dan Custom.
- Administrator dapat menambahkan Custom Dimension beserta values. Dimension dan
  Dimension Value mengikuti generated master code serta dapat memiliki reference code.
- Custom Dimension Value mendukung hierarchy parent-child.
- Setiap Account menetapkan kebijakan tiap dimension sebagai Required, Optional, atau
  Prohibited. Missing Required dimension memblokir posting.
- Satu journal line hanya boleh mempunyai satu value untuk setiap dimension.
- Dimension otomatis diambil dari source document dan dapat dioverride sebelum posting
  oleh user yang mempunyai permission.
- Inter-Branch journal otomatis membuat due-to/due-from balancing lines sesuai posting rule.
- Perubahan konfigurasi dimension tidak memerlukan approval, tetapi wajib diaudit.
- Setelah Dimension Value digunakan pada Posted journal, code, source, dan hierarchy
  dikunci. Name dan status masih dapat diubah dengan audit.
- Dimension/Value inactive atau soft-deleted tidak dapat dipakai pada transaksi baru.
  Posted journal tetap membaca snapshot dan reference historis.

## 50. `finance.posting_profile` dan `finance.posting_rule`

### Tujuan

Mengatur pemetaan event bisnis dari Sales, Purchasing, Inventory, Payment, dan modul lain
ke Account serta analytic dimension sehingga automatic journal dapat dibuat konsisten tanpa
menanam nomor akun langsung di source code.

### Tabel yang diusulkan

| Tabel | Fungsi utama |
|---|---|
| `finance.posting_profile` | Header konfigurasi posting per Company, module, dan event |
| `finance.posting_rule` | Kondisi dan hasil Account/dimension untuk setiap journal line |

### Kolom inti `finance.posting_profile`

| Kolom | Aturan awal |
|---|---|
| `id`, `code`, `reference_code`, `name` | Generated master code dan identitas profile |
| `module_code`, `event_code` | Contoh Sales/InvoicePosted atau Inventory/GoodsIssued |
| `branch_id` | Kosong untuk Company-global; terisi untuk override Branch |
| `valid_from`, `valid_to` | Periode berlaku; default `valid_to = 9999-12-31` |
| `status` | Draft/Active/Inactive |

### Kolom inti `finance.posting_rule`

| Kolom | Aturan awal |
|---|---|
| `posting_profile_id`, `line_type`, `sequence_no` | Kelompok dan urutan line yang dihasilkan |
| `condition_type`, `condition_value` | Kondisi Category, Product Type, Tax, Partner Group, dan lainnya |
| `account_source_type` | Fixed Account atau Account dari master/control account terkait |
| `account_id` | Wajib ketika sumbernya Fixed Account |
| `debit_credit` | Debit atau Credit |
| `amount_source` | Gross/Net/Tax/COGS/Inventory/Discount/Payment/Custom supported source |
| `dimension_mapping` | Mapping sumber analytic dimension, disimpan terstruktur bukan executable code |

### Hasil keputusan standar Finance

- Kombinasi Company/Branch, event, dan periode hanya mempunyai satu profile aktif.
  Profile Branch menjadi full override; jika tidak tersedia digunakan Company-global.
- Lifecycle adalah Draft/Active/Inactive. Perubahan profile yang sudah digunakan membuat
  version baru dan activation memerlukan approval satu tingkat; creator boleh approve sendiri.
- Kondisi standar mencakup Product Category, Product Type, Product, Customer/Supplier
  Group, Tax Code, Warehouse, Payment Method, dan Custom Field terdaftar.
- Rule paling spesifik dipilih secara deterministik. Priority unik dan ambiguous matching
  memblokir activation maupun posting.
- Account dapat Fixed atau berasal dinamis dari Product Category, Customer, Supplier,
  Tax Code, Bank, dan Company configuration.
- Account hasil mapping wajib active, postable, mematuhi control-account policy, dan lolos
  validasi Required/Prohibited analytic dimension.
- Preview/simulation debit-credit dan balance validation wajib sebelum activation.
- Source transaction gagal secara atomik bila rule/account/dimension tidak valid atau
  journal tidak balance. Tidak diperbolehkan partial posting.
- Profile/rule yang pernah dipakai Posted Journal immutable dan tidak dapat dihapus.
  Journal menyimpan profile version dan rule references yang digunakan.

## 51. `finance.open_item`

### Tujuan

Menyimpan saldo terbuka piutang/hutang yang lahir dari Posted Invoice, Credit/Debit Note,
advance, atau transaksi finance lain dan menjadi dasar aging, credit exposure, serta settlement.

### Keputusan standar Finance

- Open Item dibuat hanya dari Posted source dan unik berdasarkan source document/line/type.
- Menyimpan Partner, Account, Branch, Currency, original amount, settled amount, outstanding
  amount, base amount, due date, payment term schedule, serta seluruh snapshot sumber.
- Type mencakup Receivable, Payable, Customer Advance, Supplier Advance, Credit Note,
  Debit Note, dan Write-off counterpart.
- Status dihitung sebagai Open/PartiallySettled/Settled/OnHold/Cancelled; status tidak boleh
  diedit langsung.
- Partial settlement diperbolehkan. Total allocation tidak boleh melebihi outstanding amount,
  kecuali tolerance/write-off rule yang berizin dan diaudit.
- Foreign-currency settlement menghitung realized exchange gain/loss saat posting settlement.
- Open Item yang berasal dari Posted document immutable; correction dilakukan melalui
  reversal/credit-debit note dan tidak pernah dihapus.
- Customer credit exposure menggunakan Open Item bersama Sales Order, unbilled delivery,
  dan cek/giro belum cair sesuai keputusan Credit Management.

## 52. `finance.payment`, `finance.payment_instrument`, dan `finance.settlement`

### Tujuan

Mencatat penerimaan/pembayaran kas-bank, cek/giro, serta alokasi dana terhadap satu atau
beberapa Open Item dengan audit dan rekonsiliasi penuh.

### Keputusan standar Finance

- Payment mendukung Inbound, Outbound, Transfer, Refund, dan Advance; nomor dibuat saat Draft.
- Lifecycle: Draft, PendingApproval, Approved, Posted, Cancelled, Reversed. Posted immutable;
  pembatalan setelah posting menggunakan reversal.
- Payment memerlukan satu Branch, transaction date, value date, Currency, amount, payment
  method, cash/bank Account, counterparty, dan exchange-rate snapshot bila diperlukan.
- Satu Payment dapat mengalokasikan banyak Open Item. Satu Open Item dapat diselesaikan oleh
  banyak Payment/credit/write-off melalui `finance.settlement`.
- Settlement menyimpan amount transaction/base, rate snapshot, discount, tolerance,
  write-off, realized FX, dan references ke kedua sisi. Allocation tidak boleh negatif atau
  melebihi saldo yang tersedia.
- Overpayment menjadi unapplied amount/customer atau supplier advance dan dapat dialokasikan
  kemudian; tidak boleh hilang sebagai rounding tersembunyi.
- Cek/giro disimpan pada `finance.payment_instrument` dengan nomor, bank, tanggal terbit,
  due date, status Received/Deposited/Cleared/Bounced/Cancelled, dan histori perubahan.
- Cek/giro baru mengurangi exposure sesuai kebijakan yang telah disetujui dan posting cash/bank
  mengikuti event lifecycle yang dikonfigurasi.
- Approval satu tingkat dapat dikonfigurasi berdasarkan amount/method; creator boleh approve
  sendiri sesuai kebijakan global. Tolerance dan write-off di atas limit wajib approval.
- Posting Payment dan Settlement berlangsung atomik, idempotent, mengikuti Fiscal Module Lock,
  dan menghasilkan Journal melalui Posting Profile.
- Bank account dan data sensitif selalu masked sesuai Field Access; attachment dan seluruh
  perubahan status/download mengikuti audit.

## 53. `finance.tax_component` dan `finance.tax_document`

### Tujuan

Menyimpan hasil perhitungan pajak transaksi dan dokumen kepatuhan seperti faktur pajak atau
bukti potong, terpisah dari master Tax Code/Rate.

### Keputusan standar Finance

- Setiap tax component mengacu source document/line, Tax Code, Tax Rate Version, taxable base,
  rate/fixed amount, tax amount, Currency/base amount, inclusive flag, dan rounding snapshot.
- Hasil kalkulasi Published/Posted document immutable. Koreksi mengikuti revisi source atau
  credit/debit/reversal document.
- Multiple tax component per line didukung dan total wajib dapat direkonsiliasi ke document
  total serta journal tax control Account.
- Tax Document mendukung Faktur Pajak, Faktur Pajak Pengganti, Retur, Bukti Potong, dan jenis
  lain yang dikonfigurasi; menyimpan nomor seri, tanggal, Partner, NPWP/NITKU snapshot, nilai,
  status, dan attachment/link eksternal.
- Nomor kepatuhan yang wajib unik divalidasi berdasarkan type dan tax period. Duplicate,
  missing mandatory identity, atau mismatch amount memblokir finalization.
- Lifecycle Draft/Issued/Reported/Cancelled/Replaced; Issued/Reported immutable dan correction
  memakai replacement link serta revision history.
- Tax period mengikuti Fiscal Period tetapi reporting status dikelola terpisah. Period yang
  sudah dilaporkan hanya dapat dibuka kembali melalui permission dan audit khusus.
- Tidak ada hard delete untuk tax component/document yang pernah Issued, Reported, atau Posted.

## 54. `finance.budget`, `finance.budget_line`, dan `finance.budget_commitment`

### Tujuan

Menyimpan anggaran per Account dan analytic dimension, kontrol pemakaian, commitment dari
Purchasing, serta perbandingan Budget–Commitment–Actual.

### Keputusan standar Finance

- Budget memiliki Fiscal Year, Currency Company, scenario (Original/Forecast/Revised),
  version, scope, owner, status Draft/PendingApproval/Approved/Active/Closed.
- Budget Line ditentukan per Fiscal Period, postable Account, dan kombinasi analytic dimension;
  duplikasi kombinasi dalam satu version ditolak.
- Total annual budget harus sama dengan jumlah period lines setelah rounding.
- Version yang Active immutable. Revisi membuat version baru dan menyimpan hubungan ke version
  sebelumnya; activation memerlukan approval satu tingkat.
- Budget control configurable per Account/dimension sebagai None, Warning, Approval, atau Block
  dan dapat memakai basis Actual saja atau Actual + Commitment.
- Commitment dibuat dari Approved PO, disesuaikan saat amendment/receipt/invoice, dan dilepas
  ketika PO cancelled/closed. Proses wajib idempotent dan tidak boleh menghasilkan saldo negatif.
- Actual hanya berasal dari Posted Journal. Laporan dapat drill-down dari budget ke commitment,
  source document, dan journal.
- Foreign transaction dibandingkan menggunakan base amount snapshot. Transfer anggaran antar
  line/version memerlukan audit dan approval sesuai threshold.
- Budget/line/commitment yang pernah digunakan tidak dapat dihapus; correction menggunakan
  reversal atau version baru.

## 55. Workflow Definition, Version, dan Step

### Tujuan

Mendefinisikan workflow approval configurable untuk resource/transaksi tanpa menanam alur
approval di source code aplikasi.

### Tabel yang diusulkan

| Tabel | Fungsi utama |
|---|---|
| `workflow.definition` | Identitas workflow per resource dan event |
| `workflow.version` | Draft/Test/Published version dengan effective period |
| `workflow.step` | Urutan, kondisi, approver source, dan action setiap tahap |

### Hasil keputusan

- Satu Resource/Event dapat mempunyai beberapa workflow bersyarat, tetapi tepat satu workflow
  harus match suatu transaksi. Ambiguous match memblokir submit.
- Lifecycle configuration adalah Draft, Test, Published, dan Retired. Published immutable;
  perubahan membuat version baru dan publish memerlukan approval satu tingkat. Creator boleh
  approve sendiri.
- Kondisi mendukung standard/custom field, amount, Branch, Department, Partner Group, Product
  Category, dan safe expression builder tanpa executable script.
- Approver dapat berasal dari User, Role, Position, parent Position, document owner manager,
  atau Reference field pada dokumen.
- Metode keputusan step adalah Any One, All, Minimum Count, atau Minimum Percentage; default
  Any One. Untuk multiple parent Position, salah satu parent cukup dan semuanya setara.
- Action meliputi Approve, Reject, Request Revision, Return to Previous Step, dan Cancel.
  Komentar wajib untuk Reject, Revision, dan Return.
- Creator tetap boleh menyetujui dokumennya sendiri sesuai kebijakan global.
- Jika approver aktif tidak ditemukan, workflow berhenti dan membuat notifikasi serta task
  konfigurasi untuk Administrator; step tidak boleh dilewati diam-diam.
- Reminder/escalation configurable tanpa menghapus histori assignee awal.
- Instance yang sudah berjalan tetap memakai snapshot Published version saat dimulai.

## 56. `workflow.instance` dan `workflow.approval_action`

### Tujuan

Mencatat pelaksanaan workflow untuk satu record transaksi, posisi step saat ini, hasil akhir,
dan seluruh tindakan approval sebagai histori append-only.

### Tabel yang diusulkan

| Tabel | Fungsi utama |
|---|---|
| `workflow.instance` | Satu eksekusi workflow pada resource/record/revision tertentu |
| `workflow.approval_action` | Histori assignment dan tindakan setiap approver |

### Kolom inti `workflow.instance`

| Kolom | Aturan awal |
|---|---|
| `workflow_version_id` | Published version snapshot yang digunakan |
| `resource_id`, `entity_id`, `document_revision_no` | Record dan revisi source |
| `status` | Running/Approved/Rejected/RevisionRequested/Cancelled/Failed |
| `current_step_id`, `started_at`, `completed_at` | Posisi dan waktu lifecycle |
| `context_snapshot` | Nilai kondisi penting ketika workflow dimulai |

### Kolom inti `workflow.approval_action`

| Kolom | Aturan awal |
|---|---|
| `workflow_instance_id`, `step_id` | Instance dan step snapshot |
| `assigned_user_id`, `assignment_source` | Approver resolved dan sumbernya |
| `action` | Assigned/Viewed/Approved/Rejected/RevisionRequested/Returned/Delegated/Escalated |
| `comment`, `acted_at`, `acted_by` | Detail tindakan dan pelaku aktual |
| `acting_position_id` | Position aktif yang dipakai ketika bertindak |

### Hasil keputusan

- Satu record hanya boleh mempunyai satu Workflow Instance Running untuk event dan revision
  yang sama.
- Submit ulang setelah Request Revision memakai instance yang sama dengan `cycle_number` baru
  dan mempertahankan seluruh histori cycle sebelumnya.
- Perubahan material saat approval berjalan membatalkan approval yang sudah diberikan dan
  memulai cycle baru. Perubahan nonmaterial tidak mereset approval; daftar material fields
  dikonfigurasi per resource.
- Approver ditentukan dan disnapshot ketika step aktif. User yang kehilangan akses/position
  tidak dapat bertindak dan harus di-resolve ulang atau dieskalasi sesuai konfigurasi.
- Optimistic concurrency dan idempotency key wajib untuk mencegah duplicate action dari
  concurrent click maupun repeated UI/API request.
- Delegation hanya tersedia bila workflow mengizinkan, mempunyai periode berlaku, dan
  menyimpan delegator serta delegatee.
- Seluruh Approval Action append-only dan tidak dapat diedit, soft-delete, atau hard-delete,
  termasuk oleh Administrator.
- Perubahan status instance dan source document berlangsung atomik.
- Assignment, reminder, escalation, completion, rejection, dan failure membuat notifikasi
  lonceng yang jelas serta audit event.

## 57. Task, Assignment Group, Assignee, Comment, dan Checklist

### Tujuan

Mendukung koordinasi pekerjaan manual maupun otomatis, assignment satu task ke beberapa user,
komentar, checklist, reminder, dan keterkaitan ke transaksi ERP.

### Tabel yang diusulkan

| Tabel | Fungsi utama |
|---|---|
| `workflow.task` | Header task dan hubungannya dengan resource/record/workflow |
| `workflow.assignment_group` | Grup reusable untuk memilih banyak assignee sekaligus |
| `workflow.assignment_group_member` | Daftar user aktif dalam Assignment Group |
| `workflow.task_assignee` | Banyak user assignee beserta status baca/assignment |
| `workflow.task_comment` | Diskusi append-only pada task |
| `workflow.task_checklist` | Item pekerjaan yang dapat ditandai selesai |

### Kolom inti `workflow.task`

| Kolom | Aturan awal |
|---|---|
| `id`, `task_number`, `title`, `description` | Identitas dan isi task |
| `source_type` | Manual/Workflow/System/Exception/Reminder |
| `resource_id`, `entity_id`, `workflow_instance_id` | Link opsional ke record sumber |
| `priority` | Low/Normal/High/Urgent |
| `status` | Open/InProgress/Completed/Cancelled |
| `start_at`, `due_at`, `completed_at`, `completed_by` | Jadwal dan pelaku penyelesaian |

### Hasil keputusan

- Satu task dapat diberikan kepada satu atau beberapa user. Salah satu assignee dapat mengubah
  task menjadi Completed; `completed_by` wajib mencatat pelakunya dan task otomatis tertutup
  bagi seluruh assignee lain.
- Task manual boleh tanpa source. Task otomatis wajib menyimpan resource/entity/workflow source
  dan hanya dapat dibatalkan manual dengan action permission khusus.
- Checklist dapat Required atau Optional. Seluruh Required checklist wajib selesai sebelum
  task Completed. Checklist boleh mempunyai assignee/due date sendiri dan tidak otomatis
  menyelesaikan task header.
- Comment append-only dan mendukung `@mention`, attachment internal, serta link ke record.
- Read/InProgress disimpan per assignee. Reassignment menonaktifkan assignment lama tanpa
  menghapus histori.
- Overdue, reassignment, mention, comment, checklist, dan completion menghasilkan notifikasi
  sesuai user preference.
- Assignment Group reusable memilih seluruh member aktif sekaligus. User dapat deselect member
  atau menambahkan user manual sebelum Save.
- Saat Save, group diekspansi menjadi individual `task_assignee`; `assignment_group_id` dicatat
  sebagai sumber. Membership berikutnya tidak mengubah task existing.
- Duplicate user dari beberapa group/manual selection dihapus. Satu user boleh masuk banyak
  group. Group memakai generated code/reference code dan soft delete.
- Nested Assignment Group tidak digunakan pada versi awal.

## 58. Notification, Preference, dan Reminder Rule

### Tujuan

Menyediakan lonceng notifikasi per user, preferensi channel/event, reminder terjadwal, dan
eskalasi yang dapat membawa user langsung ke task atau record terkait.

### Tabel yang diusulkan

| Tabel | Fungsi utama |
|---|---|
| `workflow.notification` | Satu notifikasi untuk satu penerima user |
| `workflow.notification_preference` | Preferensi user per event dan channel |
| `workflow.reminder_rule` | Jadwal reminder/repeat/escalation configurable |

### Kolom inti `workflow.notification`

| Kolom | Aturan awal |
|---|---|
| `recipient_user_id`, `event_code` | Penerima dan jenis kejadian |
| `title`, `message`, `severity` | Info/Success/Warning/Error/Urgent |
| `resource_id`, `entity_id`, `task_id` | Target navigasi yang mengikuti permission |
| `created_at`, `read_at`, `dismissed_at` | Lifecycle tampilan per user |
| `deduplication_key` | Mencegah notifikasi event yang sama terkirim ganda |

### Hasil keputusan

- Lonceng in-app wajib. Email opsional per event/user dan push mobile ditunda.
- Setiap recipient mempunyai notification row sendiri agar Read/Dismissed independen.
- Target navigasi menggunakan Core Resource routing dan permission selalu diperiksa ulang.
  Jika akses hilang, notifikasi tetap terlihat tanpa membocorkan data sensitif.
- Event approval, payment failure, security, dan system error tidak dapat dimatikan. Event
  informatif dapat mengikuti preference user.
- User dapat Mark as Read, Mark All as Read, Dismiss, dan filter. Dismiss hanya menyembunyikan
  dari UI; bukan menghapus audit.
- Deduplication key wajib untuk mencegah notifikasi ganda akibat retry.
- Reminder dapat berjalan sebelum, tepat saat, dan setelah due date. Interval/pengulangan
  configurable.
- Escalation dapat menambah assignee/approver atau memberi tahu User, Position, dan Assignment
  Group tanpa menghapus recipient awal.
- Waktu disimpan UTC dan dihitung memakai timezone user, termasuk WIB/WITA.
- Quiet hours berlaku untuk email non-urgent. In-app dan Urgent tetap dibuat.
- Email delivery menyimpan Queued/Sent/Failed, attempt count, dan error metadata tanpa credential.
- Retention configurable; purge tidak boleh menghapus approval history atau audit.

## 59. Custom Field Definition, Version, dan Typed Index

### Tujuan

Memungkinkan Administrator menambahkan field ke seluruh resource tanpa mengubah struktur tabel
untuk setiap kebutuhan pelanggan, sekaligus mempertahankan validasi, permission, pencarian,
filter, sorting, export, dan histori metadata.

### Tabel yang diusulkan

| Tabel | Fungsi utama |
|---|---|
| `config.custom_field_definition` | Identitas field custom per Core Resource |
| `config.custom_field_version` | Version label, validation, default, options, dan lifecycle |
| `config.custom_field_index` | Nilai typed untuk search/filter/sort/export yang efisien |

### Keputusan terdahulu yang tetap berlaku

- Tipe: Text, Number/Decimal, Date, DateTime, Boolean, Select, Reference, dan Attachment.
- `field_key` dan `data_type` tidak dapat diubah Administrator; label dapat diubah.
- Metadata sortable, filterable, searchable, exportable, sensitive, dan View Unmasked tersedia.
- Setelah Publish, field otomatis masuk Field Access: Administrator visible/editable dan Role
  lain hidden. Seluruh standard/custom field wajib tampil pada configuration matrix.
- Missing Role Field Access berarti hidden. Required field boleh disembunyikan bila mempunyai
  default yang valid.
- Field inactive ditolak untuk input baru melalui UI/API; data lama tetap dapat dibaca user
  yang berizin.
- Export hanya memakai field `table_visible = true` dan `is_exportable = true`.

### Hasil keputusan

- Custom field melekat pada satu Core Resource dan `field_key` unik case-insensitive dalam
  resource tersebut.
- Nilai utama disimpan pada `custom_data` JSON. Typed index hanya dibuat untuk field yang
  Searchable, Filterable, atau Sortable.
- Lifecycle Draft/Published/Inactive. Publish dilakukan Administrator tanpa approval dan
  wajib diaudit.
- Published metadata immutable; perubahan label, validation, option, atau default membuat
  version baru. Validation baru berlaku untuk input/perubahan berikutnya, sedangkan data lama
  tetap terbaca dengan warning.
- Number memakai decimal dengan configurable precision/scale, bukan floating point.
- Reference menunjuk Core Resource terdaftar serta mengikuti View permission dan scope user.
- Attachment mendukung banyak file dan mengikuti kebijakan attachment global.
- Default mendukung literal, current date/time, current user, Branch, dan Warehouse tanpa
  executable script.
- Optional unique constraint tersedia; Text dibandingkan case-normalized dan hanya terhadap
  active records.
- Formula/computed custom field ditunda pada versi awal.
- API hanya mengekspos Published field yang diizinkan permission dan tidak membocorkan hidden
  field pada response maupun error.
- Perubahan indexing memicu background rebuild yang dapat dipantau Administrator.
- Field yang pernah Published tidak dapat hard-delete atau memakai ulang `field_key`; hanya
  dapat Inactive dengan seluruh histori dipertahankan.

## 60. Form Definition dan Form Version

### Tujuan

Mengatur layout form Create/Edit/View secara responsive menggunakan metadata, termasuk field
standard dan custom, tanpa mengubah source code untuk setiap kebutuhan pelanggan.

### Tabel yang diusulkan

| Tabel | Fungsi utama |
|---|---|
| `config.form_definition` | Identitas form per Core Resource dan form context |
| `config.form_version` | Version layout Draft/Test/Published/Retired |

### Hasil keputusan

- Satu Core Resource mempunyai form Create/Edit/View yang dapat berbagi atau memisahkan layout.
- Komponen meliputi Section, Tab, Accordion, Row, Column, Field, child-table grid, dan action area.
- Responsive grid memakai 12 kolom desktop dan otomatis satu kolom pada layar kecil; lebar
  desktop/tablet configurable.
- Field hanya ditempatkan sekali per context kecuali display read-only yang diizinkan.
- Field Access Role tetap menjadi otoritas visibility/order/View Only dan tidak dapat dilewati
  Form Layout. Role order berlaku di dalam section; layout menentukan section/tab.
- Required hidden field wajib memiliki default valid dan View Only tampil read-only saat Create.
- Custom field Published masuk Unplaced Fields dan ditempatkan dengan drag-and-drop.
- Lifecycle Draft/Test/Published/Retired. Published immutable, publish oleh Administrator tanpa
  approval tetapi diaudit.
- Preview mendukung Role, mode form, viewport, bahasa, dan sample record.
- Conditional UI menggunakan safe expression tanpa executable code. Server/API tetap menjadi
  otoritas validation dan permission.
- Publish menolak layout invalid, required field tanpa default, atau dependency cycle.
- Sesi form terbuka memakai version awal; version baru berlaku saat open/reload berikutnya.
- Form dapat di-clone sebagai Draft dan histori Published tidak dapat dihapus.
- Seluruh form transaksi memakai urutan standar: breadcrumb → title/status/number → satu action
  bar → tabs → active content. Seluruh page action/button berada di bawah judul dan di atas tab;
  tidak ada duplicate/sticky action bar di bagian bawah.
- Tab pertama adalah Overview untuk header/ringkasan, tab kedua Item/detail line, dan tab
  berikutnya mengikuti proses seperti Pengiriman, Pembayaran, Catatan & Lampiran, dan Approval.
- Action bar dapat menampilkan action kontekstual berdasarkan tab aktif, misalnya `Tambah Item`
  pada tab Item, tetapi posisinya tetap pada action bar di atas tab. Action per-row tetap berada
  pada row terkait.
- Form Master Data memakai pola yang sama: tab pertama Overview untuk field milik master, lalu
  seluruh relation ditampilkan sebagai tab terpisah. Relation tidak dicampur ke Overview.
- Relation tab mengikuti Resource/Field/Action permission dan dapat menampilkan count badge.
  Jika tab terlalu banyak, relation sekunder masuk overflow `Lainnya` tanpa menggabungkan data.
- Pada Create Master, relation tab disabled sampai Overview pertama disimpan dan master memiliki
  ID. Action relation muncul kontekstual pada action bar; edit/delete row tetap pada row menu.
- Breadcrumb record memakai identitas kontekstual (`Company > CMP0001`); transaksi turunan
  menyertakan lineage proses (`Opportunity > Quote > Q0001`).
- Semua list menempatkan filter di dalam kartu tabel serta mendukung sorting dan paging.
  Ukuran halaman efektif berasal dari `ui.list_page_size`.
- Action tambah relation hanya muncul untuk one-to-many/many-to-many yang mendukung create,
  mengunci context parent, dan kembali ke relation tab parent setelah berhasil. Setiap create
  flow relation baru wajib mengikuti pola ini; list master addable juga mempunyai tombol tambah.

## 61. Report Definition, Dashboard, Saved View, dan Report Schedule

### Tujuan

Menyediakan laporan operasional/keuangan, dashboard, filter tersimpan, export, dan distribusi
terjadwal dengan tetap mematuhi permission, scope, masking, serta audit.

### Tabel yang diusulkan

| Tabel | Fungsi utama |
|---|---|
| `config.report_definition` | Metadata dataset, column, filter, grouping, aggregate, dan visualization |
| `config.dashboard` | Layout widget dashboard per Role/User |
| `config.saved_view` | Filter/sort/column view private atau shared |
| `config.report_schedule` | Jadwal generate dan distribusi laporan |

### Hasil keputusan

- System Report bawaan vendor hanya dapat di-clone. Custom Report dibuat Administrator melalui
  approved dataset/query builder tanpa raw SQL atau executable script.
- Report mendukung standard/custom field, filter/sort/group/subtotal/aggregate, safe calculated
  expression, dan authorized drill-down.
- Permission, row scope, Field Access, dan masking diterapkan ulang pada preview, dashboard,
  export, dan scheduled delivery. Hidden field tidak boleh bocor melalui metadata/error.
- Output mencakup on-screen table/chart, CSV, XLSX, dan PDF. Export besar asynchronous dengan
  progress/notifikasi dan batas configurable.
- Preview sensitif, export, download, dan scheduled delivery diaudit.
- Custom Report Draft/Test/Published/Retired; Published immutable.
- Saved View Private/Role/Assignment Group. Dashboard mendukung KPI/table/chart/task/
  notification/shortcut dan responsive layout.
- Schedule daily/weekly/monthly/custom, timezone-aware, valid period, dan retry terbatas.
- Recipient hanya ERP user aktif dan hasil dihitung memakai permission masing-masing recipient.
- Delivery default secure expiring link; email attachment opsional dengan limit dan sensitive
  control.
- Query memakai timeout, pagination/streaming, preview row limit, dan quota. Cache key wajib
  mencakup permission/scope/version/filter/freshness.
- Soft-delete tidak menghapus execution/export audit lama.

## 62. API Client, Idempotency, Webhook, Outbox, dan Integration Log

### Tujuan

Menyediakan API integrasi yang aman, versioned, idempotent, dan dapat diaudit; serta webhook
reliable untuk pertukaran data dengan project atau sistem eksternal.

### Tabel yang diusulkan

| Tabel | Fungsi utama |
|---|---|
| `integration.api_client` | Identitas machine client, credential, role, scope, dan lifecycle |
| `integration.idempotency_key` | Mencegah duplicate mutation request |
| `integration.webhook_subscription` | Endpoint, event, filter, secret, dan status subscription |
| `integration.outbox_message` | Event transaksi yang ditulis atomik bersama business data |
| `integration.webhook_delivery` | Attempt, response status, retry, dan delivery result |
| `integration.integration_log` | Metadata request/response/error yang sudah dimasking |

### Hasil keputusan

- Semua endpoint transaksi aktif default tetapi seluruh Resource/Action/Field permission dan
  assignment scope tetap diterapkan.
- API user memakai access token login; machine integration memakai OAuth 2.0 Client Credentials.
- API Client mempunyai Role assignment, valid period, dan scope seperti user.
- Secret hanya tampil sekali, disimpan secure hash, dapat rotate/revoke, dan tidak masuk log.
- API versioned seperti `/api/v1` dan breaking change memakai version/deprecation baru.
- OpenAPI specification dan sample wajib tersedia tanpa data aktual.
- Idempotency-Key wajib untuk create transaction/payment. Optimistic concurrency memakai
  row_version/ETag dan stale update menghasilkan HTTP 409.
- Pagination/filter/sort/select/expand memakai allowlist dan permission-aware.
- Rate/request-size limit configurable per client; HTTP 429 menyertakan retry information.
- Webhook memakai HTTPS, HMAC, timestamp anti-replay, event allowlist, safe filter, dan rotation.
- Transactional outbox, exponential retry, dead-letter, authorized manual retry, stable event ID,
  consumer deduplication, dan ordering per aggregate diterapkan.
- Integration Log metadata masked tanpa password/token/secret/file body. Payload logging default
  off dan hanya dapat aktif sementara dengan masking, short retention, serta audit.
- Client inactive/expired/revoked langsung ditolak dan histori mengikuti retention.

## 63. Audit Event dan Export Event

### Tujuan

Menyediakan bukti append-only atas perubahan data, tindakan keamanan, approval, akses sensitif,
export, serta aktivitas sistem/API di seluruh modul ERP.

### Tabel yang diusulkan

| Tabel | Fungsi utama |
|---|---|
| `audit.audit_event` | Event perubahan/action append-only dengan before/after yang aman |
| `audit.export_event` | Bukti preview/export/download/scheduled delivery data |

### Hasil keputusan

- Audit mencakup data mutation, delete/restore, status/action, approval, authentication,
  permission, View Unmasked, print, dan integration administration.
- Event menyimpan UTC time, actor User/APIClient/System, acting Position, Role/scope snapshot,
  resource/entity/Branch, action, correlation/request ID, serta IP/user-agent bila tersedia.
- Business change menyimpan field-level before/after diff dan document/transaction number;
  unchanged field tidak disimpan.
- Password/token/secret/malware/encryption key tidak pernah disimpan. Sensitive business value
  encrypted/masked dan membutuhkan permission khusus.
- Audit penting ditulis atomik bersama mutation. Event append-only; application role termasuk
  Administrator tidak memiliki UPDATE/DELETE.
- Daily/partition hash chain dan periodic seal mendeteksi direct database tampering.
- Membaca sensitive audit serta search/export/download audit juga diaudit.
- Export Event menyimpan requester, report/resource, filter hash, field list, row count, format,
  masking, status, file, expiry, dan scheduled recipient tanpa menyalin seluruh result data.
- File export mengikuti encryption, secure link, retention, dan download audit.
- Finance/tax/payment/approval/permission/security/hard-delete audit tidak dapat dipurge melalui
  aplikasi. Operational audit dapat diarsipkan tanpa memutus correlation/hash chain.
- Waktu asli UTC dan timezone context dipertahankan; query memakai pagination/index/access
  isolation agar tidak mengganggu transaksi.

## 64. Purchase Request dan Purchase Request Line

### Tujuan

Mencatat kebutuhan pembelian internal Product atau Service sebagai awal proses procure-to-pay,
sebelum sourcing melalui RFQ atau pembuatan Purchase Order.

### Tabel yang diusulkan

| Tabel | Fungsi utama |
|---|---|
| `proc.purchase_request` | Header permintaan, requester, organisasi, status, approval, dan total estimasi |
| `proc.purchase_request_line` | Product/Service, UOM, quantity, kebutuhan, estimasi, dan saldo sourcing |

### Kolom inti header

| Kolom | Aturan awal |
|---|---|
| `transaction_number`, `document_number`, `revision_no` | Nomor dibuat saat Draft sesuai aturan global |
| `request_date`, `required_date` | Tanggal permintaan dan kebutuhan default header |
| `requester_user_id`, `branch_id`, `department_id` | Pemohon dan ownership organisasi |
| `warehouse_id`, `delivery_address_snapshot` | Tujuan barang; optional untuk seluruh PR jasa |
| `currency_id`, `estimated_total` | Estimasi untuk budget/approval, bukan harga PO final |
| `status` | Draft/Submitted/PendingApproval/Approved/PartiallySourced/FullySourced/Closed/Cancelled/Rejected/RevisionRequested |

### Hasil keputusan standar Purchasing

- PR mendukung Stock/NonStock/Service dalam satu Currency/Branch/Department. Creator dan
  Requester dipisahkan; requester lain membutuhkan permission.
- Warehouse wajib bila ada Inventory Item. Required date dapat diatur per line dan Supplier
  suggestion optional.
- Quantity mengikuti precision UOM. Estimated price wajib hanya ketika diperlukan budget atau
  amount-based approval.
- Submit memvalidasi master eligibility, budget, dimension, attachment, dan workflow. Budget
  commitment baru terbentuk ketika PO Approved.
- Approval awal satu tingkat dan creator boleh approve sendiri.
- Split satu PR ke beberapa RFQ/PO dan merge beberapa PR ke satu PO didukung melalui allocation.
- Perubahan material Approved PR menaikkan revision dan workflow cycle dengan nomor tetap.
- Close Remainder memerlukan reason. PR dapat berasal dari Manual, Reorder, Sales shortage, atau
  API dengan source reference/idempotency.
- Direct PO configurable dengan permission dan reason; default proses memakai PR.
- Submitted PR tidak dapat dihapus dan correction memakai status/revision.

## 65. Dokumen transaksi Purchasing standar

### Cakupan tabel

`proc.rfq`, `proc.rfq_supplier`, `proc.supplier_quotation`,
`proc.supplier_quotation_line`, `proc.quotation_comparison`, `proc.purchase_order`,
`proc.purchase_order_line`, `proc.pr_po_allocation`, `proc.goods_receipt`,
`proc.goods_receipt_line`, `proc.service_receipt`, `proc.service_receipt_line`,
`proc.supplier_invoice`, `proc.supplier_invoice_line`, `proc.three_way_match`,
`proc.purchase_return`, dan `proc.purchase_return_line`.

### Keputusan standar Purchasing

- Alur standar adalah PR → RFQ/quotation comparison → PO → Goods/Service Receipt → Supplier
  Invoice → Payment, dengan return/debit note bila diperlukan. RFQ dapat dilewati melalui
  konfigurasi/action permission.
- Supplier baru hanya dapat dipilih jika active, tidak Blocked, dan seluruh qualification aktif
  masih Qualified. Score/grade tampil pada comparison.
- Supplier Quotation menyimpan version, validity, Currency, tax, discount, freight, terms,
  lead time, attachment, dan full commercial snapshot.
- Comparison bersifat reproducible dan menyimpan price/landed estimate/lead time/score snapshot;
  pemilihan pemenang serta alasan diaudit.
- PO mendukung multi-currency, tax, line/header discount, additional cost, payment term, advance,
  partial receipt, close remainder, cancellation, dan revision setelah approval.
- PO Approved membentuk budget commitment. Material revision menjalankan approval ulang dan
  menyesuaikan commitment secara atomik.
- Goods Receipt menangani partial/over/under receipt dengan configurable tolerance. Inventory
  tracking ditentukan Product dan serial/IMEI aktual dicatat pada receipt, bukan diwajibkan di PO.
- Service Receipt menyimpan progress/accepted quantity/value dan menjadi dasar matching jasa.
- Product Service tidak membuat Goods Receipt atau Stock Ledger. Penyelesaiannya hanya melalui
  Service Receipt/progress. Product NonStock dapat memakai penerimaan administratif tetapi tidak
  menambah saldo inventory.
- Supplier Invoice wajib three-way match terhadap PO dan receipt. Default tolerance 0 dan dapat
  dikonfigurasi berdasarkan percentage/amount/quantity/Supplier/Category; di atas tolerance
  memerlukan approval atau correction.
- Return mereferensikan receipt dan unit/lot/serial asli; Supplier Invoice correction memakai
  debit note/reversal sesuai status posting.
- Seluruh Submitted/Approved/Posted document tidak dapat dihapus; menggunakan immutable revision,
  reversal, status history, snapshot, idempotency, attachment, custom field, dan audit.

## 66. Dokumen transaksi Sales standar

### Cakupan tabel

`sales.quotation`, `sales.quotation_version`, `sales.quotation_line`, `sales.sales_order`,
`sales.sales_order_line`, `sales.delivery`, `sales.delivery_line`, `sales.sales_return`,
`sales.sales_return_line`, `sales.invoice`, `sales.invoice_line`, dan `sales.credit_note`.

### Keputusan standar Sales

- Alur standar mengikuti keputusan sebelumnya: Opportunity → Quotation → Sales Order → Invoice.
  Customer wajib terdaftar. Inventory Item dipenuhi melalui reservation/picking/delivery;
  Service/NonStock dapat mengikuti fulfillment tanpa stock movement.
- Quotation memakai immutable version/revision, validity, Price List base, Currency/rate, tax,
  discount, terms, alternatives, attachment, dan configurable print template.
- Harga dasar tidak diedit manual; perubahan melalui discount. Discount di atas batas memerlukan
  approval. Creator boleh approve sendiri sesuai kebijakan global.
- Satu Quotation dapat dikonversi menjadi banyak Sales Order dan partial accepted line didukung.
- Sales Order menjalankan credit exposure/control, reservation, partial fulfillment, backorder,
  cancellation, close remainder, serta material revision dengan approval ulang.
- Product Service tidak membuat Reservation, picking, Delivery stock, Lot, Serial, atau IMEI.
  Fulfillment jasa mencatat progress/acceptance tanpa stock movement. Product NonStock juga tidak
  mempunyai saldo stok walaupun dapat memakai bukti pengiriman administratif bila dibutuhkan.
- Untuk serial-tracked Product, SO dapat melakukan optional reservation unit tertentu bila sudah
  tersedia. Serial/IMEI final wajib dipilih dan dikonfirmasi ketika Delivery diposting.
- Invoice berdasarkan Sales Order dan menyimpan snapshot item, UOM, price, discount, tax,
  serial/IMEI delivered, payment schedule, serta Open Item AR saat Posted.
- Sales Return mereferensikan Delivery/Invoice dan unit lot/serial asli; Credit Note mengoreksi
  nilai dan Open Item tanpa mengubah Posted Invoice.
- Submitted/Approved/Posted document tidak dapat dihapus; correction melalui revision,
  return/credit note/reversal dengan audit lengkap.

## 67. Lot, Serial Number, dan IMEI unit stok

### Tabel yang digunakan

| Tabel | Fungsi utama |
|---|---|
| `inventory.stock_lot_serial` | Lot atau satu unit serial-tracked Product |
| `inventory.stock_serial_identifier` | Satu atau beberapa identifier unit: Serial Number, IMEI, IMEI2, dan Other |

### Keputusan tracking

- Input mengikuti `tracking_type` Product Template/SKU: None, Lot, atau Serial.
- Hanya Product dengan `is_inventory_item = true` yang dapat memakai Lot/Serial. Product Service
  dan NonStock wajib `tracking_type = None` serta tidak pernah membuat Stock Lot/Serial record.
- Product seperti oli dapat memakai None atau Lot dan tidak menampilkan/mewajibkan serial/IMEI.
- Product seperti HP memakai Serial. Setiap unit yang diterima membuat satu Stock Serial dengan
  base quantity 1 dan wajib mempunyai identifier sesuai konfigurasi Product.
- Satu unit dapat memiliki banyak identifier, misalnya manufacturer serial, IMEI slot 1, dan
  IMEI slot 2. `identifier_type`, `slot_no`, `value`, dan `is_primary` disimpan terpisah.
- IMEI divalidasi format/check digit dan unik global. Manufacturer Serial unik per Product,
  sedangkan Lot Number unik per Product dan manufacturing context yang dikonfigurasi.
- Pada Purchasing, nomor aktual dimasukkan/scan/bulk import saat Goods Receipt. PO hanya membawa
  Product, UOM, dan quantity karena serial supplier dapat belum diketahui saat pemesanan.
- Pada Sales, unit dapat di-reserve di SO dan wajib dipilih saat picking/Delivery. Invoice serta
  print document mengambil snapshot serial/IMEI dari fulfillment terkait.
- Transfer, adjustment, stock count, return, dan reversal selalu membawa identity unit yang sama;
  serial tidak dapat diganti diam-diam atau berada di dua Warehouse secara bersamaan.
- Untuk Serial tracking, jumlah serial unit wajib tepat sama dengan accepted base quantity.
  Untuk Lot tracking, jumlah quantity seluruh lot wajib sama dengan accepted quantity.
- Tracking type tidak dapat diubah setelah ada stock movement tanpa controlled migration.
- UI/API mendukung scan berulang dan bulk import dengan duplicate/error preview sebelum commit.

## 68. Stock Ledger dan Stock Balance

### Tujuan

Menentukan sumber kebenaran seluruh pergerakan dan saldo stok setelah aturan Lot/Serial/IMEI
ditetapkan.

### Hasil keputusan

- `stock_ledger` append-only menjadi source of truth; `stock_balance` adalah projection/cache
  yang dapat dibangun ulang.
- Movement menyimpan Product, Warehouse, lot/serial, UOM/base quantity, direction, cost,
  source document/line, posting time, dan idempotency key.
- Saldo dijaga per Company/Branch/Warehouse/Product/Lot-or-Serial dan dapat diagregasi.
- Posted movement dikoreksi melalui reversal/replacement, bukan edit/delete.
- Negative stock mengikuti Warehouse tetapi selalu ditolak untuk serial unit atau lot tanpa
  saldo cukup.
- Posting source dan stock movement atomik/idempotent.
- On-hand, reserved, available, in-transit, quarantine, dan blocked ditampilkan terpisah.
- Concurrency control mencegah oversell/saldo ganda pada aktivitas bersamaan.
- Backdated posting mengikuti period/permission dan valuation recalculation terkontrol.
- Reconciliation Ledger–Balance membuat task/notifikasi saat mismatch dan tidak mengoreksi
  diam-diam.
- Drill-down dua arah tersedia. Ledger dan serial movement history tidak dapat dihapus.

## 69. Inventory Reservation

### Tujuan

Mengalokasikan stok tersedia untuk Sales Order atau kebutuhan lain tanpa langsung membuat
stock movement, sehingga available quantity dan backorder dapat dihitung secara akurat.

### Tabel utama

`inventory.reservation` menyimpan source document/line, Product, Warehouse, lot/serial optional,
requested/reserved/consumed/released quantity, status, expiry, priority, dan audit metadata.

### Hasil keputusan

- Reservation otomatis setelah SO Approved; manual create/release/reallocate membutuhkan permission.
- Satu source line dapat split ke Warehouse/Lot/Serial dan satu reservation menunjuk satu
  Warehouse serta identity bucket.
- Available = on-hand - active reserved - blocked - quarantine; in-transit belum available.
- Shortage direservasi sebagian dan sisanya menjadi backorder sekaligus task Purchasing.
- Over-reservation dilarang meskipun negative stock diizinkan.
- Serial dapat generic sementara tetapi wajib exact unit sebelum Delivery; satu unit hanya
  mempunyai satu active reservation.
- Lot dapat generic/lot-specific dan final allocation mengikuti picking strategy Product.
- Lifecycle Active/PartiallyConsumed/Consumed/Released/Expired/Cancelled dengan configurable
  expiry/reminder dan release atomik.
- Delivery mengonsumsi reservation atomik bersama ledger; Cancel/Close Remainder me-release.
- Reallocation concurrent-safe, menjaga total, menyimpan asal/tujuan/reason/actor/audit.
- Drill-down source/result tersedia dan reservation used tidak dapat hard-delete.

## 70. Inventory Transfer dan Transfer Line

### Tujuan

Memindahkan stok antar-Warehouse dalam satu Branch maupun antar-Branch menggunakan proses
Ship → In Transit → Receive terpisah dengan pelacakan quantity, lot, serial/IMEI, nilai, dan selisih.

### Tabel utama

| Tabel | Fungsi utama |
|---|---|
| `inventory.transfer` | Header source/destination, route, dates, status, dan approval |
| `inventory.transfer_line` | Product/UOM, requested/shipped/received/variance quantity |

### Hasil keputusan

- Transfer mendukung intra/inter-Branch dengan source dan destination Warehouse berbeda.
- Proses selalu Ship → In Transit → Receive menggunakan Transit Warehouse/status bucket yang
  dikonfigurasi Administrator.
- Lifecycle mendukung Draft/Approval/Partial/InTransit/Variance/Received/Closed/Cancelled.
- Inter-Branch default approval satu tingkat; intra-Branch configurable tanpa approval.
- Ship dan Receive membentuk movement atomik. Partial didukung dan receive tidak boleh melebihi
  shipped tanpa shipment correction.
- Short/damaged masuk VariancePending dengan reason/evidence/responsible party dan diselesaikan
  melalui receive, return, loss adjustment, atau claim.
- Exact serial/IMEI dan Lot/expiry tetap sama sepanjang transfer; serial quantity selalu 1 dan
  scan/bulk scan didukung.
- Reserved stock memblokir transfer kecuali release/reallocation berizin.
- Cost layer mengikuti source; transfer cost tambahan melalui Landed Cost. Inter-Branch memakai
  dimension serta due-to/due-from bila diperlukan.
- Cancel hanya sebelum shipment; correction sesudahnya melalui return/reversal/variance.
- Revision material mengulang approval, Submitted transfer tidak dapat dihapus, dan metadata
  jadwal/pelaku/attachment/note/custom/task/audit tersedia.
- Hanya Inventory Item yang dapat ditransfer; Service/NonStock ditolak UI/API.

## 71. Inventory Adjustment, Adjustment Line, dan Reason

### Tujuan

Mengoreksi quantity/status/nilai persediaan untuk kejadian barang ditemukan, hilang, rusak,
kedaluwarsa, disposal, initial balance, atau koreksi operasional dengan approval dan jurnal.

### Tabel yang diusulkan

| Tabel | Fungsi utama |
|---|---|
| `inventory.adjustment` | Header adjustment, Warehouse, date, status, source, dan approval |
| `inventory.adjustment_line` | Product, lot/serial, system/adjusted quantity, variance, cost, dan dimension |
| `inventory.adjustment_reason` | Master reason dan default accounting/control policy |

### Hasil keputusan

- Adjustment types: Increase, Decrease, StatusChange, Revaluation, Disposal, InitialBalance;
  Transfer tidak boleh disamarkan sebagai Adjustment.
- Adjustment Reason generated-code mengatur allowed type, attachment, Account, approval, status.
- Hanya Inventory Item. System/adjusted quantity disnapshot dan variance dihitung sistem.
- None/Lot/Serial mengikuti tracking Product. Serial increase per unit quantity 1 dengan IMEI
  validation; Serial/Lot decrease tidak boleh negatif.
- Increase memerlukan cost; override berizin+reason. Revaluation hanya value, bukan quantity.
- StatusChange mengubah Available/Quarantine/Blocked tanpa mengubah total on-hand.
- Disposal memerlukan reason/evidence. InitialBalance hanya migration dengan go-live lock.
- Approval satu tingkat configurable per reason/quantity/value/category/warehouse dan creator
  boleh approve sendiri.
- Adjustment, Ledger, valuation, Journal atomik/idempotent dan period-aware.
- Posted immutable; correction reversal/replacement. Submitted tidak dapat dihapus dan seluruh
  note/attachment/custom/task/audit tersedia.

## 72. Stock Count, Count Line, dan Count Entry

### Tujuan

Menjalankan full stock opname, cycle count, atau spot count dengan snapshot saldo, blind count,
multi-counter, recount, approval variance, dan automatic adjustment.

### Tabel yang diusulkan

| Tabel | Fungsi utama |
|---|---|
| `inventory.stock_count` | Header scope, cut-off, freeze policy, status, dan approval |
| `inventory.stock_count_line` | Product/Lot/Serial yang diharapkan, final quantity, dan variance |
| `inventory.stock_count_entry` | Setiap hasil hitung/recount per counter secara append-only |

### Hasil keputusan

- Full/Cycle/Spot Count per Warehouse dengan scope Category/Product/Brand/Lot didukung.
- Satu identity bucket hanya boleh berada pada satu active count. Prepare menyimpan cut-off dan
  quantity/value snapshot, termasuk optional zero-balance Product.
- Hard Freeze dan Snapshot/Soft Freeze tersedia. Blind Count menyembunyikan system data.
- Multi-counter/recount disimpan append-only per user/position/time/device/session.
- Serial scan mendeteksi duplicate/wrong/missing/unknown; Lot dihitung per lot/expiry dan
  unexpected entry wajib review.
- Recount tolerance configurable. Supervisor resolution membutuhkan reason.
- Lifecycle Draft/Prepared/Counting/PendingRecount/PendingApproval/Approved/Posted/Cancelled.
- Variance memerlukan approval satu tingkat; no-variance dapat auto-approve.
- Posting membuat Adjustment/Ledger/valuation/Journal atomik. Soft Freeze merekonsiliasi
  movement after cut-off dan Hard Freeze release terkontrol.
- Posted Count/Entry immutable. Offline batch idempotent dengan error preview dapat didukung.

## 73. Landed Cost, Component, dan Allocation

### Tujuan

Mengalokasikan freight, insurance, duty, handling, dan biaya lain ke nilai Inventory Item yang
diterima, termasuk ketika biaya baru diketahui setelah Goods Receipt.

### Tabel yang diusulkan

| Tabel | Fungsi utama |
|---|---|
| `inventory.landed_cost` | Header date, Currency, source, receipt scope, status, dan approval |
| `inventory.landed_cost_component` | Jenis biaya, supplier invoice/accrual source, amount, tax, dan allocation method |
| `inventory.landed_cost_allocation` | Hasil distribusi immutable per receipt line/valuation layer |

### Hasil keputusan

- Component Freight/Insurance/Duty/Handling/Customs/NonRecoverableTax/Other extensible oleh
  Administrator dengan Account mapping.
- Satu Landed Cost dapat mencakup banyak Posted Receipt, termasuk inter-Branch dengan dimension.
- Source dapat Supplier Invoice, accrual/estimate, atau adjustment dan menyimpan evidence.
- Allocation methods: Value/Quantity/Weight/Volume/Equal/Manual per component. Missing physical
  metadata memblokir Weight/Volume.
- Hanya Inventory Item; Service/NonStock menjadi expense.
- Allocation preview dan exact total wajib; rounding difference disimpan deterministik.
- Multi-currency memakai rate snapshot dan base value.
- Lifecycle Draft/Allocated/PendingApproval/Approved/Posted/Reversed/Cancelled; approval satu
  tingkat configurable dan creator boleh approve sendiri.
- Posting valuation/Journal atomik. Cost untuk stock issued dialokasikan ke COGS berdasarkan
  layer consumption history.
- Return mengoreksi value tanpa mengubah allocation lama. Posted immutable dan correction
  reversal+new document; seluruh input/result/audit dipertahankan.

## 74. Reorder Policy, Replenishment Run, dan Proposal

### Tujuan

Menghitung kebutuhan pengisian stok per Product–Warehouse dari saldo, demand, incoming supply,
safety stock, lead time, minimum order, dan kelipatan pemesanan; lalu menghasilkan proposal PR
atau transfer tanpa membuat pembelian ganda.

### Tabel yang diusulkan

| Tabel | Fungsi utama |
|---|---|
| `inventory.reorder_policy` | Policy Product–Warehouse, method, threshold, source, dan schedule |
| `inventory.replenishment_run` | Satu execution planning dengan cut-off/input snapshot/status |
| `inventory.replenishment_proposal` | Hasil kebutuhan dan conversion ke PR/Transfer |

### Hasil keputusan

- Policy hanya Inventory Item per Product–Warehouse; methods MinMax/ReorderPoint/DaysOfSupply/
  Manual.
- Parameter minimum/maximum/reorder/safety/target days/review/lead time/horizon tersedia.
- Position = available + confirmed incoming - demand/backorder; blocked/quarantine tidak available.
- Suggested quantity memenuhi target, MOQ, dan order multiple.
- Lead time mengambil Supplier–Product lalu Supplier Group; Preferred Supplier default.
- Source Purchase atau TransferFromWarehouse dengan projected safety validation.
- Planning manual/scheduled menyimpan cut-off dan input snapshot.
- Default output Proposal → PR/Transfer Draft idempotent. AutoCreatePR optional; AutoCreatePO
  ditunda.
- Proposal menunjukkan formula/warning lengkap, mencegah duplicate, dan menyimpan source link.
- Serial/Lot tidak dipilih saat planning. Low stock/failure membuat task/notifikasi.
- Policy version change tidak mengubah histori; converted proposal tidak dapat dihapus.

## 75. CRM Lead, Pipeline, Stage, dan Opportunity

### Tujuan

Mengelola prospek sebelum menjadi Customer, mengonversinya secara terkendali menjadi Business
Partner, lalu memantau Opportunity sebagai sumber wajib Quotation.

### Tabel yang diusulkan

| Tabel | Fungsi utama |
|---|---|
| `crm.lead` | Data prospek, source, score, consent, owner, qualification, dan conversion |
| `crm.pipeline` | Definisi pipeline per proses/team |
| `crm.pipeline_stage` | Stage, urutan, probability, mandatory field, dan aging target |
| `crm.opportunity` | Peluang per Customer, value, probability, stage, owner, won/lost |

### Hasil keputusan

- Lead Company/Individual/Government belum menjadi Business Partner; minimal name + phone/email.
- Status New/Contacted/Nurturing/Qualified/Disqualified/Converted/Inactive dan generated code.
- Lead/Opportunity satu owner; transfer tanpa approval dengan reason/history/audit.
- Duplicate detection normalized+fuzzy dan merge memindahkan references secara atomik.
- Qualified Lead dikonversi atomik ke Business Partner/Customer/Contact/Address setelah seluruh
  data wajib terpenuhi; duplicate dapat memakai Partner existing.
- Opportunity dari converted Lead atau Customer existing; satu Customer banyak Opportunity.
- Pipeline/Stage configurable probability/required/SLA/transition/terminal. Skip/backward berizin.
- Opportunity menyimpan commercial/ownership/source/competitor data.
- Quotation wajib dari Qualified/Open Opportunity. Won saat SO pertama Approved.
- Lost/Disqualified reason+comment wajib; reopen berizin. Automation task/notifikasi tersedia.
- Import preview dan terminal history tidak dapat hard-delete.

## 76. CRM Activity, Participant, Campaign, dan Member

### Tujuan

Mencatat interaksi dan follow-up CRM secara manual pada versi awal, menghubungkannya ke Lead,
Opportunity, Customer/Contact, Campaign, task, serta menghasilkan histori aktivitas yang utuh.

### Tabel yang diusulkan

| Tabel | Fungsi utama |
|---|---|
| `crm.activity` | Call/meeting/note/follow-up dan outcome |
| `crm.activity_participant` | Internal user serta external Lead/Partner Contact participant |
| `crm.campaign` | Source/campaign, periode, budget, owner, dan status |
| `crm.campaign_member` | Lead/Contact/Customer target dan response/status |

### Hasil keputusan

- Activity types Call/Meeting/EmailLog/WhatsAppLog/Note/Demo/Visit/FollowUp/Other; channel
  integration ditunda dan pencatatan awal manual/API.
- Activity dapat ditautkan ke seluruh Core Resource dengan satu primary context, satu owner, dan
  banyak internal/external participant.
- Lifecycle Planned/InProgress/Completed/Cancelled/Missed dengan UTC+timezone context.
- Linked Task optional dan sinkronisasi action configurable. Reminder hanya internal awal.
- Completed wajib outcome dan dapat mewajibkan follow-up/note/attachment; recurrence basic
  didukung dan Completed immutable.
- Campaign generated-code menyimpan type/channel/period/budget/owner/segment/status.
- Multi-campaign membership, first/latest touch, response status, dan consent enforcement wajib.
- Auto email/WhatsApp ditunda; audience export/API berizin tersedia.
- Permission-aware reporting dan permanent Completed/active history diterapkan.

## 77. Sales Territory, Team, Target, dan Commission

### Tujuan

Mengatur organisasi Sales, assignment otomatis, target periodik, actual performance, serta
perhitungan komisi yang versioned, dapat direproduksi, dan terkoreksi oleh return/credit/payment.

### Tabel yang diusulkan

| Tabel | Fungsi utama |
|---|---|
| `crm.sales_territory` | Hierarki wilayah/segment coverage |
| `crm.sales_team` | Tim, manager, Branch scope, dan status |
| `crm.sales_team_member` | Membership user dengan valid period/primary |
| `crm.sales_assignment_rule` | Rule region/Product/source dan round-robin |
| `crm.sales_target` | Target user/team per period dan metric |
| `crm.commission_rule` | Basis, tier, eligibility, rate, dan effective version |
| `crm.commission_run` | Satu calculation execution dengan cut-off/snapshot |
| `crm.commission_result` | Hasil per user/source document dan adjustment |

### Hasil keputusan

- Territory hierarchical untuk geography/industry/segment; overlap memakai priority.
- User dapat multi-Team dengan satu primary aktif; Team manager/Branch/Assignment Group tidak
  otomatis memberikan data access.
- Auto-assignment rule deterministic untuk territory/category/source/group/workload/round-robin;
  unassigned membuat queue/task.
- Target User/Team multi-metric dan actual Revenue memakai Posted Invoice net tax dikurangi
  Return/Credit Note. User/Team target tidak otomatis dijumlahkan.
- Target approval satu tingkat, Active immutable, correction revision.
- Commission basis configurable dengan default Collected Payment; mendukung flat/progressive,
  conditions, margin, cap, threshold, split total 100%, dan controlled override.
- Return/Credit/reversal/bad debt menghasilkan clawback berikutnya.
- Commission Run reproducible/idempotent, approval satu tingkat, Closed immutable, dan payroll
  integration ditunda.
- Used master/result tidak hard-delete.

## 78. Document Template, Version, dan Print Event

### Tujuan

Mengatur layout cetak/PDF Quotation, PO, Invoice, Delivery, Receipt, Payment, dan dokumen lain;
serta membuktikan template, revisi data, dan hasil file yang digunakan setiap kali print/download.

### Tabel yang diusulkan

| Tabel | Fungsi utama |
|---|---|
| `config.document_template` | Identitas template per Document Type/language/scope |
| `config.document_template_version` | Layout immutable, effective period, dan status |
| `config.document_print_event` | Histori render/print/download/email beserta output hash/file |

### Hasil keputusan

- Template per Document Type dengan Company-global dan Branch override; satu default Published
  per scope/language/effective period.
- Generated code, Draft/Test/Published/Retired, Published immutable, publish tanpa approval
  tetapi wajib preview/validation/audit.
- Designer mendukung komponen dokumen umum dan safe conditional section melalui declarative
  sanitized template tanpa script/external resource.
- Hanya Published external-safe field; internal note/attachment tidak masuk output.
- Lot/Serial/IMEI berasal dari fulfillment snapshot dan dapat ditampilkan per line.
- Preview lintas sample/language/timezone/page/multipage dan date format standar diterapkan.
- Document number+revision selalu tampil; reprint menambah Print Event bukan revision.
- Output PDF immutable per document revision/template version dan menyimpan hash/file metadata.
- Watermark status configurable dan controlled. Semua print/download/email berizin+diaudit.
- File mengikuti encryption/limit/retention/secure link. Published template dan event tidak
  hard-delete.

## 79. Inventory Valuation Layer dan Consumption

### Tujuan

Menghitung dan mempertahankan nilai persediaan/COGS untuk FIFO, Moving Average, dan Specific
Identification secara reproducible, termasuk transfer, negative stock, landed cost, return,
backdated transaction, dan rekonsiliasi General Ledger.

### Tabel yang diusulkan

| Tabel | Fungsi utama |
|---|---|
| `inventory.valuation_layer` | Cost layer inbound, original/remaining quantity dan value |
| `inventory.valuation_consumption` | Hubungan outbound movement ke layer yang dikonsumsi |
| `inventory.valuation_adjustment` | Delta landed cost, negative-stock settlement, revaluation, dan backdate correction |

### Hasil keputusan

- FIFO/MovingAverage/SpecificIdentification per Product, default FIFO; LIFO hanya picking.
- Scope Company/Warehouse configurable, default Company, dengan Warehouse tetap pada layer.
- Base-currency high precision dan source Currency/rate/original/rounding/date snapshot.
- Inbound membuat layer; outbound consumption link. FIFO deterministic, Moving Average menyimpan
  before/after, Specific memakai exact serial layer.
- Transfer/Return mempertahankan source cost identity sesuai valuation scope.
- Landed Cost/Revaluation membuat delta ke remaining inventory dan consumed COGS.
- Negative nontracked stock memakai provisional cost lalu settlement delta. Backdate memakai
  ordered recalculation dan delta, bukan rewrite.
- Method/scope locked setelah movement dan controlled cutover memerlukan approval.
- Ledger/valuation/consumption/Journal atomik/idempotent dan reconciliation GL membuat task.
- Seluruh layer/consumption/adjustment append-only dan tidak dapat dihapus.

## 80. User Identity, Password Reset, dan Auth Session

### Tujuan

Memisahkan profil User dari credential dan sesi autentikasi, mendukung login username/email,
Google SSO, forgot password, recovery khusus built-in Administrator, token rotation, serta
logout paksa ketika Role/permission berubah.

### Tabel yang diusulkan

| Tabel | Fungsi utama |
|---|---|
| `core.user_identity` | Local/Google identity dan credential metadata |
| `core.password_reset_token` | One-time reset/set-password token hashed |
| `core.auth_session` | Sesi login, device/context, security version, dan revocation |
| `core.refresh_token` | Rotating refresh-token family dan reuse detection |

### Hasil keputusan

- User dapat Local+multiple verified Google identity; provider+subject unik dan Google tidak
  auto-create User.
- Password hanya secure Argon2id/bcrypt hash; policy/history/lockout configurable.
- Forgot password user biasa memakai generic response dan hashed one-time expiring token.
- Built-in Administrator recovery hanya verified Google SSO akun yang dilindungi.
- Short-lived access token dan rotating hashed refresh-token family dengan reuse detection.
- Session menyimpan context/device/IP/security version tanpa raw token.
- Self/Admin revoke tersedia. Password/user/role/permission/scope/expiry/security change
  mencabut session dan mewajibkan login ulang.
- Current Branch/Warehouse selalu divalidasi ulang. Session limit configurable default unlimited.
- Seluruh auth event diaudit tanpa secret. Token/session dapat dipurge sesuai retention tetapi
  audit tetap; used User/Identity tidak hard-delete.

## 81. System Setting Definition, Value, Secret, dan Feature Flag

### Tujuan

Menjadi registry terpusat seluruh konfigurasi ERP agar nilai configurable mempunyai tipe,
scope, validation, effective period, permission, history, cache invalidation, dan audit yang
konsisten tanpa hard-code atau JSON bebas yang tidak terkontrol.

### Tabel yang diusulkan

| Tabel | Fungsi utama |
|---|---|
| `config.setting_definition` | Key, module, type, allowed scope, validation, dan metadata vendor |
| `config.setting_value` | Nilai versioned per scope/effective period |
| `config.setting_secret` | Nilai rahasia encrypted dengan key reference/rotation metadata |
| `config.feature_flag` | Fitur aplikasi yang hanya dikelola melalui release/update vendor |

### Hasil keputusan

- System `setting_key`/`data_type` immutable; Administrator mengelola value dan dapat membuat
  non-system Custom Setting tanpa mengubah ledger/security invariant.
- Types Boolean/Integer/Decimal/Text/Date/DateTime/Duration/Select/MultiSelect/Reference/
  validated JSON tanpa executable script.
- Scope SystemDefault/Company/Branch/Warehouse/User dengan precedence yang diizinkan definition.
  SystemDefault boleh kosong bila tidak ada default universal.
- Required missing setting memblokir operation dengan pesan jelas.
- Value versioned dengan effective period, no overlap, future date, rollback, dan immutable
  history. Noncritical berlaku setelah Save; critical dapat approval satu tingkat.
- Critical configuration mencakup fiscal/numbering/valuation/posting/tolerance/security/
  retention/integration dan tetap tunduk pada domain lock.
- Secret memakai envelope encryption dan hanya Replace/Rotate/Test/Revoke; plaintext tidak
  dikembalikan, View Unmasked tidak berlaku, audit hanya metadata/fingerprint.
- Validation/dependency/impact preview tersedia. Cache versioned dan perubahan mengirim outbox
  invalidation.
- Feature Flag system dikelola update vendor; customer hanya mengatur flag yang diizinkan.
- UI menunjukkan effective source/inheritance/override/date/actor/dependency.
- Used Setting/Secret tidak hard-delete dan historical snapshot/audit dipertahankan.

## Aturan kode global — klarifikasi

Semua kode master mengikuti pola:

```text
code = prefix + left_pad(sequence_number, numeric_length, '0')
```

Contoh Branch:

```text
prefix = BR
numeric_length = 4
BR0001 ... BR9999
```

### Hasil keputusan

| Aturan | Keputusan |
|---|---|
| Cakupan master code | Hanya kode master |
| Starting number | Selalu 1 |
| Scope | Global per entity |
| Perubahan konfigurasi | Hanya kode baru; kode lama tetap |
| Sequence exhaustion | Block create dan tampilkan popup |
| Reuse kode soft-deleted | Tidak pernah |
| Reset master sequence | Tidak pernah |

### Kode transaksi

```text
prefix + yyMMdd + running_number
```

Running number dimulai dari 1, reset per hari, dan jumlah digit dikonfigurasi.

### Nomor dokumen

```text
document_number = document_code + transaction_number
```

Nomor dokumen tidak memiliki sequence sendiri. `document_code` berasal dari jenis
dokumen, sedangkan seluruh bagian prefix, tanggal, dan running berasal dari nomor
transaksi.

### Format final

```text
transaction_number = admin_prefix + record_date(yyMMdd) + daily_running
document_number    = document_code + transaction_number
```

- Tidak menggunakan separator.
- Transaction number dibuat ketika Draft dibuat.
- Record date adalah tanggal yang menjadi bagian nomor.
- Nomor pembatalan tetap tersimpan dan tidak digunakan ulang.
- Print menampilkan `document_number` dan `revision_no`.
- Perubahan konten menaikkan `revision_no`; reprint versi sama tidak menaikkannya.
