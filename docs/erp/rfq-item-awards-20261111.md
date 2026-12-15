# RFQ item awards and tabbed navigation

RFQs submit one supplier response per demand line, with an item reason and one overall approval workflow. Approval amounts include selected line net/tax plus freight once per selected response, converted per response to base currency.

Item awards are stored in PurchaseRfqs.ComparisonSnapshotJson.Awards as immutable RfqLineId, BidId, and Reason entries. The existing column and decision snapshots preserve the selection without a schema migration. SelectedBidId remains a legacy representative pointer; it must not be used to infer all awarded suppliers. Existing approved snapshots without Awards continue to award every line to their legacy selected bid.

PO creation resolves the supplier from selected source lines and rejects mixed-response lines. Each response gets its own POs, currency, terms, prices, and freight charged once across its POs. Source quantity, concurrency, approval, scope, audit and idempotency guards remain active. Supplier responses must still cover full RFQ quantities to be selectable; partial supplier offers are outside this change.

Navigation uses existing record tabs: Overview, Item (source PRs, item selection, approval and supplier-specific PO actions), Supplier Bid List. Bid numbers open a separate overview/item page with offered items, source PR links, prices, quantity, tax and lead time. Export selection flags are per item; print includes the selected-item summary.

No deployment or live dataset modification is part of this change.

Validation: dotnet test SOP.Tests/SOP.Tests.csproj --no-restore --filter FullyQualifiedName~Rfq passed 11 tests; 3 scratch relational tests skipped without configured databases. This compiled the application and Razor pages. The split-award lifecycle also loads the RFQ and bid page models, checks supplier-specific PO candidates, and rejects an unrelated bid ID. A separate local InMemory browser session verified all three RFQ tabs, exactly one visible panel per tab, and source PR links. Screenshots: artifacts/rfq-item-awards-20261111/{overview,items,bids}.png. The temporary server was stopped after inspection.
