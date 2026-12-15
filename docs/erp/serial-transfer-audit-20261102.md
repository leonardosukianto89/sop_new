# Serial transfer and legacy demo identifiers

QA-045 exposed an unhandled valuation failure when transferring a seeded serial.
The server's original unit `SN-PR0001-001` had unit cost zero and no unit-specific
cost layer. Its warehouse had a fully unconsumed anonymous opening layer with a
documented carrying cost. A transfer must not invent a unit cost or add inventory.

The posting processor now consumes the outgoing unit's actual layer and copies
that carrying cost to the matching incoming movement. Both legs are staged in the
same transaction, along with balances, the unit, cost allocations, journals and
audits. The unit's current cost follows that carrying cost. A stale UI version is
rejected. Posting prerequisite errors return actionable domain validation after
rollback; infrastructure and audit failures still propagate and roll back.

The receiving location must be active and marked as the default receipt shelf.
The unit operation page lists different warehouses in the same branch. Administrators
configure locations through **Master Data → Warehouse → Product & Shelf**; source
and destination warehouses retain their existing general default flags.

The demo Warehouse Operator role also requires `INVENTORY/POST`. Fresh demo setup
includes that permission once; existing deployments are updated explicitly through
the administrator's role editor. An administrator's later revocation survives a
restart and is not overwritten by seeding.

## Manual legacy fixture maintenance

The migration tool has two explicitly confirmed administrator commands. Run them
only with the app stopped behind maintenance mode and a verified database/runtime
backup. No command runs automatically at startup, migration or reset.

```
dotnet SOPMIGRATOR.dll --provider PostgreSQL --repair-demo-serial-identifiers \
  --actor ADMIN_ID --reason "Correct malformed synthetic demo fixtures" --yes

dotnet SOPMIGRATOR.dll --provider PostgreSQL --allocate-demo-serial-opening \
  --actor ADMIN_ID --unit SERIAL_ID --unit-version VERSION \
  --layer OPENING_LAYER_ID --layer-version VERSION \
  --reason "Reviewed allocation of existing opening carrying cost" --yes
```

Both commands require `setup.mode=Demo` and an active built-in administrator. The
identifier command matches only the exact old seed pattern, known seed-number
range and IMEI slot. It excludes purchase-origin units and refuses sold units or
units with sales history. It retains identifier IDs, slots and unit links. Each
compare-and-set correction and signed before/after audit commits together. Normal
identifier edits remain prohibited by the domain's immutable-history guard.
Fresh demo data uses synthetic 15-digit identifiers beginning with `999`; these
satisfy the application's digit/length validator and are demo identities.

The opening allocation command requires an unchanged, completely unconsumed
anonymous opening layer for the same product/warehouse and an unsold seed unit.
It splits one existing quantity and its carrying cost into a unit-specific layer.
Total received quantity, remaining quantity, value and on-hand do not increase.
The source layer, new layer, unit cost/version and signed audit share one transaction.
Repeating either completed command does not create extra changes or audit entries.
Conflicting versions, production mode, missing confirmation and failed audits are
tested separately.

## Demo verification

The administrator configures a dedicated **Demo Serial Transfer Jakarta** warehouse
in BR0001. PR0001 uses `DEMO-UNIT-MAIN` in WH0001 and `DEMO-UNIT-TRANSFER` in the
destination. The existing unit is transferred out and back through the browser;
stale submission and missing-prerequisite behavior are checked independently.
Stock and total cost value must return to their starting amounts. The four stock
movements and four balanced journals remain as immutable demonstration history.

This work does not reconcile all historical opening stock, serial counts or the
opening inventory control account. Those remain QA-047. It also does not certify
the separate receipt, Goods Issue, return, swap or Work Order material scenarios.
Evidence and release hashes are recorded under `artifacts/chrome-audit-20261029/`.
