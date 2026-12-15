# SOP NEW — Daftar kumulatif analisis screenshot

Diperbarui: 28 Oktober 2026. Analisis awal dibuat dari source code dan screenshot. Pengguna kemudian mengizinkan implementasi pada branch `ssp`, menambahkan potongan pembayaran menggunakan retur dan bahasa `id` (default)/`en`. Status implementasi dan pengujian dicatat terpisah di [47-ssp-implementation.md](../erp/47-ssp-implementation.md); inventaris historis di bawah bukan pernyataan bahwa semuanya sudah selesai.

## Cakupan terkini

| Inventaris | Jumlah/keterangan |
| --- | --- |
| Lampiran gambar | 23 lampiran; 22 gambar unik. Dua salinan panel Utility Transaksi Dibatalkan/Diubah identik berdasarkan SHA-256. |
| Menu Tabel | 15 entri, Batch 01. |
| Menu Master | 10 entri, Batch 01. |
| Akses Transaksi | 25 entri, Batch 01; penjualan/pembayaran diperinci pada batch berikutnya. |
| Report | 103 entri submenu dalam 8 kelompok yang sudah terbuka. Nama report dapat berbagi sumber/query; ini bukan 103 fitur seluruhnya belum ada. |
| Filter Detail Penjualan | 31 baris parameter/kontrol: F01–F31; kelompok rentang nota/member dihitung satu, tanggal awal/akhir dihitung terpisah. |
| Group Report | 14 pilihan, tidak bertambah karena terlihat berulang pada foto scroll. |
| Utility | 8 menu utama, 12 akses riwayat/pengawasan, 7 checker IMEI/transaksi. |
| Pembayaran | 24 baris inventaris field/panel pada form supplier; pengguna mengonfirmasi form customer kurang lebih sama. |
| Backlog analisis | G01–G39; sebagian memperinci kebutuhan sebelumnya dan beberapa masih memerlukan konfirmasi. |

**Ada** berarti padanan ditemukan dalam kode. **Parsial** berarti fondasi ada tetapi field/tampilan/query/lifecycle belum setara. **Belum ditemukan** dibatasi lingkup kode yang diperiksa. **[T]** adalah label/field/menu yang terlihat; **[U]** adalah usulan. Kolom keluaran laporan belum terlihat sehingga kandidat kolom report tetap [U]. Prioritas pada setiap batch merupakan usulan, bukan keputusan implementasi pengguna.

## Dokumen per batch

| Batch | Sumber baru | Isi |
| --- | --- | --- |
| [01](sop-new-screenshot-gap-batch-01.md) | 6 gambar | Menu Tabel/Master/Transaksi; field Product/Stock, Customer, Pembelian; G01–G12. |
| [02](sop-new-screenshot-gap-batch-02.md) | 4 gambar | Penjualan, 22 laporan Stock, 16 Penjualan, F01–F21 dan 14 grouping; G13–G20. |
| [03](sop-new-screenshot-gap-batch-03.md) | 6 gambar | F22–F31; 13 laporan Pembelian, 16 Pembayaran, 21 Piutang/Hutang; G21–G29. |
| [04](sop-new-screenshot-gap-batch-04.md) | 5 lampiran / 4 gambar unik | 15 Grafik/Tabel; Utility utama, audit dan checker IMEI; G30–G36. |
| [05](sop-new-screenshot-gap-batch-05.md) | 1 gambar + klarifikasi pengguna | Form pembayaran supplier/customer, biaya, nomor urut dan rincian multi-nota; G37–G39. |
| [06](sop-new-screenshot-gap-batch-06.md) | 1 gambar + instruksi pengguna | Potong hutang/piutang menggunakan retur; pilihan bahasa ID/EN dan branch `ssp`. |

## Klarifikasi langsung pengguna

Pengguna menyatakan: **“untuk pembayaran customer kurang lebih sama dengan pembayaran supplier”**. Karena itu struktur umum header/rincian/total pada form supplier dipakai sebagai referensi customer dengan penyesuaian partner dan arah inbound/outbound. Kesamaan ini tidak otomatis menetapkan aturan biaya, giro, refund atau seluruh arti Single/Multi.

## Indeks inventaris field

| Area | Field/kelompok utama yang perlu diperhatikan | Rincian |
| --- | --- | --- |
| Master produk | Jenis/kelompok/model, merek, warna/varian, status/kondisi, barcode vs IMEI, UOM, gudang/shelf, harga/HPP, min/max, stok awal/mutasi/akhir, outstanding order dan total gudang. | Batch 01 bagian C. |
| Customer | Cabang, type/group/golongan, kota/provinsi/area/kode pos, pemilik, kontak tambahan, alamat/nama faktur, NPWP, salesman, blacklist, plafon/TOP/diskon, membership/poin, foto, ringkasan AR/titipan. | Batch 01 bagian D. |
| Pembelian | Invoice/supplier/cabang, PI yang belum jelas, referensi/tanggal, surat jalan, barang/qty/harga/diskon/pajak/total, detail unit, panel produk/hutang. | Batch 01 bagian E. |
| Penjualan | Nota/tanggal/Reff, customer, SO/tanggal, term/jatuh tempo, salesman, barang/gudang/qty/harga/nilai, IMEI/No. Mesin/kondisi/catatan, diskon/pajak/total, plafon/piutang. | S01–S40, Batch 02. |
| Filter Detail Penjualan awal | Rentang tanggal/basis SO, transaksi/PPN, invoice/status/customer/produk/group/gudang/jenis/salesman/kelompok/type customer/merek/PIC/type/kota/area/referensi. | F01–F21, Batch 02. |
| Filter Detail Penjualan lanjutan | Provinsi, keterangan, harga per barang >=/<=, nilai per nota >=/<=, rentang nota/member, Tunai/NonTunai, currency, lokasi dan lunas/belum lunas. | F22–F31, Batch 03. |
| Group Report | Barang, Customer, Salesman, Gudang, Tanggal, Tgl. ID, No. Invoice, Kelompok, Merek, Jenis, Type, Status, User ID, Total/Rekap. | GR01–GR14, Batch 02. |
| Pembayaran bersama | Partner, nomor pembayaran, tanggal, nomor urut, nomor/tanggal nota, tanggal bayar, jumlah/biaya/total, kode/JNS/JENIS/NOMOR, total pembayaran/catatan, Add/Delete. | P01–P24, Batch 05. |

## Rekap 103 entri Report

| Kelompok | Jumlah | ID/rincian |
| --- | --- | --- |
| Stock | 22 | RS01–RS22, Batch 02. |
| Penjualan Barang | 16 | RP01–RP16, Batch 02. |
| Pembelian Barang | 13 | RB01–RB13, Batch 03. |
| Pembayaran dari Customer | 8 | PC01–PC08, Batch 03. |
| Pembayaran ke Supplier | 8 | PS01–PS08, Batch 03. |
| Piutang Customer | 10 | AR01–AR10, Batch 03. |
| Hutang Supplier | 11 | AP01–AP11, Batch 03. |
| Grafik / Tabel | 15 | RG01–RG15, Batch 04. |
| **Total entri submenu** | **103** | Tidak mencakup Utility. |

Menu utama **Kwitansi/Faktur** dan **Cost Revenue** terlihat tetapi rincian submenunya belum dikirim. Ranking cost/revenue pada Grafik/Tabel tidak dianggap duplikat atau pengganti kelompok Cost Revenue tanpa bukti formnya.

## Register backlog G01–G39

| ID | Ringkasan | Rujukan |
| --- | --- | --- |
| G01 | Pemetaan jenis/kelompok/model, warna/varian dan status/kondisi barang. | B01 |
| G02 | Kelengkapan customer: cabang, wilayah, pemilik/kontak, profil faktur, salesman, blacklist. | B01; dipertegas B02/B03 |
| G03 | Plafon, exposure/sisa kredit, TOP/diskon dan ringkasan AR/titipan; konteks transaksi/over-limit. | B01/B02 |
| G04 | Capture dan alokasi IMEI pada penerimaan/pengeluaran. | B01 |
| G05 | Retur customer/supplier, detail unit, nota koreksi dan hubungan refund. | B01 |
| G06 | Kelengkapan pembelian: referensi, surat jalan, diskon/pajak dan total. | B01 |
| G07 | Tukar/pindah IMEI dan ubah kondisi dengan histori. | B01 |
| G08 | Buku titipan dan lifecycle pencairan instrumen. | B01; diperinci G24/G25 |
| G09 | Ringkasan stok/HPP/order per gudang dan total gudang. | B01 |
| G10 | Proses min-max menghasilkan usulan dan panel transaksi. | B01 |
| G11 | Pengiriman unit ke service center dan penerimaan kembali. | B01 |
| G12 | Membership/poin, foto, navigasi/print, perubahan master massal, Reset No. | B01; beberapa arti masih konfirmasi |
| G13 | Header/konteks penjualan: Reff, SO, salesman, term/pajak, panel. | B02 |
| G14 | Relasi unit terjual dan snapshot No. Mesin/kondisi/catatan. | B02 |
| G15 | Dataset operasional reporting gabungan. | B02 |
| G16 | Parameter, lookup, grouping dan agregasi runtime. | B02; diperinci G29 |
| G17 | Paket 22 laporan Stock. | B02 |
| G18 | Paket 16 laporan Penjualan. | B02 |
| G19 | Saldo stok historis, provenance supplier/unit dan snapshot saat kejadian. | B02 |
| G20 | Semantik/kontrol harga nol atau bonus bila diperlukan. | B02; harga nol sudah didukung |
| G21 | Paket 13 laporan Pembelian. | B03 |
| G22 | Paket 8 + 8 laporan Pembayaran customer/supplier. | B03 |
| G23 | Paket 10 + 11 laporan Piutang/Hutang, kartu dan ageing. | B03 |
| G24 | Lifecycle giro dan histori tanggal/status. | B03 |
| G25 | Ledger titipan, pemakaian dan refund. | B03 |
| G26 | Definisi saldo awal AR/AP; bedakan opening periode vs saldo bawaan. | B03; konfirmasi |
| G27 | Perhitungan/report netting AR/AP; settlement otomatis belum terbukti diminta. | B03 |
| G28 | Settlement dan saldo AR/AP historis sampai cutoff. | B03 |
| G29 | Tambahan filter F22–F31; numeric/range, lunas/tunai/lokasi. | B03 |
| G30 | Paket 15 analytics Grafik/Tabel dan renderer. | B04 |
| G31 | Paket 12 daftar audit/pengawasan lintas dokumen. | B04 |
| G32 | Paket 7 checker IMEI/transaksi. | B04 |
| G33 | Definisi Verifikasi Database dan pemeriksaan integritas bisnis. | B04; repair tidak diasumsikan |
| G34 | Definisi Proses Faktur/HPP dan koreksi/pembatalan yang konsisten. | B04 |
| G35 | Proteksi transaksi: pemetaan permission/fiscal/module/posted lock. | B04; fondasi sudah ada |
| G36 | Event dan daftar cetak/cetak ulang kwitansi/faktur. | B04 |
| G37 | Biaya pembayaran, total detail/dokumen, pemisahan dampak kas/settlement. | B05 |
| G38 | Pemetaan nomor pembayaran/urut dan JNS/JENIS/NOMOR per detail. | B05 |
| G39 | Form bersama pembayaran dengan tabel multi-nota, koreksi Draft dan recalculation. | B05; kesamaan umum dikonfirmasi pengguna |

## Kesimpulan teknis yang harus dipertahankan

- SOP NEW sudah mempunyai fondasi ERP luas. Bank/currency/UOM/gudang/price list, Product/BusinessPartner, purchasing/sales/payment, audit, user/password, cost layer/jurnal, fiscal lock, report preview dan ekspor tidak boleh dimasukkan sebagai sepenuhnya belum ada.
- Gap besar ada pada kelengkapan master customer/produk, tracking unit IMEI end-to-end, retur/koreksi, biaya/giro/titipan, query operasional/rekap/histori, serta utility pengawasan/reconciliation.
- Satu engine report scalar per tabel tidak memenuhi join lintas invoice/detail/IMEI/payment. Metadata group/aggregate/chart yang tersimpan belum membuktikan query/visualisasinya berjalan.
- Saldo terkini tidak boleh diperlakukan sebagai saldo masa lalu. Definisi cutoff, tanggal efektif, pembatalan dan snapshot diperlukan untuk report historis.
- Nomor seri/barcode/IMEI, nomor pembayaran/urut dan identitas dokumen berbeda konsep; pemetaan perlu mempertahankan makna, bukan sekadar menyamakan label.
- Nama menu membuktikan keberadaan akses lama, bukan detail field/rumus atau otorisasi menjalankan proses pada SOP NEW. Daftar ini tetap bahan review sebelum implementasi.

## Hal yang menunggu bukti lanjutan

Hasil report dan field parameter lain; form retur/refund/tukar/kondisi/service; master supplier/salesman/jenis/kelompok/type/status/warna; isi Kwitansi/Faktur dan Cost Revenue; form detail JNS/JENIS/NOMOR/biaya; serta makna PI, No. Mesin, Status report, Tgl. ID, Standby, Moving, Balance, H-Modal dan nomor urut. Kesamaan umum form pembayaran customer sudah dikonfirmasi dan tidak perlu ditanyakan ulang.
