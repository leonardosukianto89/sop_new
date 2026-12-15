# QA-081: scheduled report execution

Status: deployed and independently verified on 3 November 2026. QA-081 is closed in the audit workbook. Overall audit: 83 completed and 11 open; full release acceptance remains incomplete. Verified scheduler release: `20261103-report-scheduler-2`. The subsequent `20261103-context-ui-1` release preserves scheduler configuration, runs and report artifacts; see [account workspace preferences](account-workspace-preferences-20261103.md).

## Verified baseline

At the initial read-only production inventory on 3 November 2026, the running release was `20261103-integration-demo-1`. Twelve schedule records exist, including the ten original examples. None of the 47 report executions has a ScheduleId. All ten original schedules remain version 1 and reference private saved views owned by the administrator, while listing three other demo recipients. Private view access must remain enforced.

Evidence: `artifacts/chrome-audit-20261029/scheduler-live-inventory-20261103.json`. The first read-only probe used the wrong Identity table name and failed without mutations; the corrected probe uses Users.

## Implementation scope

- A background dispatcher queues due schedules, records a unique `(schedule, scheduled-for)` run, and advances the calendar in one database transaction. Downtime is coalesced into one recovery run rather than a delivery flood.
- Daily delivery uses the configured local time; weekly uses ValidFrom's weekday; monthly uses ValidFrom's day and clamps to the last day of shorter months. Five-field custom cron uses the configured timezone. All stored instants are UTC. Validity dates apply in the schedule timezone.
- The owner's current create/export/dataset permissions and active status are required. Each recipient receives a separately generated export using that recipient's scope and field access. Private saved views remain private. Export generation, linked executions, audit and run outputs share a transaction.
- Existing export workers generate CSV, XLSX and PDF. The scheduler waits for completed artifacts, checks permissions and scope fingerprints again, then records one immutable local delivery per recipient. The manifest identifies downloadable exports, sizes and checksums. No external messages are sent by this demo adapter.
- Retry preserves the original run, output and artifact identifiers. Errors, attempts and retry timestamps are visible. Pause, resume and manual retry require ownership or an administrator, current create permission and the current document version.
- An explicit administrator-only demo preparation action repairs untouched original schedule recipients to their saved-view owner. It preserves source report/view configuration, business records, modified schedules and historical runs. Fresh demo schedules use the administrator as recipient of the administrator's private views.

The calendar uses [Cronos 0.13.0](https://github.com/HangfireIO/Cronos), pinned in SOPDB. The upstream timezone API requires UTC instants and handles daylight-saving transitions. Monthly day clamping is implemented explicitly around the cron calculation.

## Required closure evidence

1. Successful build and focused regression tests for calendar, retries, scope/field masking, restart, concurrency, expiry and failure atomicity.
2. Native PostgreSQL and MariaDB checks, additive migrations and no pending provider model changes.
3. Browser checks of the actual create/schedule/history/download and denied-access paths.
4. Frozen deployment package, server restore/startup validation, preserved business fingerprints, activation and runtime hashes.
5. Real due schedules processed automatically by the deployed background worker, linked exports/files and inspectable local delivery records; no duplicate runs after restart.
6. Only after those gates, update QA-081 and the workbook status totals.

No claim is made yet that QA-081 is closed or that the remaining eleven findings have been fixed.

## Local verification, first runtime pass

- The implementation build succeeded with no warnings or errors. After correcting test-fixture construction (published report immutability and distinct canonical user emails), 41 focused unit/regression tests passed without skips: `scheduler-unit-regression-20261103.trx`.
- Two PostgreSQL tests passed, including failure on the second export, transaction rollback with zero partial executions/exports/artifacts, and recovery of the same run: `scheduler-postgresql-20261103.trx`.
- The same two native tests passed on MariaDB 10.4.32: `scheduler-mariadb-20261103.trx`. This is compatibility evidence, not certification against an Oracle MySQL server.
- The additive migration applied successfully to the separate `demo_test_scheduler_stage_20261103` database cloned from the existing local staging dataset. No source database was reset.
- Chrome preparation passed using the actual administrator form: ten unchanged schedule recipients were repaired, repeated preparation changed zero schedules, and schedule overview version 2 loaded. Evidence: `scheduler-stage-prepare-20261103.json` and its screenshot.
- Starting the background worker automatically completed the first three baseline schedules without a processing button. Other examples exposed invalid legacy `code` ordering on transactional datasets and an unnecessarily strict currency check for count-only finance reference reports. The worker was stopped before correcting these issues; all run/error history remains in the staging database.
- The next candidate repairs untouched default view ordering through the explicit administrator preparation action, uses dataset identifier ordering for fresh defaults, and allows count-only aggregates across currencies while retaining the currency-group guard for non-count aggregates. New schedules inherit an accessible default saved view. A regression checks counts of accounts in IDR and USD without summing monetary values.

The previous native/unit results precede that last runtime-driven correction. Rebuild and repeat the affected verification before freezing a release.

## Final local candidate

The final build passed with zero warnings and errors. `SOPDB.dll` SHA-256 is `6c63347d8f231cd4f5a89035a4c34697c06a13b884ac561962b643ba56fc56df`. Fifty-three focused regression tests passed without skips. The final worker/restart/failure-atomicity tests passed on both PostgreSQL (2) and MariaDB (2). A new full-bootstrap native test ran the default saved view and as-of date for every one of the ten demo datasets; it passed on PostgreSQL (1) and MariaDB (1). PostgreSQL and MySQL migration models have no pending changes. The first parallel dotnet-ef check encountered a shared metadata-file lock; its result is retained and the affected check passed sequentially for the same assembly.

The second full staging runtime pass exposed an Unspecified DateTime in the normal report engine's as-of upper bound. It now uses UTC, matching the custom-field report path and the stored calendar-date convention. The original runs and their failure history were retained. Two still-failed runs were retried through the normal browser button after the fix; earlier retrying runs recovered automatically.

`scheduler-stage-runtime-20261103.json` proves normal form creation of a new every-minute schedule, automatic execution, CSV/XLSX/PDF download, pause, denial of another account's schedule access and denial of another account's downloads. The initial view-repair browser probe ran before startup was ready; it made no mutations, its failed checkpoint is retained, and the same application process subsequently passed the probe. The browser helper now closes Chrome if login fails.

`scheduler-stage-date-retry-20261103.json` proves all ten original examples completed and all thirty baseline files downloaded through the browser. The generated PDFs and XLSX files have the expected binary signatures. The screenshot was visually inspected.

Independent native/file validation in `scheduler-stage-validation-20261103.json` proves eleven completed runs (ten original examples plus the new paused QA schedule), thirty-one real export artifacts, eleven unique local deliveries, retained historical run/output/delivery identities, file sizes and SHA-256 checksums, future calendar occurrences and eleven unchanged business-table fingerprints. Existing source business records were preserved.

The production release remains `20261103-integration-demo-1`, active with NRestarts=0 at the latest read-only SSH check. The scheduler candidate has not yet been deployed and QA-081 remains open in Excel.

## First production activation and configuration correction

Release `20261103-report-scheduler-1` was frozen after 65 passing tests and activated following successful server backup/restore, migrations, startup/login and preserved record counts. Runtime hashes match the frozen package. The scheduler was explicitly disabled pending administrator preparation.

The first public-URL preparation probe found no preparation button and performed no POST. This deployment intentionally disables `DemoData:Enabled` to preserve existing data without running startup seeding; the original preparation guard incorrectly depended on that seeding flag. The next patch adds the independent administrator-controlled `Reports:Scheduler:DemoPreparationEnabled` setting. Both UI and service require that setting or initial demo seeding, plus an active built-in administrator. Three configuration cases cover disabled deployment, explicit preparation without startup seeding, and initial demo seeding.

The first release remains active with the scheduler disabled and zero scheduled runs. No baseline preparation, report generation, reset or business mutation has been performed on production yet. The corrected preparation guard must be built, verified and deployed before enabling the worker and closing QA-081. The initial native health probe queried `/health` (404); the correct readiness endpoint is `/health/ready`, whose Google SSO limitation remains to be reported accurately.

The configuration correction build passed with zero warnings and errors. The combined focused suite now has 62 passing tests without skips, including all three new preparation-mode cases. `scheduler-mode-browser-20261103.json` confirms the preparation button and a successful idempotent POST with `DemoData:Enabled=false`, explicit preparation enabled and the worker disabled. No example or run was recreated. Both migration models remain unchanged. Native worker and full-dataset checks are being repeated for this candidate before freezing the second release.

All repeated native checks passed for the corrected candidate: PostgreSQL worker 2/datasets 1 and MariaDB worker 2/datasets 1. Together with the 62 regression tests, the current candidate has 68 passing executions with no skips. The current SOPDB hash is `214149dd05997314a6ed138d0bc7aa63348c4f8174401931572115f61f313d47`. The server still requires the corrected package and explicit preparation flag before the worker is enabled; the issue remains open.


## Live closure

Release `20261103-report-scheduler-2` passed server backup/restore, migration, startup/login and runtime checksum verification. The explicit demo preparation flag is enabled while startup seeding remains disabled. The normal administrator form repaired ten recipients and ten untouched view sort configurations; repeated preparation changed zero records. Audit counts are exactly ten PREPARE_DEMO_SCHEDULE and ten PREPARE_DEMO_REPORT_VIEW records.

The background worker automatically completed all ten original schedules, one attempt each. Chrome downloaded thirty original CSV/XLSX/PDF files. A new normal-form every-minute QA schedule `9ad260e1-3aa7-4e50-8433-ce838e100360` ran automatically, then was paused. Sales was denied its detail and the administrator's downloads. No processing button or external message delivery was used.

Independent PostgreSQL/file checks prove eleven completed runs, thirty-one real exports, eleven unique LocalDemo deliveries, source/recipient links, file sizes and SHA-256 checksums. Eleven business-table fingerprints and all sixteen pre-existing integration outbox records/thirty-three webhook deliveries match the pre-activation baseline.

A real restart changed MainPID 334273 to 335037. Run/output/delivery/file identities and contents remained unchanged. The application and Quick Tunnel are enabled and active independently of SSH. Normal login/liveness pass; readiness remains 503 for the pre-existing unconfigured Google SSO provider. This closes QA-081, with eleven other findings still open.

Authoritative evidence under artifacts: scheduler-live-validation-20261103.json, scheduler-live-prepare-20261103.json, scheduler-live-runtime-20261103.json, scheduler-live-all-files-20261103.json, and deployment-20261103-report-scheduler-mode/{FROZEN.json,restart-validation.json,live-final-state.json}. The live screenshot was visually inspected. The first local verifier assumed query-based download links; parsing was corrected to use the actual route UUID, then verification passed without repeating mutations. Earlier progress statements above record the phases before this closure.
