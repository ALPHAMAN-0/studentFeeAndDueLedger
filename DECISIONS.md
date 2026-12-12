# Decisions

Where the brief is not explicit, this is what I decided and why. The trade-offs, the changes I would make
for production, and what is kept in Redis follow. The full API contract is in [docs/api.md](docs/api.md);
the architecture decision records are in [docs/](docs/).

## Assumptions

### API and data

- **The 11 paths are kept exactly as the brief lists them**, with its field names (`discountPercent`,
  `totalPayable`, `receivedAt`, `due`) and its status codes: `422` for a payment above the due and `409`
  for a second reversal. The bonus due report is `GET /branches/{branchId}/dues`.
- **Other status codes**: `400` for invalid input, with an `errors` object keyed by field
  (`courses[1].fee`, `receivedAt`), so the UI can put each message under its input. `404` for an unknown
  id in the path. `409` for a duplicate name, a second reversal, or a branch out of receipt numbers. Every
  error is an RFC 9457 problem document with a plain-language `detail` and a stable machine `code`.
- **Money is whole taka**, sent and stored as integers (`bigint`). `10.5` is rejected as invalid JSON
  for the field rather than rounded silently. Fees run from 0 to 10,000,000 and payments from 1 to
  10,000,000.
- **`discountPercent`** runs from 0 to 100 with at most two decimals (12.345 is rejected). It is optional
  and defaults to 0.
- **Discount rounding** follows the brief: total discount = total fee × % ÷ 100, rounded half up, computed
  in `decimal` with `MidpointRounding.AwayFromZero`. C#'s default banker's rounding gives 86.5 → 86; the
  tests check 86.5 → 87. The brief's own 87.5 → 88 cannot tell the two rules apart.
- **The per-course discount** is shown on the screens, so the rounded total is split over the courses:
  each course gets the floor of its exact share, and the leftover taka go to the largest remainders (ties
  to the earlier course). The parts always add up to the rounded total exactly.
- **Fee snapshot**: admission saves each course's fee, discount and payable on the student. A later fee
  change only affects later admissions.
- **A program's courses** are given when the program is created. Course names are unique within a
  program, and program and branch names are unique, ignoring case. The brief only asks for fee changes
  later, so adding or removing courses afterwards is not supported.
- **Mobile numbers** must be Bangladeshi mobiles. `+880 1812-345678`, `8801812345678` and
  `01812345678` are all stored as `01812345678`. Two students may share a number (siblings often give a
  parent's number), and two students may share a name.
- **Branch codes** are 3 digits, 101 to 999, given in order when a branch is created. That allows 899
  branches; the next one gets `409 branch_limit_reached`.

### Receipts, payments and reversals

- **Receipt number** = the 3-digit branch code + a 7-digit sequence for that branch: `1010000001` is
  branch 101's first receipt. The branch can be read from the first three digits. After 9,999,999 receipts
  a branch gets `409 receipt_numbers_exhausted` rather than a wrong number.
- **No gaps**: the number comes from a per-branch counter row, incremented with `UPDATE … RETURNING`
  inside the payment's own transaction. A payment that fails rolls the counter back with it, so no number
  is lost. A PostgreSQL `SEQUENCE` was not used because it never gives a number back after a rollback.
- **A reversal does not free its receipt number.** It is never reused, and the next payment takes the
  next number.
- **A reversal has no receipt number of its own.** It is listed under its payment's receipt number.
- **A reversal needs a reason**: 1 to 500 characters after trimming. The branch doing the reversal is
  optional and only recorded as `performedAtBranch`. The reversal always counts against the payment's
  branch, as the brief says.
- **Payment branch**: a student may pay at any branch. The payment belongs to the branch chosen in the
  dropdown, not the student's admission branch.
- **`receivedAt`** is optional and defaults to now. It may not be in the future (checked against
  Bangladesh "now" on the server). It **may be backdated without a limit**: the brief only forbids the
  future, and cash received yesterday but entered today has to land in yesterday's report. The real
  entry time is kept as `recordedAt`, so a late entry can always be spotted. A reversal's time is always
  the server's now.
- **Times without an offset** (`2026-12-12T10:30`) are read as Bangladesh time. Times with an offset are
  accepted as given. Everything is stored as UTC (`timestamptz`) and sent back as UTC with a `Z`; the UI
  shows it in Bangladesh time.
- **A day** is Asia/Dhaka midnight to midnight, which is 18:00 to 18:00 UTC, whatever the server's time
  zone. The clock is an injected `TimeProvider`, so the tests can stand exactly on the boundary.

### Reports and lists

- **Daily collection** lists the branch's payments (by `receivedAt` day) and reversals (by reversal day),
  with the totals collected and reversed, and the net. A reversal from a later day appears on that later
  day; the earlier day's report never changes. Dates run from 2000-01-01 to 2100-12-31.
- **Student search** runs on the server: `GET /students?search=` matches part of a name (case ignored) or
  part of a mobile number. The list is newest first and returns at most `limit` students (default 100,
  up to 500), so it cannot grow without bound.
- **No login**: the brief has none. The cashier picks their branch in a dropdown at the top of the UI and
  the browser remembers it.

### Concurrency and double clicks

- **Payments and reversals for the same student never run at once, even across app instances.** Both start
  by locking the student's row in PostgreSQL (`SELECT … FOR NO KEY UPDATE`), then re-read the due under
  that lock. A lock inside one process would not be enough with several instances. A payment then takes
  its branch's receipt counter. The lock order is always idempotency key, then student, then counter, so
  two payments cannot deadlock.
- **The database is the last line of defence**: `CHECK (total_paid <= total_payable)` on the student, a
  unique index on each branch's receipt sequence, one reversal per payment (unique), triggers that refuse
  any `UPDATE` or `DELETE` on payments and reversals, and a trigger that lets a receipt counter move only
  forward by one.
- **Double clicks** are stopped twice. The UI disables the button while a request runs, and every
  admission, payment and reversal carries an `Idempotency-Key` (one per submission, reused when the
  cashier retries after an error). The server stores the key in the same transaction as the change.
  A second request with the key gets the first response back (`Idempotent-Replayed: true`). The same key
  with a different body gets `422 idempotency_key_reused`. Keys are kept for 24 hours.

## Trade-offs

- **A per-branch counter row for gapless receipts** serializes the payments of one branch: each waits for
  the previous one to commit. That is the price of "no gaps, even under failure". A branch still takes
  hundreds of payments a second, against the brief's hundreds a minute; the load test measured about
  1,100 a second across two branches on a laptop.
- **A row lock instead of SERIALIZABLE isolation**: simpler to reason about, and it needs no retry loop.
  Waiting payments queue instead of failing.
- **`students.total_paid` is stored**, not summed from payments on every read. Lists and dues are then a
  simple read. It is only changed inside the same locked transaction as the payment or reversal, and the
  `CHECK` keeps it at or below the payable.
- **Idempotency keys live in PostgreSQL, not Redis**: they must commit or roll back together with the
  payment. In Redis, a crash between the two writes could replay a payment that never happened, or lose
  the key of one that did.
- **One API project with folders** (Domain, Features, Data, Infrastructure), not a layered solution. The
  money and time rules sit in `Domain/` with no I/O and their own unit tests; the endpoints are small. For
  an app this size more layers would add files, not safety.
- **Migrations run when the API starts**, under a PostgreSQL advisory lock so that only one instance
  migrates. That keeps "run the app" to one command. It needs a direct database connection (not a
  transaction pooler), which the README says.
- **Integration tests use real PostgreSQL and Redis** (Testcontainers), not an in-memory database. They are
  slower to start and need Docker, but they test the locks, triggers and SQL that actually protect the
  money, and the whole suite still runs in under 10 seconds once the images are downloaded.

## What is in Redis and why

**Only the catalog: the branch list and the program list (with courses and their current fees).**

- Every screen reads them (the branch dropdown, admission, setup), and they change rarely, so they are
  worth caching.
- Nothing about money is in Redis. Dues, payments, receipts, locks and idempotency keys are all in
  PostgreSQL, so **the ledger stays correct if Redis loses its data, restarts or is unreachable**.
- Entries are stored under a version token: `ledger:catalog:{version}:branches`. A change (new branch,
  new program, fee change) commits to PostgreSQL first, then sets a new version. Every app instance then
  reads new keys, so a fee change shows up everywhere at once, as the brief requires for `GET /programs`.
  Old entries expire after 5 minutes.
- **If Redis is down**, every read falls back to PostgreSQL and `/health` reports `redis: unavailable`.
  The app is slower, never wrong; a test proves it. If setting the new version fails while Redis is down,
  an old entry can be served until its 5-minute expiry. That is the one window of staleness I accepted.

Redis locks were rejected: a lock that lives outside the database can expire or be lost while the
transaction still runs, and then the money check would rely on it. A PostgreSQL row lock lives exactly
as long as the transaction it protects.

## What I would change for production

- **Sign-in and roles.** Cashiers would be tied to their branch (no dropdown), an admin role would manage
  programs and fees, and every payment and reversal would record who made it. Reversals over a set amount
  would need a second person's approval.
- **Limit backdating**, for example to the same Bangladesh day for cashiers and longer only for an admin,
  because a backdated payment changes a day whose cash may already be counted.
- **Rate limiting and a WAF** at the edge, so a script cannot fill the database. Request bodies are
  already capped at 64 KB, and lists and the idempotency table are already bounded.
- **Separate database roles**: migrations run as the owner, while the app runs as a role that can only
  `SELECT` and `INSERT` on payments and reversals. Then even a stolen app password cannot disable the
  triggers.
- **Migrations as a deploy step**, before the new version starts, instead of at start-up.
- **Retries for transient database errors** (an execution strategy around each transaction; safe because
  the idempotency key is in the same transaction), and a lock timeout so a stuck request cannot hold a
  connection for long.
- **Observability**: structured logs with the request id, metrics on `422`/`409` rates and payment
  latency, and alerts. A nightly reconciliation query would check that `total_paid` equals the sum of
  active payments for every student.
- **Reports**: totals computed in SQL, keyset paging for long days, and a read replica if reporting grows.
- **Idempotency keys scoped to the signed-in user**, and the API docs (`/swagger`, `/scalar`) behind sign-in.
- **Backups with point-in-time recovery**, and a tested restore.
