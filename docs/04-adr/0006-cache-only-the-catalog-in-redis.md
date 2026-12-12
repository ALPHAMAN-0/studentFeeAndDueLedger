---
status: accepted
date: 2026-12-12
decision-makers: project maintainers
---

# Cache only the catalog in Redis, under a version token

## Context and Problem Statement

The brief requires Redis and leaves what to keep in it to us. Whatever is cached, the ledger must stay correct
when Redis loses data or is down, and a fee change must show in `GET /programs` on every instance at once.
What goes into Redis, and how is it invalidated?

## Decision Drivers

* Redis down or emptied must never make a due, payment or receipt wrong
* A fee change must be visible on every instance immediately
* Cache what is read often and changes rarely

## Considered Options

* The catalog (branches; programs with courses and current fees), keyed by a version token
* Student balances (due and paid)
* Locks and idempotency keys
* The catalog with per-key deletion on change

## Decision Outcome

Chosen option: "The catalog, keyed by a version token". Keys look like `ledger:catalog:{version}:programs`. A
change commits to PostgreSQL first and then sets a new version, so every instance reads new keys from then on.
Old entries expire after 5 minutes. If Redis is unreachable, reads go to PostgreSQL.

### Consequences

* Good, because nothing about money is cached, so Redis can never make the ledger wrong.
* Good, because one write of the version invalidates everything on every instance.
* Bad, because if setting the new version fails while Redis is down, an old entry can be served for up to
  5 minutes.

### Confirmation

`ResilienceTests` checks that catalog keys appear in Redis and that the whole API works with Redis unreachable
(`/health` then reports `redis: unavailable`). `ProgramsApiTests` checks that a fee changed on one instance is
seen by another.

## Pros and Cons of the Options

### Student balances

* Bad, because a stale due could let a payment through, or refuse a valid one.

### Locks and idempotency keys

* Bad, because they protect money and must commit with it (see [ADR-0004](0004-serialize-a-students-money-changes-with-a-row-lock.md)
  and [ADR-0005](0005-keep-idempotency-keys-in-postgresql.md)).

### Per-key deletion

* Bad, because an instance that read the old data just before the change can write it back after the delete.

## More Information

Recorded on 2026-12-12 from the code and [DECISIONS.md](../../DECISIONS.md#what-is-in-redis-and-why). Evidence:
`backend/src/Ledger.Api/Infrastructure/Caching/CatalogCache.cs`.
