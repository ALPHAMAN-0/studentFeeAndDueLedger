# C4 Level 3: Component, inside the Ledger API and the Web UI

The main parts inside the two containers that have code. No component diagram for the Ledger Database or the
Catalog Cache: they are off-the-shelf PostgreSQL and Redis; their tables and keys are in [Code](04-code.md)
and [ADR-0006](../04-adr/0006-cache-only-the-catalog-in-redis.md).

## Ledger API

```mermaid
flowchart TB
    web["<b>Web UI</b><br/>[Container: React 19]"]
    subgraph apiBoundary ["Ledger API [Container]"]
        errors["<b>Error Handling</b><br/>[Component: exception handler, problem details]<br/>Turns every failure into a plain-language problem response"]
        catalog["<b>Catalog Endpoints</b><br/>[Component: Minimal API]<br/>Branches, programs, fee changes"]
        students["<b>Student Endpoints</b><br/>[Component: Minimal API]<br/>Admission, student list, student account"]
        payments["<b>Payment Endpoints</b><br/>[Component: Minimal API]<br/>Payments and reversals under the student's row lock"]
        reports["<b>Report Endpoints</b><br/>[Component: Minimal API]<br/>Daily collection, due report, health"]
        domain["<b>Domain Rules</b><br/>[Component: C#, no I/O]<br/>Discount split, half-up rounding, receipt numbers, Dhaka day, mobile numbers"]
        idem["<b>Idempotency Guard</b><br/>[Component: C#]<br/>Claims an Idempotency-Key in the request's transaction, replays responses"]
        purge["<b>Idempotency Purge Job</b><br/>[Component: hosted service]<br/>Deletes keys older than 24 hours, hourly"]
        cacheClient["<b>Catalog Cache Client</b><br/>[Component: StackExchange.Redis]<br/>Versioned catalog entries, falls back to the database"]
        dbctx["<b>Ledger DbContext</b><br/>[Component: EF Core 10, Npgsql]<br/>Entities, migrations, SQL triggers and checks"]
        migrator["<b>Database Migrator</b><br/>[Component: C#]<br/>Applies migrations at start-up under an advisory lock"]
    end
    db[("<b>Ledger Database</b><br/>[Container: PostgreSQL 17]")]
    cache[("<b>Catalog Cache</b><br/>[Container: Redis 7]")]

    web -->|"Calls<br/>[JSON/HTTPS]"| catalog
    web -->|"Calls<br/>[JSON/HTTPS]"| students
    web -->|"Calls<br/>[JSON/HTTPS]"| payments
    web -->|"Calls<br/>[JSON/HTTPS]"| reports
    students -->|"Computes fees and discounts with"| domain
    payments -->|"Formats receipts and reads times with"| domain
    reports -->|"Finds the Dhaka day with"| domain
    students -->|"Guards admissions with"| idem
    payments -->|"Guards payments and reversals with"| idem
    catalog -->|"Reads and invalidates the catalog through"| cacheClient
    catalog -->|"Persists through"| dbctx
    students -->|"Persists through"| dbctx
    payments -->|"Persists and locks rows through"| dbctx
    reports -->|"Queries through"| dbctx
    idem -->|"Stores keys through"| dbctx
    purge -->|"Deletes old keys through"| dbctx
    migrator -->|"Migrates through"| dbctx
    dbctx -->|"Reads and writes<br/>[SQL/TCP]"| db
    cacheClient -->|"GET and SET<br/>[RESP/TCP]"| cache

    classDef c4container fill:#438dd5,stroke:#2e6295,color:#ffffff
    classDef c4component fill:#85bbf0,stroke:#5d82a8,color:#000000
    class web,db,cache c4container
    class errors,catalog,students,payments,reports,domain,idem,purge,cacheClient,dbctx,migrator c4component
    style apiBoundary fill:none,stroke:#444444,stroke-dasharray:5 5
```

Error Handling wraps every endpoint, so it has no arrow of its own.

### Elements

| Element | Type | Source path | Responsibility |
|---------|------|-------------|----------------|
| Catalog Endpoints | Component | `backend/src/Ledger.Api/Features/CatalogEndpoints.cs` | `POST/GET /branches`, `POST/GET /programs`, `PATCH /courses/{id}`; branch codes and receipt counters |
| Student Endpoints | Component | `backend/src/Ledger.Api/Features/StudentEndpoints.cs` | `POST /students` (fee snapshot), `GET /students` (search, limit), `GET /students/{id}` |
| Payment Endpoints | Component | `backend/src/Ledger.Api/Features/PaymentEndpoints.cs` | `POST /students/{id}/payments`, `POST /payments/{id}/reversal`: lock, due check, receipt number |
| Report Endpoints | Component | `backend/src/Ledger.Api/Features/ReportEndpoints.cs` | Collections by Dhaka day, the due report by program, `/health` |
| Domain Rules | Component | `backend/src/Ledger.Api/Domain/` | Pure rules with unit tests |
| Idempotency Guard | Component | `backend/src/Ledger.Api/Infrastructure/IdempotencyGuard.cs` | One change per Idempotency-Key; replay or `422` on reuse |
| Idempotency Purge Job | Component | `backend/src/Ledger.Api/Infrastructure/IdempotencyPurge.cs` | Keeps the key table bounded |
| Catalog Cache Client | Component | `backend/src/Ledger.Api/Infrastructure/Caching/CatalogCache.cs` | Redis connection, versioned catalog entries, fail-open to PostgreSQL |
| Ledger DbContext | Component | `backend/src/Ledger.Api/Data/` | EF Core model, snake_case tables, migrations with raw SQL triggers |
| Database Migrator | Component | `backend/src/Ledger.Api/Infrastructure/DatabaseMigrator.cs` | One instance migrates at a time |
| Error Handling | Component | `backend/src/Ledger.Api/Infrastructure/Http/` | RFC 9457 problem responses with `detail` and `code`; UTC "Z" JSON times |

### Relationships

| From | To | Description | Protocol / technology |
|------|----|-------------|-----------------------|
| Web UI | the four endpoint groups | REST calls | JSON over HTTPS |
| Student, Payment, Report Endpoints | Domain Rules | Call pure functions | In-process |
| Student, Payment Endpoints | Idempotency Guard | Claim the key first in the transaction | In-process, same database transaction |
| Catalog Endpoints | Catalog Cache Client | Read cached lists; set a new version after each change | In-process |
| All endpoints, Idempotency Guard, Purge Job, Migrator | Ledger DbContext | Persist and query | EF Core |
| Ledger DbContext | Ledger Database | SQL | Npgsql over TCP |
| Catalog Cache Client | Catalog Cache | GET, SET with expiry | RESP over TCP |

**Evidence:** `backend/src/Ledger.Api/LedgerApi.cs`, `backend/src/Ledger.Api/Features/`, `backend/src/Ledger.Api/Infrastructure/`

## Web UI

```mermaid
flowchart TB
    subgraph webBoundary ["Web UI [Container]"]
        shell["<b>App Shell</b><br/>[Component: React Router 7]<br/>Menu, routes, error boundary"]
        pages["<b>Pages</b><br/>[Component: React]<br/>Setup, Admission, Students, Student detail, Collections, Dues"]
        branch["<b>Branch Context</b><br/>[Component: React context]<br/>The cashier's branch, kept in localStorage"]
        submit["<b>Submission Key</b><br/>[Component: React hooks]<br/>One Idempotency-Key per submission, a lock against double clicks"]
        apiClient["<b>API Client</b><br/>[Component: fetch, TanStack Query]<br/>Typed calls, plain messages for every error"]
        format["<b>Formatting</b><br/>[Component: Intl]<br/>Bangladesh date and time, taka"]
    end
    api["<b>Ledger API</b><br/>[Container: ASP.NET Core 10]"]

    shell -->|"Renders"| pages
    pages -->|"Read the branch from"| branch
    pages -->|"Lock buttons and get keys from"| submit
    pages -->|"Load and save data with"| apiClient
    pages -->|"Show times and money with"| format
    apiClient -->|"Calls<br/>[JSON/HTTPS]"| api

    classDef c4container fill:#438dd5,stroke:#2e6295,color:#ffffff
    classDef c4component fill:#85bbf0,stroke:#5d82a8,color:#000000
    class api c4container
    class shell,pages,branch,submit,apiClient,format c4component
    style webBoundary fill:none,stroke:#444444,stroke-dasharray:5 5
```

### Elements

| Element | Type | Source path | Responsibility |
|---------|------|-------------|----------------|
| App Shell | Component | `frontend/src/App.tsx`, `frontend/src/main.tsx`, `frontend/src/components/ErrorBoundary.tsx` | Routes and menu; a render error shows a message, never a blank page |
| Pages | Component | `frontend/src/pages/` | One page per task |
| Branch Context | Component | `frontend/src/branch/BranchContext.tsx`, `frontend/src/components/BranchSelector.tsx` | The branch dropdown at the top; remembered by the browser |
| Submission Key | Component | `frontend/src/lib/useSubmissionKey.ts`, `frontend/src/lib/useLock.ts` | Same key on retry after an error, new key after success or an edit |
| API Client | Component | `frontend/src/api/` | Base URL from `config.js` or `VITE_API_BASE_URL`; maps problem responses and network failures to messages |
| Formatting | Component | `frontend/src/lib/format.ts` | Asia/Dhaka formatting regardless of the browser's zone |

### Relationships

| From | To | Description | Protocol / technology |
|------|----|-------------|-----------------------|
| Pages | Branch Context, Submission Key, Formatting | Use hooks and helpers | In-process |
| Pages | API Client | Queries and mutations | TanStack Query |
| API Client | Ledger API | REST calls with an Idempotency-Key on changes | JSON over HTTPS |

**Evidence:** `frontend/src/`
