namespace Ledger.Api.Infrastructure;

/// <summary>
/// Reads the connection settings. Either the .NET names (<c>ConnectionStrings__Postgres</c>,
/// <c>ConnectionStrings__Redis</c>) or the URLs hosting providers hand out (<c>DATABASE_URL</c>,
/// <c>REDIS_URL</c>). Values come from environment variables, never from committed files.
/// </summary>
public static class LedgerSettings
{
    public static string PostgresConnectionString(IConfiguration config)
    {
        var connectionString = config.GetConnectionString("Postgres");
        if (!string.IsNullOrWhiteSpace(connectionString))
        {
            return connectionString;
        }

        var url = config["DATABASE_URL"];
        return string.IsNullOrWhiteSpace(url)
            ? throw new InvalidOperationException("Set ConnectionStrings__Postgres or DATABASE_URL to the PostgreSQL database.")
            : ConnectionUrls.ToNpgsql(url);
    }

    /// <summary>Null when Redis is not configured: the API then runs without the cache.</summary>
    public static string? RedisConfiguration(IConfiguration config)
    {
        var connectionString = config.GetConnectionString("Redis");
        if (!string.IsNullOrWhiteSpace(connectionString))
        {
            return connectionString;
        }

        var url = config["REDIS_URL"];
        if (string.IsNullOrWhiteSpace(url))
        {
            return null;
        }

        return url.StartsWith("redis://", StringComparison.OrdinalIgnoreCase) || url.StartsWith("rediss://", StringComparison.OrdinalIgnoreCase)
            ? ConnectionUrls.ToRedis(url)
            : url;
    }

    /// <summary>Origins the UI is served from. Either a list (Cors:AllowedOrigins:0, ...) or one comma-separated value.</summary>
    public static string[] AllowedOrigins(IConfiguration config)
    {
        var section = config.GetSection("Cors:AllowedOrigins");
        var values = section.GetChildren().Select(c => c.Value).ToList();
        if (values.Count == 0 && section.Value is not null)
        {
            values = [.. section.Value.Split(',')];
        }

        return [.. values
            .Where(v => !string.IsNullOrWhiteSpace(v))
            .Select(v => v!.Trim().TrimEnd('/'))
            .Distinct(StringComparer.OrdinalIgnoreCase)];
    }
}
