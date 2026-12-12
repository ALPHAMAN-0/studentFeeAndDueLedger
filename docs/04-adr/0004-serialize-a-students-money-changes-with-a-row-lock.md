---
status: accepted
date: 2026-12-12
decision-makers: project maintainers
---

# Serialize a student's payments and reversals with a PostgreSQL row lock

## Context and Problem Statement

A payment may not exceed the due, and a payment and a reversal for the same student must never run at the same
time. Production runs several app instances, so a lock inside one process is not enough. How are a student's
money changes kept one at a time?

## Decision Drivers

* Correct across several app instances
* The due check must read the latest committed numbers
* No deadlocks between payments, reversals and receipt counters
* Correctness must not depend on Redis

## Considered Options

* Lock the student's row (`SELECT … FOR NO KEY UPDATE`) at the start of the transaction
* `SERIALIZABLE` isolation with retries
* A distributed lock in Redis
* A PostgreSQL advisory lock keyed by student id

## Decision Outcome

Chosen option: "Lock the student's row", because the lock lives exactly as long as the transaction it protects,
waiting requests queue instead of failing, and under READ COMMITTED the locked re-read sees the latest due.
Locks are always taken in one order (idempotency key, student, branch counter), so two requests cannot deadlock.

### Consequences

* Good, because there is no retry loop and no second system to trust.
* Good, because the database backs it up: `CHECK (total_paid BETWEEN 0 AND total_payable)` and one reversal
  per payment (unique index).
* Bad, because a slow request for one student makes that student's next request wait.

### Confirmation

`ConcurrencyTests` runs parallel payments, parallel reversals, and a reversal racing payments, on two app
instances, and checks the invariant `total_paid = sum(active payments) <= payable`.

## Pros and Cons of the Options

### SERIALIZABLE with retries

* Good, because no explicit lock is needed.
* Bad, because conflicts surface as serialization failures that every endpoint must retry.

### A Redis lock

* Bad, because the lock can expire or be lost while the transaction still runs, and then the money check
  depends on a lock that no longer holds.

### An advisory lock

* Neutral, because it would work inside a transaction (`pg_advisory_xact_lock`).
* Bad, because it adds a second key space for what the student's own row already provides.

## More Information

Recorded on 2026-12-12 from the code and [DECISIONS.md](../../DECISIONS.md#concurrency-and-double-clicks).
Evidence: `backend/src/Ledger.Api/Features/PaymentEndpoints.cs`,
`backend/tests/Ledger.Api.Tests/Integration/ConcurrencyTests.cs`.
