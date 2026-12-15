# Batch 06 — Offset retur dan bahasa

Instruksi langsung pengguna: pembayaran dapat dipotong menggunakan retur; bahasa `id` sebagai default dan `en`; implementasi di branch baru `ssp`. Tulisan/tombol di foto diperlakukan sebagai bukti antarmuka, bukan instruksi untuk menjalankan transaksi.

| Bukti pada foto [T] | Field/kontrol |
| --- | --- |
| Pembayaran offset/potong hutang supplier | Nota retur sumber dan tanggal, kode/nama supplier, jumlah offset, jenis bayar, nomor nota tujuan dan jumlah hutang, OKE/CLOSE. |
| Retur pembelian di belakang dialog | Cabang/PIC, invoice/tanggal, supplier, PO/tanggal, referensi/tanggal, surat jalan, produk, qty/nilai, pajak, keterangan, saldo hutang, tombol Offset. |

Penerapan: kredit retur hanya untuk tagihan pihak, cabang dan mata uang yang sama. Nilai dibatasi sisa kredit dan sisa tagihan setelah reservasi pembayaran lain. Offset tidak membuat arus kas. Pembatalan wajib menyimpan alasan, mengembalikan kedua saldo dan meninggalkan histori. Aturan tersebut adalah rancangan implementasi [U] untuk memenuhi instruksi potongan retur; foto sendiri tidak membuktikan seluruh validasinya.

Bahasa disimpan dalam cookie UI per browser. Nilai bisnis seperti kode status, enum, nomor dokumen, angka dan tanggal tidak diterjemahkan saat dikirim ke server. Label/tampilan menggunakan resource Indonesia/English.

Klarifikasi pengguna berikutnya: **Standby IMEI = masih tersedia untuk dijual**, bukan definisi khusus unit yang dipesan. Implementasi memakai unit Available qty 1, produk aktif/sellable, kondisi boleh dijual dan tanpa reservasi spesifik unit. Saldo available per SKU/gudang ditampilkan terpisah karena reservasi SKU dapat belum memilih IMEI.
