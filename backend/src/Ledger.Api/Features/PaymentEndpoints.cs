using System.ComponentModel;
using Ledger.Api.Contracts;
using Ledger.Api.Data;
using Ledger.Api.Domain;
using Ledger.Api.Infrastructure;
using Ledger.Api.Infrastructure.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Ledger.Api.Features;

public sealed record TakePaymentRequest(
    [property: Description("The branch taking the money. Any branch can take a payment for any student; the receipt number starts with this branch's code.")] int? BranchId,
    [property: Description("Whole taka, 1 to 10,000,000, and not more than the student's due (422 amount_exceeds_due).")] long? Amount,
    [property: Description("Optional; now when left out. When the money was received: without an offset it is Bangladesh time, for example 2026-12-12T10:30. Cannot be in the future.")] string? ReceivedAt);

public sealed record ReversePaymentRequest(
    [property: Description("Why the payment is reversed, 1 to 500 characters.")] string? Reason,
    [property: Description("Optional: the branch doing the reversal, kept as performedAtBranch. The reversal always counts at the branch that took the payment.")] int? BranchId);

/// <summary>
/// Taking and reversing payments. Both lock the student's row (SELECT ... FOR NO KEY UPDATE) first, so payments
/// and reversals of one student run one after another, across every app instance, and the due is checked
/// against committed numbers only. The receipt number comes from the branch's counter row, updated in the
/// same transaction: a failed payment rolls the counter back too, so numbers never have gaps.
/// Lock order is always student, then counter, so two payments cannot deadlock.
/// </summary>
public static class PaymentEndpoints
{
    public const int MaxReasonLength = 500;

    public static void MapPaymentEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost("/students/{studentId:int}/payments", TakePayment)
            .WithName("TakePayment")
            .WithTags("Payments")
            .WithRequestExample(new { branchId = 1, amount = 5000, receivedAt = "2026-12-10T10:30" })
            .WithSummary("Take a payment")
            .WithDescription("The amount cannot be more than the due (422). receivedAt without an offset is Bangladesh time and cannot be in the future. Supports Idempotency-Key.")
            .Produces<PaymentDto>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        app.MapGet("/payments/{paymentId:long}", GetPayment)
            .WithName("GetPayment")
            .WithTags("Payments")
            .WithSummary("One payment, with its reversal if it has one")
            .WithDescription("The payment's receipt number, amount, times and branch; reversal is null until it is reversed.")
            .Produces<PaymentDto>()
            .ProducesProblem(StatusCodes.Status404NotFound);

        app.MapPost("/payments/{paymentId:long}/reversal", Reverse)
            .WithName("ReversePayment")
            .WithTags("Payments")
            .WithRequestExample(new { reason = "Wrong amount entered", branchId = 1 })
            .WithSummary("Reverse a payment")
            .WithDescription("The payment stays on record. A payment can be reversed once (409 after that). Supports Idempotency-Key.")
            .Produces<ReversalDto>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);
    }

    private static async Task<IResult> TakePayment(
        int studentId,
        TakePaymentRequest request,
        [FromHeader(Name = IdempotencyGuard.HeaderName)] string? idempotencyKey,
        LedgerDbContext db,
        IdempotencyGuard idempotency,
        ApiJson json,
        TimeProvider clock,
        CancellationToken ct)
    {
        var now = clock.UtcNowForDb();
        var errors = new ErrorBag();
        IdempotencyGuard.Validate(idempotencyKey, errors);
        if (request.Amount is not { } amount)
        {
            errors.Add("amount", "Enter the amount.");
            amount = 0;
        }
        else if (amount is < 1 or > Money.MaxPayment)
        {
            errors.Add("amount", $"The amount must be from 1 to {Money.Taka(Money.MaxPayment)} taka.");
        }

        var receivedAt = now;
        if (request.ReceivedAt is not null)
        {
            if (!BangladeshTime.TryParseInstant(request.ReceivedAt, out var parsed))
            {
                errors.Add("receivedAt", "Enter the date and time like 2026-12-12T10:30 (Bangladesh time).");
            }
            else if (parsed > now)
            {
                errors.Add("receivedAt", "The money cannot be received in the future.");
            }
            else
            {
                receivedAt = Clock.ForDb(parsed);
            }
        }

        var branch = await FindBranchAsync(db, request.BranchId, required: true, errors, ct);
        if (errors.Any)
        {
            return ApiProblems.Validation(errors);
        }

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        if (idempotencyKey is not null
            && await idempotency.TryClaimAsync(idempotencyKey, idempotency.Fingerprint($"POST /students/{studentId}/payments", request), ct) is { } earlier)
        {
            return earlier;
        }

        var student = await LockStudentAsync(db, studentId, ct);
        if (student is null)
        {
            return ApiProblems.NotFound("This student does not exist.");
        }

        var due = student.TotalPayable - student.TotalPaid;
        if (amount > due)
        {
            var detail = due == 0
                ? "This student has nothing left to pay."
                : $"The amount {Money.Taka(amount)} is more than the due {Money.Taka(due)}.";
            return ApiProblems.Unprocessable(
                "amount_exceeds_due", "Amount is more than the due", detail, new Dictionary<string, string[]> { ["amount"] = [detail] });
        }

        if (await NextReceiptSequenceAsync(db, branch!.Id, ct) is not { } sequence)
        {
            return ApiProblems.Conflict(
                "receipt_numbers_exhausted",
                "No receipt numbers left",
                $"Branch {branch.Name} has used all {Money.Taka(ReceiptNumber.MaxSequence)} receipt numbers.");
        }

        var payment = new Payment
        {
            StudentId = student.Id,
            BranchId = branch.Id,
            Sequence = sequence,
            ReceiptNo = ReceiptNumber.Format(branch.Code, sequence),
            Amount = amount,
            ReceivedAt = receivedAt,
            RecordedAt = now,
        };
        db.Payments.Add(payment);
        student.TotalPaid += amount;
        await db.SaveChangesAsync(ct);

        payment.Branch = branch;
        var location = $"/payments/{payment.Id}";
        var body = json.Serialize(PaymentDto.From(payment));
        if (idempotencyKey is not null)
        {
            await idempotency.SaveResponseAsync(idempotencyKey, StatusCodes.Status201Created, location, body, CancellationToken.None);
        }

        await transaction.CommitAsync(CancellationToken.None); // once the work is done, a client hanging up must not abort the commit
        return new JsonTextResult(StatusCodes.Status201Created, body, location);
    }

    private static async Task<IResult> GetPayment(long paymentId, LedgerDbContext db, CancellationToken ct) =>
        await LoadPaymentAsync(db, paymentId, ct) is { } payment
            ? TypedResults.Ok(PaymentDto.From(payment))
            : ApiProblems.NotFound("This payment does not exist.");

    private static async Task<IResult> Reverse(
        long paymentId,
        ReversePaymentRequest request,
        [FromHeader(Name = IdempotencyGuard.HeaderName)] string? idempotencyKey,
        LedgerDbContext db,
        IdempotencyGuard idempotency,
        ApiJson json,
        TimeProvider clock,
        CancellationToken ct)
    {
        var errors = new ErrorBag();
        IdempotencyGuard.Validate(idempotencyKey, errors);
        var reason = Text.Required(request.Reason, "reason", MaxReasonLength, "Enter why the payment is reversed.", errors);
        var performedAt = await FindBranchAsync(db, request.BranchId, required: false, errors, ct);
        if (errors.Any)
        {
            return ApiProblems.Validation(errors);
        }

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        if (idempotencyKey is not null
            && await idempotency.TryClaimAsync(idempotencyKey, idempotency.Fingerprint($"POST /payments/{paymentId}/reversal", request), ct) is { } earlier)
        {
            return earlier;
        }

        var payment = await db.Payments.AsNoTracking().Include(p => p.Branch).SingleOrDefaultAsync(p => p.Id == paymentId, ct);
        if (payment is null)
        {
            return ApiProblems.NotFound("This payment does not exist.");
        }

        // Same lock as payments: a reversal and a payment of one student never run at the same time.
        var student = (await LockStudentAsync(db, payment.StudentId, ct))!;
        if (await db.PaymentReversals.AnyAsync(r => r.PaymentId == paymentId, ct))
        {
            return AlreadyReversed(payment);
        }

        var reversal = new PaymentReversal
        {
            PaymentId = payment.Id,
            Reason = reason,
            ReversedAt = clock.UtcNowForDb(),
            PerformedAtBranchId = performedAt?.Id,
        };
        db.PaymentReversals.Add(reversal);
        student.TotalPaid -= payment.Amount;
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.IsUniqueViolation("payment_reversals"))
        {
            return AlreadyReversed(payment);
        }

        var location = $"/payments/{payment.Id}";
        var body = json.Serialize(ReversalDto.From(reversal, payment.Branch, performedAt));
        if (idempotencyKey is not null)
        {
            await idempotency.SaveResponseAsync(idempotencyKey, StatusCodes.Status201Created, location, body, CancellationToken.None);
        }

        await transaction.CommitAsync(CancellationToken.None); // once the work is done, a client hanging up must not abort the commit
        return new JsonTextResult(StatusCodes.Status201Created, body, location);
    }

    /// <summary>Locks the student's row until the transaction ends. Must run inside a transaction.</summary>
    private static async Task<Student?> LockStudentAsync(LedgerDbContext db, int studentId, CancellationToken ct) =>
        (await db.Students.FromSql($"SELECT * FROM students WHERE id = {studentId} FOR NO KEY UPDATE").ToListAsync(ct)).SingleOrDefault();

    /// <summary>
    /// The branch's next receipt sequence, or null when all are used. The counter row stays locked until
    /// the transaction ends, so payments of one branch take numbers one at a time, and a rollback gives
    /// the number back.
    /// </summary>
    private static async Task<int?> NextReceiptSequenceAsync(LedgerDbContext db, int branchId, CancellationToken ct)
    {
        var next = await db.Database.SqlQuery<int>(
            $"""
            UPDATE branch_receipt_counters
            SET last_sequence = last_sequence + 1
            WHERE branch_id = {branchId} AND last_sequence < {ReceiptNumber.MaxSequence}
            RETURNING last_sequence AS "Value"
            """).ToListAsync(ct);
        if (next.Count == 1)
        {
            return next[0];
        }

        var exists = await db.Database.SqlQuery<int>(
            $"SELECT 1 AS \"Value\" FROM branch_receipt_counters WHERE branch_id = {branchId}").AnyAsync(ct);
        return exists
            ? null
            : throw new InvalidOperationException($"Branch {branchId} has no receipt counter row.");
    }

    private static async Task<Branch?> FindBranchAsync(LedgerDbContext db, int? branchId, bool required, ErrorBag errors, CancellationToken ct)
    {
        if (branchId is not { } id)
        {
            if (required)
            {
                errors.Add("branchId", "Choose the branch taking the money.");
            }

            return null;
        }

        var branch = await db.Branches.AsNoTracking().SingleOrDefaultAsync(b => b.Id == id, ct);
        if (branch is null)
        {
            errors.Add("branchId", "This branch does not exist.");
        }

        return branch;
    }

    private static Task<Payment?> LoadPaymentAsync(LedgerDbContext db, long paymentId, CancellationToken ct) =>
        db.Payments.AsNoTracking()
            .Include(p => p.Branch)
            .Include(p => p.Reversal).ThenInclude(r => r!.PerformedAtBranch)
            .SingleOrDefaultAsync(p => p.Id == paymentId, ct);

    private static IResult AlreadyReversed(Payment payment) =>
        ApiProblems.Conflict(
            "payment_already_reversed",
            "Payment already reversed",
            $"Receipt {payment.ReceiptNo} was already reversed. A payment can be reversed only once.");
}
