# Payment cash/bank account eligibility

QA-073 identified that Payment selected any active postable ledger account, including
Revenue, AR and Inventory. Eligibility now derives from the existing account subtype
configuration: an active **CASH** subtype under an active **Asset** type, matching
the account's type. The account must be active, postable, undeleted and not a control
account. A fixed account currency must match the payment currency; an account without
a fixed currency supports the payment's configured currency. The payment's ordinary
currency, branch, actor and permission checks still apply.

Legacy asset fixtures also reused the CASH subtype for Inventory, Input Tax and
advances. An account assigned a different reserved `SystemAccountKey` is therefore
ineligible even when that old subtype says CASH. A cash ledger may have the CASH key
or no reserved key; other system roles must use their own accounts.

Administrators create additional cash/bank ledgers through Finance Account approval,
using the Cash and Bank subtype and the appropriate currency. Account numbers, names
do not grant eligibility; the CASH mapping key alone is also insufficient. No schema migration or
reclassification of existing accounts is needed.

The create/edit selectors use the same eligibility query. Domain create, API update,
realtime draft edits and submit/approve/post recheck the rule. Save validation also
protects workflow-driven status changes. The posting engine validates either the
selected account or the configured CASH fallback before staging its journal. An old
invalid draft can be corrected or cancelled; posted history and reversals are retained.

The implementation does not add withholding, budgets or bank reconciliation; those
have separate audit findings and acceptance criteria. Local and deployed verification
results are recorded under `artifacts/chrome-audit-20261029/` before QA-073 is closed.
