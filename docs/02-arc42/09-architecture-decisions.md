# 9. Architecture decisions

The significant decisions, each recorded as an ADR in [04-adr](../04-adr/README.md).

| ADR | Title | Status | Date |
|-----|-------|--------|------|
| [0001](../04-adr/0001-use-markdown-architectural-decision-records.md) | Use Markdown Architectural Decision Records | accepted | 2026-12-12 |
| [0002](../04-adr/0002-use-one-minimal-api-project-with-pure-domain-rules.md) | Use one ASP.NET Core Minimal API project, with the money and time rules kept free of I/O | accepted | 2026-12-12 |
| [0003](../04-adr/0003-number-receipts-from-a-per-branch-counter-row.md) | Number receipts from a per-branch counter row inside the payment's transaction | accepted | 2026-12-12 |
| [0004](../04-adr/0004-serialize-a-students-money-changes-with-a-row-lock.md) | Serialize a student's payments and reversals with a PostgreSQL row lock | accepted | 2026-12-12 |
| [0005](../04-adr/0005-keep-idempotency-keys-in-postgresql.md) | Keep Idempotency-Key records in PostgreSQL, in the same transaction as the change | accepted | 2026-12-12 |
| [0006](../04-adr/0006-cache-only-the-catalog-in-redis.md) | Cache only the catalog in Redis, under a version token | accepted | 2026-12-12 |
| [0007](../04-adr/0007-host-on-render-and-neon-free-plans.md) | Host on Render's free plans, with PostgreSQL on Neon | accepted | 2026-12-12 |

**Evidence:** `docs/04-adr/`
