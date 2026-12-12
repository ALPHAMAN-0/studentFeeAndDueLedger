# Student Fee & Due Ledger: documentation

A fee and due ledger for a multi-branch training institute: cashiers admit students, take and reverse payments,
and read branch reports. Built with an ASP.NET Core 10 API, PostgreSQL, Redis and a React 19 UI.

## The five pillars

| # | Pillar | What it answers | Start here |
|---|--------|-----------------|------------|
| 1 | Docs as Code | How these docs are written, reviewed and kept current | [01-docs-as-code](01-docs-as-code/README.md) |
| 2 | arc42 | The whole architecture, in 12 standard sections | [02-arc42](02-arc42/README.md) |
| 3 | C4 model | Architecture diagrams: context → containers → components → code | [03-c4-model](03-c4-model/README.md) |
| 4 | ADR (MADR) | Why each significant technical decision was made | [04-adr](04-adr/README.md) |
| 5 | RTM | Requirement → design → code → test, and the gaps | [05-rtm](05-rtm/README.md) |

## Where to start

| You are… | Read |
|----------|------|
| New to the project | [arc42 §1 Introduction](02-arc42/01-introduction-and-goals.md), then [C4 Level 1](03-c4-model/01-system-context.md) and [Level 2](03-c4-model/02-container.md) |
| About to change the code | [Docs as Code guide](01-docs-as-code/README.md) and [ADR index](04-adr/README.md) |
| Reviewing or testing | [Traceability matrix](05-rtm/README.md) |
| Running or deploying it | [arc42 §7 Deployment view](02-arc42/07-deployment-view.md) |

## Other documentation

- [api.md](api.md): the API contract: every endpoint, field, status code and error code
- [../README.md](../README.md): how to run the app, the tests and the load test
- [../DECISIONS.md](../DECISIONS.md): assumptions, trade-offs, production changes, what is in Redis
- [../AI_USAGE.md](../AI_USAGE.md): how AI tools were used and where they were wrong

## Status

| Generated | Commit | Scope |
|-----------|--------|-------|
| 2026-12-12 | `e0f4d50` | Whole repository |
