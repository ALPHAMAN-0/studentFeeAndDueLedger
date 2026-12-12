# C4 Level 4: Code, the ledger's data model

The entities in the Ledger Database, as the EF Core model defines them. Money is whole taka in `long`
(`bigint`); times are UTC `timestamptz`.

```mermaid
classDiagram
    class Branch {
        +int Id
        +string Name
        +int Code
        +DateTimeOffset CreatedAt
    }
    class BranchReceiptCounter {
        +int BranchId
        +int LastSequence
    }
    class StudyProgram {
        +int Id
        +string Name
        +DateTimeOffset CreatedAt
    }
    class Course {
        +int Id
        +int ProgramId
        +string Name
        +long Fee
        +DateTimeOffset UpdatedAt
    }
    class Student {
        +int Id
        +string Name
        +string Mobile
        +decimal DiscountPercent
        +long TotalFee
        +long TotalDiscount
        +long TotalPayable
        +long TotalPaid
        +DateTimeOffset AdmittedAt
    }
    class StudentCourse {
        +int StudentId
        +int CourseId
        +int Position
        +long Fee
        +long Discount
        +long Payable
    }
    class Payment {
        +long Id
        +int Sequence
        +string ReceiptNo
        +long Amount
        +DateTimeOffset ReceivedAt
        +DateTimeOffset RecordedAt
    }
    class PaymentReversal {
        +long Id
        +long PaymentId
        +string Reason
        +DateTimeOffset ReversedAt
        +int? PerformedAtBranchId
    }
    class IdempotencyRecord {
        +string Key
        +string RequestHash
        +int? StatusCode
        +string? Location
        +string? ResponseBody
        +DateTimeOffset CreatedAt
    }
    Branch "1" -- "1" BranchReceiptCounter : numbers receipts with
    StudyProgram "1" *-- "1..*" Course : contains
    Branch "1" --> "*" Student : admits
    StudyProgram "1" --> "*" Student : enrols
    Student "1" *-- "1..*" StudentCourse : fee snapshot
    Course "1" --> "*" StudentCourse : snapshotted in
    Student "1" --> "*" Payment : pays
    Branch "1" --> "*" Payment : takes
    Payment "1" -- "0..1" PaymentReversal : reversed by
    Branch "1" --> "*" PaymentReversal : performs
```

| Rule | Where it is enforced |
|------|----------------------|
| `TotalPaid` is between 0 and `TotalPayable` | CHECK `ck_students_total_paid` |
| `TotalPayable = TotalFee - TotalDiscount` | CHECK `ck_students_totals` |
| One receipt sequence per branch, 1 to 9,999,999 | unique index on `(branch_id, sequence)`, CHECK `ck_payments_sequence` |
| A counter only moves forward by one, and is never deleted | trigger `branch_receipt_counters_forward_only` |
| A payment or reversal is never changed or deleted | triggers on `payments` and `payment_reversals` |
| A payment is reversed at most once | unique index on `payment_reversals.payment_id` |
| A course's fee in `StudentCourse` never follows later fee changes | copied at admission, never updated |

`IdempotencyRecord` stands alone: it is keyed by the request's Idempotency-Key and deleted after 24 hours.

**Evidence:** `backend/src/Ledger.Api/Data/Entities.cs`, `backend/src/Ledger.Api/Data/LedgerDbContext.cs`,
`backend/src/Ledger.Api/Data/Migrations/`
