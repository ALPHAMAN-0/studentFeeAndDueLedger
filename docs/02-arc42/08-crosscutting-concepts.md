# 8. Crosscutting concepts

Ideas that apply across the code.

## Domain model

Branches, programs with courses, students with a fee snapshot per course, payments, reversals, receipt
counters and idempotency records. See [C4 Level 4](../03-c4-model/04-code.md). (`backend/src/Ledger.Api/Data/Entities.cs`)

## Money and rounding

All amounts are whole taka in `long`/`bigint`; a fractional amount in JSON is refused as `400 invalid_json`.
The discount is `round_half_up(total fee × % ÷ 100)` in `decimal`, then split over the courses by the largest
remainder so the parts add up exactly. (`backend/src/Ledger.Api/Domain/DiscountCalculator.cs`)

## Time and the Bangladesh day

Instants are stored as UTC `timestamptz` and sent with a `Z`. A time without an offset is read as Dhaka time.
A report day runs from 18:00 UTC to 18:00 UTC. The clock is an injected `TimeProvider`, so tests can stand on
the boundary. The UI formats everything with `timeZone: 'Asia/Dhaka'`.
(`backend/src/Ledger.Api/Domain/BangladeshTime.cs`, `frontend/src/lib/format.ts`)

## Persistence and transactions

Every change is one transaction. Payments and reversals lock the student's row first; lock order is
idempotency key, student, receipt counter. The database refuses what the code must never do: checks on
totals, unique receipt sequences, one reversal per payment, triggers against edits and deletes.
(`backend/src/Ledger.Api/Features/`, `backend/src/Ledger.Api/Data/Migrations/`)

## Idempotency and double clicks

The UI locks the submit button while a request runs and sends one `Idempotency-Key` per submission. The API
claims the key in the request's transaction and replays the first response for a repeat.
(`frontend/src/lib/useSubmissionKey.ts`, `backend/src/Ledger.Api/Infrastructure/IdempotencyGuard.cs`)

## Input validation and error handling

Each endpoint validates its input and returns `400` with an `errors` object keyed by field. Every failure is an
RFC 9457 problem response with a plain-language `detail` and a stable `code`; an unexpected error is logged and
returns a generic `500`. The UI shows `detail` under the matching input, or "Cannot reach the server…" when the
request never arrives. An error boundary replaces a crashed page with a message.
(`backend/src/Ledger.Api/Infrastructure/Http/`, `frontend/src/api/client.ts`, `frontend/src/components/ErrorBoundary.tsx`)

## Caching

Only the catalog, under a version token, with a 5-minute expiry and a database fallback.
See [ADR-0006](../04-adr/0006-cache-only-the-catalog-in-redis.md).

## Security measures

No login (none in the brief). CORS allows only the configured origins, methods and headers. Request bodies are
capped at 64 KB; lists are limited; idempotency records expire. Responses carry `X-Content-Type-Options` and
`Referrer-Policy`; the hosted UI adds a Content-Security-Policy. Secrets come from environment variables only;
local PostgreSQL uses trust authentication bound to 127.0.0.1, so no password exists in the repository.
(`backend/src/Ledger.Api/LedgerApi.cs`, `render.yaml`, `frontend/nginx.conf`)

## Configuration

Settings come from environment variables (see [§7](07-deployment-view.md#configuration)); hosting-style
URLs (`postgres://`, `rediss://`) are converted to driver connection strings.
(`backend/src/Ledger.Api/Infrastructure/ConnectionUrls.cs`)

## Testing approach

Test-first commits. Unit tests for the rules; integration tests that run the real API (two instances where
it matters) against PostgreSQL and Redis containers; frontend component tests under a non-Dhaka time zone;
Playwright end-to-end tests; a load test that checks the ledger's rules afterwards.
(`backend/tests/Ledger.Api.Tests/`, `frontend/src/**/*.test.tsx`, `frontend/e2e/`, `loadtest/load-test.mjs`)

**Evidence:** the paths above
