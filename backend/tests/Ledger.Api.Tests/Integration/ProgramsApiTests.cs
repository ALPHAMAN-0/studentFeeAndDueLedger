using System.Net;
using System.Net.Http.Json;
using Ledger.Api.Tests.Integration.Infrastructure;

namespace Ledger.Api.Tests.Integration;

public sealed class ProgramsApiTests(InfrastructureFixture infra)
{
    private readonly HttpClient _client = infra.CreateClient();

    [Fact]
    public async Task Create_Returns201_WithItsCoursesAndFees()
    {
        var name = TestApi.Unique("Web Development - Spring 2027 Batch");

        var response = await _client.PostJson("/programs", new
        {
            name,
            courses = new[] { new { name = "Frontend", fee = 15000L }, new { name = "Backend", fee = 18000L } },
        });

        var program = await response.ReadAs<ProgramDto>(HttpStatusCode.Created);
        program.Name.Should().Be(name);
        program.Courses.Select(c => (c.Name, c.Fee)).Should().Equal(("Frontend", 15000L), ("Backend", 18000L));
        program.Courses.Should().OnlyContain(c => c.ProgramId == program.Id && c.Id > 0);
        response.Headers.Location!.ToString().Should().EndWith($"/programs/{program.Id}");
    }

    [Fact]
    public async Task List_ContainsTheProgramWithItsCourses()
    {
        var created = await _client.CreateProgram(15000, 12000, 9000);

        var programs = await (await _client.GetAsync("/programs")).ReadAs<List<ProgramDto>>(HttpStatusCode.OK);

        programs.Should().ContainEquivalentOf(created);
    }

    [Fact]
    public async Task FeeChange_IsReturnedByPatch_AndShownAsTheCurrentFee()
    {
        var program = await _client.CreateProgram(15000);
        var course = program.Courses[0];
        await _client.GetAsync("/programs"); // warm any cache first

        var updated = await (await _client.PatchAsJsonAsync($"/courses/{course.Id}", new { fee = 18000L }))
            .ReadAs<CourseDto>(HttpStatusCode.OK);
        var programs = await (await _client.GetAsync("/programs")).ReadAs<List<ProgramDto>>(HttpStatusCode.OK);

        updated.Should().Be(course with { Fee = 18000 });
        programs.Single(p => p.Id == program.Id).Courses.Single().Fee.Should().Be(18000);
    }

    [Fact]
    public async Task FeeChange_OnOneInstance_IsSeenByAnotherInstance()
    {
        await using var otherInstance = infra.CreateFactory();
        var other = otherInstance.CreateClient();
        var program = await _client.CreateProgram(15000);
        (await other.GetAsync("/programs")).StatusCode.Should().Be(HttpStatusCode.OK); // other instance caches the list

        (await _client.PatchAsJsonAsync($"/courses/{program.Courses[0].Id}", new { fee = 21000L }))
            .StatusCode.Should().Be(HttpStatusCode.OK);
        var seenByOther = await (await other.GetAsync("/programs")).ReadAs<List<ProgramDto>>(HttpStatusCode.OK);

        seenByOther.Single(p => p.Id == program.Id).Courses.Single().Fee.Should().Be(21000);
    }

    [Fact]
    public async Task NewBranch_OnOneInstance_IsListedByAnotherInstance()
    {
        await using var otherInstance = infra.CreateFactory();
        var other = otherInstance.CreateClient();
        (await other.GetAsync("/branches")).StatusCode.Should().Be(HttpStatusCode.OK);

        var branch = await _client.CreateBranch();
        var seenByOther = await (await other.GetAsync("/branches")).ReadAs<List<BranchDto>>(HttpStatusCode.OK);

        seenByOther.Should().ContainEquivalentOf(branch);
    }

    [Fact]
    public async Task PatchFee_OfAnUnknownCourse_Returns404()
    {
        var problem = await (await _client.PatchAsJsonAsync("/courses/987654321", new { fee = 100L }))
            .ReadProblem(HttpStatusCode.NotFound);

        problem.Code.Should().Be("not_found");
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(10_000_001)]
    public async Task PatchFee_RejectsFeesOutOfRange(long fee)
    {
        var program = await _client.CreateProgram(1000);

        var problem = await (await _client.PatchAsJsonAsync($"/courses/{program.Courses[0].Id}", new { fee }))
            .ReadProblem(HttpStatusCode.BadRequest);

        problem.Errors.Should().ContainKey("fee");
    }

    [Fact]
    public async Task PatchFee_RejectsAFractionalFee()
    {
        var program = await _client.CreateProgram(1000);

        var problem = await (await _client.PatchRaw($"/courses/{program.Courses[0].Id}", """{ "fee": 10.5 }"""))
            .ReadProblem(HttpStatusCode.BadRequest);

        problem.Code.Should().Be("invalid_json");
    }

    [Fact]
    public async Task PatchFee_RequiresAFee()
    {
        var program = await _client.CreateProgram(1000);

        var problem = await (await _client.PatchRaw($"/courses/{program.Courses[0].Id}", "{}"))
            .ReadProblem(HttpStatusCode.BadRequest);

        problem.Errors.Should().ContainKey("fee");
    }

    [Fact]
    public async Task Create_RequiresAtLeastOneCourse()
    {
        var problem = await (await _client.PostJson("/programs", new { name = TestApi.Unique("Empty"), courses = Array.Empty<object>() }))
            .ReadProblem(HttpStatusCode.BadRequest);

        problem.Errors.Should().ContainKey("courses");
    }

    [Fact]
    public async Task Create_RejectsANegativeCourseFee_NamingTheField()
    {
        var problem = await (await _client.PostJson("/programs", new
            {
                name = TestApi.Unique("Bad fee"),
                courses = new[] { new { name = "Frontend", fee = 100L }, new { name = "Backend", fee = -5L } },
            }))
            .ReadProblem(HttpStatusCode.BadRequest);

        problem.Errors.Should().ContainKey("courses[1].fee");
    }

    [Fact]
    public async Task Create_RejectsDuplicateCourseNames()
    {
        var problem = await (await _client.PostJson("/programs", new
            {
                name = TestApi.Unique("Twice"),
                courses = new[] { new { name = "Frontend", fee = 100L }, new { name = "frontend", fee = 200L } },
            }))
            .ReadProblem(HttpStatusCode.BadRequest);

        problem.Errors.Should().ContainKey("courses[1].name");
    }

    [Fact]
    public async Task Create_RejectsADuplicateProgramName()
    {
        var name = TestApi.Unique("Data Science");
        (await _client.PostJson("/programs", new { name, courses = new[] { new { name = "Python", fee = 100L } } }))
            .StatusCode.Should().Be(HttpStatusCode.Created);

        var problem = await (await _client.PostJson("/programs", new { name, courses = new[] { new { name = "R", fee = 100L } } }))
            .ReadProblem(HttpStatusCode.Conflict);

        problem.Code.Should().Be("duplicate_name");
    }
}
