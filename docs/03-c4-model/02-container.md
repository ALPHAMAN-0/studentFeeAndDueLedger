# C4 Level 2: Container, Student Fee & Due Ledger

The four runnable parts of the ledger and how they talk. The money lives only in the Ledger Database; the
Catalog Cache is an optional speed-up.

```mermaid
flowchart TB
    cashier(["<b>Cashier</b><br/>[Person]"])
    admin(["<b>Institute Admin</b><br/>[Person]"])
    subgraph boundary ["Student Fee & Due Ledger [Software System]"]
        web["<b>Web UI</b><br/>[Container: React 19 single-page app, TypeScript, Vite]<br/>Screens for setup, admission, students, payments and reports"]
        api["<b>Ledger API</b><br/>[Container: ASP.NET Core 10 Minimal API]<br/>Validates input, enforces the money rules, serves JSON"]
        db[("<b>Ledger Database</b><br/>[Container: PostgreSQL 17]<br/>Branches, programs, students, payments, reversals, receipt counters, idempotency keys")]
        cache[("<b>Catalog Cache</b><br/>[Container: Redis 7]<br/>Cached branch and program lists only")]
    end

    cashier -->|"Uses<br/>[HTTPS]"| web
    admin -->|"Uses<br/>[HTTPS]"| web
    web -->|"Calls, with an Idempotency-Key on every change<br/>[JSON/HTTPS, CORS]"| api
    api -->|"Reads and writes in transactions with row locks<br/>[SQL via EF Core and Npgsql]"| db
    api -->|"Reads and writes the catalog, falls back to the database when down<br/>[RESP/TCP via StackExchange.Redis]"| cache

    classDef c4person fill:#08427b,stroke:#052e56,color:#ffffff
    classDef c4system fill:#1168bd,stroke:#0b4884,color:#ffffff
    classDef c4container fill:#438dd5,stroke:#2e6295,color:#ffffff
    classDef c4component fill:#85bbf0,stroke:#5d82a8,color:#000000
    classDef c4external fill:#999999,stroke:#6b6b6b,color:#ffffff
    class cashier,admin c4person
    class web,api,db,cache c4container
    style boundary fill:none,stroke:#444444,stroke-dasharray:5 5
```

## Elements

| Element | Type | Technology | Responsibility |
|---------|------|------------|----------------|
| Web UI | Container | React 19, TypeScript, Vite 8, React Router 7, TanStack Query 5; served by nginx or a static host | Every screen of the app; shows all times in Bangladesh time; turns every error into a plain message |
| Ledger API | Container | C# on .NET 10, ASP.NET Core Minimal API, EF Core 10 | The 13 endpoints in [api.md](../api.md) (the brief's 11, the due report, health); fee and discount rules, payments, reversals, receipts, reports; applies migrations at start-up |
| Ledger Database | Container | PostgreSQL 17 | The system of record. Triggers and checks refuse overpayment and any change to a payment or reversal |
| Catalog Cache | Container | Redis 7 | Branch and program lists under a version token ([ADR-0006](../04-adr/0006-cache-only-the-catalog-in-redis.md)) |

## Relationships

| From | To | Description | Protocol / technology |
|------|----|-------------|-----------------------|
| Cashier, Institute Admin | Web UI | Use the app | HTTPS |
| Web UI | Ledger API | Calls the REST API; sends an Idempotency-Key with each admission, payment and reversal | JSON over HTTPS; the API allows the UI's origin in CORS |
| Ledger API | Ledger Database | Reads and writes; locks the student's row for payments and reversals | SQL through EF Core and Npgsql, TLS when hosted |
| Ledger API | Catalog Cache | Gets and sets the catalog; on any Redis error reads the database instead | RESP over TCP (TLS with `rediss://`) through StackExchange.Redis |

**Evidence:** `docker-compose.yml`, `render.yaml`, `backend/src/Ledger.Api/LedgerApi.cs`, `frontend/src/api/client.ts`
