---
status: accepted
date: 2026-12-12
decision-makers: project maintainers
---

# Host on Render's free plans, with PostgreSQL on Neon

## Context and Problem Statement

The app should be reachable online at no cost: an API in a Docker container, PostgreSQL, Redis and a static
UI. Which hosting gives all four for free without a credit-card trial that expires?

## Decision Drivers

* Free, and not deleted after a trial period
* Docker support for the .NET API
* As few accounts and manual steps as possible
* No secret ever committed

## Considered Options

* Render Blueprint (API, Key Value cache, static UI) with PostgreSQL on Neon
* Render for everything, including Render PostgreSQL
* Vercel for the UI, a container host for the API, Upstash for Redis, Neon for PostgreSQL

## Decision Outcome

Chosen option: "Render Blueprint with Neon", because one `render.yaml` creates the API, the cache and the UI,
and Neon's free PostgreSQL does not expire (inferred from the providers' published free plans at the time of
writing; Render's free PostgreSQL is deleted after a limited period). Secrets are entered in Render's
dashboard (`sync: false`), never in the repository.

### Consequences

* Good, because two accounts and one Blueprint are enough.
* Bad, because a free Render service sleeps after 15 idle minutes, so the first request after that is slow.
* Bad, because migrations take a session advisory lock, so `DATABASE_URL` must be Neon's direct connection,
  not its pooled one.

### Confirmation

`render.yaml` declares the three Render services; the API reads `DATABASE_URL`, `REDIS_URL` and
`Cors__AllowedOrigins` from the environment (`backend/src/Ledger.Api/Infrastructure/LedgerSettings.cs`).

## Pros and Cons of the Options

### Render for everything

* Good, because it is one provider.
* Bad, because the free PostgreSQL database expires (inferred), which would delete the ledger.

### Vercel, a container host, Upstash and Neon

* Good, because each is strong at its part; `frontend/vercel.json` keeps the UI deployable to Vercel.
* Bad, because it needs four accounts and the settings spread across them.

## More Information

Recorded on 2026-12-12 from `render.yaml`, `backend/Dockerfile`, `.env.example` and the README's
"Deploy for free" section.
