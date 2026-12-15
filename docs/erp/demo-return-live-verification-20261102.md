# Sales return and audit batch live verification

Release `20261102-audit-batch-1` is active on the demo server. Staging restored the real server backup, passed startup/login checks and preserved business record counts. Activation completed successfully; the application is running with NRestarts=0. Frozen package checksums and four runtime assembly hashes match.

The existing SO0002 Goods Issue GI00001 was invoiced as SI00009 (Approved). SR000002 returned one whole unit of PR0003 to WH0003. The form first rejected missing default receipt configuration without posting; the administrator followed the product/warehouse configuration link and enabled default receipt. Posting then created exactly one stock receipt, one actual-cost layer and one return credit. A stale posting attempt was rejected.

- Stock receipt: 1 unit at carrying cost IDR455,000; journal debit Inventory / credit COGS IDR455,000.
- Return finance: debit Revenue IDR650,000 and Output Tax IDR71,500 / credit AR IDR721,500.
- Credit RC000001: IDR721,500, linked to SR000002.

The first offset attempt returned HTTP500 because the retained audit batch had valid logical links in the order 2058 → 2059 → 2061 → 2060, while the former saver assumed max(Id) was the tip. Read-only PostgreSQL evidence proved full rollback of that offset, both settlement events and both outstanding changes. The new native saver initializes new audit hashes after generated IDs are known, within the same business transaction. It follows the existing valid logical chain without changing retained rows.

After deployment, Chrome resumed only the offset on SR000002 Posted v2. It did not repeat invoice approval, Goods Issue or return posting. Offset ROF000001 (`cfd37c32-9f6c-4ff4-9e79-659d83f8bff2`) succeeded with HTTP302; submission from a stale v2 page returned HTTP200 with a clear version message. Reload shows remaining credit zero.

PostgreSQL proves exactly one Posted offset IDR721,500 and exactly two settlement events, one per source open item. Both invoice AR and return credit are Settled, with SettledAmount=NonCashSettledAmount=721500 and outstanding zero. SR000002 is Posted v3. Offset actor is the administrator. The four retained audit rows are byte-for-byte unchanged at the field level; their hashes and all appended hashes independently recompute from persisted values. New audit rows follow actual ID order.

Offset did not change stock, valuation, stock ledger or journals. Global physical quantity and cost-layer remaining quantity are both949, remaining value is IDR2,769,095,000, and23 Posted journals balance at IDR50,607,572 on both sides. WH0003 stock remains69. Source documents and location configuration remain preserved.

Local verification comprises180 passing relevant executions without skips:13 distinct cases on PostgreSQL16.15,13 on MariaDB10.4.32,151 domain regression tests,1 fresh demo bootstrap and2 InMemory audit tests. The legacy permutation verification initially used an unsupported LINQ expression in the test; its retained maximum ID is now evaluated before composing the database query. That one test was rerun successfully on both providers. Original failure reports remain retained. Application assembly hashes stayed identical across the correction, so the other passing tests were retained without unnecessary repetition. Both migration models have no pending changes.

QA-041 is closed for location guidance, a valid source-backed return, valuation, credit and offset. Historical SR000001 remains Draft v1 without credit because its invoice has no legitimate original Goods Issue quantity. That guard remains intact. Historical source links and opening reconciliation remain tracked under QA-047.

Authoritative evidence: `demo-return-offset-live-validation.json`, `demo-return-offset-resumed.json`, `demo-return-posting-final.json`, `audit-batch-final.json`, `audit-batch-history-baseline-validation.json`, `audit-batch-stage-ready.json`, `audit-batch-activation-final.json` and `artifacts/deployment-20261102-audit-batch/FROZEN.json`.
