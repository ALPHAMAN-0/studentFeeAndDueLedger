# Student Fee & Due Ledger

A ledger for a training institute with several branches. Cashiers admit students into a program's
courses, take payments at any branch, reverse wrong payments, and see each branch's daily collection
and due report. Every amount is whole taka and every date and time is Bangladesh time (Asia/Dhaka).

| Part | Stack |
| --- | --- |
| Backend | C# on .NET 10 (LTS), ASP.NET Core Minimal API, EF Core 10 with Npgsql |
| Database | PostgreSQL 17 |
| Cache | Redis 7 (only the branch and program catalog; see [DECISIONS.md](DECISIONS.md#what-is-in-redis-and-why)) |
| Frontend | React 19, TypeScript, Vite 8, React Router 7, TanStack Query 5 |
| Tests | xUnit v3, Testcontainers (real PostgreSQL and Redis), WebApplicationFactory, AwesomeAssertions, FakeTimeProvider; Vitest 5 and React Testing Library |

## Live demo

| What | Address |
| --- | --- |
| The app (UI) | https://fee-ledger-web-4dq0.onrender.com |
| API health | https://fee-ledger-api-4dq0.onrender.com/health |
| API docs and testing (Swagger UI) | https://fee-ledger-api-4dq0.onrender.com/swagger |
| The same docs in Scalar | https://fee-ledger-api-4dq0.onrender.com/scalar |

It runs on free plans (Render in Singapore, Neon PostgreSQL in Singapore). The API sleeps after 15 idle
minutes, so **the first request after a quiet spell takes up to a minute**; after that it answers in a few
hundred milliseconds. The live data is demo data from `scripts/seed-demo.mjs` (see [Demo data](#demo-data)):
3 branches, 3 programs and 18 students with common Bangladeshi names and made-up mobile numbers.

- [docs/api.md](docs/api.md): the API contract (every endpoint, field, status code and error code)
- [DECISIONS.md](DECISIONS.md): assumptions, trade-offs, production changes, what is in Redis and why
- [AI_USAGE.md](AI_USAGE.md): which AI tools were used for what, and the mistakes they made
- [docs/](docs/): architecture (arc42, C4 diagrams), decision records and the requirements traceability matrix

## Run the app

You need **Docker Desktop** (or Docker Engine with Compose v2), running. Nothing else.

```bash
git clone https://github.com/ALPHAMAN-0/studentFeeAndDueLedger.git
cd studentFeeAndDueLedger
docker compose up --build
```

The first build takes a few minutes. When the log shows `Now listening on: http://[::]:8080`:

| What | Where |
| --- | --- |
| The app (UI) | http://localhost:3000 |
| The API | http://localhost:8080 |
| API docs: try every endpoint in the browser (Swagger UI) | http://localhost:8080/swagger |
| The same docs in Scalar | http://localhost:8080/scalar |
| The OpenAPI document | http://localhost:8080/openapi/v1.json |
| Health check | http://localhost:8080/health |

The database schema is created automatically when the API starts. To stop, press Ctrl+C, or run
`docker compose down`. `docker compose down -v` also deletes the data.

Ports 3000, 8080, 5432 and 6379 must be free. Everything listens on 127.0.0.1 only.

### A first walk through the UI

Everything can be done from the UI; no Postman or database access is needed.

1. **Setup**: add a branch or two, then a program with its courses and fees. A course fee can be changed
   here later; students already admitted keep the fee they were admitted at.
2. Pick **your branch** in the menu (on a phone, at the top of the page). It is remembered, and payments
   are taken at it.
3. **Admission**: name, mobile, branch, program, the courses (each with its current fee), and a
   discount % (0 to 100, up to two decimals). After saving, the screen shows each course's fee, discount
   and payable as the server calculated them.
4. **Students**: everyone with their payable, paid and due; search by part of a name or mobile number.
   Open a student to take a payment (optionally with an earlier receive time) or reverse one.
5. **Daily collection**: a branch's payments and reversals for a Bangladesh day, with the totals and the net.
6. **Due report** (bonus): the due of the students admitted at a branch, by program.

### Demo data

To try the app with realistic data instead of an empty ledger, seed it once through the API:

```bash
node scripts/seed-demo.mjs                                   # the local API, http://localhost:8080
node scripts/seed-demo.mjs https://fee-ledger-api-4dq0.onrender.com   # or any other API address
```

It adds 3 branches, 3 programs (Web Development, Graphic Design, Digital Marketing), 18 students with
discounts from 0 to 20%, 27 payments over the last 12 days and 2 reversals, all through the public API, so
every total, discount and receipt number is the API's own. It needs Node 20+ and nothing else. It stops
without changing anything if the ledger already has a branch.

### Run the parts separately (for development)

```bash
docker compose up -d postgres redis                    # only the databases

cd backend && dotnet run --project src/Ledger.Api      # API on http://localhost:8080 (needs the .NET 10 SDK)

cd frontend && npm ci && npm run dev                   # UI on http://localhost:5173 (needs Node 20+)
```

The UI reads the API address from `VITE_API_BASE_URL` (see `frontend/.env.example`; the default is
`http://localhost:8080`). The API's development settings already allow the UI's origin in CORS.

### Settings (environment variables)

Nothing has to be set for a local run: `docker-compose.yml` sets it all. To point the app at another
database, Redis or API, set these environment variables:

| Variable | Read by | What it is | Value in docker compose |
| --- | --- | --- | --- |
| `ConnectionStrings__Postgres` or `DATABASE_URL` | API | PostgreSQL: an Npgsql connection string, or a `postgres://user:password@host:5432/database` URL | `Host=postgres;Database=ledger;Username=ledger` |
| `ConnectionStrings__Redis` or `REDIS_URL` | API | Redis: `host:6379`, or a `redis://` / `rediss://` URL | `redis:6379` |
| `Cors__AllowedOrigins` | API | The UI's address or addresses, comma-separated | `http://localhost:3000,http://localhost:5173` |
| `PORT` | API | The port to listen on; 8080 when not set | not set |
| `VITE_API_BASE_URL` | UI (`npm run dev` and `npm run build`) | The API's address | `http://localhost:8080` |
| `API_BASE_URL` | UI Docker image, when the container starts (no rebuild) | The API's address | `http://localhost:8080` |

For example, the API against another database and Redis:

```bash
cd backend
ConnectionStrings__Postgres="Host=<host>;Database=<database>;Username=<user>;Password=<password>" \
ConnectionStrings__Redis="<host>:6379" \
dotnet run --project src/Ledger.Api
```

## Run the tests

### Backend: 208 tests

Needs the **.NET 10 SDK** and **Docker running**. The integration tests start their own PostgreSQL 17
and Redis 7 containers through Testcontainers; they do not use the compose databases.

```bash
cd backend
dotnet test --solution Ledger.slnx
```

- **91 unit tests**: the discount split and half-up rounding (the brief's 87.5 → 88, and 86.5 → 87, which banker's
  rounding gets wrong), discount % validation, receipt number layout, mobile numbers, the Dhaka day
  boundary (18:00 UTC), and the conversion of hosting URLs to connection strings.
- **117 integration tests** run the real API (two instances where it matters) against real PostgreSQL and
  Redis. They cover every endpoint and status code, the fee snapshot after a fee change, `422` above the
  due, `409` for a second reversal, idempotent replays, reports on the Dhaka day boundary, the API
  working while Redis is down, and database triggers that refuse any change to a payment or reversal.
  Ten of them check the API documentation: Swagger UI is served, every operation, parameter and request
  field is described, and every example request body is accepted by the real API.
- **Concurrency tests**: 40 parallel payments of 1,000 against a due of 25,000 sent to two app instances
  give exactly 25 payments, receipt numbers 1 to 25 with no gap or duplicate, and 15 × `422`. Ten parallel
  reversals of one payment give one `201` and nine `409`.

Coverage: run `dotnet test --solution Ledger.slnx -- --coverage --coverage-output-format cobertura`.
The last run covered 87.9% of the hand-written backend lines (82.7% of all lines, generated code included).

### Frontend: 99 tests

```bash
cd frontend
npm ci
npm test               # or: npm run test:coverage
npm run typecheck
```

The tests cover every page: validation messages, Bangladesh time formatting, the payment button locking
while a request runs, one Idempotency-Key per submission, and friendly messages for every API error and
for the server being down. They run under a non-Dhaka time zone to prove the UI does not depend on the
browser's zone.

### End-to-end tests: 2 tests in a real browser

They drive the real UI against the real API, PostgreSQL and Redis, so start the app first:

```bash
docker compose up --build -d                     # from the repository root
cd frontend && npm ci
npx playwright install chromium                  # once, downloads the browser
npm run e2e
```

To run them against the live site instead: `E2E_BASE_URL=https://fee-ledger-web-4dq0.onrender.com npx playwright test --timeout 90000`.
This adds a branch, a program and a student named "E2E …" to the live data each time.

The first test sets up a branch and a program, admits a student at 15%, double-clicks a payment (one is
saved, receipt `…0000001`), tries to pay more than the due, reverses the payment, and checks the day's
collection report. The second blocks the API and checks that the page shows a plain message, not a blank
screen. The browser runs in New York time, to prove the UI shows Bangladesh time regardless.

### Load test (bonus)

A Node script with no dependencies. It runs concurrent payments, double clicks (the same Idempotency-Key
sent twice at the same moment), over-the-due payments and reversals, then checks the ledger's rules:

```bash
docker compose up --build -d        # or any running API
node loadtest/load-test.mjs         # options: --api URL --students 200 --concurrency 50 --duration 30
```

Result on an Apple M2 laptop (8 cores, 16 GB), with the whole stack in Docker Desktop, on 12 December 2026:

| Operation | Requests | Status codes | p50 | p95 | p99 | Max |
| --- | ---: | --- | ---: | ---: | ---: | ---: |
| Payment | 37,110 | 201 × 37,110 | 24 ms | 144 ms | 241 ms | 592 ms |
| Payment above the due | 1,816 | 422 × 1,816 | 3 ms | 51 ms | 149 ms | 525 ms |
| Reversal | 3,224 | 201 × 3,224 | 5 ms | 58 ms | 143 ms | 310 ms |

- **42,150 requests in 30 seconds, about 1,400 requests a second**, from 50 concurrent workers.
- 33,482 payments were saved. All 3,628 double clicks were answered with the first payment (a replay), so
  no duplicate was saved.
- Checked after the run: no student paid more than the payable; every student's paid equals the sum of
  their payments that were not reversed; each branch's receipts run from `…0000001` with no gap or
  duplicate (16,649 and 16,833 receipts); no 5xx response.

The brief's "hundreds of payments a minute" is about 5 a second. The bottleneck is one branch's receipt
counter row, which every payment at that branch locks until it commits.

## Project layout

```
backend/
  src/Ledger.Api/
    Domain/            rules with no I/O: discount split, rounding, receipt numbers, Dhaka time, mobile numbers
    Features/          the endpoints: catalog (branches, programs, courses), students, payments, reports
    Data/              EF Core model and migrations (with the SQL triggers and checks)
    Infrastructure/    errors, JSON, idempotency, Redis catalog cache, startup migration, settings
  tests/Ledger.Api.Tests/
    Unit/              rules, no database
    Integration/       the API against real PostgreSQL and Redis containers
frontend/
  src/pages/           Setup, Admission, Students, Student detail, Collections, Dues
  src/api/             typed API client (Idempotency-Key, friendly errors)
  src/lib/             Bangladesh time and taka formatting, submission lock
loadtest/              load-test.mjs
scripts/               seed-demo.mjs: fills an empty ledger with demo data through the API
docs/                  API contract, architecture, decision records, traceability
docker-compose.yml     the whole app for local use
render.yaml            free hosting on Render (API, Redis-compatible cache, UI)
```

## Deploy for free

The repository has a Render Blueprint (`render.yaml`) for the API (Docker), a Redis-compatible Key Value
cache and the UI (static site), all on Render's free plans. PostgreSQL runs on **Neon**'s free plan, which
does not expire.

1. **Neon** (neon.tech): create a project, then copy its connection string **with connection pooling
   turned off** (the host must not contain `-pooler`). The API takes a PostgreSQL advisory lock while it
   migrates the schema, and that lock needs a direct connection.
2. **Render** (render.com): New → Blueprint → pick this repository. Render asks for:
   - `DATABASE_URL`: the Neon connection string from step 1
   - `Cors__AllowedOrigins`: the UI's address, for example `https://fee-ledger-web.onrender.com`
   - `VITE_API_BASE_URL`: the API's address, for example `https://fee-ledger-api.onrender.com`

   The cache's address (`REDIS_URL`) is filled in by the Blueprint itself.
3. Open the UI's address. A free Render service sleeps after 15 idle minutes, so the first request after
   that takes up to a minute.

The service names in `render.yaml` decide the two addresses. If Render adds a suffix because a name is
taken, put the real addresses in the two settings and redeploy. (The live demo above got the suffix `-4dq0`.)

The same steps work from a terminal with the official CLIs (`neonctl` and `render`): `neonctl projects create`,
`neonctl connection-string --pooled false`, then `render ea blueprints create --repo <this repository>` and
`render ea blueprints approve <id>`, which reads the three settings from a JSON file or standard input.
