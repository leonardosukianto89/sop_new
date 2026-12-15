# Partial Sales Orders and create retries

A quotation may supply several Sales Orders. The link remains unique per Sales Order/Quotation pair; the Quotation-only index is nonunique. Accepted capacity includes every active consuming order, including orders outside the caller's ownership view, after the source quotation has been resolved through its access policy. Positive requests against an exhausted source line fail rather than silently omitting that line.

Creating an order and its lines, link, number and audit uses the serializable domain unit of work. A create key is unique per actor. A SHA-256 snapshot distinguishes changed payloads and normalizes decimal and business-date representations. The snapshot cannot be edited and is excluded from report columns. Empty quantities mean all remaining lines; an explicit dictionary of zero quantities is a different request. Keys longer than the stored 100-character contract are rejected instead of truncated.

Existing orders retain a null snapshot. Their original explicit line quantities, date, warehouse and notes are checked before replaying an old key. An unverifiable empty legacy request is rejected. This upgrade does not recreate or rewrite business documents.

Transaction API creation has an outer domain transaction covering creation and response reading. Failure results roll back the entire unit of work. Database conflicts retry that unit; terminal errors return a safe result so the endpoint can finalize its API idempotency record. Concurrent reservations of the same API key return pending/replay/conflict without exposing a database exception. Replay reads do not compete with completion updates. Request method and path are part of key matching.

For a historical failed Sales Order API request, an administrator can use the migration tool's `--finalize-failed-sales-request ID --actor ID --reason REASON --yes` command during maintenance, after a verified backup and after migrations. It requires an active built-in administrator, an API-owned Sales Order create request older than one hour, and no order with that key, including archived orders. It finalizes the key and appends its administrator audit in one transaction. It never recreates an order. Repeating the command on a terminal request does not add another audit. The application must be drained/stopped during this maintenance action; it is never run at startup.

PostgreSQL and MySQL migrations add a nullable snapshot and adjust only the two relevant indexes. MySQL uses temporary supporting indexes while replacing indexes used by foreign keys; foreign-key checks remain enabled. The reference behavior is documented by [MySQL error 1553](https://dev.mysql.com/doc/mysql-errors/8.0/en/server-error-reference.html). After a quotation has several orders, restore the validated backup for a database rollback instead of forcing the old single-quotation uniqueness constraint.

Evidence is separated by scope:

- `sales-partial-postgresql-20261102.trx`: 41 passing checks, including six real PostgreSQL cases for partial orders, two-account contention, identical concurrent retries, audit rollback, API response failure/terminal keys, and concurrent API key reservation.
- `sales-partial-mariadb-20261102.trx`: the same six relational cases on isolated MariaDB 10.4.32 at loopback port 33316.
- `sales-partial-mysql-migration-20261102.trx`: the generated MySQL migration applied over the prior index/column layout with an existing order. Foreign keys and the old order remain; legacy retry and a second order succeed.
- `sales-partial-security-report-20261102.trx`: 36 passing checks for immutable/nonreportable request snapshots and the existing Saved View/dashboard/report behavior.
- `sales-partial-maintenance-verified-20261102.trx`: three PostgreSQL checks for administrator-only stale-request recovery, one retained audit on repeat, existing-document/fresh-request guards, and atomic rollback when its audit fails.

The MariaDB run validates the repository's compatibility path; it is not certification of every MySQL version. PostgreSQL remains the demo deployment database. Build, restored-backup staging, live UI/API checks, assembly checksums and read-only database reconciliation gate closure of QA-085. This batch does not claim full stock/financial posting, integration outbox coverage, or the final concurrency benchmark.
