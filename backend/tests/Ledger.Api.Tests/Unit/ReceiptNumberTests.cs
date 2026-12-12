using Ledger.Api.Domain;

namespace Ledger.Api.Tests.Unit;

public sealed class ReceiptNumberTests
{
    [Theory]
    [InlineData(101, 1, "1010000001")]
    [InlineData(101, 2, "1010000002")]
    [InlineData(250, 1234567, "2501234567")]
    [InlineData(999, 9_999_999, "9999999999")]
    public void Format_IsBranchCodeThenSevenDigitRunningNumber(int branchCode, int sequence, string expected)
    {
        ReceiptNumber.Format(branchCode, sequence).Should().Be(expected);
    }

    [Fact]
    public void Format_IsAlwaysTenDigits()
    {
        ReceiptNumber.Format(101, 1).Should().HaveLength(10).And.MatchRegex("^[0-9]{10}$");
    }

    [Theory]
    [InlineData(100)]
    [InlineData(1000)]
    [InlineData(0)]
    public void Format_RejectsBranchCodesOutsideThreeDigits(int branchCode)
    {
        var act = () => ReceiptNumber.Format(branchCode, 1);
        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(10_000_000)]
    public void Format_RejectsSequencesOutsideOneToMax(int sequence)
    {
        var act = () => ReceiptNumber.Format(101, sequence);
        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void BranchCodeOf_ReadsTheFirstThreeDigits()
    {
        ReceiptNumber.BranchCodeOf("2501234567").Should().Be(250);
    }
}
