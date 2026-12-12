# 11. Risks and technical debt

Real risks found in the code and configuration, highest first.

| ID | Risk or debt | Evidence | Impact | Suggested mitigation |
|----|--------------|----------|--------|----------------------|
| R-1 | No sign-in: anyone who can reach the UI or API can take or reverse payments, and records do not say who did | No auth middleware in `backend/src/Ledger.Api/LedgerApi.cs`; the branch is a dropdown | Fraud and mistakes cannot be traced to a person | Sign-in with roles; record the user on every payment and reversal (DECISIONS.md, production) |
| R-2 | Backdating `receivedAt` has no limit | `backend/src/Ledger.Api/Features/PaymentEndpoints.cs` rejects only the future | A payment can change a day whose cash was already counted | Limit to the same Dhaka day for cashiers; `recordedAt` already shows late entries |
| R-3 | No rate limiting | `LedgerApi.cs` | A script can fill a free 0.5 GB database or exhaust the free API instance | Rate limiting at the edge or with ASP.NET Core's rate limiter |
| R-4 | Migrations run at start-up with a session advisory lock | `backend/src/Ledger.Api/Infrastructure/DatabaseMigrator.cs` | Through a transaction pooler (Neon `-pooler`) the lock can leak and block the next start | Use the direct connection (README says so); move migrations to a deploy step |
| R-5 | The app connects as the table owner | `.env.example` has one `DATABASE_URL` | An owner can disable the immutability triggers | A separate app role with `SELECT, INSERT` only on payments and reversals |
| R-6 | No retry on transient database errors | `LedgerDbContext.Configure` has no execution strategy | A dropped connection fails one request with `500` | An execution strategy around each transaction (safe with idempotency keys) |
| R-7 | One counter row per branch serializes that branch's payments | [ADR-0003](../04-adr/0003-number-receipts-from-a-per-branch-counter-row.md) | Throughput per branch is bounded by commit latency | Accepted: measured well above the required rate |

**Evidence:** the paths above, `DECISIONS.md`
