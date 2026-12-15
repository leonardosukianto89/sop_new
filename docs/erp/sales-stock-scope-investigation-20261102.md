# Sales Order stock scope and false backorder

The current verified server release is `20261102-demo-locations-1`. Its 143 local
executions, staging restore, activation, browser location checks and database proof
passed. It added 26 absent shelf mappings, preserved all four existing mappings,
stock quantities, valuation and journal totals. QA-035 and QA-041 remain open.
QA-043 is complete; the workbook remains at 78 complete and 16 open findings.

The normal demo Sales journey submitted existing SO0002 (version 1 → 2) as the
administrator and approved it through the Inbox as demo.user01 (version 2 → 3).
Approval incorrectly marked its PR0003 line Backordered with reserved quantity 0,
despite actual WH0003 on-hand 69 and reserved 0. No Goods Issue was submitted; the
browser stopped because the expected line input was absent. Read-only PostgreSQL
confirmed there are no SalesGoodsIssues, no SO0002 reservation, and no stock,
valuation or journal changes from this journey. The order is retained at Confirmed
version 3, its line is Backordered version 2. Do not submit or approve it again.

The domain correctly invokes SalesOrderService.ApproveAsync from the Workflow
bridge. Its stock query, however, applies global Inventory VIEW filtering even
though the active command is a Sales Order approval and Sales has no Inventory
list permission. An invisible stock balance becomes a false shortage. This is a
functional scope bug, not a need to grant broad Inventory access to Sales.

The next local candidate validates Sales Order branch/warehouse/owner scope before
bounded internal stock and reservation queries, independently of Inventory list
access. Approval, direct submission, Goods Issue and cancellation use those guards.
It also adds a versioned ReserveAvailableStockAsync command and UI action for an
already confirmed backorder. A retry with no available stock makes no mutation;
re-reservation creates no duplicate backorder tasks. The same order must be resumed
through that action after the candidate is verified/deployed. Serial selections
likewise require source Sales Order scope before internal unit access.

Before deployment, the local candidate build passes with zero warnings/errors.
Seven focused permission tests pass, including non-serial and serial Goods Issue
with actual cost/journal posting while Inventory lists remain denied. The 149
inventory/payment/invoice/order regression executions and fresh demo bootstrap also
pass without skips. Model checks, staging and live re-verification are still required.
The current `demo-goods-issue-live.json` is a
partial journey checkpoint, not a passing test; `demo-goods-issue-proof.json` records
the state above. Its original browser script intentionally refuses a repeat. A
resume script must start at version 3 and never repeat the successful Submit or
Approve actions. Follow with SQL proof of reservation, exactly one issue, cost
allocation, balanced COGS journal, identical retry and stale rejection. Invoice and
return verification still remain after that.
