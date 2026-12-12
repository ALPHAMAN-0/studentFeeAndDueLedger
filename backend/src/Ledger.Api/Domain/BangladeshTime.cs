using System.Globalization;
using System.Text.RegularExpressions;

namespace Ledger.Api.Domain;

/// <summary>
/// "A day" in this system is a Bangladesh day (Asia/Dhaka, UTC+6), whatever timezone the server
/// runs in. Instants are stored in UTC; this class converts between the two.
/// </summary>
public static partial class BangladeshTime
{
    public const string TimeZoneId = "Asia/Dhaka";

    public static TimeZoneInfo Zone { get; } = ResolveZone();

    public static DateOnly DateOf(DateTimeOffset instant) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(instant, Zone).DateTime);

    public static DateOnly Today(TimeProvider clock) => DateOf(clock.GetUtcNow());

    /// <summary>The UTC range [start, end) of a Bangladesh calendar day.</summary>
    public static (DateTimeOffset StartUtc, DateTimeOffset EndUtc) DayBounds(DateOnly date) =>
        (LocalToUtc(date.ToDateTime(TimeOnly.MinValue)), LocalToUtc(date.AddDays(1).ToDateTime(TimeOnly.MinValue)));

    /// <summary>
    /// Reads an ISO 8601 date-time. With "Z" or an offset the instant is taken as given; without an
    /// offset it is read as Bangladesh local time (never as the server's local time). The result is UTC.
    /// </summary>
    public static bool TryParseInstant(string? text, out DateTimeOffset utc)
    {
        utc = default;
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        var match = IsoDateTime().Match(text.Trim());
        if (!match.Success)
        {
            return false;
        }

        if (match.Groups["offset"].Success)
        {
            if (!DateTimeOffset.TryParse(match.Value, CultureInfo.InvariantCulture, DateTimeStyles.None, out var withOffset))
            {
                return false;
            }

            utc = withOffset.ToUniversalTime();
            return true;
        }

        if (!DateTime.TryParse(match.Value, CultureInfo.InvariantCulture, DateTimeStyles.None, out var local))
        {
            return false;
        }

        utc = LocalToUtc(local);
        return true;
    }

    private static DateTimeOffset LocalToUtc(DateTime dhakaLocal) =>
        new(TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(dhakaLocal, DateTimeKind.Unspecified), Zone), TimeSpan.Zero);

    private static TimeZoneInfo ResolveZone()
    {
        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById(TimeZoneId);
        }
        catch (Exception e) when (e is TimeZoneNotFoundException or InvalidTimeZoneException)
        {
            // Slim containers may ship without tzdata. Bangladesh has kept a fixed UTC+6 since 2009.
            return TimeZoneInfo.CreateCustomTimeZone(TimeZoneId, TimeSpan.FromHours(6), "Bangladesh Time", "Bangladesh Time");
        }
    }

    [GeneratedRegex(@"^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}(:\d{2}(\.\d{1,7})?)?(?<offset>Z|[+-]\d{2}:\d{2})?$")]
    private static partial Regex IsoDateTime();
}
