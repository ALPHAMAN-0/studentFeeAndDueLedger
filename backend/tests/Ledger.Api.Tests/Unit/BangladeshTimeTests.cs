using Ledger.Api.Domain;
using Microsoft.Extensions.Time.Testing;

namespace Ledger.Api.Tests.Unit;

public sealed class BangladeshTimeTests
{
    private static DateTimeOffset Utc(int y, int mo, int d, int h, int mi, int s = 0) =>
        new(y, mo, d, h, mi, s, TimeSpan.Zero);

    [Fact]
    public void DateOf_MidnightInDhaka_IsSixPmUtcTheDayBefore()
    {
        BangladeshTime.DateOf(Utc(2026, 12, 11, 18, 0)).Should().Be(new DateOnly(2026, 12, 12));
    }

    [Fact]
    public void DateOf_OneSecondBeforeDhakaMidnight_IsStillThePreviousDay()
    {
        BangladeshTime.DateOf(Utc(2026, 12, 11, 17, 59, 59)).Should().Be(new DateOnly(2026, 12, 11));
    }

    [Fact]
    public void DayBounds_CoverDhakaMidnightToMidnight_InUtc()
    {
        var (start, end) = BangladeshTime.DayBounds(new DateOnly(2026, 12, 12));

        start.Should().Be(Utc(2026, 12, 11, 18, 0));
        end.Should().Be(Utc(2026, 12, 12, 18, 0));
        start.Offset.Should().Be(TimeSpan.Zero);
        end.Offset.Should().Be(TimeSpan.Zero);
    }

    [Fact]
    public void Today_UsesDhakaDate_NotTheServerOrUtcDate()
    {
        // 18:30 UTC on 11 Dec is 00:30 on 12 Dec in Dhaka.
        var clock = new FakeTimeProvider(Utc(2026, 12, 11, 18, 30));

        BangladeshTime.Today(clock).Should().Be(new DateOnly(2026, 12, 12));
    }

    [Theory]
    [InlineData("2026-12-12T10:30:00", "2026-12-12T04:30:00Z")]   // no offset → Dhaka time
    [InlineData("2026-12-12T10:30", "2026-12-12T04:30:00Z")]      // datetime-local style
    [InlineData("2026-12-12T10:30:00Z", "2026-12-12T10:30:00Z")]
    [InlineData("2026-12-12T10:30:00+06:00", "2026-12-12T04:30:00Z")]
    [InlineData("2026-12-12T10:30:00.250+06:00", "2026-12-12T04:30:00.250Z")]
    [InlineData("2026-12-12T00:15:00-05:00", "2026-12-12T05:15:00Z")]
    public void TryParseInstant_ReadsIso8601_TreatingMissingOffsetAsDhaka(string text, string expectedUtc)
    {
        BangladeshTime.TryParseInstant(text, out var instant).Should().BeTrue();

        instant.Should().Be(DateTimeOffset.Parse(expectedUtc, System.Globalization.CultureInfo.InvariantCulture));
        instant.Offset.Should().Be(TimeSpan.Zero);
    }

    [Theory]
    [InlineData("")]
    [InlineData("not a date")]
    [InlineData("12/12/2026 10:30")]
    [InlineData("2026-13-01T10:00:00")]
    [InlineData(null)]
    public void TryParseInstant_RejectsNonIsoText(string? text)
    {
        BangladeshTime.TryParseInstant(text, out _).Should().BeFalse();
    }
}
