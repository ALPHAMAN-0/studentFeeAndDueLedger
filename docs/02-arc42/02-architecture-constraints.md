# 2. Architecture constraints

What the design had to accept rather than choose.

## Technical

| Constraint | Background / evidence |
|------------|-----------------------|
| Backend in C# on .NET 10 (LTS) | Required stack; .NET 8 left support in November 2026. `backend/src/Ledger.Api/Ledger.Api.csproj` targets `net10.0` |
| PostgreSQL as the database | Required stack; PostgreSQL 17 in `docker-compose.yml` and the tests |
| Redis must be used | Required stack; what to keep in it was left open (see [ADR-0006](../04-adr/0006-cache-only-the-catalog-in-redis.md)) |
| A web frontend | React 19 with TypeScript and Vite 8 (`frontend/package.json`) |
| Money is whole taka | No paisa: amounts are integers; `discountPercent` has at most two decimals |
| Bangladesh time (Asia/Dhaka, UTC+6, no DST) | A day is Dhaka midnight to midnight whatever the server's zone |
| Several API instances in production | Locks must work across processes, so they live in PostgreSQL |
| Runs from the README with Docker | `docker compose up --build` starts everything; migrations run at start-up |

## Organisational

| Constraint | Background / evidence |
|------------|-----------------------|
| An assignment with a fixed deadline | The brief (kept private, not in the repository) is referred to in `DECISIONS.md` and `AI_USAGE.md` |
| Required deliverables | `backend/`, `frontend/`, `README.md`, `DECISIONS.md`, `AI_USAGE.md`, and an incremental commit history |
| Free hosting only | `render.yaml` uses free plans; PostgreSQL on Neon's free plan |

## Conventions

| Constraint | Background / evidence |
|------------|-----------------------|
| The 11 endpoint paths and field names of the brief | `docs/api.md` keeps them exactly |
| Errors as RFC 9457 problem details with `detail`, `code`, `errors` | `backend/src/Ledger.Api/Infrastructure/Http/ApiProblems.cs` |
| Field-error keys like `courses[1].fee` | The UI places each message under its input |
| snake_case tables and columns | `UseSnakeCaseNamingConvention()` in `LedgerDbContext.cs` |
| Test-first commits: a `test:` commit fails before its `feat:` or `fix:` | `git log` |
| Conventional commit prefixes (`feat:`, `fix:`, `test:`, `docs:`, `chore:`) | `git log` |
