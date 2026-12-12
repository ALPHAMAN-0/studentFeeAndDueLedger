namespace Ledger.Api.Domain;

public static class BangladeshTime
{
    public static DateOnly DateOf(DateTimeOffset instant) => throw new NotImplementedException();

    public static DateOnly Today(TimeProvider clock) => throw new NotImplementedException();

    public static (DateTimeOffset StartUtc, DateTimeOffset EndUtc) DayBounds(DateOnly date) =>
        throw new NotImplementedException();

    public static bool TryParseInstant(string? text, out DateTimeOffset utc) => throw new NotImplementedException();
}
