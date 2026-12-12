# 4. Solution strategy

The few ideas that make the ledger correct, and where each is decided.

| Goal or problem | Approach | Decision |
|-----------------|----------|----------|
| Technology | .NET 10 Minimal API, EF Core 10 with Npgsql, PostgreSQL 17, Redis 7, React 19 + Vite | [ADR-0002](../04-adr/0002-use-one-minimal-api-project-with-pure-domain-rules.md) |
| Decomposition | Client/server: a static SPA and one API process; inside the API, endpoint groups plus pure `Domain/` rules | [ADR-0002](../04-adr/0002-use-one-minimal-api-project-with-pure-domain-rules.md) |
| No overpayment, no payment and reversal at once for a student | Lock the student's row in the transaction, re-read the due, then write | [ADR-0004](../04-adr/0004-serialize-a-students-money-changes-with-a-row-lock.md) |
| Gap-free, unique receipts per branch | A per-branch counter row incremented in the payment's transaction | [ADR-0003](../04-adr/0003-number-receipts-from-a-per-branch-counter-row.md) |
| Double clicks and retries | UI lock plus an `Idempotency-Key` stored in the same transaction | [ADR-0005](../04-adr/0005-keep-idempotency-keys-in-postgresql.md) |
| A last line of defence | CHECK constraints, unique indexes and triggers that refuse edits to payments and reversals | [ADR-0004](../04-adr/0004-serialize-a-students-money-changes-with-a-row-lock.md) |
| Use Redis without risking the money | Cache only the catalog, under a version token; fall back to PostgreSQL | [ADR-0006](../04-adr/0006-cache-only-the-catalog-in-redis.md) |
| Bangladesh time | Store UTC; compute Dhaka days with an injected `TimeProvider`; format in Asia/Dhaka in the UI | §8 [Time](08-crosscutting-concepts.md#time-and-the-bangladesh-day) |
| Rounding | `decimal` with `MidpointRounding.AwayFromZero` on the total; largest-remainder split per course | §8 [Money](08-crosscutting-concepts.md#money-and-rounding) |
| Free hosting | Render Blueprint and Neon; local Docker Compose | [ADR-0007](../04-adr/0007-host-on-render-and-neon-free-plans.md) |

**Evidence:** `DECISIONS.md`, `backend/src/Ledger.Api/Features/PaymentEndpoints.cs`, `backend/src/Ledger.Api/Domain/`
