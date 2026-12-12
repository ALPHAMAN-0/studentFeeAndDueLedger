---
status: accepted
date: 2026-12-12
decision-makers: project maintainers
---

# Keep Idempotency-Key records in PostgreSQL, in the same transaction as the change

## Context and Problem Statement

A double click or a client retry must not create a second student, payment or reversal, even when the two
requests reach different app instances at the same moment. The UI sends an `Idempotency-Key` header with each
submission. Where does the server remember keys and their responses?

## Decision Drivers

* The key and the change must succeed or fail together
* Two requests with one key at the same moment must yield one change
* Retries must get the first response back, not an error

## Considered Options

* A PostgreSQL table, written first in the request's own transaction
* Redis (`SET NX` with the stored response)
* No server-side check; only disable the button in the UI

## Decision Outcome

Chosen option: "A PostgreSQL table in the request's transaction", because only then can a crash never separate
the key from the change. A second request with the key blocks on the unique key until the first one commits,
then replays its response (`Idempotent-Replayed: true`). The same key with a different body is
`422 idempotency_key_reused`.

### Consequences

* Good, because replays are exact, even across instances, and only successful outcomes are stored.
* Good, because an hourly job deletes records older than 24 hours, so the table stays bounded.
* Bad, because a retry waits while the first request is still running.

### Confirmation

`PaymentsApiTests`, `AdmissionApiTests` and `ReversalsApiTests` test replays and reused keys;
`ConcurrencyTests` sends 10 parallel requests with one key and gets one payment; `HardeningTests` tests the purge.

## Pros and Cons of the Options

### Redis

* Good, because it is fast.
* Bad, because the key and the payment are in two systems: a crash between the writes could replay a payment
  that never happened, or forget one that did.

### UI only

* Bad, because a retry after a network timeout, or two tabs, would still create two payments.

## More Information

Recorded on 2026-12-12 from the code and [DECISIONS.md](../../DECISIONS.md#trade-offs). Evidence:
`backend/src/Ledger.Api/Infrastructure/IdempotencyGuard.cs`, `backend/src/Ledger.Api/Infrastructure/IdempotencyPurge.cs`,
`frontend/src/lib/useSubmissionKey.ts`.
