# arc42: Student Fee & Due Ledger

The Student Fee & Due Ledger records what each student of a multi-branch training institute owes and pays.
A React single-page app (the Web UI) calls an ASP.NET Core Minimal API (the Ledger API), which keeps every
taka in PostgreSQL (the Ledger Database) and caches only the branch and program lists in Redis (the Catalog
Cache). Money rules are enforced twice: in the API, under a row lock, and in the database, by checks and
triggers.

| § | Section | Summary |
|---|---------|---------|
| 1 | [Introduction and goals](01-introduction-and-goals.md) | Admissions, payments, reversals and branch reports; correctness of money first |
| 2 | [Architecture constraints](02-architecture-constraints.md) | Stack fixed by the brief: C#/.NET, PostgreSQL, Redis, a web UI; whole taka; Asia/Dhaka |
| 3 | [Context and scope](03-context-and-scope.md) | Cashiers and an admin in a browser; no outside systems at run time |
| 4 | [Solution strategy](04-solution-strategy.md) | Row locks, a counter row for receipts, idempotency keys and DB triggers |
| 5 | [Building block view](05-building-block-view.md) | Four containers; endpoint groups, domain rules and infrastructure inside the API |
| 6 | [Runtime view](06-runtime-view.md) | Taking a payment, a double click, the catalog with Redis down |
| 7 | [Deployment view](07-deployment-view.md) | Docker Compose locally; Render and Neon free plans when hosted |
| 8 | [Crosscutting concepts](08-crosscutting-concepts.md) | Transactions, validation, errors, Dhaka time, caching, testing |
| 9 | [Architecture decisions](09-architecture-decisions.md) | Seven ADRs |
| 10 | [Quality requirements](10-quality-requirements.md) | Scenarios with the tests and load-test figures that measure them |
| 11 | [Risks and technical debt](11-risks-and-technical-debt.md) | No login, unlimited backdating, migrations at start-up, single owner role |
| 12 | [Glossary](12-glossary.md) | Due, payable, receipt number, reversal, Dhaka day and the acronyms |

**Quick tour:** read §1, §3, §4 and §5 for a 10-minute overview.
