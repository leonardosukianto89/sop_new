# Realtime Collaboration

## Status

Desain tahap awal telah disetujui dan vertical slice administrasi mulai diterapkan pada
23 Juli 2026. Company, Role, User, System Setting, Code Sequence, Transaction Sequence,
Currency, Sales Price List, Purchase Price List, Business Partner Group, Holiday
Calendar, Bank, rekening Business Partner, Payment Term header/installment, draft/revision COA,
Account Subtype, Tax Code header, Draft Tax Rate, serta Fiscal Year/Period Draft
memakai endpoint WebSocket `/realtime` pada backend ERP yang sama. Redis tidak
digunakan selama deployment hanya menjalankan satu application process/instance.

## Tujuan

Memungkinkan beberapa user membuka dan mengerjakan dokumen yang sama, terutama Quotation,
tanpa perubahan saling menimpa, sekaligus memperlihatkan siapa yang sedang membuka atau
mengedit field/line tertentu.

## Arsitektur tahap awal

```mermaid
flowchart LR
    A["Browser User A"] <-->|"WebSocket /realtime"| B["Single ERP Backend"]
    C["Browser User B"] <-->|"WebSocket /realtime"| B
    B --> D["In-memory Collaboration Store"]
    B --> E["Application/Domain Service"]
    E --> F["Database"]
    E --> G["Transactional Outbox"]
```

- WebSocket endpoint berada pada backend yang sama, misalnya `/realtime`.
- REST/API dan WebSocket memanggil Application/Domain Service yang sama. Business rule
  tidak boleh diduplikasi di socket handler.
- Database tetap menjadi source of truth.
- Transactional outbox tetap digunakan untuk business event reliable.
- Presence, room membership, dan soft lock bersifat sementara dan disimpan di memory.
- Redis tidak digunakan pada deployment tahap awal.

## Batas deployment tanpa Redis

- Backend hanya boleh menjalankan satu process/instance.
- Tidak menggunakan PM2 cluster, IIS Web Garden, multi-worker application, multiple
  container replica, rolling instance paralel, atau load balancing ke beberapa process.
- Bila deployment berubah menjadi lebih dari satu process/instance, collaboration store
  wajib diganti dengan distributed store/broker sebelum scale-out diaktifkan.
- Implementasi memakai abstraksi agar migrasi tidak mengubah business logic:

```text
ICollaborationStore
└── InMemoryCollaborationStore     # tahap awal

# implementasi masa depan bila scale-out
ICollaborationStore
└── DistributedCollaborationStore
```

## Working draft dan versi resmi

Perubahan realtime hanya memperbarui working draft, bukan versi dokumen resmi.

```text
Quotation
├── Current Working Draft      # mutable, autosave, collaborative
└── Quotation Version          # immutable setelah Submit
```

- User melihat perubahan lokal secara langsung.
- Text update dikirim setelah debounce tetap 1000 ms sejak input terakhir.
- Dropdown, checkbox, tanggal, quantity, dan action line dapat dikirim segera.
- Server memvalidasi permission, scope, type, entity status, dan base version.
- Perubahan yang diterima server disimpan ke Draft. Pengirim menerima `patch.accepted`
  beserta nilai hasil penyimpanan; pengguna lain menerima `entity.changed` berisi resource,
  entity ID dan versi, tanpa nama field atau nilai. Client memuat ulang snapshot HTML
  sesuai Field Access pengguna tersebut. Input yang sedang difokuskan tetap dilindungi
  dari penimpaan oleh snapshot.
- Permission View penerima diperiksa kembali saat mengirim presence, soft lock, dan
  notifikasi perubahan. Untuk Business Partner, join, operasi dan pengiriman notifikasi
  juga memeriksa record melalui query scope akun yang bersangkutan. Pencabutan izin atau
  penonaktifan akun berlaku pada koneksi socket yang masih terbuka.
- Draft boleh belum lengkap; full business validation dijalankan saat Submit.
- Submit mengunci Draft sementara, menyelesaikan pending operation, menjalankan full
  validation, membuat immutable document version, lalu mengubah status secara atomik.
- Approve, Reject, Cancel, Convert, Create Revision, dan perubahan status lain tetap
  berupa transactional command; hanya satu command bersaing yang boleh berhasil.

## Presence dan field-level soft lock

User lain dapat melihat:

- siapa yang sedang membuka dokumen;
- tab yang sedang aktif;
- field atau line yang sedang diedit; dan
- kapan editor terakhir aktif.

Contoh tampilan:

```text
Payment Term
30 Hari
Andi sedang mengedit
```

Aturan:

- Event `field.focused` membuat presence/soft lock sementara.
- Client mengirim heartbeat sekitar setiap 10 detik.
- Soft lock default kedaluwarsa sekitar 30 detik tanpa heartbeat.
- Event `field.blurred`, perpindahan halaman, atau disconnect melepaskan lock.
- User lain tetap dapat mengedit field/line lain pada dokumen yang sama.
- Field yang sedang dikunci tampil read-only bagi user lain pada mode awal.
- Force takeover hanya tersedia bila nanti dibuat action permission khusus, reason,
  notification, dan audit.
- Database transaction tidak pernah ditahan selama user mengetik.
- Nilai field sensitif tidak dibroadcast sebagai preview; hanya status presence-nya.

## Conflict control

Setiap header dan line membawa `row_version`. Operation membawa `base_version` dan
idempotency key.

- Perubahan pada field/line berbeda dapat diterima dan digabung.
- Perubahan stale pada field/line yang sama ditolak; tidak memakai silent
  last-write-wins.
- Client menampilkan nilai server, nilai user, actor perubahan terakhir, dan pilihan
  reload/compare/override sesuai permission.
- Add/update/delete/reorder line diperlakukan sebagai structured operation.
- Delete line yang sedang diedit atau update line yang sudah dihapus menghasilkan conflict.
- Teks panjang memakai field soft lock pada tahap awal. CRDT/Operational Transformation
  tidak digunakan pada versi awal.

## Reconnect dan kegagalan server

- Bila koneksi terputus, client menandai mode offline/reconnecting dan tidak menganggap
  perubahan belum acknowledged sebagai tersimpan.
- Setelah reconnect, client mengambil document snapshot dan sequence terakhir dari server.
- Gap sequence menyebabkan full resync sebelum edit dilanjutkan.
- Selama form edit terbuka, client juga mengambil snapshot database berkala. Perubahan
  yang dilakukan di luar endpoint realtime (misalnya maintenance langsung di database)
  tampil tanpa refresh manual; field yang sedang mempunyai perubahan lokal tidak ditimpa.
- Restart server menghapus presence/soft lock in-memory; seluruh client reconnect dan
  membangun ulang state dari database.
- Hilangnya presence saat restart dapat diterima karena presence bukan data bisnis.

## UI

- Tampilkan avatar/nama user aktif pada dokumen.
- Field/line yang sedang diedit mempunyai border/indicator editor.
- Autosave menampilkan status `Menyimpan`, `Semua perubahan tersimpan`, atau
  `Gagal tersimpan`.
- Form edit realtime tidak menampilkan tombol `Simpan` atau `Simpan Draft`. Perubahan
  text dikirim setelah debounce 1000 ms, sedangkan dropdown, checkbox, tanggal, dan
  pilihan akses dikirim segera.
- Page action tetap berada pada standardized action bar di bawah judul dan di atas tab.
- `Submit Approval` disabled selama masih ada operation lokal yang belum acknowledged.
- Tombol eksplisit tetap digunakan untuk command yang mempunyai makna bisnis tersendiri,
  misalnya membuat record baru, Submit Approval, Revoke Session, atau membuat reset link.

## Vertical slice yang sudah diterapkan

- Satu koneksi WebSocket per halaman dapat bergabung ke satu atau beberapa room entity.
- Company, Role, User, Setting, Currency, Price List header, tanggal Draft version,
  nilai Draft item, Business Partner Group header, Holiday Calendar event, Bank,
  metadata rekening Business Partner, Payment Term header/installment, draft/revision
  COA, Account Subtype, Tax Code header/Draft rate, Fiscal Year metadata, Fiscal
  Period Draft, prefix master, dan prefix transaksi
  tersimpan melalui operation `entity.patch`.
- Standar yang sama berlaku pada seluruh halaman Edit aktif: Branch, Warehouse,
  Department, Business Partner, Product, Payment Method, Product Catalog/UOM,
  Position, Opportunity, Quotation Draft, Sales Order Draft, Sales Invoice Draft,
  General Journal Draft, Inventory Transfer/Adjustment/Stock Count Draft,
  Adjustment Reason, Reorder Policy, Supplier Invoice Draft, Custom Field Draft,
  Form Configuration Draft, Workflow Draft, dan Task. Halaman Create/Tambah tetap memakai
  tombol eksplisit karena record belum mempunyai identity/version untuk room socket.
- Entity master lama yang sebelumnya belum mempunyai optimistic version sekarang
  memiliki kolom `Version`: Branch, Warehouse, Department, Product Category, Brand,
  Product Type, UOM Category, Unit of Measure, Inventory Adjustment Reason, dan
  Reorder Policy. Migration tersedia untuk PostgreSQL dan MySQL; debug Development
  menerapkannya melalui auto-migration, sedangkan environment lain menjalankan
  `SOPMIGRATOR --status` lalu `SOPMIGRATOR --apply`.
- Setelah patch diterima, client memperbarui `base_version` pada seluruh action form
  di halaman yang sama. Submit/Approve/Close tidak boleh memakai versi lama hanya
  karena header baru saja tersimpan otomatis.
- Price List Published/Superseded ditolak server. Harga nol hanya dapat dibuat melalui
  command eksplisit dengan konfirmasi; patch realtime tidak boleh melewati guard ini.
- Nomor rekening, unmask, primary mapping, verification, merge Bank, dan archive
  memakai command eksplisit. Nilai lengkap rekening tidak dikirim pada event realtime.
- Create/delete installment Payment Term dan archive header memakai command eksplisit.
  Term aktif menolak perubahan line dan hanya dapat diaktifkan bila total tepat 100%.
- Create/archive Business Partner Group dan assignment group ke Business Partner
  memakai command eksplisit. Field default komersial pada group tersimpan realtime,
  tetapi server tetap menolak kombinasi Customer/Supplier, Price List, dan Payment Term
  yang tidak cocok.
- Create/archive Holiday Calendar memakai command eksplisit. Field event holiday
  tersimpan realtime, tetapi server tetap menolak Branch yang bukan milik Company,
  tipe holiday yang tidak cocok, dan duplicate scope/date.
- Create Draft, Start Revision, Submit, Approve, Reject, dan Request Delete COA memakai
  command eksplisit. Patch realtime hanya mengubah Draft/proposed revision; current
  approved account tidak berubah sebelum Approve.
- Tax Code header dan Draft Tax Rate memakai patch realtime. Pending/Published/
  Rejected/Superseded rate immutable; create rate, Submit, Approve, Reject, dan
  archive tetap command eksplisit.
- Fiscal Year metadata dan Fiscal Period pada year `Draft` memakai patch realtime.
  Open, Close, Request Reopen, Approve, Reject, posting override, dan archive tetap
  command eksplisit agar checklist, permission, notification, dan audit tidak dilewati.
- Server memvalidasi permission, type, nilai, dan `base_version` sebelum menyimpan.
- Role mencakup action access, field access, user assignment, dan audit.
- User mencakup profil, identity, multi-role, primary role, scope Branch/Warehouse/
  Department/Ownership, session command, dan audit.
- Presence dan field-level soft lock diterapkan lintas tab/client. Field yang sedang
  difokuskan oleh client lain menjadi read-only sampai blur/disconnect/timeout.
- PostgreSQL/MySQL tetap menyimpan state bisnis; in-memory store hanya menyimpan
  connection, presence, room, dan soft lock sementara.

## Security dan audit

- WebSocket memakai access/session token yang sama dengan aplikasi.
- Permission Resource/Action/Field dan data scope divalidasi saat connect, join room,
  setiap operation, dan setiap reconnect.
- User tidak menerima event field yang tidak boleh dilihat.
- Accepted business change diaudit setelah server menerima operation; keystroke mentah
  dan presence heartbeat tidak masuk audit business.
- Connection, permission denial, conflict, forced takeover, dan failure masuk log teknis/
  security sesuai kategorinya.

## Kapan distributed store dibutuhkan

Distributed collaboration store/broker baru diperlukan sebelum:

- backend menjalankan lebih dari satu process atau instance;
- aplikasi memakai beberapa container/replica;
- rolling deployment menjalankan instance lama dan baru bersamaan;
- realtime connection perlu diskalakan independen; atau
- background service/instance lain harus broadcast langsung ke connection.
