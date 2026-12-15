# Inventory reservation and Draft creation

Reservations hold `Reserved - Consumed - Released` while Active, PartiallyConsumed, or PartiallyReleased. Expiry does not silently free a held balance on read: a background worker commits the release with the source line, balance, version and audit. Inconsistent legacy data stops maintenance and requires an administrator to inspect the reconciliation page.

Manual reservations and partial/full releases use Inventory Create/Edit permission and warehouse/branch scope. Serial products require one available unit. Transaction reservations are released through their source. Request IDs replay completed results and reject a changed payload. Stale versions, insufficient available stock and inconsistent stored/document reservations are rejected.

The administrator reconciliation preview compares balance, open documents, expiry and Sales Order reserved quantities. The explicit, reasoned command expires due reservations and repairs only reserved balances/source quantities from valid remaining documents; original references and history remain. Physical stock, cost layers and accounting are unchanged. Startup never runs a reset or legacy reconciliation. New seed records use valid manual references and balanced quantities; existing records remain untouched.

Stock Count, Adjustment and Transfer Draft creation saves numbering, header, lines, request result and audit through the shared serializable domain transaction. Creating a Draft never posts stock or accounting. Empty optional UI rows are ignored; partially filled rows are rejected.

Validation evidence is recorded in the audit output directory. Release acceptance requires browser lifecycle checks, isolated PostgreSQL conflict/rollback tests and read-only database reconciliation. This change does not establish complete inventory valuation, physical-stock or financial reconciliation.
