# Account preferences and active workspace

Deployed and verified on 3 November 2026 as `20261103-context-ui-1`, based on `20261103-report-scheduler-2`.

## Using the interface

- Open the account menu, then **Preferensi & setting / Preferences & settings**, to choose Indonesian or English. The sidebar language buttons have been removed. The preference belongs to the signed-in account and survives a new login.
- Click the active company in the header to choose a permitted company and branch. The same selector appears under account preferences. Apply the selection to open a fresh dashboard. Choose all permitted companies/branches to return to the account's full authorized scope.
- The notification button uses a bell and retains its unread badge and accessible label.

The workspace selection narrows existing record access; it does not grant permissions or alter role assignments. It is saved per user, audited, protected by request verification and version checks, and applied to database record filters and domain scope checks. Report permission fingerprints include explicit workspace selections so cached exports cannot silently cross contexts. Display language changes keep numeric form binding stable.

The account preferences page is available to ordinary authenticated demo users. The system configuration link remains subject to administrator permissions. Company and branch choices include active, permitted masters. Deleted or inactive companies do not become choices.

## Verification

The candidate passed 100 focused regression tests, one native PostgreSQL test and one native MariaDB/MySQL test. Both provider models match their additive migrations. A local restored dataset with two active companies verified cross-company choices, invalid company/branch combinations, stale updates, record filtering, report fingerprints and account isolation.

Server preflight restored the production backup into a temporary database, applied migrations and checked startup/login before activation. Production browser checks passed for the moved language control, bell, header selector, transaction branch choices, stale-tab rejection, foreign-branch direct URL rejection, preferences after fresh login, a 390-pixel viewport, restoration of the testing account's preferences and isolation of the ordinary demo account.

Production currently has one active company; the other two company records are deleted/inactive. Production testing used existing branches and did not create business masters. Multiple active companies were verified in the local browser and both native providers. The first production browser attempt assumed another active company existed; it restored preferences after this fixture assertion failed. The corrected production run passed.

Post-deployment PostgreSQL evidence confirms unchanged fingerprints for eleven business tables, unchanged company/branch/warehouse masters, thirty other account preferences unchanged, all thirty-one report files unchanged, and unchanged report scheduler/integration state. Only the testing administrator's personal preferences and their audit history changed. The account was returned to Indonesian and its original unrestricted authorized workspace.

The application and persistent Quick Tunnel are active. Login and liveness pass. The pre-existing readiness failure for unconfigured Google SSO remains recorded separately.

## Evidence and maintenance

- Frozen package: `artifacts/deployment-20261103-context-ui/FROZEN.json`.
- Final checks: `artifacts/deployment-20261103-context-ui/VALIDATED.json`.
- Production browser: `artifacts/context-ui-20261103/browser-live-retest.json`.
- Database comparison: `artifacts/deployment-20261103-context-ui/post-browser-state.json` and `live-after-activation.json`.
- Source merge: `artifacts/context-ui-20261103/source-merge.json`; earlier unfinished supplier qualification work was preserved and excluded from this deployment.
- Server rollback backup: `/var/backups/sop-erp/20261103-context-ui-1`.

No demo reset or startup seeding was performed. The audit workbook remains at 83 completed and 11 open findings. QA-027 remains open because moving and saving the language preference does not finish translation of every module.
