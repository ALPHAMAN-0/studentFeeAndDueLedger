# 1. Introduction and goals

What the ledger does, the qualities that matter most, and who cares about it.

## Requirements overview

A training institute with several branches admits students into a program's courses and takes their fees in
instalments at any branch. The ledger:

- keeps branches, and programs with courses and fees; a fee change only affects later admissions,
- admits a student with a discount %, rounded half up on the total and split over the courses,
- takes a payment at any branch, never above the due, with a 10-digit, gap-free receipt number per branch,
- reverses a wrong payment once, with a reason, and never edits or deletes a payment,
- shows every student's payable, paid and due, with search,
- reports a branch's daily collection for a Bangladesh day, and (bonus) its due by program,
- never creates two records from a double click, and shows Bangladesh time and plain-language errors everywhere.

The full list, with the code and tests behind each item, is in the [RTM](../05-rtm/README.md).

## Quality goals

| Priority | Quality goal | Motivation |
|----------|--------------|------------|
| 1 | Reliability: the money is always right | No overpayment, no duplicate or missing receipt, no lost or doubled payment, even with several app instances and concurrent cashiers. NFR-01, NFR-05 ([RTM](../05-rtm/README.md#non-functional-requirements)) |
| 2 | Usability: plain and local | Every time in Bangladesh time, every error in words a cashier understands, never a blank page. NFR-02, NFR-03 ([RTM](../05-rtm/README.md#non-functional-requirements)) |
| 3 | Reliability: degrade, don't fail | Redis down makes the app slower, never wrong or unavailable. NFR-04 ([RTM](../05-rtm/README.md#non-functional-requirements)) |
| 4 | Performance efficiency | Hundreds of payments a minute across branches. NFR-06 ([RTM](../05-rtm/README.md#non-functional-requirements)) |
| 5 | Security | Bounded inputs and storage, no secrets in the repository. NFR-07, NFR-08 ([RTM](../05-rtm/README.md#non-functional-requirements)) |

## Stakeholders

| Role | Expectation |
|------|-------------|
| Cashier | Fast admissions and payments, correct receipts, clear messages, the day's collection to reconcile cash |
| Institute Admin | Manage branches, programs and fees without affecting students already admitted |
| Evaluator of the assignment | Runs the app and the tests from the README alone; reads DECISIONS.md and AI_USAGE.md |
| Developer | Understands why the design is safe under concurrency; tests that prove it |
| Operator | One-command local run; free hosting with secrets kept out of the repository |

**Evidence:** `README.md`, `DECISIONS.md`, `docs/api.md`, `backend/tests/Ledger.Api.Tests/`
