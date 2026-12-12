using Ledger.Api.Data;

namespace Ledger.Api.Infrastructure;

public static class IdempotencyPurge
{
    public static readonly TimeSpan Lifetime = TimeSpan.FromHours(24);

    public static Task<int> PurgeAsync(LedgerDbContext db, DateTimeOffset olderThan, CancellationToken ct) =>
        throw new NotImplementedException();
}
