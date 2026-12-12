---
status: accepted
date: 2026-12-12
decision-makers: project maintainers
---

# Use one ASP.NET Core Minimal API project, with the money and time rules kept free of I/O

## Context and Problem Statement

The brief fixes the stack (C# on .NET, PostgreSQL, Redis, a web frontend). The API has 13 endpoints and a
handful of rules where a mistake costs money: half-up rounding, the discount split, receipt numbers, the
Bangladesh day. How should the backend be structured so those rules are easy to test and the rest stays small?

## Decision Drivers

* The money and time rules must be unit-tested without a database
* The app is small: a layered solution would add projects and mapping code, not safety
* .NET 8 left support in November 2026; .NET 10 is the current LTS

## Considered Options

* One Minimal API project with folders (Domain, Features, Data, Infrastructure)
* A layered solution (Api, Application, Domain, Infrastructure projects)
* MVC controllers in one project

## Decision Outcome

Chosen option: "One Minimal API project with folders", because the rules that need isolation get it from the
`Domain/` folder (pure static code with its own unit tests), and every endpoint stays one short function.

### Consequences

* Good, because the rules in `Domain/` are unit-tested directly, with no database or web host.
* Good, because one endpoint's code (validation, transaction, response) can be read in one place.
* Bad, because nothing but review stops a feature file from calling the database in a rule; the folders are a
  convention, not a compiler-checked boundary.

### Confirmation

`backend/src/Ledger.Api/Domain/` has no `using` of EF Core, Npgsql or ASP.NET Core, and
`backend/tests/Ledger.Api.Tests/Unit/` tests it directly.

## Pros and Cons of the Options

### A layered solution

* Good, because project references enforce the boundaries.
* Bad, because a 13-endpoint API would gain four projects, interfaces and mappings with one implementation each.

### MVC controllers

* Neutral, because it works equally well.
* Bad, because Minimal API endpoints with typed results need less ceremony for the same OpenAPI output.

## More Information

Recorded on 2026-12-12 from the code and [DECISIONS.md](../../DECISIONS.md#trade-offs). Evidence:
`backend/src/Ledger.Api/Domain/`, `backend/src/Ledger.Api/Features/`, `backend/src/Ledger.Api/Ledger.Api.csproj`.
