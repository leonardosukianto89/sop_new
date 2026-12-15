# Strategi Rilis dan Risiko

## Penilaian target tiga hari

Target tiga hari tidak realistis untuk membangun seluruh cakupan ERP yang telah
dikonfirmasi hingga production-ready. Cakupan mencakup puluhan proses lintas modul,
accounting dan pajak, workflow configurable, report builder, API, cloud/on-premise,
security, audit, recovery, serta target 100 concurrent users.

Target tiga hari dapat digunakan untuk **prototype executable/vertical slice** yang
membuktikan fondasi teknis dan satu alur sederhana. Prototype tidak boleh dinyatakan
sebagai production-ready atau memenuhi seluruh requirement.

## Scope prototype tiga hari yang diusulkan

### Hari 1 — Fondasi

- Struktur perusahaan, cabang, dan gudang.
- Login lokal, seed built-in administrator, user, role, dan permission dasar.
- Kerangka database single-tenant dan audit fields.
- Navigasi modul serta shell UI responsive Indonesia/Inggris.

### Hari 2 — Master Data

- Business Partner dasar dengan peran customer/supplier.
- Product, kategori, merek, tipe, satuan, dan konversi dasar.
- Kode otomatis dan reference code.
- Daftar/search sederhana serta validasi.

### Hari 3 — Vertical slice

- Alur minimal Opportunity → Quotation → Sales Order.
- Approval satu tingkat dan notifikasi lonceng dasar.
- Smoke test, seed demo data, dan dokumentasi menjalankan aplikasi.

Invoice, payment, inventory valuation, purchasing lengkap, finance, pajak, report
builder, custom metadata engine, production API, hardening, deployment automation,
load test, dan disaster recovery berada setelah prototype.

## Roadmap produk tingkat tinggi

1. **Prototype fondasi:** scope tiga hari di atas.
2. **Foundation release:** security, master data lengkap, configuration engine, audit,
   task/notifikasi, API baseline.
3. **Procure-to-pay:** supplier, PR/RFQ/PO, receipt, three-way matching, AP/payment.
4. **Quote-to-cash:** CRM, quotation, order, fulfillment, invoice, payment/AR.
5. **Inventory dan finance:** valuation, landed cost, opname, GL, tax, budgeting,
   period close, statements.
6. **Reporting dan hardening:** report builder, dashboard, performance, SLA, backup,
   observability, cloud/on-premise packaging.

Estimasi durasi setiap fase harus dibuat setelah requirement dipecah menjadi backlog
dan diberi acceptance criteria serta estimasi engineering.

## Risiko utama

| Risiko | Dampak | Mitigasi |
|---|---|---|
| Scope sangat luas | Rilis terlambat atau kualitas rendah | Rilis inkremental dan scope freeze per fase |
| Target tiga hari disalahartikan sebagai production release | Kegagalan operasional dan keamanan | Label prototype secara eksplisit |
| Custom field/form/workflow lintas modul | Kompleksitas model data, query, dan upgrade | Metadata engine berversi sejak foundation |
| Cloud dan on-premise sekaligus | Packaging dan support lebih kompleks | Satu artifact, konfigurasi eksternal, migration tooling |
| Single database per pelanggan | Upgrade banyak database | Orchestrator migration, health/status, retry, rollback |
| Self-approval diperbolehkan | Risiko kontrol internal | Permission eksplisit, audit, opsi larangan per workflow |
| Built-in admin terlindungi | Risiko lockout/abuse | Google recovery, audit, break-glass procedure |
| Public integration API aktif default | Permukaan serangan lebih luas | Least-privilege scopes, rate limit, audit, secret rotation |
| Stok negatif | Valuasi sementara dapat berubah | Rekonsiliasi, warning, dan laporan exception |
| Target tanpa bug | Tidak dapat dibuktikan absolut | Severity-based release gate dan automated tests |

