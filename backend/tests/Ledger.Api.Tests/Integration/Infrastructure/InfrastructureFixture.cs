using Testcontainers.PostgreSql;
using Testcontainers.Redis;

[assembly: AssemblyFixture(typeof(Ledger.Api.Tests.Integration.Infrastructure.InfrastructureFixture))]

namespace Ledger.Api.Tests.Integration.Infrastructure;

/// <summary>
/// One real PostgreSQL and one real Redis for the whole test run (Testcontainers), plus one shared
/// API instance. Tests that need their own clock, a broken Redis, or a second app instance create
/// extra factories against the same database, just like several production instances would.
/// Every test makes its own branches, programs and students, so tests never step on each other.
/// </summary>
public sealed class InfrastructureFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17-alpine")
        .WithCommand("-c", "max_connections=500")
        .Build();

    private readonly RedisContainer _redis = new RedisBuilder("redis:7-alpine").Build();

    private readonly Lazy<LedgerApiFactory> _sharedApi;

    public InfrastructureFixture()
    {
        _sharedApi = new Lazy<LedgerApiFactory>(() => new LedgerApiFactory(this), LazyThreadSafetyMode.ExecutionAndPublication);
    }

    public string PostgresConnectionString => _postgres.GetConnectionString();

    public string RedisConnectionString => _redis.GetConnectionString();

    /// <summary>A client for the shared API instance (real clock, real Redis).</summary>
    public HttpClient CreateClient() => _sharedApi.Value.CreateClient();

    /// <summary>A separate API instance on the same database and Redis.</summary>
    public LedgerApiFactory CreateFactory(TimeProvider? clock = null, string? redisConnectionString = null) =>
        new(this, clock, redisConnectionString);

    public async ValueTask InitializeAsync() =>
        await Task.WhenAll(_postgres.StartAsync(), _redis.StartAsync());

    public async ValueTask DisposeAsync()
    {
        if (_sharedApi.IsValueCreated)
        {
            await _sharedApi.Value.DisposeAsync();
        }

        await _postgres.DisposeAsync();
        await _redis.DisposeAsync();
    }
}
