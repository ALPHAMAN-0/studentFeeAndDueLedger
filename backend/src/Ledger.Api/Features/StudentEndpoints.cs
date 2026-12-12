using System.ComponentModel;
using System.Globalization;
using Ledger.Api.Contracts;
using Ledger.Api.Data;
using Ledger.Api.Domain;
using Ledger.Api.Infrastructure;
using Ledger.Api.Infrastructure.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Ledger.Api.Features;

public sealed record AdmitStudentRequest(
    [property: Description("The student's name, 1 to 100 characters.")] string? Name,
    [property: Description("Bangladesh mobile number: 01 then 9 digits, for example 01712345678. +880, spaces and dashes are accepted.")] string? Mobile,
    [property: Description("The branch admitting the student.")] int? BranchId,
    [property: Description("The program.")] int? ProgramId,
    [property: Description("One or more courses of that program, each once.")] List<int>? CourseIds,
    [property: Description("0 to 100, at most 2 decimal places. The discount is rounded half up to whole taka and split across the courses.")] decimal? DiscountPercent);

public static class StudentEndpoints
{
    public static void MapStudentEndpoints(this IEndpointRouteBuilder app)
    {
        var students = app.MapGroup("/students").WithTags("Students");
        students.MapPost("/", Admit)
            .WithName("AdmitStudent")
            .WithSummary("Admit a student")
            .WithRequestExample(new
            {
                name = "Rahim Uddin",
                mobile = "01712345678",
                branchId = 1,
                programId = 1,
                courseIds = new[] { 1, 2 },
                discountPercent = 10,
            })
            .WithDescription("Saves the fee, discount and payable of every chosen course; later fee changes do not touch them. Supports Idempotency-Key.")
            .Produces<StudentDetailsDto>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);
        students.MapGet("/", List)
            .WithName("ListStudents")
            .WithSummary("Students with their due, newest first")
            .WithDescription("search matches part of the name (case ignored) or part of the mobile number. limit is 1 to 500 (default 100).")
            .Produces<List<StudentSummaryDto>>()
            .ProducesProblem(StatusCodes.Status400BadRequest);
        students.MapGet("/{studentId:int}", Get)
            .WithName("GetStudent")
            .WithSummary("A student's full account: courses, payments and reversals")
            .WithDescription("Each course with its fee, discount and payable as admitted, the totals, and every payment with its reversal (null if not reversed).")
            .Produces<StudentDetailsDto>()
            .ProducesProblem(StatusCodes.Status404NotFound);
    }

    private static async Task<IResult> Admit(
        AdmitStudentRequest request,
        [FromHeader(Name = IdempotencyGuard.HeaderName)] string? idempotencyKey,
        LedgerDbContext db,
        IdempotencyGuard idempotency,
        ApiJson json,
        TimeProvider clock,
        CancellationToken ct)
    {
        var errors = new ErrorBag();
        IdempotencyGuard.Validate(idempotencyKey, errors);
        var name = Text.Required(request.Name, "name", 100, "Enter the student's name.", errors);
        if (!MobileNumber.TryNormalize(request.Mobile, out var mobile))
        {
            errors.Add("mobile", "Enter a Bangladesh mobile number, like 01712345678.");
        }

        var discountPercent = request.DiscountPercent ?? 0m;
        if (!DiscountPercent.IsValid(discountPercent))
        {
            errors.Add("discountPercent", "The discount must be from 0 to 100, with at most 2 decimal places.");
        }

        Branch? branch = null;
        if (request.BranchId is not { } branchId)
        {
            errors.Add("branchId", "Choose the branch.");
        }
        else if ((branch = await db.Branches.AsNoTracking().SingleOrDefaultAsync(b => b.Id == branchId, ct)) is null)
        {
            errors.Add("branchId", "This branch does not exist.");
        }

        StudyProgram? program = null;
        if (request.ProgramId is not { } programId)
        {
            errors.Add("programId", "Choose the program.");
        }
        else if ((program = await db.Programs.AsNoTracking().Include(p => p.Courses).SingleOrDefaultAsync(p => p.Id == programId, ct)) is null)
        {
            errors.Add("programId", "This program does not exist.");
        }

        var courseIds = request.CourseIds ?? [];
        if (courseIds.Count == 0)
        {
            errors.Add("courseIds", "Choose at least one course.");
        }
        else if (courseIds.Distinct().Count() != courseIds.Count)
        {
            errors.Add("courseIds", "A course is chosen more than once.");
        }
        else if (program is not null && courseIds.Any(id => program.Courses.All(c => c.Id != id)))
        {
            errors.Add("courseIds", "Choose only courses of the chosen program.");
        }

        if (errors.Any)
        {
            return ApiProblems.Validation(errors);
        }

        // Fees are read now and copied into the student: this is the fee snapshot the brief asks for.
        var chosen = program!.Courses.Where(c => courseIds.Contains(c.Id)).OrderBy(c => c.Id).ToList();
        var fees = DiscountCalculator.Calculate([.. chosen.Select(c => new CourseFee(c.Id, c.Fee))], discountPercent);
        var names = chosen.ToDictionary(c => c.Id, c => c.Name);
        var student = new Student
        {
            Name = name,
            Mobile = mobile,
            BranchId = branch!.Id,
            ProgramId = program.Id,
            DiscountPercent = discountPercent,
            TotalFee = fees.TotalFee,
            TotalDiscount = fees.TotalDiscount,
            TotalPayable = fees.TotalPayable,
            TotalPaid = 0,
            AdmittedAt = clock.UtcNowForDb(),
            Courses = [.. fees.Courses.Select((c, position) => new StudentCourse
            {
                CourseId = c.CourseId,
                Position = position,
                Name = names[c.CourseId],
                Fee = c.Fee,
                Discount = c.Discount,
                Payable = c.Payable,
            })],
        };

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        if (idempotencyKey is not null
            && await idempotency.TryClaimAsync(idempotencyKey, idempotency.Fingerprint("POST /students", request), ct) is { } earlier)
        {
            return earlier;
        }

        db.Students.Add(student);
        await db.SaveChangesAsync(ct);

        var location = $"/students/{student.Id}";
        var body = json.Serialize(StudentDetailsDto.From(student, branch, program));
        if (idempotencyKey is not null)
        {
            await idempotency.SaveResponseAsync(idempotencyKey, StatusCodes.Status201Created, location, body, CancellationToken.None);
        }

        await transaction.CommitAsync(CancellationToken.None); // once the work is done, a client hanging up must not abort the commit
        return new JsonTextResult(StatusCodes.Status201Created, body, location);
    }

    public const int DefaultListLimit = 100;
    public const int MaxListLimit = 500;

    private static async Task<IResult> List(string? search, string? limit, LedgerDbContext db, CancellationToken ct)
    {
        var take = DefaultListLimit;
        if (limit is not null && (!int.TryParse(limit, NumberStyles.None, CultureInfo.InvariantCulture, out take) || take is < 1 or > MaxListLimit))
        {
            var errors = new ErrorBag();
            errors.Add("limit", $"limit must be a whole number from 1 to {MaxListLimit}.");
            return ApiProblems.Validation(errors);
        }

        IQueryable<Student> query = db.Students.AsNoTracking().Include(s => s.Branch).Include(s => s.Program);
        var term = search?.Trim();
        if (!string.IsNullOrEmpty(term))
        {
            term = term.Length > 100 ? term[..100] : term;
            var pattern = $"%{EscapeLike(term)}%";
            var mobilePart = MobilePart(term);
            query = mobilePart is null
                ? query.Where(s => EF.Functions.ILike(s.Name, pattern, @"\"))
                : query.Where(s => EF.Functions.ILike(s.Name, pattern, @"\") || EF.Functions.Like(s.Mobile, $"%{mobilePart}%"));
        }

        var students = await query.OrderByDescending(s => s.AdmittedAt).ThenByDescending(s => s.Id).Take(take).ToListAsync(ct);
        return TypedResults.Ok(students.Select(StudentSummaryDto.From).ToList());
    }

    private static async Task<IResult> Get(int studentId, LedgerDbContext db, CancellationToken ct) =>
        await LoadAccountAsync(db, studentId, ct) is { } student
            ? TypedResults.Ok(StudentDetailsDto.From(student))
            : ApiProblems.NotFound("This student does not exist.");

    internal static Task<Student?> LoadAccountAsync(LedgerDbContext db, int studentId, CancellationToken ct) =>
        db.Students.AsNoTracking()
            .AsSplitQuery()
            .Include(s => s.Branch)
            .Include(s => s.Program)
            .Include(s => s.Courses)
            .Include(s => s.Payments).ThenInclude(p => p.Branch)
            .Include(s => s.Payments).ThenInclude(p => p.Reversal).ThenInclude(r => r!.PerformedAtBranch)
            .SingleOrDefaultAsync(s => s.Id == studentId, ct);

    private static string EscapeLike(string text) =>
        text.Replace(@"\", @"\\", StringComparison.Ordinal)
            .Replace("%", @"\%", StringComparison.Ordinal)
            .Replace("_", @"\_", StringComparison.Ordinal);

    /// <summary>
    /// The digits to look for in mobile numbers, when the search looks like part of a phone number
    /// ("01712", "+880 1712", "1712-34"). A name search such as "Rahim 2" does not also match mobiles.
    /// </summary>
    private static string? MobilePart(string term)
    {
        if (!term.All(c => char.IsAsciiDigit(c) || c is ' ' or '-' or '+'))
        {
            return null;
        }

        var digits = new string([.. term.Where(char.IsAsciiDigit)]);
        if (digits.StartsWith("880", StringComparison.Ordinal) && digits.Length > 3)
        {
            digits = "0" + digits[3..];
        }

        return digits.Length == 0 ? null : digits;
    }
}
