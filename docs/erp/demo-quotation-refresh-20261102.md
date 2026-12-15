# Quotation examples for the separate demo

The demo remains a shared deployment with normal login and existing demo accounts.
There is no automatic refresh or reset. The administrator retains expired documents
as history and creates replacement quotations through the normal application.

## Current examples

Provisioned on 2 November 2026 through the deployed domain services, with approval
by `demo.user01` in the Approval Inbox:

| Example | State | Purpose |
| --- | --- | --- |
| QT0006 | Approved | Accept All Lines, then start an order |
| QT0007 | Accepted | Start an order immediately; accepted quantity 3 remains available |

Both examples use the original `OPP-2026-0001`, `BP0001` and `PR0003` master data,
IDR, quotation date 2026-11-02 and validity through 2027-11-02. They add no stock,
receivable, payment or journal posting. Their lines use zero additional percentage
tax; these examples do not certify the separate Indonesian tax scenarios.

## A short sales demo

1. Sign in as Sales Manager `demo.user01`. Open **Quotation** and **QT0006** to
   review the Approved example, or go directly to **Sales Order → Create** and
   select **QT0007**.
2. For QT0006, choose **Accept All Lines** and confirm. This changes its status
   through the normal domain validation; it does not bypass the validity date.
3. Select warehouse **WH0003**, keep today's order date, enter quantity **1** and
   create the order. The source retains two units for another partial order.
4. Submit the draft. Follow the assigned account shown in its approval panel and
   use the Approval Inbox for the next step. Warehouse fulfillment and Finance
   posting then follow the account named in the dashboard guide.

The workspace is shared. Another visitor's accepted orders reduce the remaining
quantity. Do not cancel or archive another visitor's work to recover capacity.

## Administrator refresh procedure

Before a demonstration, and at least monthly, inspect the examples' **Valid Until**,
status, remaining quantity, customer/product activity and the demo account's scope.
If an example is expired or exhausted:

1. Take the normal administrator backup/snapshot of the demo deployment. Retain
   the previous quotation, its lines, order links and audit history.
2. Open **Quotation → Create**, select a normal open/qualified IDR opportunity
   such as `OPP-2026-0001`, and use the current business date. Choose an explicit
   validity horizon appropriate for the next demonstration. Keep currency,
   product, price, unit, payment terms and tax choices consistent with the example.
3. Add PR0003 quantity 3 using the existing product price/unit, and add short
   bilingual notes identifying the intended next step. Submit; sign in with the
   assigned approver and approve in the Inbox.
4. Keep one replacement **Approved** for the acceptance step. Create a second
   replacement through the same process and **Accept All Lines** for the immediate
   order example. Do not change dates on an old approved/accepted document.
5. Sign in as the actual demo Sales account. Confirm the accepted replacement
   appears in **Sales Order → Create**, has positive remaining quantity and offers
   a warehouse within that account's scope. Update the recorded example numbers.
6. After reconciliation, save an administrator snapshot for the manual reset
   baseline. Startup, migration and upgrades must never rerun this refresh or reset.

Runtime evidence is retained in `artifacts/chrome-audit-20261029/`
(`sales-demo-quotations.json` and `sales-demo-quotation-validation.json`).
