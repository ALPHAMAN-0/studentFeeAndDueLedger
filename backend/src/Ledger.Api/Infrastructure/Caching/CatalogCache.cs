using Ledger.Api.Infrastructure.Http;
using StackExchange.Redis;

namespace Ledger.Api.Infrastructure.Caching;

/// <summary>
/// One Redis connection per app instance. Commands fail fast while Redis is down (no queueing), and
/// callers then go straight to PostgreSQL, so Redis being down makes the API slower, never wrong.
/// </summary>
public sealed class RedisConnection(string? configuration, ILogger<RedisConnection> logger) : IAsyncDisposable
{
    private readonly Lazy<Task<ConnectionMultiplexer?>> _connection = new(() => ConnectAsync(configuration, logger));

    /// <summary>The Redis database while connected, otherwise null.</summary>
    public async Task<IDatabase?> GetDatabaseAsync()
    {
        if (configuration is null)
        {
            return null;
        }

        var multiplexer = await _connection.Value;
        return multiplexer is { IsConnected: true } ? multiplexer.GetDatabase() : null;
    }

    public async Task<bool> PingAsync()
    {
        try
        {
            var database = await GetDatabaseAsync();
            if (database is null)
            {
                return false;
            }

            await database.PingAsync();
            return true;
        }
        catch (Exception ex) when (CatalogCache.IsRedisFailure(ex))
        {
            return false;
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_connection.IsValueCreated && await _connection.Value is { } multiplexer)
        {
            await multiplexer.DisposeAsync();
        }
    }

    private static async Task<ConnectionMultiplexer?> ConnectAsync(string? configuration, ILogger logger)
    {
        try
        {
            var options = ConfigurationOptions.Parse(configuration!);
            options.AbortOnConnectFail = false;           // keep retrying in the background
            options.BacklogPolicy = BacklogPolicy.FailFast; // while disconnected, fail at once instead of waiting
            return await ConnectionMultiplexer.ConnectAsync(options);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Could not set up Redis. The API runs without the cache.");
            return null;
        }
    }
}

/// <summary>
/// Caches the catalog (branches, programs with their courses and current fees): read on every screen,
/// changed rarely. Nothing about money is cached; dues and payments are always read from PostgreSQL.
/// <para>
/// Entries live under a version token, <c>ledger:catalog:{version}:{name}</c>. A change commits to
/// PostgreSQL first and then sets a new version, so every app instance stops reading the old entries at
/// once. Old entries simply expire.
/// </para>
/// </summary>
public sealed class CatalogCache(RedisConnection redis, ApiJson json, ILogger<CatalogCache> logger)
{
    public const string VersionKey = "ledger:catalog:version";
    public static readonly TimeSpan EntryLifetime = TimeSpan.FromMinutes(5);

    /// <summary>The cached JSON, or the JSON of <paramref name="load"/> (which is then cached).</summary>
    public async Task<string> GetJsonAsync<T>(string name, Func<CancellationToken, Task<T>> load, CancellationToken ct)
    {
        var cache = await redis.GetDatabaseAsync();
        string? key = null;
        if (cache is not null)
        {
            try
            {
                key = $"ledger:catalog:{await CurrentVersionAsync(cache)}:{name}";
                var cached = await cache.StringGetAsync(key);
                if (cached.HasValue)
                {
                    return cached.ToString();
                }
            }
            catch (Exception ex) when (IsRedisFailure(ex))
            {
                logger.LogWarning(ex, "Redis read failed; reading {Name} from PostgreSQL.", name);
                key = null;
            }
        }

        var fresh = json.Serialize(await load(ct));
        if (cache is not null && key is not null)
        {
            try
            {
                await cache.StringSetAsync(key, fresh, EntryLifetime);
            }
            catch (Exception ex) when (IsRedisFailure(ex))
            {
                logger.LogWarning(ex, "Redis write failed; {Name} was not cached.", name);
            }
        }

        return fresh;
    }

    /// <summary>Call after the change is committed.</summary>
    public async Task InvalidateAsync()
    {
        try
        {
            var cache = await redis.GetDatabaseAsync();
            if (cache is null)
            {
                logger.LogWarning("Redis is unavailable, so the catalog version was not changed. Cached copies expire within {Lifetime}.", EntryLifetime);
                return;
            }

            await cache.StringSetAsync(VersionKey, NewVersion());
        }
        catch (Exception ex) when (IsRedisFailure(ex))
        {
            logger.LogWarning(ex, "Could not change the catalog version. Cached copies expire within {Lifetime}.", EntryLifetime);
        }
    }

    internal static bool IsRedisFailure(Exception ex) => ex is RedisException or TimeoutException or ObjectDisposedException;

    private static async Task<string> CurrentVersionAsync(IDatabase cache)
    {
        var version = await cache.StringGetAsync(VersionKey);
        if (version.HasValue)
        {
            return version.ToString();
        }

        await cache.StringSetAsync(VersionKey, NewVersion(), when: When.NotExists);
        return (await cache.StringGetAsync(VersionKey)).ToString();
    }

    private static string NewVersion() => Guid.NewGuid().ToString("N");
}
