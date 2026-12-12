---
status: accepted
date: 2026-12-12
decision-makers: project maintainers
---

# Number receipts from a per-branch counter row inside the payment's transaction

## Context and Problem Statement

Every payment needs a 10-digit receipt number from which the branch can be read. Numbers must be sequential
per branch with no gap and no duplicate, even when payments run at once on several app instances or a payment
fails, and a reversed payment's number is never reused. Where should the number come from?

## Decision Drivers

* No gaps, even when a payment's transaction rolls back
* No duplicates across app instances
* The branch must be readable from the number

## Considered Options

* A counter row per branch, incremented with `UPDATE … RETURNING` in the payment's transaction
* A PostgreSQL `SEQUENCE` per branch
* A Redis `INCR` per branch
* `MAX(sequence) + 1` at insert time

## Decision Outcome

Chosen option: "A counter row per branch", because it is the only option where a rolled-back payment gives its
number back: the counter's increment commits or rolls back with the payment. The number is the 3-digit branch
code followed by the 7-digit sequence (`1010000001`).

### Consequences

* Good, because gaps and duplicates are impossible by construction, and a unique index on
  `(branch_id, sequence)` backs it up.
* Good, because a trigger lets a counter move only forward by one, so even direct database edits cannot
  rewind it.
* Bad, because payments at one branch take their numbers one at a time: each waits for the previous commit.
  The load test still measured about 1,100 payments a second over two branches.
* Bad, because a branch runs out after 9,999,999 receipts and then gets `409 receipt_numbers_exhausted`.

### Confirmation

`ConcurrencyTests` sends 40 parallel payments through two app instances and checks receipts 1 to 25 with no
gap; `PaymentsApiTests` checks that a refused payment leaves no gap; `HardeningTests` checks the counter
trigger. `loadtest/load-test.mjs` checks gapless numbers after tens of thousands of payments.

## Pros and Cons of the Options

### A PostgreSQL SEQUENCE

* Good, because it never blocks.
* Bad, because a sequence never gives a number back after a rollback, so a failed payment leaves a gap.

### Redis INCR

* Bad, because the increment and the payment are in two systems: a payment that fails after `INCR` leaves a
  gap, and losing Redis data could repeat numbers.

### MAX(sequence) + 1

* Bad, because two transactions can read the same maximum; it needs a lock anyway, and it would reuse the
  number of a deleted row.

## More Information

Recorded on 2026-12-12 from the code and [DECISIONS.md](../../DECISIONS.md#receipts-payments-and-reversals).
Evidence: `backend/src/Ledger.Api/Features/PaymentEndpoints.cs`, `backend/src/Ledger.Api/Domain/ReceiptNumber.cs`,
`backend/src/Ledger.Api/Data/Migrations/`.
