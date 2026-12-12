# 7. Deployment view

Where the containers run and how they are configured. Diagrams: [C4 deployment](../03-c4-model/05-deployment.md).

## Infrastructure

- **Local:** `docker-compose.yml` runs PostgreSQL 17, Redis 7, the Ledger API (built from `backend/Dockerfile`)
  and the Web UI (built into nginx from `frontend/Dockerfile`). All ports bind to 127.0.0.1.
- **Hosted:** `render.yaml` is a Render Blueprint: the API as a Docker web service, a Key Value instance as the
  Catalog Cache (private network only), and the UI as a static site with security headers. PostgreSQL is on
  Neon. `frontend/vercel.json` also allows hosting the UI on Vercel.

## Environments

| Environment | How it is reached |
|-------------|-------------------|
| Local (Docker Compose) | UI `http://localhost:3000`, API `http://localhost:8080`, API docs `/swagger` (Swagger UI) and `/scalar` |
| Local development | `dotnet run` (API on 8080) and `npm run dev` (UI on 5173) with the compose databases |
| Tests | Testcontainers starts its own PostgreSQL and Redis per test run |
| Hosted (live demo, deployed 2026-12-12) | UI `https://fee-ledger-web-4dq0.onrender.com`, API `https://fee-ledger-api-4dq0.onrender.com` (Render, Singapore), database on Neon (Singapore) |

## Build and run

| Task | Command (from the README) |
|------|---------------------------|
| Run everything | `docker compose up --build` |
| Backend tests | `cd backend && dotnet test --solution Ledger.slnx` |
| Frontend tests | `cd frontend && npm ci && npm test` |
| End-to-end tests | `cd frontend && npm run e2e` (app running) |
| Load test | `node loadtest/load-test.mjs` |

The API applies database migrations when it starts.

## Configuration

| Environment variable | Purpose | Required |
|----------------------|---------|----------|
| `ConnectionStrings__Postgres` or `DATABASE_URL` | PostgreSQL connection (URL form is converted; TLS required for hosted hosts) | Yes, one of them |
| `ConnectionStrings__Redis` or `REDIS_URL` | Redis connection; without it the API runs uncached | No |
| `Cors__AllowedOrigins` | The UI's origins, comma-separated | Yes when the UI is on another origin |
| `PORT` | Port to listen on (default 8080) | No |
| `Idempotency__PurgeIntervalMinutes` | Purge interval (default 60, 0 turns it off) | No |
| `VITE_API_BASE_URL` | The API's address, built into the UI | Yes for a static build |
| `API_BASE_URL` | The API's address, written into `config.js` when the UI container starts | No (Docker image only) |

**Evidence:** `docker-compose.yml`, `render.yaml`, `.env.example`, `backend/src/Ledger.Api/Infrastructure/LedgerSettings.cs`,
`frontend/docker-entrypoint.d/40-app-config.sh`
