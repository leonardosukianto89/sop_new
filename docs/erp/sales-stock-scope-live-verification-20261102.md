# Sales Order stock scope release verification

QA-035 is complete on `20261102-sales-stock-scope-1`, following the product shelf
preparation in `20261102-demo-locations-1`. The location release added 26 absent
mappings and preserved four existing configurations, stock, valuation and journal
totals. Its one-time marker preserves subsequent administrator configuration.

The Sales scope release passed 157 local executions without skips: seven focused
checks, 149 inventory/payment/invoice/order regressions and one fresh demo bootstrap.
Focused checks cover reservations and cancellation without Inventory VIEW, exact
branch/warehouse/owner denial, re-reservation without duplicate tasks, and non-serial
and serial Goods Issue with actual valuation/journals. PostgreSQL and MySQL EF models
have no pending changes. No database migration or reset was needed. Staging restored
the real server backup and passed startup, login and retained business counts;
activation completed with zero service restarts and matching runtime assembly hashes.

The existing SO0002 was retained. Its earlier administrator submission and Sales
Inbox approval had reached Confirmed version 3 but incorrectly produced a backorder
because Inventory VIEW filtering hid 69 available units. The fixed application let
demo.user01 re-reserve stock at version 4, then post GI00001 at version 5. Inventory
list access remained denied. There was no new Sales Order and no repeated approval.

PostgreSQL proves one reservation of 1 consumed fully, one issue ledger, one cost
allocation and one balanced COGS/INVENTORY journal for 455,000, all attributed to the
Sales account. WH0003 on-hand changed 69 → 68, reserved remained zero afterwards,
global stock/cost quantity changed 949 → 948 and cost value changed 2,769,095,000 →
2,768,640,000. Posted debit and credit both equal 48,709,572. SO0002 is Completed,
version 5, with delivered quantity 1 and invoiced quantity 0 at this checkpoint.

The original browser journey stopped after successful posting because its flash
selector used `.alert-info`; Sales Order displays `.alert-success`. Its failed
harness evidence is preserved. Posting and reservation were not repeated. Remaining
checks resumed using Chrome-authenticated POSTs with fresh CSRF and the original
persisted business input. An identical retry returned 302 and displayed the success
message, while a stale version 4 with a new key returned 200 validation. A second
read-only SQL proof confirms that those requests created no additional posting.
This is a browser-session HTTP retry/stale test, not a second normal form posting.

Evidence is under `artifacts/chrome-audit-20261029/`: `sales-stock-scope-live.json`,
`sales-stock-scope-proof.json`, `sales-stock-scope-live-validation.json`,
`demo-locations-live-validation.json` and final TRX files. Original harness failures
and the pre-retry SQL proof remain retained. Frozen source, runtime hashes and
provider checks are in `artifacts/deployment-20261102-sales-stock-scope/FROZEN.json`.
The workbook now records 79 complete and 15 open findings. Legacy opening stock
and its related sample transactions remain QA-047; this release does not certify
those legacy records as reconciled. Invoice and return verification continues next.
