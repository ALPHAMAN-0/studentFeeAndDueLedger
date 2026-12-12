using System.Net;
using Ledger.Api.Tests.Integration.Infrastructure;

namespace Ledger.Api.Tests.Integration;

public sealed class AdmissionApiTests(InfrastructureFixture infra)
{
    private readonly HttpClient _client = infra.CreateClient();

    [Fact]
    public async Task Admission_ShowsCourseWiseFeeDiscountAndPayable()
    {
        var branch = await _client.CreateBranch();
        var program = await _client.CreateProgram(15000, 15000);

        var response = await _client.PostJson("/students", new
        {
            name = "Rahim Uddin",
            mobile = "01712345678",
            branchId = branch.Id,
            programId = program.Id,
            courseIds = program.Courses.Select(c => c.Id).ToArray(),
            discountPercent = 15m,
        });

        var student = await response.ReadAs<StudentDetailsDto>(HttpStatusCode.Created);
        student.Name.Should().Be("Rahim Uddin");
        student.Branch.Should().Be(branch);
        student.Program.Should().Be(new ProgramRefDto(program.Id, program.Name));
        student.DiscountPercent.Should().Be(15m);
        student.Courses.Should().HaveCount(2).And.AllSatisfy(c =>
        {
            c.Fee.Should().Be(15000);
            c.Discount.Should().Be(2250);
            c.Payable.Should().Be(12750);
        });
        student.TotalFee.Should().Be(30000);
        student.TotalDiscount.Should().Be(4500);
        student.TotalPayable.Should().Be(25500);
        student.TotalPaid.Should().Be(0);
        student.Due.Should().Be(25500);
        student.Payments.Should().BeEmpty();
        response.Headers.Location!.ToString().Should().EndWith($"/students/{student.Id}");
    }

    [Fact]
    public async Task Admission_RoundsAnExactHalfTakaUp_AsInTheBrief()
    {
        var branch = await _client.CreateBranch();
        var program = await _client.CreateProgram(1750);

        var student = await _client.Admit(branch.Id, program, discountPercent: 5m);

        student.TotalDiscount.Should().Be(88); // 87.5 → 88
        student.TotalPayable.Should().Be(1662);
    }

    [Fact]
    public async Task Admission_CanPickSomeOfTheProgramsCourses()
    {
        var branch = await _client.CreateBranch();
        var program = await _client.CreateProgram(10000, 20000, 40000);

        var student = await _client.Admit(branch.Id, program, courseIds: [program.Courses[0].Id, program.Courses[2].Id]);

        student.Courses.Select(c => c.CourseId).Should().Equal(program.Courses[0].Id, program.Courses[2].Id);
        student.TotalFee.Should().Be(50000);
    }

    [Fact]
    public async Task Admission_SavesTheMobileInLocalForm()
    {
        var branch = await _client.CreateBranch();
        var program = await _client.CreateProgram(1000);

        var student = await _client.Admit(branch.Id, program, mobile: "+880 1812-345678");

        student.Mobile.Should().Be("01812345678");
    }

    [Fact]
    public async Task Admission_WithoutADiscount_DefaultsToZero()
    {
        var branch = await _client.CreateBranch();
        var program = await _client.CreateProgram(5000);

        var student = await (await _client.PostJson("/students", new
            {
                name = "No Discount",
                mobile = "01912345678",
                branchId = branch.Id,
                programId = program.Id,
                courseIds = new[] { program.Courses[0].Id },
            }))
            .ReadAs<StudentDetailsDto>(HttpStatusCode.Created);

        student.DiscountPercent.Should().Be(0);
        student.TotalPayable.Should().Be(5000);
    }

    [Theory]
    [InlineData("empty name", "name")]
    [InlineData("bad mobile", "mobile")]
    [InlineData("no courses", "courseIds")]
    [InlineData("repeated course", "courseIds")]
    [InlineData("three decimals", "discountPercent")]
    [InlineData("over 100", "discountPercent")]
    [InlineData("negative discount", "discountPercent")]
    [InlineData("unknown program", "programId")]
    [InlineData("unknown branch", "branchId")]
    public async Task Admission_RejectsInvalidInput_NamingTheField(string scenario, string field)
    {
        var branch = await _client.CreateBranch();
        var program = await _client.CreateProgram(1000, 2000);
        var courseId = program.Courses[0].Id;
        object body = scenario switch
        {
            "empty name" => Body(branch.Id, program.Id, [courseId], name: " "),
            "bad mobile" => Body(branch.Id, program.Id, [courseId], mobile: "12345"),
            "no courses" => Body(branch.Id, program.Id, []),
            "repeated course" => Body(branch.Id, program.Id, [courseId, courseId]),
            "three decimals" => Body(branch.Id, program.Id, [courseId], discount: 12.345m),
            "over 100" => Body(branch.Id, program.Id, [courseId], discount: 100.01m),
            "negative discount" => Body(branch.Id, program.Id, [courseId], discount: -1m),
            "unknown program" => Body(branch.Id, 987654321, [courseId]),
            "unknown branch" => Body(987654321, program.Id, [courseId]),
            _ => throw new ArgumentOutOfRangeException(nameof(scenario)),
        };

        var problem = await (await _client.PostJson("/students", body)).ReadProblem(HttpStatusCode.BadRequest);

        problem.Code.Should().Be("validation_failed");
        problem.Errors.Should().ContainKey(field);
    }

    [Fact]
    public async Task Admission_RejectsACourseFromAnotherProgram()
    {
        var branch = await _client.CreateBranch();
        var program = await _client.CreateProgram(1000);
        var otherProgram = await _client.CreateProgram(2000);

        var problem = await (await _client.PostJson("/students",
                Body(branch.Id, program.Id, [program.Courses[0].Id, otherProgram.Courses[0].Id])))
            .ReadProblem(HttpStatusCode.BadRequest);

        problem.Errors.Should().ContainKey("courseIds");
    }

    [Fact]
    public async Task Admission_SentTwiceWithOneIdempotencyKey_CreatesOneStudent()
    {
        var branch = await _client.CreateBranch();
        var program = await _client.CreateProgram(1000);
        var body = Body(branch.Id, program.Id, [program.Courses[0].Id], name: TestApi.Unique("Double click"));
        var key = Guid.NewGuid().ToString();

        var first = await (await _client.PostJson("/students", body, key)).ReadAs<StudentDetailsDto>(HttpStatusCode.Created);
        var secondResponse = await _client.PostJson("/students", body, key);
        var second = await secondResponse.ReadAs<StudentDetailsDto>(HttpStatusCode.Created);

        second.Id.Should().Be(first.Id);
        secondResponse.Headers.GetValues("Idempotent-Replayed").Should().ContainSingle().Which.Should().Be("true");
        var matches = await (await _client.GetAsync($"/students?search={Uri.EscapeDataString(first.Name)}"))
            .ReadAs<List<StudentSummaryDto>>(HttpStatusCode.OK);
        matches.Should().ContainSingle();
    }

    private static object Body(
        int branchId, int programId, int[] courseIds, string name = "Karim", string mobile = "01712345678", decimal discount = 10m) =>
        new { name, mobile, branchId, programId, courseIds, discountPercent = discount };
}
