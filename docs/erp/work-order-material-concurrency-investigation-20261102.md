# Material completion concurrency investigation

The failure below is a historical checkpoint, superseded by the verified fix in
`work-order-material-live-verification-20261102.md`. The original contention now
passes on both providers, 176 final executions pass, and QA-043 is complete on
`20261102-work-material-1`. Failed test and lock-capture evidence remain retained.

## Earlier failed candidate

The candidate is local, unfrozen and undeployed. QA-043 remains open. The active
server release is `20261102-serial-transfer-1`; the workbook has 77 completed and
17 open findings after verified closure of QA-045 and QA-046.

The final material application assemblies passed 28 focused checks, 129 inventory /
payment / sales invoice regression executions and a fresh demo bootstrap. Both
relational suites passed the audit-failure rollback, missing-mapping / missing-layer
rollback, and additive migration tests. The two-account competition failed on both
PostgreSQL and MariaDB with a database command timeout. The candidate must not be
frozen, deployed or marked complete while this failure remains.

The failing test is
`Competing_work_order_material_completions_consume_the_last_serial_once_for_two_accounts`.
It runs two separate principals, contexts, serializable transactions and Work Order
lines against one remaining serial. This is not an observation timeout; both TRX
files record a terminal failure. Scratch databases are disposed by the tests.

Evidence:

- `artifacts/chrome-audit-20261029/work-material-current-test-status.json`
- `test-results/work-material-postgresql-verified-20261102.trx`: 3 pass, 1 fail.
- `test-results/work-material-mariadb-verified-20261102.trx`: 3 pass, 1 fail.
- `test-results/work-material-final-access-20261102.trx`: 28 pass, no skip.
- `test-results/work-material-regression-20261102.trx`: 129 pass, no skip.
- `test-results/work-material-bootstrap-20261102.trx`: 1 pass, no skip.

A code-supported hypothesis is an interaction between `AuditHashLock` in
`ApplicationDbContext.SaveValidatedChangesAsync` and database row locks held by the
outer transaction. Material completion first saves stock, valuation and a posting
audit, then saves the line's explicit audit before transaction commit. One context
can hold data-row locks while needing the process audit mutex again; another may
hold that mutex while waiting for the data-row locks. The stack points to the first
SaveChanges in material ChangeStatus. Live lock capture or an instrumented repro
is still needed to confirm that exact cycle.

The next correction must preserve stock / cost / journal atomicity and audit-chain
ordering, avoid extending timeouts as a workaround, and pass the original two-account
test on both providers. Consider transaction-aware database locking for the audit
chain so database deadlock / serialization handling can resolve contention. A
workaround that only serializes the test or weakens its assertions is insufficient.

The PostgreSQL and MySQL material migrations and their SQL scripts are already
generated. No server schema migration has been applied. The demo setup only added
the PR0003 / WH0003 issue shelf `DEMO-SERVICE-MATERIAL` through the administrator UI.
Existing material line `f2ef512d-c2cb-461d-b133-fce69194bedd` is still Planned, v1,
on `DEMO-WO-001-03`, which remains Draft. No material stock issue has been performed
on the server. The prepared browser script must run only after a passing release
has been staged and activated.
