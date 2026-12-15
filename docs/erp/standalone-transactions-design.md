# Transaksi tanpa dokumen sumber

Pada halaman daftar, sediakan pilihan **Buat langsung** dan pertahankan jalur dari dokumen sumber yang sudah ada. Dokumen langsung menyimpan pihak transaksi dan konteks organisasi sendiri. Relasi sumber boleh kosong dan ditampilkan hanya jika ada. Jangan membuat dokumen sumber pengganti.

| Dokumen | Data untuk jalur langsung | Aturan posting |
|---|---|---|
| Quotation | Customer, mata uang, tanggal, masa berlaku, termin, dan produk | Pakai alur approval dan penerimaan penawaran yang ada. PO atau stok tidak berubah. Quotation yang diterima tetap dapat menjadi Sales Order. |
| Purchase Receipt | Supplier, cabang, gudang, tanggal, produk, UOM, jumlah diterima, diterima baik dan ditolak, biaya, serta lot atau serial | Posting stok sesuai jumlah diterima baik tanpa memperbarui saldo PO. Pertahankan validasi identitas unit dan audit pergerakan. |
| Supplier Invoice | Supplier, cabang, mata uang, nomor tagihan supplier, tanggal, jatuh tempo, dan baris tagihan | Bentuk utang melalui proses persetujuan yang ada. Invoice langsung tidak menerima barang secara otomatis. |
| Supplier Refund | Supplier, tanggal, dan baris dari satu atau beberapa Supplier Invoice dengan kuantitas serta harga baru | Hitung kredit dari selisih harga per baris tanpa mewajibkan Purchase Receipt. Periksa supplier, mata uang, cakupan organisasi, dan saldo setiap target. |
| Customer Return | Customer, cabang, gudang, mata uang, alasan, produk, kuantitas, kondisi, nilai, dan identitas unit bila relevan | Catat barang masuk serta kredit customer sesuai aturan valuasi dan posting. Tanpa invoice sumber, kebijakan valuasi perlu ditetapkan sebelum implementasi posting. |
| Supplier Return | Supplier, cabang, gudang, mata uang, alasan, produk, kuantitas, kondisi, nilai, dan identitas unit bila relevan | Catat barang keluar berdasarkan stok yang tersedia serta kredit supplier. Tanpa invoice sumber, kebijakan valuasi perlu ditetapkan sebelum implementasi posting. |

## Beberapa invoice dari supplier yang sama

Input satu per satu dari menu Supplier Invoice. Setiap tagihan menjadi satu invoice ERP dengan nomor supplier, tanggal, jatuh tempo, baris, saldo, dan riwayat pembayaran sendiri. Supplier yang sama dapat dipilih lagi untuk tagihan berikutnya. Gunakan aturan duplikat nomor invoice supplier yang berlaku.

Untuk refund tanpa penerimaan, pilih supplier lalu pilih baris dari beberapa invoice yang memenuhi syarat. Hitung selisih harga per baris berdasarkan harga invoice dan harga baru untuk kuantitas yang dikoreksi. Simpan referensi ke setiap baris invoice, batasi kuantitas yang dapat dikoreksi, dan cegah klaim ganda. Periksa mata uang serta cakupan organisasi sebelum menggabungkan baris. Nilai total alokasi tidak boleh melebihi saldo kredit maupun saldo tagihan tujuan.

## Pemeriksaan sebelum rilis

- Migrasikan relasi sumber di database tanpa mengubah relasi dokumen lama. Tinjau filter hak akses dan join daftar serta detail agar dokumen langsung muncul sesuai cakupannya.
- Jalankan kembali alur bersumber dan uji alur langsung, termasuk penomoran, approval, posting stok dan jurnal, saldo utang atau kredit, lot dan serial, serta percobaan simpan ulang.
- Pastikan retur langsung tidak mengubah histori invoice yang tidak dipilih dan penerimaan langsung tidak mengubah kuantitas PO.
