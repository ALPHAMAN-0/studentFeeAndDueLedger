# 10. Quality requirements

The quality goals of [§1](01-introduction-and-goals.md#quality-goals) as testable scenarios.

## Quality tree

```mermaid
flowchart LR
    Q["Quality"] --> R["Reliability"]
    Q --> U["Usability"]
    Q --> P["Performance efficiency"]
    Q --> S["Security"]
    R --> QS1["QS-1 concurrent payments"]
    R --> QS2["QS-2 double click"]
    R --> QS3["QS-3 direct database edit"]
    R --> QS4["QS-4 Redis down"]
    U --> QS5["QS-5 Dhaka day boundary"]
    U --> QS6["QS-6 server unreachable"]
    P --> QS7["QS-7 sustained load"]
    S --> QS8["QS-8 oversized or unbounded input"]
```

## Quality scenarios

| ID | Quality | Scenario | Measure | Related requirement |
|----|---------|----------|---------|---------------------|
| QS-1 | Reliability | 40 payments of 1,000 for one student with a due of 25,000 arrive at once at two API instances; exactly 25 are saved | 25 × `201`, 15 × `422`, receipts 1–25 with no gap (`ConcurrencyTests`) | NFR-01 ([RTM](../05-rtm/README.md#non-functional-requirements)) |
| QS-2 | Reliability | A cashier double-clicks Pay; both requests carry one key | One payment; the second response is a replay. The load test: 3,628 double clicks, 0 duplicates | FR-14, NFR-01 ([RTM](../05-rtm/README.md#non-functional-requirements)) |
| QS-3 | Reliability | Someone runs `UPDATE payments` or rewinds a receipt counter in SQL | The database raises an error (`ResilienceTests`, `HardeningTests`) | NFR-05 ([RTM](../05-rtm/README.md#non-functional-requirements)) |
| QS-4 | Reliability | Redis is unreachable while cashiers work | Every endpoint still answers correctly; `/health` says `redis: unavailable` (`ResilienceTests`) | NFR-04 ([RTM](../05-rtm/README.md#non-functional-requirements)) |
| QS-5 | Usability | A payment is received at 00:01 Dhaka time (18:01 UTC the day before) | It appears in the new Dhaka day's report (`CollectionReportTests`) | NFR-02 ([RTM](../05-rtm/README.md#non-functional-requirements)) |
| QS-6 | Usability | The API is down when a page loads | The page shows "Cannot reach the server…", not a blank screen (`frontend/e2e/ledger.e2e.ts`) | NFR-03 ([RTM](../05-rtm/README.md#non-functional-requirements)) |
| QS-7 | Performance efficiency | 50 concurrent clients send payments, double clicks and reversals for 30 seconds | 1,403 requests/s, payment p95 144 ms, no 5xx (README, Apple M2 laptop with Docker) | NFR-06 ([RTM](../05-rtm/README.md#non-functional-requirements)) |
| QS-8 | Security | A client sends a 1 MB body or asks for every student at once | Bodies over 64 KB are refused; `limit` is at most 500 (`HardeningTests`; the body cap is configuration, not tested) | NFR-07 ([RTM](../05-rtm/README.md#non-functional-requirements)) |

**Evidence:** `backend/tests/Ledger.Api.Tests/Integration/`, `frontend/e2e/ledger.e2e.ts`, `loadtest/load-test.mjs`, `README.md`
