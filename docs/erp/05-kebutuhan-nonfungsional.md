# Kebutuhan Nonfungsional

Seluruh target masih **Terbuka** dan perlu dibuat terukur.

## Keamanan dan akses

- **Terkonfirmasi:** Login menggunakan username/email dan password atau Google SSO.
- **Terkonfirmasi:** Tidak ada self-registration; user dibuat oleh user berwenang.
- **Terkonfirmasi:** Built-in administrator `yuckzzzz89@gmail.com` tidak dapat dihapus
  atau diubah oleh user lain.
- **Terkonfirmasi:** Built-in administrator dapat mengubah credential sendiri dan
  recovery dilakukan melalui Google SSO/Gmail khusus administrator.
- **Terkonfirmasi:** User biasa memiliki forgot-password dan perubahan password profil.
- **Terkonfirmasi:** Role-based access control hingga menu, aksi, field, cabang, gudang,
  department, serta record sendiri/team.
- **Terkonfirmasi:** Pembuat dokumen boleh menyetujui dokumennya sendiri jika memiliki
  permission; segregation of duties bukan aturan wajib.
- **Terkonfirmasi:** Audit trail mencakup login, nilai sebelum/sesudah, approval,
  posting, ekspor, dan konfigurasi.
- **Terkonfirmasi:** Enkripsi dan data masking diperlukan.
- **Terkonfirmasi:** Retensi audit trail dapat dikonfigurasi.
- **Terbuka:** MFA, password policy, session timeout/lockout, serta detail enkripsi.

## Kinerja dan kapasitas

- **Terkonfirmasi:** Sekurangnya 100 user dapat beraktivitas bersamaan per perusahaan.
- **Terkonfirmasi:** Transaksi biasa p95 ≤2 detik; pencarian/list p95 ≤3 detik;
  laporan biasa ≤10 detik; laporan berat diproses asynchronous.
- **Terkonfirmasi:** Target lebih dari 50 aktivitas/penambahan produk dan lebih dari
  1.000 transaksi per hari.
- **Terkonfirmasi:** Sistem menangani sekitar 1.000–10.000 produk aktif.
- **Terbuka:** Total Business Partner dan pertumbuhan database.
- Batas ukuran data, lampiran, dan periode retensi.
- **Terkonfirmasi:** Realtime collaboration tahap awal mendukung presence, field-level
  soft lock, autosave Draft, conflict detection, reconnect, dan resynchronization.
- **Terkonfirmasi:** Text edit dikirim dengan debounce tetap 1000 ms; presence heartbeat
  sekitar 10 detik dan soft lock default kedaluwarsa sekitar 30 detik.

## Ketersediaan dan pemulihan

- **Terkonfirmasi:** Uptime 99,5% per bulan, RPO 15 menit, dan RTO 4 jam.
- **Terkonfirmasi:** Full backup harian, log backup berkala, retensi 30 hari, dan uji
  restore berkala.
- Jadwal pemeliharaan masih perlu ditetapkan.

## Kepatuhan

- **Terkonfirmasi:** Lokalisasi awal ditujukan untuk Indonesia.
- Aturan pajak dan akuntansi Indonesia yang berlaku.
- Kebutuhan perlindungan data pribadi.
- Nomor dokumen, arsip, dan retensi sesuai regulasi/kebijakan perusahaan.

## Pengalaman pengguna

- **Terkonfirmasi:** Bahasa Indonesia dan Inggris.
- **Terkonfirmasi:** Timezone default Asia/Jakarta.
- **Terkonfirmasi:** Format tabel `dd/MM/yyyy` dan `dd/MM/yyyy hh:ii`; format dokumen
  `dd mmm yyyy` dan `dd mmm yyyy hh:ii`; implementasi memakai waktu 24 jam `HH:mm`.
- **Terkonfirmasi:** Web responsive untuk desktop/tablet/mobile; native app tidak perlu.
- Impor/ekspor data dan aksesibilitas.

## Arsitektur dan operasional

- **Terkonfirmasi:** Setiap pelanggan/perusahaan menggunakan satu database khusus yang
  tidak dibagikan dengan pelanggan lain (single-tenant database).
- **Terkonfirmasi:** Deployment cloud dan on-premise didukung.
- Monitoring, logging, alerting, serta pengelolaan konfigurasi.
- **Terkonfirmasi:** Produk harus memiliki API.
- **Terkonfirmasi:** API hanya untuk integrasi eksternal dan harus menyediakan
  OpenAPI/Swagger, test environment, log, retry, serta monitoring.
- **Terkonfirmasi:** API menggunakan REST/JSON `/api/v1`, OAuth2/API key, idempotency,
  rate limit, webhook, dan audit log.
- **Terbuka:** Kebijakan kompatibilitas versi dan konfirmasi activation endpoint.
- Provisioning, upgrade schema, backup, dan monitoring perlu dapat dikelola konsisten
  pada setiap database pelanggan.
- **Terkonfirmasi:** Health check, centralized logging, metrics, alerting, error
  tracking, serta halaman status background job/integrasi diperlukan.
- **Terkonfirmasi:** WebSocket realtime berada dalam backend ERP yang sama dan menggunakan
  Application/Domain Service yang sama dengan REST/API.
- **Terkonfirmasi:** Deployment awal hanya satu application process/instance dan tidak
  menggunakan Redis untuk presence, room, soft lock, atau Pub/Sub.
- **Terkonfirmasi:** Presence/soft lock memakai in-memory store melalui abstraction
  `ICollaborationStore`; Redis/distributed store baru wajib sebelum multi-process/instance.
- **Terkonfirmasi:** Restart server boleh menghapus presence/soft lock, tetapi client wajib
  reconnect dan resync working draft dari database tanpa kehilangan accepted edit.

## Attachment dan privasi

- **Terkonfirmasi:** Attachment default maksimum 25 MB/file, tipe file whitelist,
  malware scanning, total storage configurable, dan data masking.
- **Di luar cakupan saat ini:** Kebijakan retensi dokumen dan workflow
  ekspor/penghapusan data pribadi.
