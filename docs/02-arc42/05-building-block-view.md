# 5. Building block view

The ledger's parts, from the containers down to the components inside the API and the UI.

## Level 1: the whole system

Four containers: the Web UI in the browser, the Ledger API, the Ledger Database and the Catalog Cache. The
diagram is [C4 Level 2](../03-c4-model/02-container.md).

| Building block | Responsibility | Source path |
|----------------|----------------|-------------|
| Web UI | Every screen; Bangladesh time; plain errors; one request per click | `frontend/src/` |
| Ledger API | REST endpoints, validation, money rules, transactions, reports | `backend/src/Ledger.Api/` |
| Ledger Database | System of record, with checks and triggers | `backend/src/Ledger.Api/Data/Migrations/` |
| Catalog Cache | Branch and program lists | `backend/src/Ledger.Api/Infrastructure/Caching/CatalogCache.cs` |

## Level 2: inside the Ledger API

See [Ledger API components](../03-c4-model/03-component.md#ledger-api).

| Building block | Responsibility | Source path |
|----------------|----------------|-------------|
| Catalog Endpoints | Branches, programs, fee changes | `backend/src/Ledger.Api/Features/CatalogEndpoints.cs` |
| Student Endpoints | Admission, list, account | `backend/src/Ledger.Api/Features/StudentEndpoints.cs` |
| Payment Endpoints | Payments and reversals | `backend/src/Ledger.Api/Features/PaymentEndpoints.cs` |
| Report Endpoints | Collections, dues, health | `backend/src/Ledger.Api/Features/ReportEndpoints.cs` |
| Domain Rules | Discount, rounding, receipt numbers, Dhaka time, mobile numbers | `backend/src/Ledger.Api/Domain/` |
| Idempotency Guard and Purge Job | One change per key; keys deleted after 24 hours | `backend/src/Ledger.Api/Infrastructure/IdempotencyGuard.cs`, `backend/src/Ledger.Api/Infrastructure/IdempotencyPurge.cs` |
| Catalog Cache Client | Versioned catalog entries, fail-open | `backend/src/Ledger.Api/Infrastructure/Caching/CatalogCache.cs` |
| Ledger DbContext | Model, migrations, SQL triggers | `backend/src/Ledger.Api/Data/` |
| Database Migrator | Start-up migrations under an advisory lock | `backend/src/Ledger.Api/Infrastructure/DatabaseMigrator.cs` |
| Error Handling | Problem details, JSON settings | `backend/src/Ledger.Api/Infrastructure/Http/` |
| Composition root | Services, middleware, CORS, headers | `backend/src/Ledger.Api/LedgerApi.cs`, `backend/src/Ledger.Api/Program.cs` |

## Level 2: inside the Web UI

See [Web UI components](../03-c4-model/03-component.md#web-ui).

| Building block | Responsibility | Source path |
|----------------|----------------|-------------|
| App Shell | Routes, menu, error boundary | `frontend/src/App.tsx`, `frontend/src/components/ErrorBoundary.tsx` |
| Pages | Setup, Admission, Students, Student detail, Collections, Dues | `frontend/src/pages/` |
| Branch Context | The cashier's branch | `frontend/src/branch/BranchContext.tsx` |
| Submission Key | Idempotency keys and the double-click lock | `frontend/src/lib/useSubmissionKey.ts`, `frontend/src/lib/useLock.ts` |
| API Client | Typed calls and error messages | `frontend/src/api/` |
| Formatting | Bangladesh time and taka | `frontend/src/lib/format.ts` |

## Important interfaces

- **The REST API** between the Web UI and the Ledger API, fully specified in [docs/api.md](../api.md).
- **`Domain/`** is called by the endpoints as plain static functions; it never calls back into I/O.

**Evidence:** `backend/src/Ledger.Api/`, `frontend/src/`
