Opportunity activity timezone correction, 1 November 2026

Activity creation converts the entered company-local due time to UTC before persistence. The Opportunity activity table now converts that stored UTC instant back to the configured company timezone and labels the column with that timezone. This also works when the browser timezone differs from the company timezone. The stored timestamp and calendar-day semantics of the expected closing date are unchanged.

Runtime validation must verify normal Stage and internal Note/FollowUp forms, fresh reload, version/audit changes, and PostgreSQL timestamps. Audit artifacts record the deployment and final result; the UI build by itself does not close QA058/059.
