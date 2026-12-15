# Proses Bisnis

## Alur utama order-to-cash

**Status: Asumsi**

```mermaid
flowchart LR
    A[Lead / Customer] --> B[Opportunity]
    B --> C[Quotation]
    C --> D[Sales Order]
    D --> E[Pemenuhan / Pengiriman]
    E --> F[Invoice]
    F --> G[Penerimaan Pembayaran]
    G --> H[Rekonsiliasi dan Jurnal]
```

Hal yang perlu divalidasi: quotation wajib atau opsional, urutan pengiriman dan
invoice, partial delivery, partial invoice, uang muka, retur, pembatalan, serta
approval diskon/kredit.

### Detail CRM terkonfirmasi

- Lead dikualifikasi dan dikonversi menjadi Business Partner.
- Opportunity wajib menjadi sumber quotation.
- Pipeline dan atribut tahap dapat dikonfigurasi.
- Activity/follow-up dapat memicu task serta notifikasi berdasarkan konfigurasi.
- Integrasi email, WhatsApp, telepon, website form, dan calendar ditunda.

### Detail quotation terkonfirmasi

- Quotation hanya dibuat untuk pelanggan terdaftar dan akses pembuatannya berbasis role.
- Harga dasar berasal dari daftar harga dan tidak dapat diedit langsung.
- Diskon di atas batas memerlukan approval.
- Alternatif item dan penerimaan sebagian baris didukung.
- Urutan dokumen wajib Quotation → Sales Order → Invoice; satu quotation dapat
  menghasilkan beberapa Sales Order.
- Revisi, kedaluwarsa, pembatalan, alasan kalah, dan perubahan penting memiliki histori.

### Detail Sales Order terkonfirmasi

- Invoice harus bersumber dari Sales Order.
- Sales Order mendukung partial fulfillment, backorder, pembatalan sisa, reservasi
  stok, pengiriman dari beberapa gudang, dan retur.
- Credit limit atau overdue pelanggan dapat memblokir Sales Order dan dibuka melalui
  approval override.
- Perubahan Sales Order dari quotation sumber memerlukan approval dan notifikasi.
- Satu Sales Order dapat ditagih melalui beberapa invoice; satu invoice dapat
  menggabungkan beberapa Sales Order milik pelanggan yang sama.
- Invoice menjadi final setelah approval.
- Retur penjualan menghasilkan credit note yang dapat dialokasikan ke tagihan.

## Alur utama procure-to-pay

**Status: Asumsi**

```mermaid
flowchart LR
    A[Kebutuhan Pembelian] --> B[Purchase Request]
    B --> C[Approval]
    C --> D[Purchase Order]
    D --> E[Penerimaan Barang / Jasa]
    E --> F[Tagihan Supplier]
    F --> G[Pembayaran]
    G --> H[Rekonsiliasi dan Jurnal]
```

Hal yang perlu divalidasi: purchase request dan approval, pemilihan supplier,
partial receipt, three-way matching, retur pembelian, biaya tambahan, dan termin.

### Detail purchasing terkonfirmasi

- Dokumen lengkap mencakup PR, RFQ, perbandingan penawaran, PO, penerimaan barang/jasa,
  tagihan, pembayaran, retur, dan debit note.
- PR dapat dipecah ke beberapa PO/supplier; beberapa PR dapat digabung ke satu PO.
- Approval awal satu tingkat dan dapat dikembangkan menjadi workflow configurable.
- Penerimaan mendukung parsial, toleransi lebih/kurang, lokasi, batch, serial, dan
  kedaluwarsa.
- Tagihan supplier wajib melalui three-way matching.
- Selisih three-way matching menggunakan tolerance + approval.
- Pembatalan, revisi, penutupan sisa, dan retur memiliki audit trail.

### Detail supplier management terkonfirmasi

- Supplier menggunakan master Business Partner dengan atribut dan lifecycle supplier.
- Onboarding dan qualification menggunakan checklist, dokumen, task, reminder, dan
  approval.
- Supplier dapat berstatus preferred/approved atau blacklist berdasarkan konfigurasi.
- Evaluasi supplier memakai metrik dan bobot/periode configurable.
- Supplier portal ditunda.

## Alur inventory-to-finance

**Status: Terkonfirmasi sebagian**

Setiap penerimaan, pengeluaran, transfer, retur, dan penyesuaian persediaan mengubah
kartu stok. Transaksi yang berdampak nilai akan membentuk atau memicu jurnal sesuai
metode valuasi dan kebijakan posting yang disetujui.

- Stok dicatat per gudang dan dapat diagregasi per cabang/perusahaan.
- Stok negatif diperbolehkan.
- Metode valuasi dapat dikonfigurasi.
- Metode valuasi tersedia: FIFO (default), Moving Average, dan Specific Identification,
  dipilih per produk.
- Transfer menggunakan proses pengiriman, In Transit, dan penerimaan terpisah.
- Batch/serial/kedaluwarsa dapat diaktifkan per produk dan harus traceable.
- Stock opname mendukung counting, approval selisih, dan adjustment.
- Landed cost menjadi bagian nilai persediaan.
- Kekurangan reservasi menghasilkan backorder dan task purchasing.
- Strategi picking dipilih per produk dengan default FIFO.

## Alur task dan notifikasi

**Status: Terkonfirmasi sebagian**

Task dapat dibuat manual atau otomatis dan memiliki beberapa assignee. Task dianggap
selesai ketika salah satu assignee mengubah status menjadi Complete; sistem menyimpan
identitas dan waktu perubahan. Event transaksi, approval, reject/revisi, mention,
perubahan status, due date, dan jatuh tempo dapat menghasilkan notifikasi in-app.

## Alur posting finance

**Status: Terkonfirmasi sebagian**

Dokumen operasional yang berdampak keuangan menghasilkan jurnal terintegrasi. Jurnal
manual melewati Draft → Approval → Posting. Jurnal yang sudah posted tidak dapat diedit
dan harus dikoreksi melalui reversal. Periode mendukung Open, Soft Close, dan Hard
Close; pembukaan kembali memerlukan approval dan audit trail. Mode posting jurnal
operasional dapat dikonfigurasi per jenis transaksi. Standar akuntansi juga dapat
dikonfigurasi tanpa default universal.
