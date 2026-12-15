# Work Order Implementation

## Scope

Work Order adalah child langsung dari Case. Work Order hanya dapat dibuat ketika Case
masih `New`, `In Progress`, atau `On Hold`, dan customer selalu diwarisi dari Case.

## Lifecycle

- `Draft` dapat dijadwalkan (`Scheduled`) atau dibatalkan.
- `Scheduled` dapat dimulai (`In Progress`), ditahan, atau dibatalkan.
- `In Progress` dapat ditahan, diselesaikan, atau dibatalkan.
- `On Hold` dapat kembali ke `Scheduled`/`In Progress` atau dibatalkan.
- `Completed` dan `Cancelled` terminal.
- Jadwal start/end wajib lengkap dan end harus setelah start.
- Actual start dicatat saat pertama kali masuk `In Progress`.
- `Completed` wajib completion note, actor, dan timestamp.
- `Cancelled` wajib cancellation reason, actor, dan timestamp.

## Data dan kontrol

- Nomor sequence `WORK_ORDER` memakai format `WO00001`.
- Work Order memiliki Case, Branch, owner/coordinator, subject, description, work type,
  priority, alamat service, planned schedule, actual start, dan outcome audit.
- Duplicate Work Order aktif dengan subject sama (case-insensitive) dalam Case yang
  sama ditolak.
- Case tidak dapat menjadi `Resolved`, `Closed`, atau `Cancelled` selama masih ada
  Work Order non-terminal.
- Permission resource `WORK_ORDER`, optimistic `Version`, audit trail, soft delete
  hanya saat `Draft`, dan physical delete ditolak.

## UI

- Tab `Work Order` berada di overview Case dan menyediakan filter, sorting, paging,
  serta link ke overview WO.
- Create Work Order selalu dimulai dari Case.
- Overview WO menyediakan edit scope/jadwal, lifecycle action, parent Case link, dan
  audit trail.

## Tahap berikutnya

Service Assignment dan Work Order Line Item akan menjadi child dari Work Order.
