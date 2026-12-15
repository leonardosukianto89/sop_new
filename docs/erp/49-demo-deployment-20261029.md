# Demo deployment — 29 October 2026

Historical installation evidence is retained below. The latest verified patch is `20261103-report-scheduler-2`, activated on 3 November 2026 without a dataset reset. See [current progress](48-demo-release-progress.md) and [scheduler verification](report-scheduler-runtime-investigation-20261103.md) for the current release and audit status.

The owner authorized replacing the previous application on `10.70.75.142`. The new demo runs through the existing `sop-erp.service` in the `erp-demo` LXD container. The previous process was stopped; one application process serves the existing address.

## Installed version and access

- Release: `20261029-092756Z`, including the current uncommitted workspace changes.
- LAN: <http://10.70.75.142:8080>.
- Existing public Quick Tunnel at verification: <https://pregnant-villa-insider-gene.trycloudflare.com>. This address can change when the tunnel restarts.
- Active files: `/opt/sop-new/releases/20261029-092756Z/web`; `/opt/sop-new/web` points to this directory.
- Runtime: ASP.NET Core/.NET 8.0.32, PostgreSQL 16.15, Playwright .NET Chromium 1187.
- PostgreSQL: 42 applied migrations, through `20261029072701_PaymentReversal20261029`.
- The service remains enabled at boot. Runtime files, state and configuration are independent of the temporary SSH user's home and session.

## Preservation and recovery

- Database, account identities, products, sales orders, payments and invoices were retained. Before/after counts remained 11 users, 10 products, 5 sales orders, 5 payments and 5 invoices.
- Compared fingerprints of existing product values, document statuses/amounts/versions and account identities before and after activation; they matched.
- Preserved `/etc/sop-erp/erp.env`, attachment/settings encryption keys and Data Protection state. Added writable report/browser paths under `/var/lib/sop-erp`.
- Private recovery backup: `/var/backups/sop-erp/20261029-092756Z`. It contains the pre-upgrade database dump, global database roles, runtime state, configuration, proxy configuration and previous web/migrator/source directories.
- Normal login and the existing demo accounts remain in use. No anonymous visitor workspace, automatic reset or dataset reseeding was introduced.

## Verification on the server

- Verified package checksums and the installed `SOP.dll`/`SOPDB.dll` hashes against the published local binaries.
- Restored a server database backup into a disposable database, applied migrations, booted the staged application as `sop_erp`, checked health/login and original business row counts, then removed the disposable database/process.
- After activation, health and login returned HTTP 200, with one `SOP.dll` process and no service restart loop.
- Browser checks passed on the LAN deployment: normal administrator login, five demo flows, existing sales-order print, English interface, dated DPP tax calculation and no frontend exceptions.
- Real queued downloads passed: CSV 442 bytes, XLSX 1,662 bytes, PDF 19,971 bytes. Checked file signatures and stored verification output privately under `/root/sop-deploy/20261029-092756Z/live-verification`.
- Public tunnel login returned HTTP 200.

## Upgrade findings

- Recovered a stale APT metadata-update operation and allowed Ubuntu's pending updates to finish. Restored both existing APT timers after dependency provisioning. Browser provisioning uses bounded network/lock waits and avoids restarting its own deployment service through `needrestart`.
- Existing report execution fixtures already used `REX000001` through `REX000005`, while their counter lagged behind. Advanced only the counter to the next available number; existing execution numbers and business documents were unchanged. The idempotent [reconciliation SQL](../../deploy/ubuntu-lxd/reconcile-report-sequence.sql) is included in the upgrade procedure.
- The deployment is the current demo version. Remaining functional and release gates are tracked in [implementation progress](48-demo-release-progress.md).

## Audit fixes deployed — 31 October 2026

Release `20261031-084829Z` was staged against a restored PostgreSQL backup and activated through the existing `sop-erp` systemd service. Staging and activation preserved the six checked business table counts. The private rollback backup is `/var/backups/sop-erp/20261031-084829Z`. The running SOP/SOPDB binary checksums matched the local build and the service reported no restarts.

Chrome retests verified the dashboard examples for sales orders, cases and journals, tax rate version labels, notification destination binding, normal calendar-date creation of Lead/Opportunity/Quotation, and Purchase Request numbering recovery. Read-only PostgreSQL confirmed the three calendar-date fixtures as UTC midnight on the requested dates. New QA documents remain available with their audit history; no stock or journal posting was performed by these retests.

The audit workbook tracks each issue separately. These checks do not establish completion of the full demo release; remaining authorization, concurrency, inventory valuation, finance and end-to-end workflow findings remain open or pending verification.

The follow-up `20261031-listfix-1` release fixes PostgreSQL translation of the Sales Order, Quotation and Sales Invoice list queries by using member-initializer projections before database filtering/sorting/paging. It passed restored-backup staging, activation count checks, binary checksum comparison and service checks (`NRestarts=0`). Chrome passed 20 list variants: default, total ascending, matching search, and empty search with page 2; Sales Order/Quotation were exercised as Sales Manager and Administrator, and Invoice as Administrator. Backup: `/var/backups/sop-erp/20261031-listfix-1`. The current workbook distinguishes 12 verified issues, 15 awaiting final retest, and 67 open issues; the full release remains incomplete.

The `20261031-privacyfix-1` release adds a shared Saved View visibility query for owner/role/group access, excludes archived roles from form required-field validation, and centralizes Tax Code / Business Partner Group archive guards for both domain services and generic single/bulk archive. Targeted regressions passed: 27 tests, no failures or skips.

Chrome verified owner-only Private views (Auditor list empty, direct detail 404), Test/Publish of the existing isolated QA form draft, and rejection of a forced generic archive POST against an own group referenced by an active QA partner. Published Tax Code archive was verified read-only as blocked. The own form/view/group/partner were archived through the application after testing; read-only PostgreSQL confirmed retained rows and all 16 original published forms still active/published. Seven archived-role View permissions remained stored as history.

Staging restored the database backup and verified startup, login and business counts before activation. The running SOP/SOPDB checksums matched the tested local binaries; the service remained active with `NRestarts=0`. Rollback backup: `/var/backups/sop-erp/20261031-privacyfix-1`. Audit status after these three fixes: 15 closed, 15 awaiting final retest, and 64 open; the complete release gate is not met.

Release `20261031-paymentaccess-2` aligns Payment Details, Add Allocation and payment print with the scoped header joins used by Overview, plus explicit branch/owner access checks; all four Details POST handlers guard access before reading child rows. Real Chrome retests passed 12 checks: Sales Manager received 404 without document data on four GET routes and four mutation attempts, while Administrator retained HTTP 200 on the four GET routes. The initial patch was not marked resolved when live testing exposed the missing master-scope joins; an additional regression now covers this case.

The same release replays terminal failed idempotent API responses. Two retries of the existing failed key returned the same 422 body; a changed payload returned 409 idempotency_conflict. PostgreSQL confirmed the key remained Failed/422 with completion recorded. Payment PAY00004 remains Draft with amount/applied 6,375,000, three allocations and three instruments. Targeted combined tests: 23 passed, zero failed/skipped. Restored-backup staging and activation business counts passed; service active, no restarts, binary hashes verified. Backup: `/var/backups/sop-erp/20261031-paymentaccess-2`. Workbook scope remains unfinished: 17 closed, 15 pending final retest, 62 open.
