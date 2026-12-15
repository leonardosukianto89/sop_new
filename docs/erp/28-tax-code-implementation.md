# Implementasi Tax Code dan Tax Rate Version

Dokumen ini mencatat vertical slice master Tax Code berdasarkan review tabel bagian 45
dan keputusan DEC-167/DEC-168. Entity berada di `SOPMODEL`, kontrak di
`SOPAPPLICATION`, sedangkan mapping, service, seeder, dan migration berada di `SOPDB`.

## Cakupan

- Tax Code internal generated `TAX0001`, optional reference/government code, nama,
  PPN/PPnBM/PPh/Other, Sales/Purchase/Both, Percentage/FixedAmount, Line/Document
  rounding, sequence, withholding, recoverable, status aktif, note, custom data,
  soft delete, audit, dan optimistic concurrency.
- Mapping Input Tax, Output Tax, Payable, dan Receivable ke posting account aktif.
  Setiap nilai relasi dapat diklik menuju overview Chart of Accounts.
- Tax Rate versioned dengan periode, status
  `Draft → PendingApproval → Published/Rejected`; Published lama menjadi
  `Superseded`.
- Creator boleh menyetujui rate sendiri sesuai keputusan bisnis. Actor dan waktu
  submit/approve/reject tersimpan.
- Hanya Draft rate yang dapat diubah. Published/Superseded/Rejected immutable.
- Approval rate baru menutup `ValidTo` Published sebelumnya pada satu hari sebelum
  `ValidFrom` baru. Published period tidak boleh tumpang tindih atau mundur.
- Percentage wajib 0–100 dan FixedAmount wajib nol atau positif; tepat satu nilai
  digunakan sesuai calculation method.
- Tax Code dengan Published rate tidak dapat dihapus.

Compound/tax-on-tax tidak diterapkan. Inclusive/exclusive tetap merupakan atribut
Price List/dokumen. Transaksi mendatang wajib menyimpan snapshot Tax Code, Tax Rate
Version, taxable base, hasil, rounding, dan account mapping.

## UI dan realtime

- Sidebar `Finance Reference > Tax Code` membuka list terlebih dahulu.
- List mendukung filter, sorting, paging dari `ui.list_page_size`, tombol tambah,
  serta kode yang dapat diklik.
- Breadcrumb overview adalah `Tax Code > TAX0001`.
- Overview mempunyai tab `Overview | Rate Version | Account Mapping`.
- Tombol `Tambah Draft Rate` tersedia kontekstual bila tidak ada Draft/Pending rate.
- Header dan Draft rate autosave melalui WebSocket tanpa tombol Save.
- Command Submit/Approve/Reject ditampilkan pada history rate.
- Mapping account ditampilkan sebagai link relasi ke overview account.

## Permission dan audit

Resource `TAX_CODE` terdaftar pada seluruh action permission dan field access.
Create, autosave, create rate, submit, approve, reject, publish, serta delete
menulis structured audit. Konflik version ditolak agar sesi realtime tidak
menimpa perubahan sesi lain.

## Demo data

Seeder development membuat dan memvalidasi:

- 10 Tax Code Indonesia/custom, `TAX0001` sampai `TAX0010`;
- PPN 11/12/0, PPnBM, PPh 21/22/23/4(2)/26, dan Other;
- variasi Sales/Purchase/Both, withholding, recoverable, serta Line/Document;
- tepat 3 rate version per Tax Code atau 30 detail;
- tepat satu Published rate dan dua Superseded history per Tax Code;
- account mapping ke Chart of Accounts demo;
- 21 Field Definition dan sequence Tax Code.

Seeder idempotent dan tidak boleh diaktifkan pada production.

## Migration dan cara menjalankan manual

| Provider | Migration |
| --- | --- |
| PostgreSQL | `20260727060135_TaxCode20260727` |
| MySQL | `20260727060201_TaxCode20260727` |

Periksa status tanpa mengubah database:

```powershell
$env:Database__Provider = "PostgreSQL"
$env:ConnectionStrings__DefaultConnection = "<connection-string-dari-secret-manager>"
dotnet run --project SOPMIGRATOR -- --status
```

Buat SQL offline:

```powershell
dotnet run --project SOPMIGRATOR -- --provider PostgreSQL --script artifacts/migrations/tax-code-postgresql.sql
dotnet run --project SOPMIGRATOR -- --provider MySQL --script artifacts/migrations/tax-code-mysql.sql
```

Setelah backup dan hasil script diverifikasi:

```powershell
dotnet run --project SOPMIGRATOR -- --provider PostgreSQL --apply --yes
```

Gunakan provider `MySQL` untuk MySQL. Connection string/password berasal dari
environment variable atau secret manager dan tidak boleh masuk Git. Increment ini
tidak menjalankan migration pada database remote.

## Verifikasi 27 Juli 2026

- 100 automated test lulus setelah penambahan test lifecycle, supersede period,
  mapping validation, delete protection, realtime Draft lock, dan bootstrap demo;
- build solution Release 0 warning dan 0 error;
- snapshot PostgreSQL/MySQL sesuai model;
- SQL incremental kedua provider tersedia pada folder `artifacts/migrations` yang
  diabaikan Git;
- bootstrap InMemory memvalidasi 10 Tax Code, 30 rate version, tepat 10 Published,
  permission, sequence, dan 21 field registry.
- authenticated HTTP smoke test memvalidasi list 10 kode, create action, clickable
  overview, breadcrumb, tab rate/account mapping, contextual add rate, account
  relation link, create Draft, serta edit header realtime tanpa tombol Save.

## Batas berikutnya

- calculator multi-tax dan snapshot pada Quotation/Order/Invoice/PO/AP/AR;
- Tax Component, Faktur Pajak, Bukti Potong, correction/reversal, dan export pajak;
- unified Approval Inbox dan notification untuk Tax Rate;
- fiscal/tax period, posting profile, journal, reconciliation, dan laporan pajak;
- dependency protection setelah Tax Code direferensikan transaksi;
- renderer/query Custom Field pada seluruh halaman Tax Code.
