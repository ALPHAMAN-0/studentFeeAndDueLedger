using Ledger.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace Ledger.Api.Infrastructure;

/// <summary>
/// Applies EF Core migrations at startup. Several instances may start at once, so they take turns
/// through a PostgreSQL advisory lock; the ones that come later find nothing left to apply.
/// </summary>
public static class DatabaseMigrator
{
    private const long MigrationLockKey = 726_171_201;

    public static async Task MigrateLedgerDatabaseAsync(this IServiceProvider services, CancellationToken ct = default)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<LedgerDbContext>();
        var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(DatabaseMigrator));

        await db.Database.OpenConnectionAsync(ct);
        try
        {
            await db.Database.ExecuteSqlAsync($"SELECT pg_advisory_lock({MigrationLockKey})", ct);
            try
            {
                var pending = (await db.Database.GetPendingMigrationsAsync(ct)).ToList();
                if (pending.Count > 0)
                {
                    logger.LogInformation("Applying database migrations: {Migrations}", string.Join(", ", pending));
                    await db.Database.MigrateAsync(ct);
                }
            }
            finally
            {
                await db.Database.ExecuteSqlAsync($"SELECT pg_advisory_unlock({MigrationLockKey})", ct);
            }
        }
        finally
        {
            await db.Database.CloseConnectionAsync();
        }
    }
}
