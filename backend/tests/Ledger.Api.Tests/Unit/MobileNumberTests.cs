using Ledger.Api.Domain;

namespace Ledger.Api.Tests.Unit;

public sealed class MobileNumberTests
{
    [Theory]
    [InlineData("01712345678", "01712345678")]
    [InlineData("01312345678", "01312345678")]
    [InlineData("01912345678", "01912345678")]
    [InlineData("+8801712345678", "01712345678")]
    [InlineData("8801712345678", "01712345678")]
    [InlineData("017-1234-5678", "01712345678")]
    [InlineData(" 01712 345678 ", "01712345678")]
    [InlineData("+880 1712-345678", "01712345678")]
    public void TryNormalize_AcceptsBangladeshMobiles(string input, string expected)
    {
        MobileNumber.TryNormalize(input, out var normalized).Should().BeTrue();
        normalized.Should().Be(expected);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    [InlineData("0171234567")]
    [InlineData("017123456789")]
    [InlineData("01212345678")]
    [InlineData("02712345678")]
    [InlineData("abcdefghijk")]
    [InlineData("+1 01712345678")]
    [InlineData("0171234567a")]
    public void TryNormalize_RejectsAnythingElse(string? input)
    {
        MobileNumber.TryNormalize(input, out _).Should().BeFalse();
    }
}
