# Implementasi Setup Wizard Database Baru

Dokumen ini mencatat standar bootstrap ketika database masih kosong atau baru.

## Status

Selesai untuk setup awal database baru.

## Perilaku utama

- Bootstrap tetap membuat fondasi minimal: role sistem, permission, built-in
  administrator, company default, currency IDR bila perlu, setting inti, sequence,
  dan konfigurasi field/form dasar.
- Sebelum fondasi minimal dibuat, sistem mendeteksi database fresh dari kondisi belum
  ada user dan belum ada company.
- Jika database fresh dan `DemoData:Enabled=false`, bootstrap menandai setup sebagai
  wajib melalui `SystemSettings`. Nilai default tracked untuk Development adalah
  `false` agar database baru selalu meminta keputusan wizard.
- Saat debug `Development`, `Database:AutoMigrateOnStartup=true` membuat web app
  menjalankan pending migration PostgreSQL/MySQL sebelum schema guard. Ini hanya
  untuk database baru atau database development yang sudah punya migration history;
  database existing tanpa migration history tetap harus memakai `SOPMIGRATOR
  --adopt-baseline`.
- Launch profile debug (`http`, `https`, dan `IIS Express`) memaksa
  `DemoData__Enabled=false` agar debug biasa tidak tersendat full demo seed dari
  `appsettings.Local.json`. Jika developer ingin bootstrap demo otomatis, jalankan
  manual dengan environment override di luar launch profile atau pilih mode `Demo`
  dari Setup Wizard.
- User yang sudah login akan diarahkan ke `/Setup` sampai setup selesai.
- Wizard hanya dapat diselesaikan oleh built-in administrator atau user dengan role
  `Administrator`.
- Mode `Production` menandai setup selesai tanpa membuat data demo.
- Mode `Demo` menjalankan `DemoDataSeeder` dan `SeedFormConfigurationsAsync` secara
  idempotent, lalu menandai setup selesai.
- Jika database existing di-upgrade dan belum memiliki flag setup, sistem otomatis
  menandai mode `Production` agar user lama tidak terblokir wizard.
- Jika `DemoData:Enabled=true`, bootstrap headless tetap mengisi demo data dan
  menandai setup selesai dengan mode `Demo`. Jalur ini dipakai untuk automated
  test atau environment demo yang memang dikonfigurasi otomatis.

## Setting yang dipakai

| Setting key | Isi | Catatan |
| --- | --- | --- |
| `setup.required` | `true`/`false` | Gate redirect wizard. |
| `setup.completed` | `true`/`false` | Penanda setup sudah selesai. |
| `setup.mode` | `Pending`, `Production`, atau `Demo` | Keputusan mode setup awal. |
| `setup.demo_seeded` | `true`/`false` | Penanda demo data dibuat dari wizard/config. |
| `setup.completed_at` | UTC ISO timestamp | Waktu setup selesai. |

## Standar pengembangan berikutnya

- Fitur baru yang membutuhkan demo data harus tetap dimasukkan ke
  `DemoDataSeeder`, bukan ke page wizard.
- Wizard hanya menjadi pemilih mode dan pemicu demo seed; struktur data tetap berada
  di `SOPDB`, sedangkan model/constant berada di `SOPMODEL`.
- Demo seed harus tetap dapat dijalankan ulang tanpa membuat data ganda.
- Automated test wajib menjaga dua jalur:
  1. database fresh tanpa demo harus masuk status setup required;
  2. pilihan Demo dari wizard harus mengisi dataset demo otomatis.
