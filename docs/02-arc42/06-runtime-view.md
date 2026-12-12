# 6. Runtime view

The scenarios where the design earns its keep.

## Taking a payment

A cashier takes 5,000 taka for a student at their branch.

```mermaid
sequenceDiagram
    actor Cashier
    participant UI as Web UI
    participant API as Ledger API
    participant DB as Ledger Database
    Cashier->>UI: Enters 5000, clicks Take payment
    UI->>UI: Locks the button, takes this submission's Idempotency-Key
    UI->>API: POST /students/7/payments {branchId, amount}, Idempotency-Key
    API->>API: Validates amount, branch and receivedAt
    API->>DB: BEGIN
    API->>DB: INSERT idempotency key (ON CONFLICT DO NOTHING)
    API->>DB: SELECT student FOR NO KEY UPDATE
    API->>API: amount <= payable - paid? else 422 amount_exceeds_due
    API->>DB: UPDATE branch counter SET last_sequence + 1 RETURNING
    API->>DB: INSERT payment, UPDATE student total_paid, store response
    API->>DB: COMMIT
    API-->>UI: 201 Created, receipt 1010000042
    UI-->>Cashier: Payment saved. Receipt no. 1010000042
```

- Everything after `BEGIN` is one transaction: if anything fails, the receipt number, the key and the payment
  all roll back together. (`backend/src/Ledger.Api/Features/PaymentEndpoints.cs`)
- A reversal follows the same path without the counter: claim the key, lock the student, check the payment is
  not reversed yet (`409 payment_already_reversed`), insert the reversal, lower `total_paid`.

## A double click

The same payment request arrives twice at the same moment, possibly at two app instances.

```mermaid
sequenceDiagram
    participant A as Ledger API (request 1)
    participant B as Ledger API (request 2)
    participant DB as Ledger Database
    A->>DB: BEGIN, INSERT key K
    B->>DB: BEGIN, INSERT key K (waits on the unique key)
    A->>DB: lock student, take receipt, insert payment, store response
    A->>DB: COMMIT
    DB-->>B: key K exists (conflict)
    B->>DB: SELECT stored response for K
    B->>DB: ROLLBACK
    B-->>B: 201 with the first payment, Idempotent-Replayed: true
```

- If request 1 had failed and rolled back, request 2's insert would go through and it would run normally.
  (`backend/src/Ledger.Api/Infrastructure/IdempotencyGuard.cs`)
- The same key with a different body gets `422 idempotency_key_reused`.

## Reading the catalog while Redis is down

```mermaid
sequenceDiagram
    participant UI as Web UI
    participant API as Ledger API
    participant Cache as Catalog Cache
    participant DB as Ledger Database
    UI->>API: GET /programs
    API->>Cache: GET ledger:catalog:version
    Cache--xAPI: connection error
    API->>DB: SELECT programs with courses
    API-->>UI: 200 programs with current fees
```

- Commands fail fast while Redis is disconnected (no queueing), and a failed set-up is retried after
  30 seconds. `/health` reports `redis: unavailable` but stays `200`.
  (`backend/src/Ledger.Api/Infrastructure/Caching/CatalogCache.cs`)

**Evidence:** `backend/src/Ledger.Api/Features/PaymentEndpoints.cs`, `backend/src/Ledger.Api/Infrastructure/`
