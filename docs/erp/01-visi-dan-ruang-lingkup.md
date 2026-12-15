# Visi dan Ruang Lingkup

## Ringkasan

**Status: Terkonfirmasi**

Membangun produk ERP generik untuk digunakan oleh berbagai jenis bisnis. Produk harus
modular dan fleksibel, sekaligus mengintegrasikan alur dari prospek dan penjualan,
penawaran, pesanan, penagihan dan pembayaran, persediaan dan pembelian, hingga
pencatatan keuangan dan laporan manajemen.

Satu perusahaan dapat memiliki banyak cabang, satu cabang dapat memiliki banyak
gudang, dan transaksi dapat menggunakan banyak mata uang.

## Tujuan bisnis

**Status: Terbuka**

Tujuan dan indikator keberhasilan akan ditentukan melalui interview. Kandidat tujuan:

- Mengurangi input data berulang antarbagian.
- Mempercepat siklus quotation hingga pembayaran.
- Menyediakan posisi stok, piutang, utang, dan kas secara lebih cepat.
- Meningkatkan kontrol melalui approval dan jejak audit.
- Menyediakan laporan operasional dan keuangan dari satu sumber data.

## Prinsip produk

- **Terkonfirmasi:** Seluruh domain ERP yang telah disebutkan menjadi bagian produk.
- **Terkonfirmasi:** Pengguna dapat menambahkan custom field sesuai kebutuhan.
- **Terkonfirmasi:** Sistem harus menyediakan API untuk integrasi.
- **Terkonfirmasi:** Target negara awal adalah Indonesia.
- **Terkonfirmasi:** Satu pelanggan hanya mengelola satu perusahaan, dengan banyak
  cabang dan banyak gudang per cabang.
- **Terkonfirmasi:** Setiap instalasi/pelanggan menggunakan satu database khusus untuk
  satu perusahaan; database tidak dibagi dengan pelanggan lain.
- **Terkonfirmasi:** Administrator dapat mengatur tampilan form, penomoran dokumen,
  dan workflow approval.
- **Terkonfirmasi:** Pelanggan dapat membuat role dan permission sendiri.
- **Asumsi:** Fitur dapat diaktifkan per pelanggan tanpa mengubah source code inti.
- **Terkonfirmasi:** Arsitektur data bersifat single-tenant, bukan shared multi-tenant.

## Cakupan produk

| Domain | Cakupan sementara | Status |
|---|---|---|
| Master Data | Pelanggan, produk/jasa, harga, pajak, satuan, gudang, akun, pengguna | Asumsi |
| CRM/Sales | Lead, opportunity, aktivitas, pipeline, salesperson | Asumsi |
| Quotation | Penawaran, revisi, diskon, approval, konversi ke order | Asumsi |
| Order/Invoice | Sales order, pemenuhan, invoice, retur/credit note | Asumsi |
| Payment | Penerimaan, alokasi invoice, status piutang, rekonsiliasi | Asumsi |
| Inventory | Stok masuk/keluar, transfer, penyesuaian, opname, valuasi | Asumsi |
| Supplier | Profil supplier, kontak, syarat bayar, evaluasi | Asumsi |
| Purchasing | Permintaan beli, purchase order, penerimaan, tagihan supplier | Asumsi |
| Finance | Jurnal, buku besar, piutang, utang, kas/bank, tutup buku | Asumsi |
| Laporan | Dashboard, laporan operasional, penjualan, stok, dan keuangan | Asumsi |

## Di luar cakupan

**Status: Terbuka**

Belum ditentukan. Seluruh modul yang disebutkan masuk cakupan produk, tetapi batas
fitur di dalam masing-masing modul dan roadmap rilis belum diprioritaskan. Domain
tambahan seperti HR/payroll, manufaktur, aset tetap, project management, e-commerce,
dan aplikasi mobile masih perlu diputuskan.

## Pemangku kepentingan

**Status: Terbuka**

Produk ditujukan untuk seluruh fungsi umum perusahaan, termasuk pengguna operasional,
pemberi approval, manajer, direksi, dan administrator. Persona spesifik, kewenangan,
serta kebutuhan setiap peran belum dirinci.

## Indikator keberhasilan

**Status: Terkonfirmasi sebagian**

Target yang disampaikan adalah aplikasi berjalan normal tanpa bug. Karena "tanpa bug"
tidak dapat dibuktikan secara absolut, indikator tersebut perlu diterjemahkan menjadi
kriteria penerimaan terukur: seluruh critical flow lulus, tidak ada defect Severity 1
atau Severity 2 yang terbuka, automated test lulus, dan target performa terpenuhi.

Target waktu yang disampaikan adalah 3 hari. Dengan cakupan penuh yang telah
didokumentasikan, 3 hari diperlakukan sebagai target prototype/vertical slice, bukan
production-ready ERP lengkap.

## Prioritas rilis awal

**Status: Terkonfirmasi untuk urutan tingkat tinggi; kedalaman fitur masih terbuka**

1. Master Data Management
2. Purchasing
3. Quotation

Ketergantungan minimal terhadap inventory, supplier, finance, dan akses pengguna akan
tetap diperlukan agar ketiga domain tersebut dapat berjalan end-to-end.
