using System.Globalization;
using Ledger.Api.Data;
using Ledger.Api.Infrastructure;

namespace Ledger.Api.Contracts;

// The JSON shapes of docs/api.md. Money is whole taka (long); times are UTC and are written with a Z.

public sealed record BranchDto(int Id, string Name, string Code)
{
    public static BranchDto From(Branch branch) =>
        new(branch.Id, branch.Name, branch.Code.ToString("D3", CultureInfo.InvariantCulture));
}

public sealed record CourseDto(int Id, int ProgramId, string Name, long Fee)
{
    public static CourseDto From(Course course) => new(course.Id, course.ProgramId, course.Name, course.Fee);
}

public sealed record ProgramDto(int Id, string Name, IReadOnlyList<CourseDto> Courses)
{
    public static ProgramDto From(StudyProgram program) =>
        new(program.Id, program.Name, [.. program.Courses.OrderBy(c => c.Id).Select(CourseDto.From)]);
}

public sealed record ProgramRefDto(int Id, string Name);

public sealed record StudentCourseDto(int CourseId, string Name, long Fee, long Discount, long Payable);

public sealed record ReversalDto(
    long Id, long PaymentId, string Reason, DateTimeOffset ReversedAt, BranchDto Branch, BranchDto? PerformedAtBranch)
{
    /// <summary><paramref name="paymentBranch"/> is where the reversal is counted: the branch that took the money.</summary>
    public static ReversalDto From(PaymentReversal reversal, Branch paymentBranch, Branch? performedAt) =>
        new(reversal.Id, reversal.PaymentId, reversal.Reason, reversal.ReversedAt, BranchDto.From(paymentBranch),
            performedAt is null ? null : BranchDto.From(performedAt));
}

public sealed record PaymentDto(
    long Id, int StudentId, string ReceiptNo, long Amount, DateTimeOffset ReceivedAt, DateTimeOffset RecordedAt,
    BranchDto Branch, ReversalDto? Reversal)
{
    /// <summary>Needs Branch and Reversal.PerformedAtBranch loaded.</summary>
    public static PaymentDto From(Payment payment) =>
        new(payment.Id, payment.StudentId, payment.ReceiptNo, payment.Amount, payment.ReceivedAt, payment.RecordedAt,
            BranchDto.From(payment.Branch),
            payment.Reversal is null ? null : ReversalDto.From(payment.Reversal, payment.Branch, payment.Reversal.PerformedAtBranch));
}

public sealed record StudentSummaryDto(
    int Id, string Name, string Mobile, BranchDto Branch, ProgramRefDto Program, decimal DiscountPercent,
    long TotalPayable, long TotalPaid, long Due, DateTimeOffset AdmittedAt)
{
    public static StudentSummaryDto From(Student student) => From(student, student.Branch, student.Program);

    public static StudentSummaryDto From(Student student, Branch branch, StudyProgram program) =>
        new(student.Id, student.Name, student.Mobile, BranchDto.From(branch), new ProgramRefDto(program.Id, program.Name),
            Money.Normalize(student.DiscountPercent), student.TotalPayable, student.TotalPaid,
            student.TotalPayable - student.TotalPaid, student.AdmittedAt);
}

public sealed record StudentDetailsDto(
    int Id, string Name, string Mobile, BranchDto Branch, ProgramRefDto Program, decimal DiscountPercent,
    long TotalPayable, long TotalPaid, long Due, DateTimeOffset AdmittedAt,
    IReadOnlyList<StudentCourseDto> Courses, long TotalFee, long TotalDiscount, IReadOnlyList<PaymentDto> Payments)
{
    /// <summary>Needs Branch, Program, Courses and Payments (with their Branch and Reversal) loaded.</summary>
    public static StudentDetailsDto From(Student student) => From(student, student.Branch, student.Program);

    public static StudentDetailsDto From(Student student, Branch branch, StudyProgram program)
    {
        var summary = StudentSummaryDto.From(student, branch, program);
        return new StudentDetailsDto(
            summary.Id, summary.Name, summary.Mobile, summary.Branch, summary.Program, summary.DiscountPercent,
            summary.TotalPayable, summary.TotalPaid, summary.Due, summary.AdmittedAt,
            [.. student.Courses.OrderBy(c => c.Position).Select(c => new StudentCourseDto(c.CourseId, c.Name, c.Fee, c.Discount, c.Payable))],
            student.TotalFee,
            student.TotalDiscount,
            [.. student.Payments.OrderBy(p => p.Id).Select(PaymentDto.From)]);
    }
}

public sealed record CollectionPaymentDto(
    long PaymentId, string ReceiptNo, int StudentId, string StudentName, long Amount, DateTimeOffset ReceivedAt);

public sealed record CollectionReversalDto(
    long ReversalId, long PaymentId, string ReceiptNo, int StudentId, string StudentName, long Amount, string Reason,
    DateTimeOffset ReversedAt, DateTimeOffset PaymentReceivedAt);

public sealed record CollectionReportDto(
    BranchDto Branch, string Date, string TimeZone, IReadOnlyList<CollectionPaymentDto> Payments,
    IReadOnlyList<CollectionReversalDto> Reversals, int PaymentCount, long TotalCollected, int ReversalCount,
    long TotalReversed, long NetCollection);

public sealed record ProgramDueDto(
    int ProgramId, string ProgramName, int StudentCount, long TotalPayable, long TotalPaid, long TotalDue);

public sealed record DueReportDto(
    BranchDto Branch, IReadOnlyList<ProgramDueDto> Programs, int StudentCount, long TotalPayable, long TotalPaid, long TotalDue);

public sealed record HealthDto(string Status, string Database, string Redis);
