using Npgsql;
using StackExchange.Redis;

namespace Ledger.Api.Infrastructure;

/// <summary>
/// Hosting platforms (Neon, Render, Upstash, ...) give URL-style connection strings in
/// DATABASE_URL / REDIS_URL. Npgsql and StackExchange.Redis each want their own format.
/// </summary>
public static class ConnectionUrls
{
    public static string ToNpgsql(string databaseUrl)
    {
        if (!Uri.TryCreate(databaseUrl, UriKind.Absolute, out var uri) || uri.Scheme is not ("postgres" or "postgresql"))
        {
            throw new ArgumentException(
                "DATABASE_URL must look like postgres://user:password@host:5432/database.", nameof(databaseUrl));
        }

        var (user, password) = UserInfo(uri);
        var builder = new NpgsqlConnectionStringBuilder
        {
            Host = uri.Host,
            Port = uri.Port > 0 ? uri.Port : 5432,
            Database = Uri.UnescapeDataString(uri.AbsolutePath.TrimStart('/')),
            Username = user,
            Password = password,
        };

        var sslMode = QueryValue(uri, "sslmode")?.Replace("-", string.Empty, StringComparison.Ordinal);
        if (sslMode is not null && Enum.TryParse<SslMode>(sslMode, ignoreCase: true, out var mode))
        {
            builder.SslMode = mode;
        }
        else if (!IsLocalHost(uri.Host))
        {
            builder.SslMode = SslMode.Require; // a hosted database is reached over the internet: never in plain text
        }

        // Serverless PostgreSQL (Neon) sleeps after about 5 idle minutes and drops open connections. Closing idle
        // pooled connections after a minute means no dead connection is waiting in the pool when it wakes up.
        builder.ConnectionIdleLifetime = 60;
        builder.MaxPoolSize = 20; // free database plans allow few connections
        return builder.ConnectionString;
    }

    /// <summary>localhost, a loopback address, or a one-word name such as a docker compose service.</summary>
    private static bool IsLocalHost(string host) =>
        host is "localhost" || !host.Contains('.', StringComparison.Ordinal) || (System.Net.IPAddress.TryParse(host, out var ip) && System.Net.IPAddress.IsLoopback(ip));

    public static string ToRedis(string redisUrl)
    {
        if (!Uri.TryCreate(redisUrl, UriKind.Absolute, out var uri) || uri.Scheme is not ("redis" or "rediss"))
        {
            throw new ArgumentException("REDIS_URL must look like redis://host:6379 or rediss://user:password@host:6379.", nameof(redisUrl));
        }

        var options = new ConfigurationOptions
        {
            AbortOnConnectFail = false,
            Ssl = uri.Scheme == "rediss",
        };
        options.EndPoints.Add(uri.Host, uri.Port > 0 ? uri.Port : 6379);

        var (user, password) = UserInfo(uri);
        if (!string.IsNullOrEmpty(user))
        {
            options.User = user;
        }

        if (!string.IsNullOrEmpty(password))
        {
            options.Password = password;
        }

        return options.ToString(includePassword: true);
    }

    private static (string? User, string? Password) UserInfo(Uri uri)
    {
        if (string.IsNullOrEmpty(uri.UserInfo))
        {
            return (null, null);
        }

        var parts = uri.UserInfo.Split(':', 2);
        return (Uri.UnescapeDataString(parts[0]), parts.Length > 1 ? Uri.UnescapeDataString(parts[1]) : null);
    }

    private static string? QueryValue(Uri uri, string name) =>
        uri.Query.TrimStart('?')
            .Split('&', StringSplitOptions.RemoveEmptyEntries)
            .Select(pair => pair.Split('=', 2))
            .Where(kv => string.Equals(kv[0], name, StringComparison.OrdinalIgnoreCase) && kv.Length == 2)
            .Select(kv => Uri.UnescapeDataString(kv[1]))
            .FirstOrDefault();
}
