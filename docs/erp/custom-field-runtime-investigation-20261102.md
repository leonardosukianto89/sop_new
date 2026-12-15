# QA-060: Business Partner custom fields

Status: deployed and verified on 3 November 2026. QA-060 is closed. The active demo release is `20261103-partner-custom-1`; the validated workbook has 81 completed and 13 open findings.

## Root cause and implementation

Published BUSINESS_PARTNER marketSegment metadata was disconnected from Create, Edit/autosave and Overview. Create saved directly, the realtime allow-list accepted only static fields, and the operational service was not registered through the atomic domain proxy. Master browsing and reports did not read custom indexes.

Create now calls the shared domain service with persistent request identity. Record, number, custom JSON, indexes, idempotency response and audit share the atomic transaction. Identical retry returns the existing record; changed payload is rejected. Edit and socket autosave call the same version-checked domain update. Static/custom field access is checked there. The allocator avoids its CLR semaphore while a relational transaction is held; the atomic wrapper retries number/unique conflicts.

Custom input is a patch: omitted hidden, read-only, inactive and legacy keys retain values; inaccessible/unknown and duplicate submitted keys are rejected. Explicit null clears optional editable fields. Defaults apply only to absent properties. Malformed stored JSON is rejected for reconciliation rather than overwritten. Indexed text limits are validated before persistence. Date indexes use UTC midnight for PostgreSQL timestamp compatibility; DateTime stores a UTC instant. ISO timestamps with explicit offsets are accepted with or without fractional seconds; offsetless, locale-specific or invalid dates are rejected, including literal defaults before publication.

Create/Edit/Overview share published metadata, Field Access and effective Form Configuration. Typed controls use defaults, required/read-only state, options, supported master references and existing clean linked attachments. Conditions use readable values including defaults on Create. Group order, section titles and desktop/tablet widths follow layout; mobile stacks fields. Masked values are protected text with explicit replacement. Unplaced visible fields remain available; conditionally hidden fields are not appended again. Each request resolves current published metadata.

Business Partner browsing filters, sorts, counts and pages in the database. Search/sort use permitted unmasked fields and current typed indexes. Reports support custom columns, filters/sorts, groups and aggregates using registry policy. Nonexportable custom columns are excluded from export and cannot supply export aggregates. Hidden/masked fields cannot supply filter/sort inference. Pending indexes produce guidance before filtering/sorting.

Audit retains complete, valid custom before/after JSON even beyond the default audit preview length, and record version; display protects nested custom fields with current role policy. Realtime broadcasts only resource, entity ID and version, and peers reload through their own authorized pages. Raw custom storage JSON is not broadcast.

## Local browser evidence

An isolated InMemory application verified administrator Create, same-request retry returning the same ID, socket autosave version 1 to 2, detail reload and custom search. Sales could not see the custom control/value in detail or editor, could not find the record by its hidden custom value, and a direct socket patch was rejected without version advance.

A real report definition was created, tested and published once. Preview returned exactly the selected partner/custom value. Normal worker exports produced downloadable CSV/XLSX/PDF with correct MIME types and file signatures. CSV, XLSX worksheet XML and PDF text contained the custom column/value. The PDF was rendered with Poppler and visually checked: one readable page with context/table/timestamp/page number.

Evidence under artifacts/chrome-audit-20261029:
- partner-custom-local-browser.json and partner-custom-local-browser-finished.json.
- partner-custom-local-permission.json.
- partner-custom-local-downloads-resumed.json and partner-custom-local-export-validation.json.
- partner-custom-local-export-preview.png.

Local fixture BP0011 / a4d9ddac-104d-437d-b0a8-5850bc6fe997 is not a production fixture. Its isolated app was stopped after browser/download checks, before the final build.

Initial harness errors are preserved separately: hidden input filling, screenshot timeout after successful mutations, eager diagnostic evaluation, a table selector counting relation rows, and a relative request URL without base. Checks resumed saved IDs without repeating successful creates, Test/Publish, preview or the queued CSV export. They are not product defects or production verification.

## Release verification

The final build has zero warnings/errors. All 133 final executions pass without skips: 121 regression tests, 6 native PostgreSQL tests and 6 native MariaDB tests. They cover patch retention, permissions, idempotency/version conflicts, unique races, audit-failure rollback, typed browse/report queries, export policy, masks, layout/default conditions, metadata versions and complete long audit JSON. Native tests create unique loopback scratch databases and remove only those databases. The earlier failing fixture assertions and timestamp-format defect are preserved separately; final results use the corrected implementation. The immutable candidate and tested assembly/source hashes are in artifacts/deployment-20261103-partner-custom/FROZEN.json.

Both migration model checks pass with no pending changes. The package was assembled over `20261102-audit-batch-1` with shared web/migrator assemblies, localization satellites, CSS/JS and source overlays. Staging restored the existing backup, booted the application, and preserved record counts. Activation retained the existing dataset, passed health/login checks and matched the frozen assembly hashes with zero service restarts.

Live Chrome created BP0028 / 80e6a9b7-5ce3-4c21-966f-c6b214c50603. Identical Create retry returned that record, custom autosave advanced version 1 to 2, and stale version 1 was rejected at version 2. Detail reload and custom search showed the edited value. Sales could not see/search the custom value and its direct socket patch was rejected. An initial screenshot timeout occurred after successful writes; read-only verification resumed the existing ID, and a CDP screenshot succeeded. No successful mutation was repeated to recover the screenshot.

PostgreSQL proves one new partner, one current-version custom index, one idempotency row and two CREATE/UPDATE audit events by the administrator with the expected before/after values. All 27 existing partner snapshots, all stock balances, 37 ledger rows, 23 journals and 51 journal lines are unchanged. The report definition completed Test/Publish, then produced four successful executions: preview and CSV/XLSX/PDF exports. Each has one row and the correct actor/date/custom value. Downloaded files match artifact sizes/checksums; CSV, worksheet XML and PDF text match the preview. The PDF was rendered and visually checked.

Evidence: partner-custom-live-complete.json, partner-custom-live-permission.json, partner-custom-live-report.json, partner-custom-proof.json and partner-custom-live-validation.json in artifacts/chrome-audit-20261029. The workbook was regenerated and validated: 94 findings, 81 completed, 13 open, consistent formulas/tables/freeze panes, and no supplied password in the file. QA-060 closure is limited to the Business Partner integration described here.

Supported master selectors and existing clean linked attachments are included. New-record attachment upload/staging and a full rendering of every designer component are broader capabilities, not claimed as verified by this field integration.
