namespace Ledger.Api.Data;

// Database rows. Table and column names are snake_case (EFCore.NamingConventions). Money is whole taka in
// bigint columns and long properties; times are timestamptz, always written in UTC.

public sealed class Branch
{
    public int Id { get; set; }

    public required string Name { get; set; }

    /// <summary>101 to 999; the first 3 digits of every receipt number of the branch.</summary>
    public int Code { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
}

/// <summary>
/// The branch's last used receipt sequence. Incremented inside the payment transaction, so a payment
/// that rolls back gives its number back and receipt numbers stay gap-free (a database SEQUENCE would not).
/// </summary>
public sealed class BranchReceiptCounter
{
    public int BranchId { get; set; }

    public Branch Branch { get; set; } = null!;

    public int LastSequence { get; set; }
}

/// <summary>A program (batch), such as "Web Development - Spring 2027 Batch". Named so it does not clash with Program.</summary>
public sealed class StudyProgram
{
    public int Id { get; set; }

    public required string Name { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public List<Course> Courses { get; set; } = [];
}

public sealed class Course
{
    public int Id { get; set; }

    public int ProgramId { get; set; }

    public required string Name { get; set; }

    /// <summary>The current fee. Students keep the fee they were admitted with (see StudentCourse).</summary>
    public long Fee { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }
}

public sealed class Student
{
    public int Id { get; set; }

    public required string Name { get; set; }

    public required string Mobile { get; set; }

    public int BranchId { get; set; }

    public Branch Branch { get; set; } = null!;

    public int ProgramId { get; set; }

    public StudyProgram Program { get; set; } = null!;

    public decimal DiscountPercent { get; set; }

    public long TotalFee { get; set; }

    public long TotalDiscount { get; set; }

    public long TotalPayable { get; set; }

    /// <summary>Sum of the student's payments that are not reversed. Kept in step inside every payment and reversal transaction.</summary>
    public long TotalPaid { get; set; }

    public DateTimeOffset AdmittedAt { get; set; }

    public List<StudentCourse> Courses { get; set; } = [];

    public List<Payment> Payments { get; set; } = [];
}

/// <summary>The fee, discount and payable of one course, fixed at admission.</summary>
public sealed class StudentCourse
{
    public int StudentId { get; set; }

    public int CourseId { get; set; }

    public int Position { get; set; }

    public required string Name { get; set; }

    public long Fee { get; set; }

    public long Discount { get; set; }

    public long Payable { get; set; }
}

/// <summary>Never updated or deleted (a database trigger refuses both). A mistake is corrected with a reversal.</summary>
public sealed class Payment
{
    public long Id { get; set; }

    public int StudentId { get; set; }

    public Student Student { get; set; } = null!;

    /// <summary>The branch that took the money.</summary>
    public int BranchId { get; set; }

    public Branch Branch { get; set; } = null!;

    public int Sequence { get; set; }

    public required string ReceiptNo { get; set; }

    public long Amount { get; set; }

    public DateTimeOffset ReceivedAt { get; set; }

    public DateTimeOffset RecordedAt { get; set; }

    public PaymentReversal? Reversal { get; set; }
}

/// <summary>At most one per payment (unique index). Never updated or deleted.</summary>
public sealed class PaymentReversal
{
    public long Id { get; set; }

    public long PaymentId { get; set; }

    public Payment Payment { get; set; } = null!;

    public required string Reason { get; set; }

    public DateTimeOffset ReversedAt { get; set; }

    /// <summary>The branch the reversal was made from, kept for the audit trail. It is counted at the payment's branch.</summary>
    public int? PerformedAtBranchId { get; set; }

    public Branch? PerformedAtBranch { get; set; }
}

/// <summary>The stored outcome of a request sent with an Idempotency-Key header.</summary>
public sealed class IdempotencyRecord
{
    public required string Key { get; set; }

    public required string RequestHash { get; set; }

    public int? StatusCode { get; set; }

    public string? Location { get; set; }

    public string? ResponseBody { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
}
