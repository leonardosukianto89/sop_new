# Kriteria Penerimaan

## Definisi release berjalan normal

Sebuah release dianggap layak diterima apabila:

- Seluruh acceptance test dalam scope release lulus.
- Tidak ada defect **Severity 1 (system unusable/data loss/security critical)** terbuka.
- Tidak ada defect **Severity 2 (critical flow gagal tanpa workaround)** terbuka.
- Defect Severity 3/4 yang diterima memiliki workaround, owner, dan target perbaikan.
- Migration, rollback, backup, dan restore untuk perubahan release telah diuji.
- Permission dan isolasi database pelanggan diuji.
- Audit trail terbentuk untuk aksi sensitif dalam scope.
- Monitoring tidak menunjukkan error berulang yang belum ditangani.

## Kriteria prototype tiga hari yang diusulkan

1. Aplikasi dapat dijalankan dari environment pengembangan dengan instruksi yang jelas.
2. Built-in administrator dapat login dan tidak dapat dihapus/diubah oleh user lain.
3. Administrator dapat membuat user, role, perusahaan, cabang, dan gudang.
4. Administrator dapat membuat Business Partner customer/supplier dan Product dasar.
5. User berizin dapat membuat Opportunity, Quotation, dan Sales Order secara berurutan.
6. Approval satu tingkat mengubah status dokumen dan membuat notifikasi lonceng.
7. User tanpa permission ditolak pada UI dan server.
8. Perubahan status dan approval menyimpan user serta waktu pada audit trail.
9. Smoke test critical flow lulus dan tidak ada Severity 1/2 terbuka.

## Kriteria performa produk

- Mendukung minimal 100 concurrent users pada skenario load test representatif.
- Transaksi biasa memenuhi p95 ≤2 detik.
- Pencarian/list memenuhi p95 ≤3 detik.
- Laporan biasa selesai ≤10 detik; laporan berat diproses asynchronous.
- Baseline data mencakup 1.000–10.000 produk aktif dan lebih dari 1.000 transaksi/hari.

## Kriteria realtime collaboration

1. Dua user dapat membuka working draft Quotation yang sama dan melihat presence satu sama lain.
2. Ketika satu user fokus pada field/line, user lain melihat nama editor dan soft lock tanpa
   mengunci field/line lain.
3. Perubahan pada field/line berbeda tersimpan dan muncul pada kedua client tanpa kehilangan data.
4. Perubahan stale pada field/line yang sama ditolak sebagai conflict; silent overwrite tidak terjadi.
5. Text autosave dikirim 1000 ms setelah input terakhir dan indikator UI membedakan saving/saved/failed.
6. Submit menunggu pending edit, membuat immutable version, dan hanya satu concurrent Submit berhasil.
7. Permission/Field Access/scope tetap diterapkan pada connect, join room, event, dan reconnect.
8. Disconnect/reconnect melakukan sequence check dan resync tanpa kehilangan edit yang sudah acknowledged.
9. Restart single process membersihkan presence/lock, client reconnect, dan data Draft tetap utuh di database.
10. Deployment test memastikan hanya satu application process/instance aktif selama in-memory store digunakan.

## Status

Kriteria prototype masih **Diusulkan** dan membutuhkan persetujuan pemilik produk.
Kriteria setiap fase produksi akan diturunkan dari requirement ID pada dokumen kebutuhan
fungsional dan nonfungsional.
