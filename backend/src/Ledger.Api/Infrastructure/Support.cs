using System.Globalization;
using Ledger.Api.Infrastructure.Http;
using Npgsql;

namespace Ledger.Api.Infrastructure;

public static class Clock
{
    /// <summary>Now in UTC, cut to whole microseconds: what PostgreSQL stores, so a returned time equals the saved one.</summary>
    public static DateTimeOffset UtcNowForDb(this TimeProvider clock) => ForDb(clock.GetUtcNow());

    public static DateTimeOffset ForDb(DateTimeOffset instant)
    {
        var utc = instant.ToUniversalTime();
        return utc.AddTicks(-(utc.Ticks % 10));
    }
}

public static class Money
{
    public const long MaxFee = 10_000_000;
    public const long MaxPayment = 10_000_000;

    /// <summary>12500 → "12,500".</summary>
    public static string Taka(long amount) => amount.ToString("N0", CultureInfo.InvariantCulture);

    public static void ValidateFee(long? fee, string field, ErrorBag errors)
    {
        if (fee is null)
        {
            errors.Add(field, "Enter the fee.");
        }
        else if (fee is < 0 or > MaxFee)
        {
            errors.Add(field, $"The fee must be from 0 to {Taka(MaxFee)} taka.");
        }
    }

    /// <summary>15.00 → 15, so the JSON shows the percent the way it was typed.</summary>
    public static decimal Normalize(decimal value) => value / 1.0000000000000000000000000000m;
}

public static class Text
{
    /// <summary>Trims the value and records an error when it is empty or longer than <paramref name="maxLength"/>.</summary>
    public static string Required(string? value, string field, int maxLength, string missingMessage, ErrorBag errors)
    {
        var trimmed = value?.Trim() ?? string.Empty;
        if (trimmed.Length == 0)
        {
            errors.Add(field, missingMessage);
        }
        else if (trimmed.Length > maxLength)
        {
            errors.Add(field, $"Use at most {maxLength} characters.");
        }

        return trimmed;
    }
}

public static class PostgresErrors
{
    public static bool IsUniqueViolation(this Exception exception, string table) =>
        Find(exception) is { SqlState: PostgresErrorCodes.UniqueViolation } error && error.TableName == table;

    private static PostgresException? Find(Exception? exception)
    {
        for (; exception is not null; exception = exception.InnerException)
        {
            if (exception is PostgresException postgres)
            {
                return postgres;
            }
        }

        return null;
    }
}
