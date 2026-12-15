# Audit batch ordering and return offset

## Observed failure

Posting SR000002 created its stock receipt, credit open item and journals atomically. An offset to SI00009 then failed with HTTP 500. Read-only PostgreSQL inspection proved that the offset, both settlement events and both balance changes rolled back. The return remains Posted v2, and no repeat posting is required.

The retained hashes are cryptographically valid. Their logical order is 2058 → 2059 → 2061 → 2060, with the coordinator correctly pointing to 2060. The former saver hashed tracked entries before EF inserted the mixed batch; EF assigned IDs in a different order. Subsequent writes incorrectly treated max(Id) as the logical tip.

## Change

Hold the existing database coordinator row lock through the business transaction. Insert new audit rows, obtain actual generated IDs, then initialize hashes in ascending persisted ID order before committing. Initialize only new rows whose two hash fields are still NULL. Business writes, audit rows, hash initialization and coordinator advancement remain in the same transaction. Failure at any stage rolls everything back. Committed historical rows are never rewritten.

A bounded fallback recognizes the existing valid logical chain when its tip is below max(Id), including upgrades without an initialized coordinator and continuous suffixes written by an older version. Missing checkpoints, missing predecessors, forks and cycles are rejected. Ordinary appends retain the indexed constant-sized fast path. No schema migration or dataset reset is introduced.

## Verification and deployment gate

Nine audit relational tests cover concurrent writers, transaction rollback, additive migration, missing checkpoints, mixed batches, actual ID order, valid legacy permutations, failure during hash initialization and SaveChanges(false). Four real database material-posting tests retain race and rollback coverage. Both PostgreSQL and MariaDB must pass, followed by domain regression and fresh demo bootstrap. Each scratch database is isolated and deleted by its own test.

Live deployment and return-offset validation are pending. Retained hashes are captured in audit-batch-baseline.json and independently checked by audit-batch-proof-helpers.cjs. Resume only the offset on the existing Posted return after deployment; do not repeat invoice approval, Goods Issue or return posting. QA-041 remains open until browser and PostgreSQL proof agree.
