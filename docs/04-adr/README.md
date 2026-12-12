# Architecture Decision Records

This folder records the significant technical decisions of the Student Fee & Due Ledger in the
[MADR](https://adr.github.io/madr/) format: one file per decision, numbered, never deleted.

| ADR | Title | Status | Date |
|-----|-------|--------|------|
| [0001](0001-use-markdown-architectural-decision-records.md) | Use Markdown Architectural Decision Records | accepted | 2026-12-12 |
| [0002](0002-use-one-minimal-api-project-with-pure-domain-rules.md) | Use one ASP.NET Core Minimal API project, with the money and time rules kept free of I/O | accepted | 2026-12-12 |
| [0003](0003-number-receipts-from-a-per-branch-counter-row.md) | Number receipts from a per-branch counter row inside the payment's transaction | accepted | 2026-12-12 |
| [0004](0004-serialize-a-students-money-changes-with-a-row-lock.md) | Serialize a student's payments and reversals with a PostgreSQL row lock | accepted | 2026-12-12 |
| [0005](0005-keep-idempotency-keys-in-postgresql.md) | Keep Idempotency-Key records in PostgreSQL, in the same transaction as the change | accepted | 2026-12-12 |
| [0006](0006-cache-only-the-catalog-in-redis.md) | Cache only the catalog in Redis, under a version token | accepted | 2026-12-12 |
| [0007](0007-host-on-render-and-neon-free-plans.md) | Host on Render's free plans, with PostgreSQL on Neon | accepted | 2026-12-12 |

## Adding a decision

1. Copy [template.md](template.md) to the next free number: `NNNN-short-title.md`.
2. Fill it in with `status: proposed` and open a pull request with the code change.
3. Set `status: accepted` when the pull request is merged, and add a row to this table and to
   [arc42 §9](../02-arc42/09-architecture-decisions.md).
4. To change an accepted decision, write a new ADR and set the old one to
   `superseded by ADR-NNNN`. Do not edit the old ADR's content.
