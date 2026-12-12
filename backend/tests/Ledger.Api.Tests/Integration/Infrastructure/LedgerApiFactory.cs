using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Ledger.Api.Tests.Integration.Infrastructure;

/// <summary>Runs the real API in memory against the test containers.</summary>
public sealed class LedgerApiFactory(
    InfrastructureFixture infrastructure,
    TimeProvider? clock = null,
    string? redisConnectionString = null) : WebApplicationFactory<Program>
{
    /// <summary>The origin the tests send as the UI's, allowed by CORS.</summary>
    public const string UiOrigin = "http://ui.test";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("Cors:AllowedOrigins", UiOrigin);
        builder.UseSetting("Idempotency:PurgeIntervalMinutes", "0"); // tests with a fake clock keep their records
        builder.UseSetting("ConnectionStrings:Postgres", infrastructure.PostgresConnectionString);
        builder.UseSetting("ConnectionStrings:Redis", redisConnectionString ?? infrastructure.RedisConnectionString);

        if (clock is not null)
        {
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<TimeProvider>();
                services.AddSingleton(clock);
            });
        }
    }
}
