# Implementasi distribusi SSP

Branch: `ssp`, dibuat dari `base-ERP-Development` pada 28 Oktober 2026 atas permintaan pengguna. Scope mengikuti G01–G39 pada `docs/analysis/README.md`. Pengguna mengizinkan implementasi; analisis historis tetap dipertahankan.

Status: dalam pengerjaan. Item yang belum diuji tidak dianggap selesai.

## Perubahan tersedia pada branch

- Profil distribusi produk/mitra dengan field asli, referensi wilayah/warna/kondisi/model/salesman, izin per field, masking NIK, versi dan audit.
- Pemeriksaan blacklist, plafon/currency dan tunggakan saat persetujuan invoice; snapshot exposure pada invoice. Form referensi invoice untuk salesman, referensi/tanggal, surat jalan dan nomor pajak.
- Detail pembayaran customer/supplier bersama: biaya terpisah dari settlement, referensi detail, edit/hapus Draft, giro dan tanggal setor/cair/tolak. Giro belum cair menahan settlement sampai posting.
- Penerimaan serial/IMEI, pemilihan unit untuk pengeluaran/invoice jual dan invoice supplier, snapshot unit terjual dan histori append-only.
- Retur penjualan/pembelian berdasarkan invoice dan unit asal, stok/HPP, credit/debit note, offset ke tagihan separtner/cabang/currency, pembatalan offset dan histori pelunasan.
- Operasi unit: kondisi, pindah gudang satu cabang, kirim/terima service; status blocked mengurangi stok tersedia. Tukar unit jual dari stok dan tukar supplier dengan identitas baru, pasangan histori dan mutasi stok, nilai invoice tetap.
- Dua bahasa UI `id` (default) / `en`, cookie per browser, resource terpisah, nilai enum/kode/angka POST tetap. Cakupan terjemahan masih diaudit; data pengguna tidak diterjemahkan.
- Laporan operasional gabungan 12 dataset, filter equality/contains/range, grouping dan sum/ranking, pemisahan currency/UOM, CSV dengan proteksi formula dan audit. Ini belum berarti seluruh 103 variasi laporan lama sudah selesai.
- Utility administrator: pemeriksaan IMEI/serial, saldo vs unit/ledger, relasi invoice–open item dan daftar audit bertanggal/user/preset. Print mencatat permintaan cetak, bukan menjamin cetak fisik.
- Migration PostgreSQL/MySQL dibuat; belum diterapkan ke database kerja. Migration pertama juga menangkap model operational accounting/report artifacts yang sudah ada pada base tetapi belum masuk snapshot sebelumnya.

## Verifikasi

- Build berhasil tanpa warning/error setelah penambahan operasi tukar.
- Tes terarah: 40 lulus, termasuk penerimaan serial, pengaitan invoice supplier, tukar unit supplier lalu retur/offset, serta giro Approved → cair → Posted. Guard status lama yang menolak Approved → Posted sudah diperbaiki.
- Full suite sebelum perubahan tukar terbaru: 314 lulus, satu kegagalan assertion jumlah field demo (registry bertambah 23 menjadi 35). Assertion registry diperbarui untuk memeriksa field wajib dan field fitur baru; rerun belum selesai.
- Skrip SQL kedua provider berhasil dihasilkan. Seluruh migration sampai SSP unit swap berhasil diterapkan pada MariaDB 10.4.32 scratch, port 33316, database terpisah `ssp_migration_check`. Penggantian indeks unik unit sale menjaga indeks penopang FK selama perubahan. PostgreSQL belum dieksekusi pada server.
- Dua tes pembayaran lulus pada server relasional tersebut (biaya/alokasi dan giro). Fixture purchasing dilengkapi CreatedBy/UpdatedBy pada payment term line setelah FK menolak data fixture kosong; tes tukar/retur supplier sedang diulang secara relasional.
- UAT browser pada preview InMemory: login Indonesia default, pergantian EN/ID dan persistensi cookie, grouping Product + Currency/Uom, parameter kosong serta download CSV berhasil. Error implicit-required pada parameter query opsional sudah diperbaiki. Data uji kosong; uji transaksi finansial dilakukan melalui service tests.

## Pekerjaan lanjutan

- Selesaikan tes swap/retur, giro settlement, batas scope dan status blocked; periksa semua perubahan terhadap jalur stock count/adjustment/transfer lama.
- Paket preset 103 laporan, seluruh filter/group legacy, kartu AR/AP historis/ageing/netting, analitik dan renderer grafik masih perlu dilengkapi di atas dataset yang tersedia.
- Buku titipan/advance dan pemakaian/refund lengkap belum selesai. Jangan menyatakan seluruh Advance/Refund lama sudah setara dengan foto.
- Summary produk per gudang, panel transaksi, default TOP/diskon, perubahan harga/master massal, membership/poin dan foto perlu dituntaskan.
- Selesaikan cakupan bahasa pada teks statis/dinamis/validasi dan uji ID/EN via browser.
- Istilah Standby, Reset No., Verifikasi Database/repair serta Proses Faktur/HPP tetap mengikuti bukti/aturan yang diketahui; jangan menebak proses destructive.

Urutan pekerjaan: master distribusi/customer → pembayaran → IMEI penerimaan/pengeluaran dan histori → retur/koreksi/service → dataset laporan/filter/agregasi/analytics → utility/audit → migration PostgreSQL/MySQL dan verifikasi.

Istilah yang belum jelas pada foto dipertahankan sebagai referensi/catatan atau membutuhkan definisi eksplisit; proses destructive seperti reset nomor dan repair data tidak dijalankan terhadap database aktif.
