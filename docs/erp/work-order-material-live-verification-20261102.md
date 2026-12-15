# Work Order material release verification

QA-043 is complete on release `20261102-work-material-1`. The release was frozen,
uploaded, staged against a restored production backup and activated with additive
migrations. Startup and login passed, existing business counts were preserved and
the application service is running with zero restarts. SSH observation was briefly
unavailable after the browser journey; reconnecting enabled the final read-only
database proof without repeating the stock posting.

The final application passed 176 executions without skips: 30 focused tests, 129
inventory/payment/invoice regressions, one fresh demo bootstrap, eight PostgreSQL
tests and eight MariaDB 10.4.32 tests. This is evidence for those provider versions;
it does not constitute separate Oracle MySQL 8 certification. Both provider EF
models have no pending changes. The original two-account last-serial race passes.

Chrome completed the existing `DEMO-WO-001-03`, including both assignments and its
PR0003 material. Missing warehouse validation retained line version 1. Completion
posted once at version 2, and a stale form was rejected. Planned cost 650,000 was
preserved while actual carrying cost was 455,000. The Work Order reached Completed
version 4. The case remains In Progress because its other Work Orders are open.

PostgreSQL verified WH0003 on-hand 70 → 69, one issue ledger, one cost allocation
and one balanced SERVICE_MATERIAL/INVENTORY journal for 455,000. Global on-hand and
cost quantity changed 950 → 949; remaining cost value changed 2,769,550,000 →
2,769,095,000. Posted journal debit and credit both changed 47,799,572 → 48,254,572.
Accounts, products, orders, invoices, payments and Work Order counts were retained.
The linked audit actor, before/after values, previous hash and persisted event hash
were checked; its SHA-256 was independently recomputed. The audit coordinator
matches the final tail. Historical completed material without a ledger remained
unchanged, with the reconciliation notice visible in Chrome. QA-047 remains open.

The earlier relational timeouts were real failures. A PostgreSQL lock capture
confirmed a writer waiting for FinanceAccounts while holding the process audit
mutex and another transaction needing that mutex before commit. The database
audit-head lock removes that cross-runtime lock cycle. Both original contention
tests, twelve concurrent standalone audit writers, outer rollback, owned-save
failure, additive migration and continuous legacy-suffix checks now pass. Historical
failed TRX and lock-capture files are retained as investigation evidence.

Primary evidence is under `artifacts/chrome-audit-20261029/`: `work-material-live.json`,
`work-material-proof.json`, `work-material-live-validation.json` and final
`test-results/work-material-*-audit-head-20261102.trx`. Frozen hashes and test counts
are in `artifacts/deployment-20261102-work-material/FROZEN.json`. The audit workbook
now records 78 complete and 16 open findings. Full project release remains pending.
