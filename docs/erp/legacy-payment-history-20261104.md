# Imported payment settlement history

Status: QA-034 completed in deployed release `20261104-payment-history-1`. The audit workbook now records 91 completed findings and three open findings. QA-080 remains a separate GL opening reconciliation issue.

The existing demo has six AR items already reduced by the allocations of PAY00003 and PAY00005 (IDR 12,750,000). Their legacy Approved payments have no settlement events or source journals. PAY00005 still has three Received cheques. Inferring a cleared instrument or a cash posting from the AR reduction would be incorrect.

`DemoPaymentHistoryMaintenance` imports six immutable events at the original receipt dates, with the actual import timestamp and administrator actor. It preserves the original items, allocations, payments, instruments, invoices, journals and inventory. Each payment receives an immutable import audit record. The existing historical-report completeness guard remains enabled.

The CLI is manual and restricted to a relational database explicitly configured in Demo mode, an active built-in administrator and one explicit active company. A preview hash binds all source evidence. Apply requires that hash, a reason and explicit confirmation. Unexplained, partial, foreign-currency, noncash, conflicting or nonlegacy settlements are rejected. The operation, events and audit are transactional; repeating a completed operation does not duplicate history. It is never invoked by startup, migrations or seed routines.

```text
SOPMIGRATOR --provider PostgreSQL --preview-demo-payment-history --actor <administrator-id> --company <company-id>
SOPMIGRATOR --provider PostgreSQL --apply-demo-payment-history --actor <administrator-id> --company <company-id> --preview-hash <hash> --reason <reason> --yes
```

The database connection comes from `ConnectionStrings__DefaultConnection`. Run against a restored backup first. Production application requires maintenance mode, drained requests and a verified backup.

Normal payment posting accepts imported history only when an import audit exists, every event exactly matches the current allocations and receipt date, all item histories reconcile, and no source journal exists. Instrument clearing, permission, version, scope, field access and fiscal checks still apply. Posting creates the ordinary cash/AR journal without applying the imported reduction again. Reversal preserves the positive historical events and adds dated corrections.

Operational report reads use one repeatable-read database snapshot so concurrent payment posting cannot combine an old item balance with new events and falsely report incomplete history.

Broader payment regression testing also exposed a workspace-filter regression: `IgnoreQueryFilters` nested inside the shared filter could suppress the outer role and master scopes. Workspace membership is now loaded separately. A private keyless IDs-only projection over the existing warehouse table derives stock branch membership without suppressing the surrounding resource/role filter. It adds no database table or public dataset. The payment detail/allocation/print owner-scope regression, stock roles, workspace choices and both migration models are included in release checks. Three older relational fixtures now provide their required referenced user, warehouse and audit actor instead of relying on InMemory accepting missing foreign keys.

Validation evidence is under `artifacts/finance-reconciliation-20261104`. A copy of the current production backup is restored into a separate local database; it is not a reset of the running demo.

The frozen release passed 96 test executions, including PostgreSQL/MariaDB, concurrency, rollback, stale preview, workspace and payment access checks. Local and live Chrome each verified eight reporting cutoffs in two languages with 16 CSV downloads. Every downloaded numeric value matched the event reconstruction. Four demo roles passed ten allowed page checks; the Sales Manager's four restricted payment URLs returned 404 without document data. Chromium's empty-404 navigation handling required a harness correction; the original failure evidence is retained.

Server staging restored the production backup, ran the explicit import, started the application and verified original document counts. Production activation followed backup, maintenance and request draining. Exactly six events and three administrator audit records were added. All eight prior events and 22 source groups, including balances, payments, allocations, instruments, invoices, journals and inventory, were preserved. The import did not post cash. Runtime/configuration hashes and the independent enabled Quick Tunnel were verified. The existing optional Google SSO readiness condition still reports 503; login and liveness return 200, and this does not certify the entire project release.

Closure proof: `artifacts/deployment-20261104-payment-history/CLOSED.json`. Workbook verification preserved all unrelated values, formulas, styles, tables, validations and panes; only QA-034 status/evidence and dependent summary caches changed. Remaining findings are QA-072, QA-077 and QA-080.
