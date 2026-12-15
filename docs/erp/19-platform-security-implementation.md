# Implementasi Platform Security

Dokumen ini mencatat foundation attachment, audit, serta health check yang sudah
tersedia. UI attachment per modul ditambahkan ketika vertical slice parent dibangun;
seluruh modul wajib memakai service yang sama dan tidak boleh membaca file storage
secara langsung.

## Attachment

Persistence mengikuti pemisahan yang disetujui:

- `AttachmentObjects`: objek fisik encrypted, hash, MIME hasil deteksi, dan scan status.
- `Attachments`: identitas file logis, uploader, soft delete, dan purge eligibility.
- `AttachmentLinks`: relasi file ke Resource, record, field, kategori, dan flag internal.

Upload menjalankan aturan berikut:

1. Permission `EDIT` pada parent Resource diperiksa di server.
2. Stream dibatasi tetap maksimum 25 MB.
3. Nama file disanitasi; extension dan byte signature harus cocok dengan whitelist.
4. SHA-256 dan ukuran dipakai untuk deduplikasi dalam satu process deployment.
5. Total storage diperiksa melalui setting `attachment.max_total_storage_bytes`.
6. Objek baru disimpan dengan storage key acak dan AES-256-GCM.
7. Scanner eksternal menerima file melalui HTTP. Status selain `Clean` tetap quarantine.
8. Identitas/link dan audit upload disimpan. Download hanya tersedia jika scan `Clean`.

Whitelist awal mencakup PDF, Office Open XML/legacy Office, PNG, JPEG, GIF, WebP,
text/CSV UTF-8, dan ZIP. Declared MIME dari client tidak dipercaya.

Soft delete memakai optimistic version dan setting
`attachment.purge_retention_days`. Physical purge worker belum diaktifkan; implementasi
worker wajib memeriksa semua reference/retention sebelum menghapus objek.

## Konfigurasi secret

`Attachment:Storage:EncryptionKeyBase64` wajib berupa key 256-bit Base64.
`Attachment:Storage:EncryptionKeyReference` menyimpan identitas/versi key, bukan
plaintext. Rotasi key memerlukan job re-encryption terkontrol dan belum boleh dilakukan
dengan mengganti key lama secara langsung.

Malware scanner dikonfigurasi melalui:

- `Attachment:MalwareScanner:Endpoint`
- `Attachment:MalwareScanner:HealthEndpoint`
- `Attachment:MalwareScanner:ApiKey`
- `Attachment:MalwareScanner:TimeoutSeconds`

Endpoint scan mengembalikan JSON status `Clean` atau `Infected`. Timeout, koneksi gagal,
HTTP non-success, dan respons tidak valid dipetakan menjadi `Failed` sehingga file tetap
quarantine.

## Audit

Audit event sekarang mendukung before/after JSON, correlation ID, IP, user agent, flag
sensitive, previous hash, dan event hash. Nama property credential seperti password,
token, secret, credential, dan encryption key otomatis direduksi menjadi `[REDACTED]`.

`ApplicationDbContext` menolak update/delete AuditLog. Event baru diberi SHA-256 hash
chain dalam urutan insert. Row audit legacy boleh mempunyai hash kosong; chain baru
dimulai dari event pertama setelah migration. Perubahan dan purge audit operasional
berdasarkan retention memerlukan archival service khusus dan tidak boleh dilakukan
melalui CRUD biasa.

## Identity dan email

User authenticated mempunyai halaman `Profil & keamanan` untuk mengubah password
miliknya sendiri, termasuk built-in Administrator. Identity security stamp berubah
melalui `UserManager`, dan action dicatat ke audit tanpa menyimpan credential.

Undangan user serta forgot-password memakai abstraction `IEmailDelivery`. Adapter SMTP
mendukung TLS, basic credential dari secret manager, sender address/name, dan fail-closed
bila konfigurasi tidak lengkap. Production tidak menampilkan activation/reset link di
UI. Development tetap menampilkan link test.

Forgot-password selalu memberi respons generik. Kegagalan delivery hanya dicatat sebagai
kode metadata audit dan tidak mengungkap apakah email terdaftar.

Google SSO memakai adapter ASP.NET Core Google dengan konfigurasi secret:

- `Authentication:Google:ClientId`
- `Authentication:Google:ClientSecret`
- redirect URI `https://<host>/signin-google`

Handler hanya didaftarkan bila kedua secret tersedia. Google tidak pernah auto-create
User. User aktif menautkan identity dari Profil; callback wajib membawa verified email
yang canonical-nya sama dengan email User dan `(provider, subject)` harus unik. Login
Google berikutnya mencari `UserIdentity` berdasarkan subject, bukan email.

Setiap application cookie membuat row `AuthSessions` dengan session ID, context,
security-stamp snapshot, expiry, last seen, dan revocation metadata. Cookie tanpa session
row, session expired/revoked, user inactive, atau security stamp berubah langsung
ditolak. Perubahan password/role/permission yang merotasi security stamp karena itu
mencabut akses sesi lama. Setting `session.limit_per_user` mencabut sesi paling lama
ketika batas positif diterapkan.

## Field access dan masking

`IFieldAccessService` menyelesaikan rule berdasarkan primary role. Built-in Administrator
bypass, sedangkan user lain memakai row `RoleFieldAccess` dan default deny jika rule
tidak tersedia. Policy menyediakan enforcement terpisah untuk table visibility, form
visibility, order, read-only, sensitive, dan View Unmasked.

Nilai sensitive yang tidak memiliki View Unmasked dimasking di server sebelum masuk ke
view model. Pencarian User juga tidak memakai email bila kolom tersebut tidak visible,
sehingga hasil filter tidak menjadi side channel. Realtime mutation Company/Role/User/
Setting memeriksa form visibility dan read-only di server; manipulasi WebSocket tidak
dapat melewati field access.

Setiap resolve policy yang benar-benar membuka field sensitive menulis audit
`VIEW_UNMASKED` tanpa menyalin nilai sensitive.

## Secret setting

`SettingSecrets` menyimpan versi secret secara terpisah dari `SystemSettings`. Row
menyimpan ciphertext AES-256-GCM, nonce, authentication tag, SHA-256 fingerprint,
encryption key reference, actor/time, status Active/Replaced/Revoked, dan concurrency
version.

`ISecretSettingService` hanya menyediakan:

- Replace: versi Active lama menjadi Replaced dan versi encrypted baru dibuat;
- ResolveInternal: plaintext hanya untuk adapter internal, tidak untuk endpoint/UI;
- Revoke: memerlukan permission Setting Edit serta expected version.

Audit hanya menyimpan key dan 12 karakter awal fingerprint. Plaintext byte buffer
dibersihkan setelah operasi crypto. `SettingSecrets:MasterKeyBase64` dan
`SettingSecrets:KeyReference` wajib berasal dari secret manager; readiness menjadi
unhealthy jika key bukan 256-bit atau reference kosong. Penggantian key reference tanpa
job re-encryption akan membuat versi lama sengaja tidak dapat dibuka.

## Health check

- `/health/live`: process hidup; tidak memeriksa dependency.
- `/health/ready`: database, encrypted storage, malware scanner, DNS host SMTP, dan
  konfigurasi/DNS Google OAuth harus sehat.

Konfigurasi external yang belum tersedia tidak menghentikan startup, tetapi readiness
menjadi unhealthy dan upload tidak dapat menghasilkan file `Clean`. Ini mencegah
aktivasi semu di production.

## Migration dan test

Migration `PlatformAttachmentSecurity20260723`, `StructuredAudit20260723`,
`IdentitySessionGoogle20260723`, serta `SecretSettingRegistry20260723` tersedia
terpisah untuk PostgreSQL dan MySQL. Jalankan melalui `SOPMIGRATOR` setelah backup dan
review script.

Automated test mencakup upload/download Clean, quarantine saat scanner gagal, enkripsi
dan dekripsi storage lokal, hash chain append-only, serta redaction credential.
