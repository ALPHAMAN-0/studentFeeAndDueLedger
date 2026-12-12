namespace Ledger.Api.Domain;

/// <summary>A course and its fee at the moment of admission.</summary>
public sealed record CourseFee(int CourseId, long Fee);

/// <summary>What one course costs the student after the discount.</summary>
public sealed record CourseCharge(int CourseId, long Fee, long Discount, long Payable);

public sealed record FeeBreakdown(
    IReadOnlyList<CourseCharge> Courses,
    long TotalFee,
    long TotalDiscount,
    long TotalPayable);

public static class DiscountCalculator
{
    public static FeeBreakdown Calculate(IReadOnlyList<CourseFee> courses, decimal discountPercent) =>
        throw new NotImplementedException();
}
