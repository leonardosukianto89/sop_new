# Integration API Foundation Implementation

Tanggal implementasi: 2026-07-29.

Slice ini menutup fondasi requirement PLT-005, PLT-031, PLT-032, PLT-037,
PLT-038, PLT-042 serta keputusan DEC-052, DEC-210, DEC-211, dan DEC-212
secara parsial. API publik diposisikan sebagai kontrak integrasi eksternal,
bukan kontrak internal UI.

## Cakupan

- Entity integration ditempatkan di `SOPMODEL/Entities/Integration`.
- Persistence, permission check, secret hashing, idempotency, outbox, webhook
  delivery, dan integration log ditempatkan di `SOPDB/Integration`.
- Endpoint REST versioned tersedia di project web `SOP` dengan prefix `/api/v1`.
- Migration dibuat terpisah untuk PostgreSQL dan MySQL di `SOPDB/Migrations`.

## Endpoint awal

- `GET /api/v1/ping`
- `GET /api/v1/openapi.json`
- `POST /api/v1/oauth/token`
- `GET /api/v1/metadata/resources`
- `POST /api/v1/transactions/general-journals`
- `GET /api/v1/transactions/general-journals/{id}`
- `PATCH /api/v1/transactions/general-journals/{id}`
- `GET /api/v1/transactions/{documentType}` untuk list header transaksi dengan
  paging dan `fields=`.
- `POST /api/v1/transactions/{documentType}` untuk create transaksi awal dengan
  `Idempotency-Key`.
- `GET /api/v1/transactions/{documentType}/{id}` untuk dokumen aktif default:
  `quotations`, `sales-orders`, `sales-invoices`, `payments`,
  `purchase-requests`, `purchase-orders`, `purchase-receipts`, dan
  `supplier-invoices`.
- `PATCH /api/v1/transactions/{documentType}/{id}` untuk update header Draft
  transaksi awal dengan `If-Match`.
- `POST /api/v1/transactions/{documentType}/{id}/actions/{action}` untuk action
  lifecycle transaksi dengan `If-Match`.

Endpoint transaksi `general-journals` memakai Application Service yang sama dengan
UI (`IGeneralJournalService`), mewajibkan `Idempotency-Key`, mencatat
`IntegrationLog`, dan menulis event ke `OutboxMessages`.

Endpoint generic `GET /transactions/{documentType}` dan
`GET /transactions/{documentType}/{id}` memakai resource/action permission dan
Role Field Access yang sama dengan UI/API Client Role. List memakai paging
`page`/`pageSize` dan mengembalikan header `X-Page`, `X-Page-Size`, serta
`X-Total-Count`. Response dibatasi oleh query `fields=`. Untuk detail,
`fields=` mendukung field header dan turunan transaksi dengan prefix relation,
misalnya `line.productId`, `line.quantity`, `allocation.amount`, atau
`instrument.instrumentNumber`.

Endpoint action generic memakai service lifecycle domain yang sama dengan UI.
Action awal yang tersedia:

- General Journal: `submit`, `approve`, `post`, `cancel`, `reverse`;
- Quotation: `submit`, `approve`, `reject`, `cancel`, `accept`;
- Sales Order: `submit`, `approve`, `cancel`, `close`;
- Sales Invoice: `approve`, `cancel`;
- Payment: `submit`, `approve`, `cancel`;
- Purchase Request: `submit`, `approve`;
- Purchase Order: `approve`;
- Supplier Invoice: `approve`.

Purchase Receipt tetap read-only pada API action sampai service lifecycle cancel/
reversal receipt tersedia di domain Purchasing.

Endpoint create generic awal memakai idempotency runtime Integration API dan domain
service yang sama dengan UI. Document type yang sudah didukung:

- `payments`;
- `purchase-requests`;
- `quotations`;
- `sales-orders`;
- `sales-invoices`;
- `purchase-orders`;
- `purchase-receipts`;
- `supplier-invoices`.

Response create berupa envelope create plus `data` hasil generic read yang dapat
dibatasi dengan `fields=`.

Endpoint update generic awal mendukung header Draft `quotations`,
`sales-orders`, `payments`, `purchase-requests`, `sales-invoices`,
`purchase-orders`, dan `supplier-invoices`. Update memakai `If-Match`,
memvalidasi master reference yang dipakai, menulis audit, menaikkan `Version`,
dan mengembalikan envelope update plus `data` hasil generic read yang dapat
dibatasi dengan `fields=`.

## Security

- Machine client memakai `ApiClient` dengan `ClientId` dan secret yang hanya
  diberikan sekali.
- Secret disimpan sebagai hash PBKDF2-SHA256 dengan salt random.
- API client memiliki `RoleId`; `PermissionChecker` membaca principal API client
  melalui claim `sop:api_client_id`.
- Principal API client juga membawa `NameIdentifier` user sistem aktif agar kolom
  audit/FK seperti `CreatedBy` dan `UpdatedBy` tetap valid. Authorization dan
  field-access tetap memprioritaskan Role API Client ketika claim
  `sop:api_client_id` tersedia.
- API mendukung:
  - API key header: `X-Api-Client-Id` + `X-Api-Key`;
  - OAuth2 Client Credentials token melalui `/api/v1/oauth/token`.
- Token bearer dibuat memakai ASP.NET Data Protection dan tetap divalidasi ulang
  terhadap status/masa berlaku API client.
- Resource/action permission tetap memakai registry yang sama dengan UI.
- Runtime `/api/v1` menegakkan `RateLimitPerMinute` per API Client memakai
  in-memory limiter satu application process; response sukses membawa header
  `X-RateLimit-Limit`, `X-RateLimit-Remaining`, dan `X-RateLimit-Reset`.
- Ketika quota habis API mengembalikan HTTP `429` dengan header `Retry-After`.
- Request dengan `Content-Length` di atas `MaxRequestBodyBytes` API Client
  ditolak HTTP `413`.

## Idempotency dan concurrency

- `IdempotencyKeys` menyimpan owner, key, method, path, request hash, status,
  response, resource, dan entity.
- Replay dengan payload sama mengembalikan response tersimpan.
- Key sama dengan payload berbeda menghasilkan conflict.
- `IntegrationRetentionService` menghapus idempotency key yang sudah melewati
  `ExpiresAt` dan melewati retention cutoff, dengan batch limit agar aman untuk
  production.
- `POST /api/v1/transactions/{documentType}` mewajibkan `Idempotency-Key` untuk
  create Payment dan Purchase Request. Replay payload sama mengembalikan response
  tersimpan, sedangkan payload berbeda dengan key sama menghasilkan conflict.
- `GET /api/v1/transactions/general-journals/{id}` mengembalikan header `ETag`
  dan `X-Resource-Version` dari `JournalEntry.Version`.
- `PATCH /api/v1/transactions/general-journals/{id}` mengubah header Draft
  General Journal dan mewajibkan header `If-Match`. Jika version stale, API
  mengembalikan HTTP `409` dengan ETag terbaru.
- Query `fields=` membatasi response General Journal, termasuk field line dengan
  format `line.<field>`, misalnya `fields=number,status,totalDebit,line.debitAmount`.
- Response GET/PATCH memakai role field-access registry. Untuk API Client,
  field-access policy diambil dari Role yang terhubung ke API Client.
- `GET /api/v1/transactions/{documentType}/{id}` mengembalikan `ETag` dan
  `X-Resource-Version` dari `Version` dokumen sumber untuk Quotation, Sales
  Order, Sales Invoice, Payment, Purchase Request, Purchase Order, Purchase
  Receipt, dan Supplier Invoice.
- `GET /api/v1/transactions/{documentType}` mengembalikan list header transaksi
  dengan paging default `page=1&pageSize=20`, maksimum `pageSize=200`.
- Query `fields=` pada endpoint generic read dapat membatasi response list/detail
  dan collection turunan detail (`line.*`, `allocation.*`, `instrument.*`) sambil
  tetap menghormati Role Field Access API Client.
- `POST /api/v1/transactions/{documentType}/{id}/actions/{action}` mewajibkan
  `If-Match`. Jika version stale, service domain mengembalikan HTTP `409` dan API
  menyertakan ETag terbaru saat dokumen masih tersedia.
- `PATCH /api/v1/transactions/{documentType}/{id}` mewajibkan `If-Match` untuk
  update Draft Payment dan Purchase Request. Jika version stale, API
  mengembalikan HTTP `409` dengan current version/ETag.
- Response action berupa envelope action plus `data` yang diambil ulang melalui
  generic read service untuk document type yang didukung, sehingga `fields=`
  tetap membatasi data mutation response.

## Webhook dan outbox

- `WebhookSubscriptions` menyimpan endpoint HTTPS, event allowlist, filter, secret
  hash, encrypted signing secret, status, dan delivery state.
- `OutboxMessages` menyimpan event stabil untuk worker/webhook, diurutkan per
  aggregate resource/id/occurred time saat worker mengambil batch.
- `WebhookDeliveries` menyimpan attempt, response, retry time, dan hasil akhir.
- `WebhookDeliveryWorker` membaca outbox secara background jika
  `IntegrationApi:WebhookWorker:Enabled=true`.
- Delivery dikirim sebagai HTTP POST JSON dengan header `X-SOP-Event-Id`,
  `X-SOP-Event-Type`, `X-SOP-Timestamp`, `X-SOP-Signature`, aggregate header, dan
  correlation id. Signature memakai format `v1=<hex-hmac-sha256>` terhadap
  `timestamp.eventId.body`.
- Consumer sample anti-replay tersedia di `SOPAPPLICATION/Integration` melalui
  `WebhookConsumerVerifier`. Sample ini memvalidasi HMAC, window timestamp default
  5 menit, serta idempotensi event ID melalui `IWebhookConsumerReplayStore`.
  Implementasi production consumer wajib mengganti
  `InMemoryWebhookConsumerReplayStore` dengan store durable agar replay tetap
  ditolak setelah restart.
- Worker memakai retry exponential backoff sampai `MaxAttempts`; setelah tidak ada
  retry tersisa, outbox berubah menjadi `DeadLetter`.
- Outbox `DeadLetter` dapat dikembalikan ke antrean lewat manual retry. Retry
  manual menyimpan `ManualRetryCount` dan `LastManualRetryAt`, mengosongkan
  lock/error, mengembalikan status ke `Pending`, dan memulai cycle attempt baru
  tanpa menghapus riwayat `WebhookDeliveries`.
- Header dan payload sensitif dimasking pada `WebhookDeliveries` dan
  `IntegrationLogs`.

Konfigurasi default worker:

```json
"IntegrationApi": {
  "WebhookWorker": {
    "Enabled": false,
    "PollIntervalSeconds": 15,
    "BatchSize": 20,
    "MaxAttempts": 5,
    "InitialRetrySeconds": 60,
    "MaxRetrySeconds": 3600,
    "DeliveryTimeoutSeconds": 10
  }
}
```

## Integration log

`IntegrationLogs` mencatat metadata inbound/outbound:

- API client/user;
- method/path/correlation/idempotency key;
- resource/action/request hash;
- masked request/response headers;
- status code, duration, error code/message;
- payload capture default off.
- Retention worker dapat menghapus integration log yang lebih tua dari
  `IntegrationLogRetentionDays` saat `IntegrationApi:Retention:Enabled=true`.

Konfigurasi default retention:

```json
"IntegrationApi": {
  "Retention": {
    "Enabled": false,
    "PollIntervalMinutes": 60,
    "IdempotencyRetentionDays": 7,
    "IntegrationLogRetentionDays": 90,
    "BatchSize": 500
  }
}
```

## Sample consumer anti-replay

Contoh minimal consumer webhook:

```csharp
var replayStore = new InMemoryWebhookConsumerReplayStore();
var result = WebhookConsumerVerifier.Verify(
    new WebhookConsumerVerificationCommand(
        signingSecret,
        request.Headers["X-SOP-Event-Id"]!,
        request.Headers["X-SOP-Timestamp"]!,
        request.Headers["X-SOP-Signature"]!,
        requestBody,
        DateTimeOffset.UtcNow),
    replayStore);

if (!result.Succeeded)
{
    return Results.Unauthorized();
}
```

Nilai signature dihitung dari `X-SOP-Timestamp + "." + X-SOP-Event-Id + "." +
raw request body`. Consumer tidak boleh melakukan parse/serialize ulang body
sebelum verifikasi karena perubahan whitespace/order JSON akan mengubah HMAC.

## UI Integration

- Menu `Integration` memakai pola tree sidebar dan mengikuti standar list-first.
- Halaman `/Integrations/Index` menampilkan list per jenis data: Outbox Message,
  Webhook Delivery, Webhook Subscription, dan API Client.
- Kode record dapat diklik untuk masuk ke `/Integrations/Overview`.
- Overview memakai breadcrumb bisnis `Integration API > <kode>` dan tab relation
  berupa list, misalnya API Client ke Webhook, Webhook ke Delivery, dan Outbox ke
  Delivery.
- Tombol `Retry Manual` hanya muncul untuk Outbox status `DeadLetter` dan hanya
  aktif bagi principal dengan permission `IntegrationApi:Edit`.
- Halaman list Integration menampilkan metric dashboard 24 jam: API client aktif,
  webhook aktif, outbox pending/dead-letter, next retry, webhook success rate, dan
  integration log error rate.
- Pola Integration ini menjadi standar tambahan untuk slice berikutnya: halaman
  master/transaksi/monitoring harus list-first, kode menuju overview, relation
  tampil sebagai tab list, dan action kontekstual ditempatkan di tab relation.

## Observability metrics

Kontrak `IIntegrationMetricsService` berada di `SOPAPPLICATION/Integration`,
sedangkan query runtime berada di `SOPDB/Integration`.

Snapshot metrics default memakai window 24 jam dan menghitung:

- API Client `Active` dan `Revoked`;
- Webhook Subscription `Active`;
- Outbox status `Pending`, `Processing`, `DeadLetter`, dan `Published`;
- Webhook Delivery total, `Succeeded`, `Failed`, success rate, dan next retry;
- Integration Log total, error by `ErrorCode` atau HTTP status >= 400, dan error
  rate.

Metric card ini dipakai sebagai checkpoint observability awal sebelum alerting dan
dashboard eksternal production ditambahkan.

## Demo data

`DemoDataSeeder` menambahkan:

- 10 API Client demo (`demo-client-01` sampai `demo-client-10`);
- 10 Webhook Subscription demo (`WHDEMO001` sampai `WHDEMO010`);
- 5 Idempotency Key demo;
- 5 Outbox Message demo;
- 5 Integration Log demo;
- 15 Webhook Delivery attempt demo.

Secret API Client demo disimpan dalam hash. Secret Webhook demo disimpan sebagai
hash verifikasi dan encrypted signing secret agar worker dapat membuat HMAC.
Secret plain text tidak dicatat di dokumentasi runtime/log.

## Automated test

`SOP.Tests/IntegrationApiServiceTests.cs` memverifikasi:

- API client dapat dibuat, diautentikasi, dan permission Role berlaku untuk
  machine principal;
- idempotency replay mengembalikan response tersimpan dan payload mismatch
  ditolak;
- outbox + webhook delivery melacak retry sampai sukses.
- rate limiter menolak request setelah quota per menit dan reset pada window
  berikutnya.
- webhook signing secret dapat round-trip melalui enkripsi berbasis
  `SettingSecrets:MasterKeyBase64` dan menolak key reference yang tidak aktif;
- worker webhook membuat signature HMAC yang dapat diverifikasi dan menandai
  outbox `Published` saat delivery sukses;
- worker webhook melakukan retry dan memindahkan outbox ke `DeadLetter` setelah
  mencapai `MaxAttempts`.
- manual retry outbox `DeadLetter` membutuhkan permission edit, mengembalikan
  outbox ke `Pending`, mereset attempt cycle, mempertahankan riwayat delivery, dan
  dapat diproses sukses oleh worker pada percobaan berikutnya.
- sample consumer anti-replay menerima signature valid, menolak timestamp di luar
  window, dan menolak event ID yang sudah pernah diterima dalam replay store.
- retention job menghapus idempotency key/log yang eligible, mempertahankan record
  yang masih dalam window retention, dan menghormati batch size per tabel.
- metrics snapshot menghitung status API client/webhook/outbox, success/error rate
  window 24 jam, next retry, dan fallback default window.
- General Journal header update menaikkan version dan menolak stale update.
- Field access service memakai Role API Client untuk response field filtering.

`SOP.Tests/IntegrationTransactionReadServiceTests.cs` memverifikasi:

- generic GET mendukung Quotation, Sales Order, Sales Invoice, Payment, Purchase
  Request, Purchase Order, Purchase Receipt, dan Supplier Invoice;
- list GET mendukung paging, page size normalization, dan `fields=` header;
- detail GET mendukung `fields=` untuk field header dan line transaksi;
- permission view resource wajib sebelum daftar/detail transaksi dibaca.

`SOP.Tests/IntegrationTransactionActionServiceTests.cs` memverifikasi:

- action API menjalankan Payment cancel melalui domain service, menulis audit, dan
  mengembalikan ETag/version baru;
- response action memakai `fields=` pada data hasil read ulang;
- stale `If-Match` dipetakan ke HTTP `409` dengan current version;
- action yang belum didukung ditolak eksplisit.

`SOP.Tests/IntegrationTransactionCreateServiceTests.cs` memverifikasi:

- create Payment melalui domain service, menulis audit, dan mengembalikan
  ETag/version;
- create Purchase Request melalui domain service;
- create Quotation melalui domain service Sales, menulis audit, dan
  mengembalikan ETag/version;
- create Sales Order dari Quotation Accepted melalui domain service Sales,
  membuat line sesuai `quantities`, menulis audit, dan mengembalikan data line;
- create Sales Invoice dari Sales Order confirmed/processing melalui domain
  service Sales, membuat line sesuai `quantities`, menulis audit, dan
  mengembalikan data line;
- create Purchase Order dari Purchase Request approved/partially sourced melalui
  domain service Purchasing, memakai mapping line `quantities` + `unitPrices`;
- create Purchase Receipt dari Purchase Order approved/partially received melalui
  domain service Purchasing, memakai mapping line `quantities` + `unitCosts`;
- create Supplier Invoice dari Purchase Order yang sudah receipt melalui domain
  service Purchasing, memakai mapping line `quantities` + `unitPrices` dan
  membuat three-way match;
- response create memakai `fields=` pada data hasil read ulang;
- payload create yang belum lengkap dan document type yang belum didukung ditolak
  eksplisit.

`SOP.Tests/IntegrationTransactionUpdateServiceTests.cs` memverifikasi:

- update Draft Quotation, Sales Order, Payment, Purchase Request, Sales Invoice,
  Purchase Order, dan Supplier Invoice menaikkan version, menulis audit, dan
  mengembalikan ETag baru;
- response update memakai `fields=` pada data hasil read ulang;
- stale `If-Match` dipetakan ke HTTP `409` dengan current version;
- dokumen non-Draft ditolak untuk update header.

## Gap berikutnya

Slice ini belum menyelesaikan Integration API production penuh. Gap berikutnya:

- create endpoint dokumen aktif default utama sudah tersedia untuk Payment,
  Purchase Request, Quotation, Sales Order, Sales Invoice, Purchase Order,
  Purchase Receipt, dan Supplier Invoice; perluasan berikutnya adalah dokumen
  transaksi tambahan di luar active default dan variasi command line/detail yang
  belum punya mapping API;
- perluasan update endpoint transaksi untuk dokumen aktif default lain di luar
  Quotation, Sales Order, Payment, Purchase Request, Sales Invoice, Purchase
  Order, dan Supplier Invoice;
- perluasan action endpoint untuk lifecycle yang belum punya service domain
  production, misalnya Purchase Receipt cancel/reversal;
- perluasan `fields=` ke response create/update endpoint transaksi yang belum
  mempunyai mapping mutation;
- perluasan ETag/If-Match mutation endpoint dan HTTP 409 stale update ke seluruh
  create/update endpoint transaksi yang belum mempunyai mapping mutation;
- sandbox/test environment data isolation dan sample request lengkap;
- alerting/error tracking production dan dashboard eksternal.
