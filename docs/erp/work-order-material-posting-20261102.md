# Work Order stock material completion

QA-043 found that completing a material line only changed its status and estimated
cost. Completion now stages an inventory issue through the shared valuation and
posting processor. The warehouse, default issue shelf, lot/serial where applicable,
date and actual quantity are validated before any stock mutation.

The line's Work Order branch, owner and warehouse must be within the completing
user's WORK_ORDER_LINE_ITEM/EDIT scope. This operation does not grant a technician
access to the global Inventory list. An active default issue shelf is required;
tracked stock must be available, unexpired, unreserved and at that shelf. Serial
consumption requires exactly one unit. The quantity must use the product's inventory
UOM; the command refuses an implicit conversion. NonStock material and Service
products retain their fulfillment/cost process without inventory movements.

The line, stock balance, lot/serial, cost allocations, stock ledger, balanced expense
journal and audit commit in one serializable transaction. The journal debits the
SERVICE_MATERIAL mapping and credits INVENTORY. The service material mapping must
use an active postable expense account. Demo setup defaults this mapping to its
existing COGS expense account and respects an administrator's existing mapping.

The planned unit cost and planned total remain unchanged. Actual cost is the total
consumed valuation rounded to two decimals, midpoint away from zero, matching the
journal. Displayed actual unit cost has six decimals; multiplying its rounded display
must not replace the allocation total. FIFO, Moving Average and Specific
Identification use the shared valuation service. A used serial becomes Consumed
with an append-only material consumption event. Identifiers and origin remain intact.

The cost fields use Field Access on the overview, cost editor and its audit panel.
Hidden or masked costs are not populated in the numeric editor. A changed planned
unit cost also requires field write access in the domain service. Protecting audit
presentation leaves the stored audit unchanged.

A stale version or retry cannot issue the same line again. Posting prerequisites
return domain validation after rollback. An infrastructure or audit failure rolls
back completion and all stock/accounting changes. Posted material consumption is
immutable and requires a separate correction document for later corrections.

Concurrent completion exposed an interaction between the process audit mutex and
database posting row locks. Relational saves now coordinate the audit tail through
an internal `AuditChainHeads` row locked until transaction commit/rollback. Database
deadlock and serialization errors use the existing domain retry policy. The process
mutex remains only for InMemory. Standalone audited saves own a database transaction
and accept changes after commit. New audit timestamps use database microsecond
precision so the retained values can reproduce their hashes.

The additional PostgreSQL/MySQL migration creates only the internal coordinator.
It preserves prior audit rows and lazily initializes from their existing tail. A
continuous suffix written by an older application after a deliberate rollback can
be followed without rewriting history. A missing or discontinuous checkpoint is
rejected for administrator reconciliation. The row is internal state and has no
configuration UI or integration resource.

The additive PostgreSQL/MySQL migrations add nullable posting references and cost
metadata. They preserve existing rows and do not fabricate historical movements.
The page identifies an old Completed stock material without a ledger as requiring
administrator reconciliation. This change alone does not certify or reconcile all
historical stock/material records; the inventory opening reconciliation is QA-047.

On the line overview, choose Change Status, Completed, actual quantity, the issue
warehouse/shelf and posting date, plus lot/serial for tracked material, and provide
the outcome note. If configuration is missing, the page explains the required master
setup. The resulting detail and audit retain the issue reference and actual cost.

Release verification must include a real PostgreSQL browser completion, stale retry,
stock/cost/GL reconciliation, permission checks, additive migrations and regression
tests. Until those checks pass, QA-043 remains open in the audit workbook.
