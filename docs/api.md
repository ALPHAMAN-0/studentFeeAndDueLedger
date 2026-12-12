# API contract

This is the contract between the backend (`backend/`) and the React UI (`frontend/`). The 11
endpoints the brief asks for keep their exact methods and paths. The branch due report is the
optional bonus.

Base URL: `http://localhost:8080` (the UI reads it from `VITE_API_BASE_URL`).

To try the API in a browser, open **`/swagger`** (Swagger UI). Every endpoint there has a description, a
description for each parameter and field, and a working example body; the page also lists the order to
try them in. `/scalar` shows the same document, and `/openapi/v1.json` is the document itself (OpenAPI 3.1).

## Conventions

- JSON in and out, `camelCase` field names.
- **Money** is whole taka, sent as JSON integers (`15000`). Fractions are rejected.
- **Times** in responses are ISO 8601 in UTC, for example `"2026-12-12T04:30:00Z"`. The UI always
  shows them in Bangladesh time (Asia/Dhaka, UTC+6).
- **Dates** (`?date=`, report `date`) are `YYYY-MM-DD` and mean a Bangladesh calendar day.
- **Ids** are integers. **Receipt numbers** and **branch codes** are strings of digits
  (`"1010000001"`, `"101"`).

## Errors

Every error is an RFC 7807 problem details object (`application/problem+json`):

```json
{
  "type": "https://httpstatuses.io/422",
  "title": "Amount is more than the due",
  "status": 422,
  "detail": "The amount 5,000 is more than the due 3,000.",
  "code": "amount_exceeds_due",
  "errors": { "amount": ["The amount 5,000 is more than the due 3,000."] }
}
```

- `detail` is written for the person using the app and can be shown as it is.
- `errors` is present for input errors and maps a field name to its messages.
- `code` is stable, for the UI to branch on.

| Status | `code` | When |
|---|---|---|
| 400 | `validation_failed` | A field is missing or invalid (`errors` lists the fields) |
| 400 | `invalid_json` | The body is not valid JSON, or a field has the wrong type (for example `"fee": 10.5`) |
| 404 | `not_found` | The id in the path does not exist |
| 409 | `duplicate_name` | A branch or program with this name already exists |
| 409 | `payment_already_reversed` | The payment was reversed before |
| 409 | `receipt_numbers_exhausted` | The branch has used all 9,999,999 receipt numbers |
| 409 | `branch_limit_reached` | All branch codes (101 to 999) are in use |
| 422 | `amount_exceeds_due` | The payment amount is more than the student's due |
| 422 | `idempotency_key_reused` | An `Idempotency-Key` was sent again with a different request |
| 500 | `internal_error` | Anything unexpected |

## Idempotency (double clicks)

`POST /students`, `POST /students/{studentId}/payments` and `POST /payments/{paymentId}/reversal`
accept an optional `Idempotency-Key` header (1 to 100 characters, for example a UUID). The UI makes
one key per form submission and sends the same key again if that submission is retried. When a
request with the same key was already processed, the API returns the first result (same status and
body) with the header `Idempotent-Replayed: true`, and creates nothing new.

## Shared shapes

```jsonc
// Branch
{ "id": 1, "name": "Dhaka Main", "code": "101" }

// Course
{ "id": 1, "programId": 1, "name": "Frontend", "fee": 15000 }

// Program
{ "id": 1, "name": "Web Development - Spring 2027 Batch", "courses": [ /* Course */ ] }

// Reversal
{
  "id": 1,
  "paymentId": 1,
  "reason": "Wrong amount entered",
  "reversedAt": "2026-12-12T06:00:00Z",
  "branch": { /* Branch: the payment's branch, where the reversal is counted */ },
  "performedAtBranch": { /* Branch the reversal was made from, or null */ }
}

// Payment
{
  "id": 1,
  "studentId": 1,
  "receiptNo": "1010000001",
  "amount": 5000,
  "receivedAt": "2026-12-12T04:30:00Z",
  "recordedAt": "2026-12-12T04:30:02Z",
  "branch": { /* Branch the money was taken at */ },
  "reversal": null            // or a Reversal
}

// StudentSummary (list rows)
{
  "id": 1,
  "name": "Rahim Uddin",
  "mobile": "01712345678",
  "branch": { /* admission Branch */ },
  "program": { "id": 1, "name": "Web Development - Spring 2027 Batch" },
  "discountPercent": 15,
  "totalPayable": 25500,
  "totalPaid": 10000,
  "due": 15500,
  "admittedAt": "2026-12-12T04:00:00Z"
}

// StudentDetails = StudentSummary fields, plus:
{
  "courses": [
    { "courseId": 1, "name": "Frontend", "fee": 15000, "discount": 2250, "payable": 12750 },
    { "courseId": 2, "name": "Backend",  "fee": 15000, "discount": 2250, "payable": 12750 }
  ],
  "totalFee": 30000,
  "totalDiscount": 4500,
  "payments": [ /* Payment, in the order they were recorded */ ]
}
```

Course-wise `fee`, `discount` and `payable` are saved at admission and never change afterwards,
even when a course fee changes. The total discount is
`round(totalFee × discountPercent ÷ 100)`, with .5 rounded up; it is split across the courses so
that the parts add up exactly to the total.

## Endpoints

### 1. `POST /branches`: create a branch

Request: `{ "name": "Dhaka Main" }`. The name is required (1 to 100 characters) and must be unique
(case is ignored).

`201 Created` with a Branch. The branch code (`"101"`, `"102"`, ...) is assigned automatically and
is the first 3 digits of every receipt number of that branch.

### 2. `GET /branches`: all branches

`200 OK` with `[Branch]`, oldest first.

### 3. `POST /programs`: create a program with its courses

```json
{
  "name": "Web Development - Spring 2027 Batch",
  "courses": [ { "name": "Frontend", "fee": 15000 }, { "name": "Backend", "fee": 15000 } ]
}
```

The name is required (1 to 200 characters) and unique. At least one course; course names are
required (1 to 100 characters) and unique within the program; `fee` is an integer from 0 to
10,000,000.

`201 Created` with a Program.

### 4. `GET /programs`: all programs, with their courses and current fees

`200 OK` with `[Program]`, oldest first; courses oldest first.

### 5. `PATCH /courses/{courseId}`: change a course fee

Request: `{ "fee": 18000 }` (integer from 0 to 10,000,000).

`200 OK` with the Course. `404` if the course does not exist. Students admitted earlier keep the
fee they were admitted with.

### 6. `POST /students`: admission

```json
{
  "name": "Rahim Uddin",
  "mobile": "01712345678",
  "branchId": 1,
  "programId": 1,
  "courseIds": [1, 2],
  "discountPercent": 15
}
```

- `name`: required, 1 to 100 characters.
- `mobile`: a Bangladesh mobile number, 11 digits starting with `013` to `019`. A `+880` or `880`
  prefix, spaces and dashes are accepted; it is saved as `01XXXXXXXXX`.
- `branchId`: the branch the student is admitted at (the branch chosen at the top of the UI).
- `courseIds`: at least one, no repeats, all from the chosen program.
- `discountPercent`: from 0 to 100, at most 2 decimal places. Optional, default 0.

`201 Created` with StudentDetails. Supports `Idempotency-Key`.

### 7. `GET /students`: students, with their due

Optional `?search=` matches part of the name (case ignored) or part of the mobile number.
Optional `?limit=` is 1 to 500 (default 100); anything else is `400` with `errors.limit`.

`200 OK` with `[StudentSummary]`, newest first.

### 8. `GET /students/{studentId}`: the student's full account

`200 OK` with StudentDetails. `404` if the student does not exist.

### 9. `POST /students/{studentId}/payments`: take a payment

```json
{ "branchId": 1, "amount": 5000, "receivedAt": "2026-12-12T10:30:00+06:00" }
```

- `branchId`: required, the branch taking the money (the branch chosen at the top of the UI).
- `amount`: required, an integer from 1 to 10,000,000, and not more than the due (`422`
  otherwise).
- `receivedAt`: optional, when the money was received. With `Z` or an offset it is used as given;
  without an offset it is read as Bangladesh time. It cannot be later than the server's current time.
  When left out, the server's current time is used.

`201 Created` with a Payment. Receipt numbers are 10 digits: the branch code (3 digits) followed by
the branch's running number (7 digits), so `1010000001` is the first receipt of branch `101`.
Numbers have no gaps and are never reused, even when payments fail or are reversed. `404` if the
student does not exist. Supports `Idempotency-Key`.

### 10. `POST /payments/{paymentId}/reversal`: reverse a payment

```json
{ "reason": "Wrong student", "branchId": 1 }
```

- `reason`: required, 1 to 500 characters.
- `branchId`: optional, the branch the reversal is made from (kept for the audit trail).

`201 Created` with a Reversal. A payment can be reversed once; a second reversal gets `409`. `404`
if the payment does not exist. Supports `Idempotency-Key`.

### 11. `GET /branches/{branchId}/collections?date=YYYY-MM-DD`: daily collection

`date` is a Bangladesh calendar day from 2000-01-01 to 2100-12-31; when left out, today in Bangladesh is used.
A date that is not `YYYY-MM-DD` or is outside that range is `400` with `errors.date`.

```json
{
  "branch": { "id": 1, "name": "Dhaka Main", "code": "101" },
  "date": "2026-12-12",
  "timeZone": "Asia/Dhaka",
  "payments": [
    { "paymentId": 1, "receiptNo": "1010000001", "studentId": 1, "studentName": "Rahim Uddin",
      "amount": 5000, "receivedAt": "2026-12-12T04:30:00Z" }
  ],
  "reversals": [
    { "reversalId": 1, "paymentId": 1, "receiptNo": "1010000001", "studentId": 1,
      "studentName": "Rahim Uddin", "amount": 5000, "reason": "Wrong amount entered",
      "reversedAt": "2026-12-12T06:00:00Z", "paymentReceivedAt": "2026-12-12T04:30:00Z" }
  ],
  "paymentCount": 1,
  "totalCollected": 5000,
  "reversalCount": 1,
  "totalReversed": 5000,
  "netCollection": 0
}
```

- A payment is counted on the Bangladesh day of its `receivedAt`, at the branch that took it.
- A reversal is counted on the Bangladesh day it was made, at the **original payment's branch**.
  So a later reversal never changes an earlier day's report.

`200 OK`. `400` for a bad date, `404` for an unknown branch.

### Bonus: `GET /branches/{branchId}/dues`: branch due report

The due of all students admitted at the branch, split by program.

```json
{
  "branch": { "id": 1, "name": "Dhaka Main", "code": "101" },
  "programs": [
    { "programId": 1, "programName": "Web Development - Spring 2027 Batch", "studentCount": 3,
      "totalPayable": 76500, "totalPaid": 20000, "totalDue": 56500 }
  ],
  "studentCount": 3,
  "totalPayable": 76500,
  "totalPaid": 20000,
  "totalDue": 56500
}
```

### `GET /health`

`200 OK` with `{ "status": "ok", "database": "ok", "redis": "ok" }`. `redis` is `"unavailable"`
when Redis is down (the API keeps working without it); the status is `503` when the database is
down.
