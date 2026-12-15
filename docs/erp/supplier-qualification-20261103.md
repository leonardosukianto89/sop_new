# QA-074: supplier qualification

Deployed as `20261103-supplier-qualification-1` and verified through the existing Cloudflare demo on 3 November 2026. QA-074 is complete in the audit workbook. The overall audit has 84 completed and 10 open findings; full release acceptance remains incomplete.

## User flow

Open **Purchasing → Supplier qualification**, the qualification step on the dashboard, or the qualification link from a supplier's overview. A purchasing user starts a review, completes supplier identity, delivery capability and commercial terms with evidence references, then submits it. The pending review identifies the assigned approver account and links to the approval inbox. The assigned approver can approve, reject or request revision. A new revision retains the previous assessment and its immutable decision history.

An approved review has an explicit validity period. New PO creation and initial PO approval require an active, unblocked supplier whose approved qualification is valid on both today's company date and the order date. Rejected/incomplete/expired/suspended qualification returns a reason and a route to the review. Supplier blacklist remains in the distribution profile; clearing it does not clear a qualification suspension. A new approved review clears suspension. Existing approved orders can still be received, invoiced and settled.

Qualification changes no stock, cash or journal balances. The same purchasing service guards apply to callers through the UI, API and other domain entry points. Permission checks use the qualification action being performed, including approval without an EDIT grant. Record access and active company/branch context remain in force. Evidence and comments respect Field Access; an auditor can inspect a masked, read-only review.

## Implementation

The additive schema stores supplier aggregate state, versioned reviews and append-only decisions. A review starts Draft, becomes PendingApproval and ends Approved, Rejected, RevisionRequested or Cancelled. Renewal uses a new revision. Submitted assessment/validity and original review identity cannot be edited. Decisions carry actor, version, request hash, workflow link and idempotency key.

Submission and terminal decisions use the existing configurable workflow engine and document bridge inside the atomic transaction. Default demo approval has one level; configured multiple levels remain supported. Both review and workflow versions protect stale tabs. Repeating an identical decision is idempotent; reusing its key for a changed request is rejected. Native concurrent creates retain one current review and retry serialization/deadlock conflicts through the shared transaction wrapper.

An explicit administrator action prepares six untouched default suppliers with fictional demonstration evidence using normal create, assessment, submit and approval commands. It adds missing qualification field/access definitions consistent with the existing purchasing role grants and preserves existing explicit access rules. It refuses to replace a customized approval workflow. It does not run during startup or migrations. Production keeps `DemoData__Enabled=false`; the separate preparation flag enables the administrator action.

Startup now selects an existing company in a stable order instead of assuming there is only one. MySQL archive migrations create replacement supporting indexes before removing indexes used by foreign keys; rollback uses the corresponding safe order.

## Verified evidence

- 117 unit/regression tests plus three native PostgreSQL and three native MariaDB/MySQL tests passed without skips on the frozen release. Tests cover approval without EDIT, two approval levels, stale workflow steps, criteria/evidence, revisions, retry/race, scope, masked commands, supplier blocking and initial PO guards.
- PostgreSQL upgrade applied to a restored local dataset. Both provider model checks pass. MariaDB applied all 53 migrations from an empty database, rolled back to `PaymentTermLineArchive20261031`, then reapplied successfully. This is MariaDB compatibility evidence, not an Oracle MySQL 8 server run.
- Chrome used `demo.user03` for assessment/submission and the assigned administrator for decisions. The live QA supplier has five distinct revisions: Approved, Rejected, RevisionRequested, Cancelled and Approved. Blacklist, suspension, stale edit, identical retry, restored eligibility and history passed.
- Auditor `demo.user07` sees masked read-only data; forged creation is denied. Sales `demo.user01` cannot open the direct review URL or use demo preparation to gain access.
- Native production PostgreSQL confirms seven supplier states, eleven reviews, forty-one decisions, eleven bound workflows and no duplicate decision keys. Six states belong to default suppliers and one to the isolated QA supplier. Approval decisions match immutable workflow actions.
- Eleven original business table fingerprints, all twenty-eight original partner rows, company/branch/warehouse masters, existing scheduler and integration state, and thirty-one report files are unchanged. The live QA supplier is one added master; it causes no posting.
- A real application process restart changed the PID and preserved all review/decision/workflow identities and snapshots. The service and persistent tunnel remain enabled. Login/liveness pass. The existing readiness 503 for unconfigured Google SSO is still recorded.
- The workbook edit changes only QA-074's status and evidence cells, its row height and the recalculated summary caches. Other values, formulas, styles, tables and validations are preserved.

Primary evidence: `artifacts/deployment-20261103-supplier-qualification/FROZEN.json`, `VALIDATED.json` and `final-state.json`; `artifacts/qualification-20261103/browser-live.json`, `access-live.json`, `mysql-migration-validation.json` and `workbook-applied.json`. Original failing test/harness/migration attempts remain saved alongside successful retests.

Rollback snapshot: `/var/backups/sop-erp/20261103-supplier-qualification-1`. No demo reset occurred.
