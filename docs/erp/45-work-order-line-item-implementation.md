# Work Order Line Item Implementation

## Scope

Work Order Line Item adalah child Work Order untuk merencanakan dan mencatat
material, tenaga kerja, layanan, biaya, atau kebutuhan lain pada pekerjaan service.

## Lifecycle

- `Planned` dapat menjadi `In Progress`, `Completed`, atau `Cancelled`.
- `In Progress` dapat menjadi `Completed` atau `Cancelled`.
- `Completed` dan `Cancelled` bersifat terminal serta wajib outcome note dan actual
  end.
- Line Item hanya dapat ditambah atau diedit saat Work Order `Draft`/`Scheduled`.
- Line Item hanya dapat dimulai atau diselesaikan saat Work Order `In Progress`.

## Data dan kontrol

- Line number unik dan berurutan per Work Order (`#1`, `#2`, dan seterusnya).
- Item type: `Material`, `Labor`, `Service`, `Expense`, atau `Other`.
- Product aktif wajib dipilih untuk tipe `Material` dan `Service`.
- Description Line Item aktif tidak boleh duplikat dalam Work Order yang sama.
- Planned quantity wajib positif dan unit cost tidak boleh negatif.
- Planned/actual cost dihitung otomatis dari quantity dikali unit cost dan dibulatkan
  dua desimal.
- WO memerlukan minimal satu Line Item `Planned` untuk masuk `Scheduled`.
- WO tidak dapat `On Hold` saat Line Item masih `In Progress`, serta tidak dapat
  `Completed`/`Cancelled` sampai seluruh Line Item terminal.
- Permission resource `WORK_ORDER_LINE_ITEM`, optimistic `Version`, audit trail,
  soft delete hanya saat `Planned`, dan physical delete ditolak.

## UI

- Tab `Line Item` berada di overview Work Order dan menampilkan total planned serta
  actual cost.
- Create Line Item dimulai dari Work Order.
- Overview Line Item menyediakan edit saat `Planned`, lifecycle action, Product dan
  parent Work Order link, serta audit trail.

## Verifikasi

- Test service mencakup create, update, lifecycle, kalkulasi biaya, validasi Product,
  pencegahan description duplikat, dan invariant terminal.
- Test Work Order dan Service Assignment diperbarui untuk aturan Line Item wajib
  sebelum scheduling.
