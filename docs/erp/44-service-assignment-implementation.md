# Service Assignment Implementation

## Scope

Service Assignment adalah child Work Order yang menentukan technician, peran,
instruksi, dan window kerja setiap personel service.

## Lifecycle

- `Assigned` dapat menjadi `Accepted`, `Declined`, atau `Cancelled`.
- `Accepted` dapat menjadi `In Progress` atau `Cancelled`.
- `In Progress` dapat menjadi `Completed` atau `Cancelled`.
- `Completed`, `Declined`, dan `Cancelled` terminal dan wajib outcome note serta
  actual end.
- Assignment hanya dapat diterima setelah Work Order dijadwalkan.
- Assignment hanya dapat dimulai/diselesaikan ketika Work Order `In Progress`.

## Data dan kontrol

- Sequence unik per Work Order (`#1`, `#2`, dan seterusnya).
- Role: `Lead Technician`, `Technician`, `Helper`, atau `Inspector`.
- Technician wajib user aktif dan hanya boleh memiliki satu assignment non-terminal
  dalam Work Order yang sama.
- Jadwal assignment wajib berada di dalam window Work Order apabila jadwal WO sudah
  ditentukan.
- WO memerlukan minimal satu assignment aktif untuk masuk `Scheduled` dan minimal
  satu assignment `Accepted` untuk masuk `In Progress`.
- WO tidak dapat `On Hold` saat assignment masih `In Progress`, serta tidak dapat
  `Completed`/`Cancelled` sampai seluruh assignment terminal.
- Permission resource `SERVICE_ASSIGNMENT`, optimistic `Version`, audit trail, soft
  delete hanya saat `Assigned`, dan physical delete ditolak.

## UI

- Tab `Service Assignment` berada di overview Work Order.
- Create Assignment dimulai dari Work Order.
- Overview Assignment menyediakan edit sebelum accepted, lifecycle action, parent
  Work Order link, dan audit trail.

## Tahap berikutnya

Work Order Line Item sebagai child Work Order telah dilanjutkan pada
`45-work-order-line-item-implementation.md`.
