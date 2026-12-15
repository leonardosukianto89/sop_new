# CRM editors and administrator approval

The Lead, Opportunity, and Quotation screens now support the corrections requested in the November 5 screenshots.

| Screen | Result |
| --- | --- |
| Lead details | Edit is available before conversion or disqualification. Contact validation, duplicate checks, permission, and document version checks apply. |
| Lead conversion | Search existing customer/prospect records using at least 3 characters, with up to 100 ordered database results. Creating a customer from the Lead remains available. |
| Opportunity edit and owner transfer | Business partner, currency, and owner use searchable lookups. |
| Opportunity activity | Edit type, subject, status, company-local due time, and note. Creation identity and sequence are retained; changes append before/after audit records. |
| Quotation create and header edit | Search price lists and payment terms. Price lists respect the opportunity/document currency. Create form has internal padding. |
| Draft Quotation lines | Edit product, UOM, quantity, discount, tax, and alternative details. Prices and totals are recalculated through the domain service. Submitted lines remain locked. |
| Priced product selection | With a price list, only products/UOMs priced in the effective published version for the document date and quantity are offered. Domain validation still rejects invalid or stale selections. |
| Default product prices | Without a price list, the existing product price and optional default UOM remain available, including products without an explicit sales-UOM record. |
| Quotation Approval tab | Between Sales Order and audit trail: Request Date, Status, Approval Date, Approver, Action By, and Remark. Pending assignments and decisions from earlier revisions are retained. |

## Administrator decisions

The active built-in administrator can process another user's pending workflow assignment through Approval Inbox or the Quotation action buttons. The assigned approver stays unchanged; `ActedBy`, document approval, and audit records identify the administrator. A remark records whose assignment was processed.

An administrator decision satisfies one assigned approver. Multi-step and All/MinimumCount/Percentage workflows retain their configured thresholds. Decisions cannot repeat for the same assignment. Source scope, pending state, submitted version, and domain posting checks still apply; a stale source cannot advance an intermediate step. API clients do not inherit this override from an administrator used as their audit actor.

Opportunity commands now use the shared atomic domain wrapper, keeping the parent version, activity changes, audit, and integration events in one transaction. No schema migration, dataset reset, or approval configuration replacement is required.

## Verification

- Build: zero errors and zero warnings.
- Final targeted service, pricing, lookup, and workflow suite: 51 passed.
- Broader regression: 843 passed, zero failures; two opt-in PDF browser tests skipped.
- PostgreSQL workflow cancellation rollback and competing cancellation/approval: 2 passed.
- MySQL/MariaDB equivalents: 2 passed.
- Chrome with a separate local PostgreSQL demo database: Lead edit and conversion, searchable owner and currency, Activity edit with Jakarta time, Quotation header lookups and spacing, priced-UOM filtering, Draft line edit, administrator approval, and separate assigned approver/actual actor. The default-price path also passed creating and editing a `Jasa Instalasi` service line without an explicit UOM. Browser evidence is retained locally under `artifacts/screenshot-fixes-20261105/`; it contains no authentication credentials and is excluded from Git.

Run the focused suite with:

```powershell
dotnet test SOP.Tests/SOP.Tests.csproj --filter 'FullyQualifiedName~LeadEditingTests|FullyQualifiedName~SalesLookupTests|FullyQualifiedName~OpportunityServiceTests|FullyQualifiedName~QuotationServiceTests|FullyQualifiedName~WorkflowServiceTests|FullyQualifiedName~DemoWorkflowIntegrationTests|FullyQualifiedName~PriceListServiceTests'
```
