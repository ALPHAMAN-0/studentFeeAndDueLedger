using System.Security.Cryptography;
using System.Text;
using Ledger.Api.Data;
using Ledger.Api.Infrastructure.Http;
using Microsoft.EntityFrameworkCore;

namespace Ledger.Api.Infrastructure;

/// <summary>
/// Makes a request with an <c>Idempotency-Key</c> header happen at most once, even when a double click or a
/// retry sends it again, in parallel, to another app instance.
/// <para>
/// The key is inserted as the first statement of the request's own transaction. A second request with the
/// same key blocks on that insert until the first one commits or rolls back. After a commit it finds the key
/// and replays the stored response; after a rollback its insert goes through and it runs normally. Errors are
/// rolled back with the transaction, so only successful outcomes are stored and replayed.
/// </para>
/// </summary>
public sealed class IdempotencyGuard(LedgerDbContext db, TimeProvider clock, ApiJson json)
{
    public const string HeaderName = "Idempotency-Key";
    public const int MaxKeyLength = 100;

    public static void Validate(string? key, ErrorBag errors)
    {
        if (key is not null && (string.IsNullOrWhiteSpace(key) || key.Length > MaxKeyLength))
        {
            errors.Add(HeaderName, $"The {HeaderName} header must be 1 to {MaxKeyLength} characters.");
        }
    }

    /// <summary>A fingerprint of what was asked, so one key cannot be used for two different requests.</summary>
    public string Fingerprint(string scope, object request) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes($"{scope}\n{json.Serialize(request)}")));

    /// <summary>
    /// Call inside the request's transaction, before any other work. Returns null when this request owns the
    /// key and should go ahead, or the result to send instead (a replay, or 422 when the key was used for a
    /// different request).
    /// </summary>
    public async Task<IResult?> TryClaimAsync(string key, string fingerprint, CancellationToken ct)
    {
        var now = clock.UtcNowForDb();
        var claimed = await db.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO idempotency_records (key, request_hash, created_at)
            VALUES ({key}, {fingerprint}, {now})
            ON CONFLICT (key) DO NOTHING
            """,
            ct);
        if (claimed == 1)
        {
            return null;
        }

        var record = await db.IdempotencyRecords.AsNoTracking().SingleAsync(r => r.Key == key, ct);
        if (record.RequestHash != fingerprint)
        {
            return ApiProblems.Unprocessable(
                "idempotency_key_reused",
                "This Idempotency-Key was used for another request",
                "This Idempotency-Key was already used for a different request. Send a new key with a new request.");
        }

        return record is { StatusCode: { } status, ResponseBody: { } body }
            ? new JsonTextResult(status, body, record.Location, replayed: true)
            : ApiProblems.Conflict("request_in_progress", "Still being processed", "This request is still being processed. Try again in a moment.");
    }

    /// <summary>Stores the response in the same transaction as the change it describes.</summary>
    public Task SaveResponseAsync(string key, int statusCode, string location, string body, CancellationToken ct) =>
        db.Database.ExecuteSqlAsync(
            $"""
            UPDATE idempotency_records
            SET status_code = {statusCode}, location = {location}, response_body = {body}
            WHERE key = {key}
            """,
            ct);
}
