# Advanced finance release — 5 November 2026

QA-077 is closed after deployment and live verification of `20261105-advanced-finance-1`, schema 58. The authoritative audit workbook records 94 completed findings and zero open findings. The [live verification record](advanced-finance-live-verification-20261105.md) documents the deployed workflows, retained data, exports, corrections and backup/restore evidence.

## Recurring and accrual journals

Published schedule definitions are immutable revisions. The original calendar anchor controls month-end and leap-year occurrences. Generating an occurrence creates an ordinary Draft journal; approval uses the existing workflow and posting requires an open Finance period. Family/date uniqueness prevents generating a second occurrence through a new definition revision. Accrual reversal retains the planned date and the actual correction journal.

Two demo templates and two zero-balance accounts are added once in demo mode. No financial journal is posted automatically. A bounded upgrade versions only the untouched default journal approval rule when its original assigned user has no document scope. Existing workflow instances, administrator-edited rules and every account's scope remain unchanged. A failed source transition rolls back the approval decision and returns a domain error.

## Budgets and commitments

A published plan fixes period, expense account and optional department amounts in company base currency. A Hard control blocks an overspend; Warn permits it with an immutable check. Available capacity is planned minus posted actual minus outstanding reservations. Creating a Draft against a commitment also protects its pending claim. Posting consumes the hold atomically; reversal restores it on the correction date. Explicit release cancels the remaining spending intent. Append-only dated events support historical reports. Existing holds must be handled before replacing a published plan, and restored commitments from old revisions remain included in the current plan's capacity.

The shared service supports UI and authenticated API. Reporting requires complete journal scope so an owner-only view cannot understate actual expenditure. Source-field exportability, permission changes and download ownership are enforced for queued CSV, Open XML XLSX and Chromium PDF files. The demo plan is a zero-posting 10M configuration, not a financial opening balance.

## Evidence checkpoint

Evidence is under `artifacts/advanced-finance-20261105/`:

| Area | Evidence |
|---|---|
| Schedule browser workflow | `local-flow-v4-browser.json`, `schedule-provenance-browser.json` |
| Schedule journal/data reconciliation | `schedule-history-reconciliation.json` |
| Budget browser workflow | `budget-flow-v2-browser.json` |
| Authenticated API and retry behavior | `advanced-finance-api.json` |
| Downloaded exports, normal correction | `advanced-exports-final-browser.json` |
| Permission, masking, socket rejection | `advanced-security-browser.json` |
| Print layouts and actual file validation | `advanced-final-print-browser.json`, `advanced-final-files-validation.json` |
| Business balances and immutable snapshots | `advanced-business-reconciliation.json` |
| Forty-table backup/restore | `advanced-history-backup-restore.json` |
| Administrator create/edit/publish/retire and revision forms | `admin-configuration-v6-browser.json`, `admin-configuration-reconciliation.json` |
| MariaDB upgrade/down/reapply | `mysql-upgrade-rollback.json` |
| Native concurrent budget checks | `tests/budget-postgresql-races-final.trx`, `tests/budget-mysql-races-final.trx` |

All eight final PDF pages were visually inspected through a separate PDFium renderer. Repeated test runs are not additional unique acceptance scenarios. Failed intermediate artifacts are retained. Temporary local Field Access changes were restored and their exact restoration is recorded.

## Pre-release verification record

Administrator configuration forms passed browser verification, including middle-row deletion/reindexing and retained format metadata. The local retest has a published 11M budget r2 and retains the original 10M r1; thirty-six financial/history/access/report tables remained exactly unchanged by these actions. An empty optional GUID no longer prevents generation of the new-template Save URL.

Dated FX sources, immutable previews/rate snapshots, ordinary journal posting and source/payment/valuation corrections passed the retained browser flow. Signed base settlement evidence retains original amounts during payment reversal; realized FX is derived at posting. The AR/AP source report separates foreign nominal quantities from base carrying amounts, and the FX register retains dated effective adjustments. Both AR and AP examples passed normal approval, valuation, 40 USD partial payment and dependent payment/valuation/opening corrections. The AR example uses a separate branch so its historical preview does not precede the AP example's later settlement history.

PostgreSQL 57→58 retained old columns in forty tables. Startup added two unposted opening Drafts and zero-balance configuration without creating monetary open items. MariaDB 55→58→57→58 passed with exact sentinel retention and safe scratch-database removal. The combined unit/regression batch passed 113 checks; thirteen native checks were excluded from that batch. The latest native PostgreSQL and MariaDB runs each passed four targeted cases covering AR/AP corrections and dated cross-report balances, competing snapshots/audit rollback, payment reversal concurrency and withholding atomic-post regression. Evidence: `fx-stage-migration.json`, `fx-startup-preservation.json`, `mysql-fx-upgrade-rollback.json`, `tests/fx-realized-binding-v1.trx`, `tests/fx-payment-postgresql-v3.trx`, `tests/fx-payment-mysql-v4.trx`.

Browser checks exposed an unrelated required Side field on preview and raw revision text; both are corrected. Latest example-currency rates are now selected for preview, while a new source defaults to its example's original date. English, Indonesian and mobile checks passed. The ordinary payment approver remains demo.user01 with its existing permissions/scopes; a test that initially tried different accounts did not change that configuration. Failed intermediate runs are retained.

`fx-api.json` covers actual Finance/Sales OAuth access, immutable retries, changed-payload conflicts, zero-exposure behavior and administrator configuration. `fx-security-browser.json` covers download ownership, exportability revocation, hidden source-field access to direct routes/report/print, socket rejection and exact restoration of temporary policies. Twelve actual CSV/XLSX/PDF exports plus four journal print PDFs passed structure and nonzero historical-amount checks. All twelve pages in those eight PDFs were rendered and visually inspected; alternate PDFium renders resolved image-preview glyph artifacts. Evidence: `fx-exports-browser.json`, `fx-files-validation.json`, `fx-pdf-visual-review.json`.

`fx-business-reconciliation.json` verifies eighteen balanced added journals with zero net additional movement per account, three corrected openings, two reversed valuations/payments, seven signed base settlement facts and twelve dated control balances. Thirty-five original business/configuration tables retain their old-column hashes after excluding the known added source/payment/journal records. Append-only workflow/report histories are retained separately. `fx-history-backup-restore.json` verifies exact forty-four-table dump/restore at schema 58. `server-baseline-upgrade58.json` proves the downloaded production schema-55 backup upgrades to 58 while retaining the original columns and hashes of thirty-one pre-existing tables. Disposable successful restore databases were removed.

The complete regression exposed stale fixture expectations for newly added source fields, translated socket errors, supplier qualification and unposted demo-payment balances. Those tests now follow the existing domain rules. `tests/advanced-release-final-v2.trx` passed 832 checks with zero failures; 101 relational checks were excluded from this general batch. Fourteen targeted native executions from the separate schedule, budget-race and FX/payment PostgreSQL/MariaDB batches passed. These execution counts can overlap and are not a unique-scenario total. The core bootstrap remains separate from the application's bounded demo-configuration upgrade. Both providers report no pending model changes.

The frozen candidate subsequently passed server restore/startup and guarded rollback verification, then activated from the withholding release. Live recurring/accrual, budget and combined-branch AR/AP valuation workflows passed normal approval/posting and dated corrections. Eighteen downloads and six print PDFs passed structural and visual checks; twenty posted/reversal journals net to zero, and thirty original business tables remain unchanged. A fresh live-history backup restored with exact forty-table hashes. QA-077 and its workbook status were closed after those checks. The original pre-release evidence and failed intermediate runs remain retained. No automatic data reset or tunnel restart occurred.
