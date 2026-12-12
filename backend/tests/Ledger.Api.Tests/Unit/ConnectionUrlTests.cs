using Ledger.Api.Infrastructure;
using Npgsql;
using StackExchange.Redis;

namespace Ledger.Api.Tests.Unit;

/// <summary>
/// Hosting platforms hand out URL-style connection strings (DATABASE_URL, REDIS_URL);
/// Npgsql and StackExchange.Redis want their own formats.
/// </summary>
public sealed class ConnectionUrlTests
{
    [Fact]
    public void PostgresUrl_BecomesAnNpgsqlConnectionString()
    {
        var cs = ConnectionUrls.ToNpgsql("postgres://ledger_user:p%40ss@db.example.com:5433/ledger?sslmode=require");

        var parsed = new NpgsqlConnectionStringBuilder(cs);
        parsed.Host.Should().Be("db.example.com");
        parsed.Port.Should().Be(5433);
        parsed.Database.Should().Be("ledger");
        parsed.Username.Should().Be("ledger_user");
        parsed.Password.Should().Be("p@ss");
        parsed.SslMode.Should().Be(SslMode.Require);
    }

    [Fact]
    public void PostgresqlScheme_WithoutPort_DefaultsTo5432()
    {
        var parsed = new NpgsqlConnectionStringBuilder(ConnectionUrls.ToNpgsql("postgresql://u:pw@host/db"));

        parsed.Port.Should().Be(5432);
        parsed.Database.Should().Be("db");
    }

    [Fact]
    public void RedissUrl_TurnsOnTls_AndKeepsTheCredentials()
    {
        var options = ConfigurationOptions.Parse(ConnectionUrls.ToRedis("rediss://default:tok3n@cache.example.io:6380"));

        options.Ssl.Should().BeTrue();
        options.User.Should().Be("default");
        options.Password.Should().Be("tok3n");
        options.AbortOnConnectFail.Should().BeFalse();
        options.EndPoints.Should().ContainSingle().Which.ToString().Should().Contain("cache.example.io").And.Contain("6380");
    }

    [Fact]
    public void RedisUrl_WithoutCredentials_HasNoTls()
    {
        var options = ConfigurationOptions.Parse(ConnectionUrls.ToRedis("redis://localhost:6379"));

        options.Ssl.Should().BeFalse();
        options.Password.Should().BeNull();
        options.AbortOnConnectFail.Should().BeFalse();
    }

    [Fact]
    public void HostedPostgres_WithoutSslmode_RequiresTls()
    {
        var parsed = new NpgsqlConnectionStringBuilder(ConnectionUrls.ToNpgsql("postgres://u:pw@db.example.com/db"));

        parsed.SslMode.Should().Be(SslMode.Require);
    }

    [Theory]
    [InlineData("localhost")]
    [InlineData("127.0.0.1")]
    [InlineData("postgres")]
    public void LocalPostgres_WithoutSslmode_KeepsTheDriverDefault(string host)
    {
        var parsed = new NpgsqlConnectionStringBuilder(ConnectionUrls.ToNpgsql($"postgres://u:pw@{host}:5432/db"));

        parsed.SslMode.Should().Be(new NpgsqlConnectionStringBuilder().SslMode);
    }

    [Fact]
    public void PostgresUrl_ClosesIdleConnectionsBeforeAServerlessDatabaseSleeps_AndCapsThePool()
    {
        var parsed = new NpgsqlConnectionStringBuilder(ConnectionUrls.ToNpgsql("postgres://u:pw@db.example.com/db?sslmode=require"));

        parsed.ConnectionIdleLifetime.Should().BeLessThanOrEqualTo(60);
        parsed.MaxPoolSize.Should().Be(20);
    }

    [Fact]
    public void GssEncryption_IsOff_UnlessTheConnectionStringAsksForIt()
    {
        var plain = new NpgsqlConnectionStringBuilder(Ledger.Api.Data.LedgerDbContext.WithLedgerDefaults("Host=h;Database=d;Username=u;Password=p"));
        var asked = new NpgsqlConnectionStringBuilder(Ledger.Api.Data.LedgerDbContext.WithLedgerDefaults("Host=h;Database=d;GSS Encryption Mode=Require"));

        plain.GssEncryptionMode.Should().Be(GssEncryptionMode.Disable);
        plain.Password.Should().Be("p");
        asked.GssEncryptionMode.Should().Be(GssEncryptionMode.Require);
    }

    [Theory]
    [InlineData("mysql://u:p@h/db")]
    [InlineData("not a url")]
    public void UnsupportedUrls_AreRejected(string url)
    {
        var act = () => ConnectionUrls.ToNpgsql(url);
        act.Should().Throw<ArgumentException>();
    }
}
