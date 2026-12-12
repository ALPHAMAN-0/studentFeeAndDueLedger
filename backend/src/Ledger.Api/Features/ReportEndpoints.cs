using System.Globalization;
using Ledger.Api.Contracts;
using Ledger.Api.Data;
using Ledger.Api.Domain;
using Ledger.Api.Infrastructure.Caching;
using Ledger.Api.Infrastructure.Http;
using Microsoft.EntityFrameworkCore;

namespace Ledger.Api.Features;

public static class ReportEndpoints
{
    public static void MapReportEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/branches/{branchId:int}/collections", Collections)
            .WithName("GetCollectionReport")
            .WithTags("Reports")
            .WithSummary("Daily collection of a branch")
            .WithDescription("date is a Bangladesh calendar day (YYYY-MM-DD), today when left out. A payment counts on the day of its receivedAt at the branch that took it; a reversal counts on the day it was made, at the payment's branch.")
            .Produces<CollectionReportDto>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound);

        app.MapGet("/branches/{branchId:int}/dues", Dues)
            .WithName("GetDueReport")
            .WithTags("Reports")
            .WithSummary("Due of the students admitted at a branch, by program")
            .WithDescription("For each program: how many students the branch admitted, what they owe in total, have paid (at any branch) and still owe.")
            .Produces<DueReportDto>()
            .ProducesProblem(StatusCodes.Status404NotFound);

        app.MapGet("/health", Health)
            .WithName("GetHealth")
            .WithTags("Health")
            .WithSummary("Database and Redis status")
            .WithDescription("200 while the database answers, 503 when it does not. Redis being down is reported, but the API keeps working without it.")
            .Produces<HealthDto>()
            .Produces<HealthDto>(StatusCodes.Status503ServiceUnavailable);
    }

    // The ledger's sane lifetime; outside it a date is a typo (and DateOnly.MaxValue has no next day).
    private static readonly DateOnly FirstReportDay = new(2000, 1, 1);
    private static readonly DateOnly LastReportDay = new(2100, 12, 31);

    private static async Task<IResult> Collections(int branchId, string? date, LedgerDbContext db, TimeProvider clock, CancellationToken ct)
    {
        DateOnly day;
        if (date is null)
        {
            day = BangladeshTime.Today(clock);
        }
        else if (!DateOnly.TryParseExact(date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out day))
        {
            var errors = new ErrorBag();
            errors.Add("date", "Enter the date like 2026-12-12.");
            return ApiProblems.Validation(errors);
        }
        else if (day < FirstReportDay || day > LastReportDay)
        {
            var errors = new ErrorBag();
            errors.Add("date", $"Pick a date from {FirstReportDay:yyyy-MM-dd} to {LastReportDay:yyyy-MM-dd}.");
            return ApiProblems.Validation(errors);
        }

        var branch = await db.Branches.AsNoTracking().SingleOrDefaultAsync(b => b.Id == branchId, ct);
        if (branch is null)
        {
            return ApiProblems.NotFound("This branch does not exist.");
        }

        var (start, end) = BangladeshTime.DayBounds(day);

        // Both lists are read from one snapshot, so a reversal committed in between cannot make them disagree.
        await using var snapshot = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.RepeatableRead, ct);
        var payments = await db.Payments.AsNoTracking()
            .Where(p => p.BranchId == branchId && p.ReceivedAt >= start && p.ReceivedAt < end)
            .OrderBy(p => p.ReceivedAt).ThenBy(p => p.Id)
            .Select(p => new CollectionPaymentDto(p.Id, p.ReceiptNo, p.StudentId, p.Student.Name, p.Amount, p.ReceivedAt))
            .ToListAsync(ct);
        var reversals = await db.PaymentReversals.AsNoTracking()
            .Where(r => r.Payment.BranchId == branchId && r.ReversedAt >= start && r.ReversedAt < end)
            .OrderBy(r => r.ReversedAt).ThenBy(r => r.Id)
            .Select(r => new CollectionReversalDto(
                r.Id, r.PaymentId, r.Payment.ReceiptNo, r.Payment.StudentId, r.Payment.Student.Name, r.Payment.Amount,
                r.Reason, r.ReversedAt, r.Payment.ReceivedAt))
            .ToListAsync(ct);

        var collected = payments.Sum(p => p.Amount);
        var reversed = reversals.Sum(r => r.Amount);
        return TypedResults.Ok(new CollectionReportDto(
            BranchDto.From(branch),
            day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            BangladeshTime.TimeZoneId,
            payments,
            reversals,
            payments.Count,
            collected,
            reversals.Count,
            reversed,
            collected - reversed));
    }

    private static async Task<IResult> Dues(int branchId, LedgerDbContext db, CancellationToken ct)
    {
        var branch = await db.Branches.AsNoTracking().SingleOrDefaultAsync(b => b.Id == branchId, ct);
        if (branch is null)
        {
            return ApiProblems.NotFound("This branch does not exist.");
        }

        var programs = await db.Students.AsNoTracking()
            .Where(s => s.BranchId == branchId)
            .GroupBy(s => new { s.ProgramId, s.Program.Name })
            .Select(g => new
            {
                g.Key.ProgramId,
                g.Key.Name,
                Students = g.Count(),
                Payable = g.Sum(s => s.TotalPayable),
                Paid = g.Sum(s => s.TotalPaid),
            })
            .OrderBy(x => x.ProgramId)
            .ToListAsync(ct);

        var rows = programs
            .Select(p => new ProgramDueDto(p.ProgramId, p.Name, p.Students, p.Payable, p.Paid, p.Payable - p.Paid))
            .ToList();
        return TypedResults.Ok(new DueReportDto(
            BranchDto.From(branch),
            rows,
            rows.Sum(r => r.StudentCount),
            rows.Sum(r => r.TotalPayable),
            rows.Sum(r => r.TotalPaid),
            rows.Sum(r => r.TotalDue)));
    }

    private static async Task<IResult> Health(LedgerDbContext db, RedisConnection redis, CancellationToken ct)
    {
        bool databaseUp;
        try
        {
            databaseUp = await db.Database.CanConnectAsync(ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            databaseUp = false;
        }

        var redisUp = await redis.PingAsync();
        var health = new HealthDto(databaseUp ? "ok" : "unavailable", databaseUp ? "ok" : "unavailable", redisUp ? "ok" : "unavailable");
        return TypedResults.Json(health, statusCode: databaseUp ? StatusCodes.Status200OK : StatusCodes.Status503ServiceUnavailable);
    }
}
