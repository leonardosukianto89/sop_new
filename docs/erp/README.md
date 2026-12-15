# Dokumentasi Kebutuhan ERP

Dokumentasi ini menjadi sumber utama kebutuhan bisnis dan produk untuk pengembangan ERP.
Isinya akan diperbarui berdasarkan hasil interview dengan pemilik proses dan pengguna.

**Status per 27 Juli 2026:** interview dan review desain database awal selesai untuk
81 kelompok tabel. Seluruh kelompok pada `13-review-tabel.md` telah disetujui;
implementasi berjalan bertahap dan status aktual dicatat di dokumen 18.

## Status kebutuhan

- **Terkonfirmasi**: sudah disetujui melalui interview.
- **Asumsi**: dugaan sementara untuk menjaga analisis tetap berjalan.
- **Terbuka**: masih membutuhkan jawaban atau keputusan.

## Indeks dokumen

1. [Visi dan Ruang Lingkup](01-visi-dan-ruang-lingkup.md)
2. [Catatan Interview](02-catatan-interview.md)
3. [Proses Bisnis](03-proses-bisnis.md)
4. [Kebutuhan Fungsional](04-kebutuhan-fungsional.md)
5. [Kebutuhan Nonfungsional](05-kebutuhan-nonfungsional.md)
6. [Pertanyaan Terbuka](06-pertanyaan-terbuka.md)
7. [Glosarium](07-glosarium.md)
8. [Log Keputusan](08-log-keputusan.md)
9. [Strategi Rilis dan Risiko](09-strategi-rilis-dan-risiko.md)
10. [Kriteria Penerimaan](10-kriteria-penerimaan.md)
11. [Desain Database](11-desain-database.md)
12. [Katalog Tabel Awal](12-katalog-tabel-awal.md)
13. [Review Tabel](13-review-tabel.md)
14. [Mockup UI](14-mockup-ui.md)
15. [Realtime Collaboration](15-realtime-collaboration.md)
16. [Demo Data](16-demo-data.md)
17. [Implementasi Product dan Inventory](17-product-inventory-implementation.md)
18. [Status Implementasi dan Traceability](18-implementation-status.md)
19. [Implementasi Platform Security](19-platform-security-implementation.md)
20. [Implementasi Workflow, Task, dan Notification](20-workflow-task-notification-implementation.md)
21. [Implementasi Workflow Approval dan Position](21-workflow-approval-position-implementation.md)
22. [Implementasi Custom Field dan Form Configuration](22-custom-field-form-configuration-implementation.md)
23. [Implementasi Currency dan Exchange Rate](23-currency-exchange-rate-implementation.md)
24. [Implementasi Sales dan Purchase Price List](24-sales-purchase-price-list-implementation.md)
25. [Implementasi Bank dan Rekening Bank Business Partner](25-bank-partner-bank-account-implementation.md)
26. [Implementasi Payment Term dan Installment Schedule](26-payment-term-implementation.md)
27. [Implementasi Chart of Accounts](27-chart-of-accounts-implementation.md)
28. [Implementasi Tax Code dan Tax Rate Version](28-tax-code-implementation.md)
29. [Implementasi Fiscal Calendar](29-fiscal-calendar-implementation.md)
30. [Implementasi Business Partner Group](30-business-partner-group-implementation.md)
31. [Implementasi Holiday Calendar](31-holiday-calendar-implementation.md)
32. [Implementasi Payment Management](32-payment-management-implementation.md)
33. [Implementasi Purchasing Management](33-purchasing-management-implementation.md)
34. [Implementasi Reporting Foundation](34-reporting-foundation-implementation.md)
35. [Implementasi Opportunity Management](35-opportunity-management-implementation.md)
36. [Implementasi Quotation Management](36-quotation-management-implementation.md)
37. [Implementasi Sales Order Management](37-sales-order-management-implementation.md)
38. [Implementasi Sales Invoice Foundation](38-sales-invoice-foundation-implementation.md)
39. [Implementasi General Journal Foundation](39-general-journal-foundation-implementation.md)
40. [Implementasi Integration API Foundation](40-integration-api-foundation-implementation.md)
41. [Implementasi Setup Wizard Database Baru](41-setup-wizard-implementation.md)

## Modul dalam cakupan awal

- Master Data Management
- CRM/Sales
- Quotation
- Order/Invoice
- Payment Management
- Inventory
- Supplier
- Purchasing
- Finance
- Laporan

## Cara memperbarui

Setiap sesi interview dicatat di `02-catatan-interview.md`. Jawaban yang telah jelas
kemudian diselaraskan ke dokumen proses, kebutuhan fungsional/nonfungsional, dan log
keputusan. Pertanyaan yang belum selesai tetap dicatat di `06-pertanyaan-terbuka.md`.
