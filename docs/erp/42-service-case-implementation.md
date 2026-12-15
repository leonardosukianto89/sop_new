# Service Case Implementation

## Scope

Modul Case menjadi entry point proses after-sales/service sebelum Work Order dibuat.
Setiap Case wajib terhubung ke satu Business Partner customer/prospect aktif dan satu
owner user aktif.

## Lifecycle

- `New` dapat berubah ke `In Progress`, `On Hold`, `Resolved`, atau `Cancelled`.
- `In Progress` dapat berubah ke `On Hold`, `Resolved`, atau `Cancelled`.
- `On Hold` dapat berubah ke `In Progress`, `Resolved`, atau `Cancelled`.
- `Resolved` dapat dibuka kembali ke `In Progress` atau ditutup ke `Closed`.
- `Closed` dan `Cancelled` bersifat terminal.
- `Resolved`, `Closed`, dan `Cancelled` wajib memiliki resolution/closure note serta
  actor dan timestamp yang sesuai.

## Data dan kontrol

- Nomor transaksi memakai sequence `SERVICE_CASE` dengan format `CASE00001`.
- Duplicate Case aktif dengan subject yang sama (case-insensitive) untuk customer
  yang sama ditolak.
- Priority: `Low`, `Medium`, `High`, `Urgent`.
- Origin: `Phone`, `Email`, `Web`, `WhatsApp`, `Walk In`, `Internal`.
- Optimistic concurrency memakai `Version`.
- Semua create, update, perubahan status, dan transfer owner ditulis ke audit resource
  `CASE`.
- Akses memakai resource permission `CASE` dengan action platform standar.
- Soft delete tersedia melalui record action; physical delete ditolak DbContext.

## UI

- Menu `Service > Case`.
- Halaman list mendukung filter, sorting, paging, dan bulk soft delete.
- Halaman create menangkap customer, owner, laporan, contact, priority, origin, dan
  target resolution.
- Halaman overview mendukung edit detail, transfer owner, lifecycle status, related
  record link, dan audit trail.

## Tahap berikutnya

Work Order akan menjadi child langsung dari Case. Service Assignment dan Work Order
Line Item akan menjadi child dari Work Order.
