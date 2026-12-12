# 3. Context and scope

Who and what the ledger talks to, and where its responsibility ends.

## Business context

| Actor / partner | What it sends to the system | What it gets back |
|-----------------|-----------------------------|-------------------|
| Cashier | Admissions, payments (amount, optional received time), reversals with a reason, report requests | Student accounts with due, receipt numbers, the daily collection, the due report, plain error messages |
| Institute Admin | New branches, programs with courses and fees, fee changes | The catalog with current fees and branch codes |

## Technical context

| Interface | Protocol / format | Channel |
|-----------|-------------------|---------|
| Web UI to Ledger API | REST, JSON, RFC 9457 problem details, `Idempotency-Key` header | HTTPS (HTTP locally); address from `VITE_API_BASE_URL` or `API_BASE_URL`; origin allowed by `Cors__AllowedOrigins` |
| Ledger API to Ledger Database | SQL | TCP, TLS when hosted; `DATABASE_URL` or `ConnectionStrings__Postgres` |
| Ledger API to Catalog Cache | RESP | TCP (TLS with `rediss://`); `REDIS_URL` or `ConnectionStrings__Redis` |
| Health check | `GET /health`, JSON | HTTP, used by Render and Docker |

Diagram: [C4 Level 1: System Context](../03-c4-model/01-system-context.md)

## Scope

**Inside:** the catalog, admissions with fee snapshots, payments, reversals, receipt numbering, student
balances, the daily collection and due reports, the UI for all of it.

**Outside, or not done:** sign-in and roles (the brief has none; the branch is a dropdown), printing receipts,
SMS or email, online payment, editing or deleting
students, adding courses to an existing program.

**Evidence:** `docs/api.md`, `frontend/src/pages/`, `backend/src/Ledger.Api/Infrastructure/LedgerSettings.cs`
