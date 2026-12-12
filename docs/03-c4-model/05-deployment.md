# C4 Deployment: where the Student Fee & Due Ledger runs

Two set-ups come from the repository: the free hosted one described by `render.yaml` and the README, and the
local one in `docker-compose.yml`, which is what the evaluators and the end-to-end tests run.

## Hosted (Render and Neon free plans)

```mermaid
flowchart TB
    browser["<b>Web browser</b><br/>[Deployment node: the cashier's computer]"]
    subgraph render ["Render [Deployment node: cloud platform, Singapore region]"]
        subgraph staticSite ["fee-ledger-web [Deployment node: static site with CDN]"]
            webI["<b>Web UI</b><br/>[Container: built React bundle]"]
        end
        subgraph apiService ["fee-ledger-api [Deployment node: Docker web service, free plan]"]
            apiI["<b>Ledger API</b><br/>[Container: .NET 10 on aspnet image]"]
        end
        subgraph kv ["fee-ledger-cache [Deployment node: Key Value, free plan, private network only]"]
            cacheI[("<b>Catalog Cache</b><br/>[Container: Redis-compatible]")]
        end
    end
    subgraph neon ["Neon [Deployment node: serverless PostgreSQL, free plan]"]
        dbI[("<b>Ledger Database</b><br/>[Container: PostgreSQL]")]
    end

    browser -->|"Downloads the UI<br/>[HTTPS]"| webI
    browser -->|"Calls the API from the UI, VITE_API_BASE_URL<br/>[JSON/HTTPS]"| apiI
    apiI -->|"Connects with DATABASE_URL, direct host<br/>[SQL over TLS]"| dbI
    apiI -->|"Connects with REDIS_URL<br/>[RESP, private network]"| cacheI

    classDef c4container fill:#438dd5,stroke:#2e6295,color:#ffffff
    classDef c4external fill:#999999,stroke:#6b6b6b,color:#ffffff
    class webI,apiI,cacheI,dbI c4container
    class browser c4external
    style render fill:none,stroke:#444444
    style staticSite fill:none,stroke:#444444
    style apiService fill:none,stroke:#444444
    style kv fill:none,stroke:#444444
    style neon fill:none,stroke:#444444
```

| Node | Runs | Configuration (names only) |
|------|------|----------------------------|
| `fee-ledger-web` static site | Web UI, built with `npm ci && npm run build` | `VITE_API_BASE_URL` at build time; security headers and SPA rewrite in `render.yaml` |
| `fee-ledger-api` Docker service | Ledger API from `backend/Dockerfile`, health check `/health` | `DATABASE_URL`, `REDIS_URL` (from the Key Value service), `Cors__AllowedOrigins`, `PORT` |
| `fee-ledger-cache` Key Value | Catalog Cache, `allkeys-lru`, no outside access | — |
| Neon project | Ledger Database | Its connection string with pooling off goes into `DATABASE_URL` |

A free Render service sleeps after 15 idle minutes; Neon suspends its compute when idle. The API closes idle
database connections after 60 seconds so none is stale when Neon wakes.

## Local (Docker Compose)

```mermaid
flowchart TB
    subgraph machine ["Developer or evaluator machine [Deployment node: Docker Compose, 127.0.0.1 only]"]
        webL["<b>Web UI</b><br/>[Container: nginx serving the built bundle, port 3000]"]
        apiL["<b>Ledger API</b><br/>[Container: .NET 10, port 8080]"]
        dbL[("<b>Ledger Database</b><br/>[Container: postgres:17-alpine, port 5432]")]
        cacheL[("<b>Catalog Cache</b><br/>[Container: redis:7-alpine, port 6379]")]
    end
    webL -.->|"Browser calls API_BASE_URL<br/>[JSON/HTTP]"| apiL
    apiL -->|"ConnectionStrings__Postgres<br/>[SQL/TCP]"| dbL
    apiL -->|"ConnectionStrings__Redis<br/>[RESP/TCP]"| cacheL

    classDef c4container fill:#438dd5,stroke:#2e6295,color:#ffffff
    class webL,apiL,dbL,cacheL c4container
    style machine fill:none,stroke:#444444
```

The dotted arrow is made by the browser, which loads the UI from port 3000 and calls the API on port 8080.

**Evidence:** `render.yaml`, `docker-compose.yml`, `backend/Dockerfile`, `frontend/Dockerfile`,
`frontend/nginx.conf`, `frontend/docker-entrypoint.d/40-app-config.sh`, `.env.example`
