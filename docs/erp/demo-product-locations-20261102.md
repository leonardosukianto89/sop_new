# Demo product shelf prerequisites

QA-035 and QA-041 identified missing product shelf mappings for Goods Issue and
returns. The candidate prepares missing locations once in Demo mode, using existing
stock balances, positive lot/serial records, Sales Order lines and return lines.
Active inventory products and warehouses are required. An existing physical shelf
is retained; ambiguous multiple shelves require an administrator decision. Existing
inactive or customized mappings are preserved. A persisted preparation marker
prevents startup from restoring mappings later changed or removed by an administrator.
The added mappings and marker commit together with the audit records. Quantity,
reservation, valuation, source document status and prior ledger entries are untouched.

Missing location guidance on Goods Issue and return detail links authorized
administrators to the warehouse product editor with the actual product selected.
Links use persisted source IDs. Invalid Goods Issue forms reload current product,
warehouse and shelf metadata while retaining the entered quantity and selection.
Other users receive an administrator setup instruction. Returns require an active
default receipt shelf for sales returns and a default issue shelf for purchase returns,
consistently in the domain and the page guidance.

This preparation does not repair an unrecorded delivery or manufacture a source
Goods Issue. The actual server has no SalesGoodsIssue records and its old SO-2026-0003
reservations were already expired/released. SR000001 also has no original issued
quantity. These source and opening-stock prerequisites need separate reconciliation
and an actual fulfillment/return journey before QA-035 or QA-041 can be closed.

QA-043 is already verified on the current server release and remains complete.
The workbook records 78 completed and 16 open findings. This location candidate is
not a claim that the inventory dataset or the full ERP has passed release gates.
