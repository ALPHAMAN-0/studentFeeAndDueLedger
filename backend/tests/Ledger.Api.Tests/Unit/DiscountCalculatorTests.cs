using Ledger.Api.Domain;

namespace Ledger.Api.Tests.Unit;

public sealed class DiscountCalculatorTests
{
    private static IReadOnlyList<CourseFee> Fees(params long[] fees) =>
        fees.Select((fee, i) => new CourseFee(i + 1, fee)).ToList();

    [Fact]
    public void TotalDiscount_RoundsExactHalfUp_AsInTheBrief()
    {
        // 1750 × 5% = 87.5 → 88 (the brief's own example)
        var result = DiscountCalculator.Calculate(Fees(1750), 5m);

        result.TotalDiscount.Should().Be(88);
        result.TotalPayable.Should().Be(1662);
    }

    [Fact]
    public void TotalDiscount_RoundsHalfUp_NotToEven()
    {
        // 1730 × 5% = 86.5 → 87. Banker's rounding (the .NET default) would give 86.
        var result = DiscountCalculator.Calculate(Fees(1730), 5m);

        result.TotalDiscount.Should().Be(87);
    }

    [Fact]
    public void TotalDiscount_RoundsBelowHalfDown()
    {
        // 1000 × 12.34% = 123.4 → 123
        DiscountCalculator.Calculate(Fees(1000), 12.34m).TotalDiscount.Should().Be(123);
    }

    [Fact]
    public void TotalDiscount_UsesTwoDecimalPercentExactly()
    {
        // 999 × 33.33% = 332.9667 → 333
        DiscountCalculator.Calculate(Fees(999), 33.33m).TotalDiscount.Should().Be(333);
    }

    [Fact]
    public void TotalDiscount_IsRoundedOnceOnTheTotal_NotPerCourse()
    {
        // Each course alone would be 87.5 → 88, giving 176. The brief rounds the total: 175.
        var result = DiscountCalculator.Calculate(Fees(1750, 1750), 5m);

        result.TotalFee.Should().Be(3500);
        result.TotalDiscount.Should().Be(175);
        result.Courses.Sum(c => c.Discount).Should().Be(175);
    }

    [Fact]
    public void ZeroPercent_GivesNoDiscount()
    {
        var result = DiscountCalculator.Calculate(Fees(15000, 15000), 0m);

        result.TotalDiscount.Should().Be(0);
        result.TotalPayable.Should().Be(30000);
        result.Courses.Should().AllSatisfy(c => c.Payable.Should().Be(c.Fee));
    }

    [Fact]
    public void HundredPercent_MakesEverythingFree()
    {
        var result = DiscountCalculator.Calculate(Fees(15000, 10000), 100m);

        result.TotalDiscount.Should().Be(25000);
        result.TotalPayable.Should().Be(0);
        result.Courses.Should().AllSatisfy(c => c.Discount.Should().Be(c.Fee));
    }

    [Fact]
    public void Split_GivesLeftoverTakaToLargestRemainders_ThenToEarlierCourses()
    {
        // Each course: 100 × 33.33% = 33.33. Total 99.99 → 100. Floors 33+33+33 = 99, one taka left.
        var result = DiscountCalculator.Calculate(Fees(100, 100, 100), 33.33m);

        result.TotalDiscount.Should().Be(100);
        result.Courses.Select(c => c.Discount).Should().Equal(34, 33, 33);
    }

    [Theory]
    [InlineData(15)]
    [InlineData(12.5)]
    [InlineData(33.33)]
    [InlineData(0.01)]
    [InlineData(99.99)]
    [InlineData(66.67)]
    public void Split_AlwaysAddsUpToTheTotals(double percent)
    {
        var result = DiscountCalculator.Calculate(Fees(15000, 12500, 9999, 1), (decimal)percent);

        result.Courses.Sum(c => c.Discount).Should().Be(result.TotalDiscount);
        result.Courses.Sum(c => c.Payable).Should().Be(result.TotalPayable);
        result.TotalPayable.Should().Be(result.TotalFee - result.TotalDiscount);
        result.Courses.Should().AllSatisfy(c =>
        {
            c.Discount.Should().BeInRange(0, c.Fee);
            c.Payable.Should().Be(c.Fee - c.Discount);
        });
    }

    [Fact]
    public void Courses_KeepTheirIdsAndOrder()
    {
        var result = DiscountCalculator.Calculate(
            [new CourseFee(7, 15000), new CourseFee(3, 9000)], 10m);

        result.Courses.Select(c => c.CourseId).Should().Equal(7, 3);
        result.Courses.Select(c => c.Fee).Should().Equal(15000, 9000);
    }

    [Fact]
    public void Rejects_AnEmptyCourseList()
    {
        var act = () => DiscountCalculator.Calculate([], 10m);
        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Rejects_ANegativeFee()
    {
        var act = () => DiscountCalculator.Calculate(Fees(-1), 10m);
        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Theory]
    [InlineData(-0.01)]
    [InlineData(100.01)]
    [InlineData(12.345)]
    public void Rejects_AnInvalidPercent(double percent)
    {
        var act = () => DiscountCalculator.Calculate(Fees(1000), (decimal)percent);
        act.Should().Throw<ArgumentOutOfRangeException>();
    }
}
