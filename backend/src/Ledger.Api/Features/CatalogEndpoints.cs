using Ledger.Api.Contracts;
using Ledger.Api.Data;
using Ledger.Api.Domain;
using Ledger.Api.Infrastructure;
using Ledger.Api.Infrastructure.Caching;
using Ledger.Api.Infrastructure.Http;
using Microsoft.EntityFrameworkCore;

namespace Ledger.Api.Features;

public sealed record CreateBranchRequest(string? Name);

public sealed record CreateProgramRequest(string? Name, List<CreateCourseRequest?>? Courses);

public sealed record CreateCourseRequest(string? Name, long? Fee);

public sealed record ChangeCourseFeeRequest(long? Fee);

/// <summary>Branches, programs and courses: the catalog the rest of the ledger refers to.</summary>
public static class CatalogEndpoints
{
    /// <summary>Branch codes are handed out one at a time, across all app instances.</summary>
    private const long BranchCodeLockKey = 726_171_202;

    public static void MapCatalogEndpoints(this IEndpointRouteBuilder app)
    {
        var branches = app.MapGroup("/branches").WithTags("Branches");
        branches.MapPost("/", CreateBranch)
            .WithSummary("Create a branch")
            .WithDescription("The 3-digit branch code is assigned automatically and starts every receipt number of the branch.")
            .Produces<BranchDto>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status409Conflict);
        branches.MapGet("/", ListBranches).WithSummary("All branches, oldest first").Produces<List<BranchDto>>();
        branches.MapGet("/{branchId:int}", GetBranch).WithSummary("One branch").Produces<BranchDto>().ProducesProblem(StatusCodes.Status404NotFound);

        var programs = app.MapGroup("/programs").WithTags("Programs");
        programs.MapPost("/", CreateProgram)
            .WithSummary("Create a program with its courses")
            .Produces<ProgramDto>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status409Conflict);
        programs.MapGet("/", ListPrograms).WithSummary("All programs with their courses and current fees").Produces<List<ProgramDto>>();
        programs.MapGet("/{programId:int}", GetProgram).WithSummary("One program").Produces<ProgramDto>().ProducesProblem(StatusCodes.Status404NotFound);

        app.MapPatch("/courses/{courseId:int}", ChangeCourseFee)
            .WithTags("Programs")
            .WithSummary("Change a course fee")
            .WithDescription("Students admitted earlier keep the fee they were admitted with.")
            .Produces<CourseDto>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound);
    }

    private static async Task<IResult> CreateBranch(
        CreateBranchRequest request, LedgerDbContext db, CatalogCache catalog, TimeProvider clock, CancellationToken ct)
    {
        var errors = new ErrorBag();
        var name = Text.Required(request.Name, "name", 100, "Enter the branch name.", errors);
        if (errors.Any)
        {
            return ApiProblems.Validation(errors);
        }

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await db.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock({BranchCodeLockKey})", ct);
        if (await db.Branches.AnyAsync(b => b.Name.ToLower() == name.ToLower(), ct))
        {
            return DuplicateName("branch", name);
        }

        var lastCode = await db.Branches.MaxAsync(b => (int?)b.Code, ct) ?? ReceiptNumber.MinBranchCode - 1;
        if (lastCode >= ReceiptNumber.MaxBranchCode)
        {
            return ApiProblems.Conflict(
                "branch_limit_reached",
                "No branch codes left",
                $"All branch codes from {ReceiptNumber.MinBranchCode} to {ReceiptNumber.MaxBranchCode} are in use.");
        }

        var branch = new Branch { Name = name, Code = lastCode + 1, CreatedAt = clock.UtcNowForDb() };
        db.BranchReceiptCounters.Add(new BranchReceiptCounter { Branch = branch, LastSequence = 0 });
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.IsUniqueViolation("branches"))
        {
            return DuplicateName("branch", name);
        }

        await transaction.CommitAsync(CancellationToken.None); // once the work is done, a client hanging up must not abort the commit
        await catalog.InvalidateAsync();
        return TypedResults.Created($"/branches/{branch.Id}", BranchDto.From(branch));
    }

    private static async Task<IResult> ListBranches(LedgerDbContext db, CatalogCache catalog, CancellationToken ct)
    {
        var json = await catalog.GetJsonAsync(
            "branches",
            async token => (await db.Branches.AsNoTracking().OrderBy(b => b.Id).ToListAsync(token)).Select(BranchDto.From).ToList(),
            ct);
        return new JsonTextResult(StatusCodes.Status200OK, json);
    }

    private static async Task<IResult> GetBranch(int branchId, LedgerDbContext db, CancellationToken ct) =>
        await db.Branches.AsNoTracking().SingleOrDefaultAsync(b => b.Id == branchId, ct) is { } branch
            ? TypedResults.Ok(BranchDto.From(branch))
            : ApiProblems.NotFound("This branch does not exist.");

    private static async Task<IResult> CreateProgram(
        CreateProgramRequest request, LedgerDbContext db, CatalogCache catalog, TimeProvider clock, CancellationToken ct)
    {
        var errors = new ErrorBag();
        var name = Text.Required(request.Name, "name", 200, "Enter the program name.", errors);
        var courses = request.Courses ?? [];
        if (courses.Count == 0)
        {
            errors.Add("courses", "Add at least one course.");
        }
        else if (courses.Count > 100)
        {
            errors.Add("courses", "A program can have at most 100 courses.");
        }

        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < courses.Count; i++)
        {
            if (courses[i] is not { } course)
            {
                errors.Add($"courses[{i}]", "Enter the course name and fee.");
                continue;
            }

            var courseName = Text.Required(course.Name, $"courses[{i}].name", 100, "Enter the course name.", errors);
            if (courseName.Length > 0 && !names.Add(courseName))
            {
                errors.Add($"courses[{i}].name", "Two courses of the program have this name.");
            }

            Money.ValidateFee(course.Fee, $"courses[{i}].fee", errors);
        }

        if (errors.Any)
        {
            return ApiProblems.Validation(errors);
        }

        if (await db.Programs.AnyAsync(p => p.Name.ToLower() == name.ToLower(), ct))
        {
            return DuplicateName("program", name);
        }

        var now = clock.UtcNowForDb();
        var program = new StudyProgram
        {
            Name = name,
            CreatedAt = now,
            Courses = [.. courses.Select(c => new Course { Name = c!.Name!.Trim(), Fee = c.Fee!.Value, UpdatedAt = now })],
        };
        db.Programs.Add(program);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.IsUniqueViolation("programs") || ex.IsUniqueViolation("courses"))
        {
            return DuplicateName("program", name);
        }

        await catalog.InvalidateAsync();
        return TypedResults.Created($"/programs/{program.Id}", ProgramDto.From(program));
    }

    private static async Task<IResult> ListPrograms(LedgerDbContext db, CatalogCache catalog, CancellationToken ct)
    {
        var json = await catalog.GetJsonAsync(
            "programs",
            async token => (await db.Programs.AsNoTracking().Include(p => p.Courses).OrderBy(p => p.Id).ToListAsync(token))
                .Select(ProgramDto.From)
                .ToList(),
            ct);
        return new JsonTextResult(StatusCodes.Status200OK, json);
    }

    private static async Task<IResult> GetProgram(int programId, LedgerDbContext db, CancellationToken ct) =>
        await db.Programs.AsNoTracking().Include(p => p.Courses).SingleOrDefaultAsync(p => p.Id == programId, ct) is { } program
            ? TypedResults.Ok(ProgramDto.From(program))
            : ApiProblems.NotFound("This program does not exist.");

    private static async Task<IResult> ChangeCourseFee(
        int courseId, ChangeCourseFeeRequest request, LedgerDbContext db, CatalogCache catalog, TimeProvider clock, CancellationToken ct)
    {
        var errors = new ErrorBag();
        Money.ValidateFee(request.Fee, "fee", errors);
        if (errors.Any)
        {
            return ApiProblems.Validation(errors);
        }

        var course = await db.Courses.SingleOrDefaultAsync(c => c.Id == courseId, ct);
        if (course is null)
        {
            return ApiProblems.NotFound("This course does not exist.");
        }

        // Only the current fee changes. Admitted students keep their own copy (student_courses).
        course.Fee = request.Fee!.Value;
        course.UpdatedAt = clock.UtcNowForDb();
        await db.SaveChangesAsync(ct);
        await catalog.InvalidateAsync();
        return TypedResults.Ok(CourseDto.From(course));
    }

    private static IResult DuplicateName(string what, string name) =>
        ApiProblems.Conflict("duplicate_name", $"This {what} already exists", $"A {what} named \"{name}\" already exists.");
}
