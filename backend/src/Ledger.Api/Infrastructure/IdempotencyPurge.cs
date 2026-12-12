using Ledger.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace Ledger.Api.Infrastructure;

/// <summary>
/// Idempotency-Key records only need to outlive a double click or a client's retries. Keeping them for a day
/// covers that; after that they are deleted so the table cannot grow without bound.
/// </summary>
public static class IdempotencyPurge
{
    public static readonly TimeSpan Lifetime = TimeSpan.FromHours(24);
    private const int BatchSize = 5_000;

    /// <summary>Deletes the records created before <paramref name="olderThan"/>, in small batches. Returns how many.</summary>
    public static async Task<int> PurgeAsync(LedgerDbContext db, DateTimeOffset olderThan, CancellationToken ct)
    {
        var cutoff = olderThan.ToUniversalTime();
        var total = 0;
        int deleted;
        do
        {
            deleted = await db.Database.ExecuteSqlAsync(
                $"""
                DELETE FROM idempotency_records
                WHERE key IN (SELECT key FROM idempotency_records WHERE created_at < {cutoff} LIMIT {BatchSize})
                """,
                ct);
            total += deleted;
        }
        while (deleted == BatchSize);

        return total;
    }
}

/// <summary>Runs <see cref="IdempotencyPurge"/> every hour. Idempotency:PurgeIntervalMinutes = 0 turns it off.</summary>
public sealed class IdempotencyPurgeService(
    IServiceScopeFactory scopes, TimeProvider clock, IConfiguration config, ILogger<IdempotencyPurgeService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var minutes = config.GetValue("Idempotency:PurgeIntervalMinutes", 60);
        if (minutes <= 0)
        {
            return;
        }

        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(minutes), clock);
        do
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var db = scope.ServiceProvider.GetRequiredService<LedgerDbContext>();
                var purged = await IdempotencyPurge.PurgeAsync(db, clock.GetUtcNow() - IdempotencyPurge.Lifetime, stoppingToken);
                if (purged > 0)
                {
                    logger.LogInformation("Deleted {Count} expired Idempotency-Key records.", purged);
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogWarning(ex, "Could not delete expired Idempotency-Key records; will try again later.");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
