using Ledger.Api.Domain;

namespace Ledger.Api.Tests.Unit;

public sealed class DiscountPercentTests
{
    [Theory]
    [InlineData("0")]
    [InlineData("100")]
    [InlineData("15")]
    [InlineData("15.5")]
    [InlineData("12.25")]
    [InlineData("0.01")]
    [InlineData("99.99")]
    [InlineData("15.50")]
    public void Accepts_ZeroToHundred_WithAtMostTwoDecimals(string value)
    {
        DiscountPercent.IsValid(decimal.Parse(value, System.Globalization.CultureInfo.InvariantCulture))
            .Should().BeTrue();
    }

    [Theory]
    [InlineData("-0.01")]
    [InlineData("-1")]
    [InlineData("100.01")]
    [InlineData("101")]
    [InlineData("12.345")]
    [InlineData("0.001")]
    public void Rejects_OutOfRangeOrTooManyDecimals(string value)
    {
        DiscountPercent.IsValid(decimal.Parse(value, System.Globalization.CultureInfo.InvariantCulture))
            .Should().BeFalse();
    }
}
