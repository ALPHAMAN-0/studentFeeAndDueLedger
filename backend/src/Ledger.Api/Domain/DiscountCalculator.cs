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

/// <summary>
/// The brief's rule: total discount = total fee × discountPercent ÷ 100, rounded to whole taka
/// with an exact .5 going up. The total is rounded once; the per-course split (shown on screen)
/// gives each course the floor of its exact share and hands the leftover taka to the courses with
/// the largest remainders (earlier courses first on ties), so the parts always add up to the total.
/// </summary>
public static class DiscountCalculator
{
    public static FeeBreakdown Calculate(IReadOnlyList<CourseFee> courses, decimal discountPercent)
    {
        ArgumentNullException.ThrowIfNull(courses);
        if (courses.Count == 0)
        {
            throw new ArgumentException("At least one course is required.", nameof(courses));
        }

        if (!DiscountPercent.IsValid(discountPercent))
        {
            throw new ArgumentOutOfRangeException(
                nameof(discountPercent), discountPercent, "Discount must be 0 to 100 with at most 2 decimals.");
        }

        if (courses.Any(c => c.Fee < 0))
        {
            throw new ArgumentOutOfRangeException(nameof(courses), "A course fee cannot be negative.");
        }

        // decimal, not double: an exact .5 must stay exactly .5 for the rounding rule to hold.
        var totalFee = checked(courses.Sum(c => c.Fee));
        var totalDiscount = RoundHalfUp(totalFee * discountPercent / 100m);

        var shares = courses
            .Select((course, index) =>
            {
                var exact = course.Fee * discountPercent / 100m;
                var floor = decimal.Floor(exact);
                return (Index: index, Course: course, Floor: (long)floor, Remainder: exact - floor);
            })
            .ToList();

        var leftover = totalDiscount - shares.Sum(s => s.Floor);
        var getsOneMore = shares
            .OrderByDescending(s => s.Remainder)
            .ThenBy(s => s.Index)
            .Take((int)leftover)
            .Select(s => s.Index)
            .ToHashSet();

        var charges = shares
            .Select(s =>
            {
                var discount = s.Floor + (getsOneMore.Contains(s.Index) ? 1 : 0);
                return new CourseCharge(s.Course.CourseId, s.Course.Fee, discount, s.Course.Fee - discount);
            })
            .ToList();

        return new FeeBreakdown(charges, totalFee, totalDiscount, totalFee - totalDiscount);
    }

    /// <summary>
    /// Math.Round defaults to banker's rounding (86.5 → 86). For the non-negative amounts here,
    /// AwayFromZero is exactly "half up" (86.5 → 87, 87.5 → 88).
    /// </summary>
    private static long RoundHalfUp(decimal value) =>
        (long)Math.Round(value, 0, MidpointRounding.AwayFromZero);
}
