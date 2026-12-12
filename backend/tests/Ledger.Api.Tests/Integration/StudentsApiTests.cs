using System.Net;
using System.Net.Http.Json;
using Ledger.Api.Tests.Integration.Infrastructure;

namespace Ledger.Api.Tests.Integration;

public sealed class StudentsApiTests(InfrastructureFixture infra)
{
    private readonly HttpClient _client = infra.CreateClient();

    [Fact]
    public async Task List_ShowsProgramTotalPayableTotalPaidAndDue()
    {
        var branch = await _client.CreateBranch();
        var program = await _client.CreateProgram(10000, 10000);
        var token = Guid.NewGuid().ToString("N");
        var student = await _client.Admit(branch.Id, program, discountPercent: 10m, name: $"Nusrat {token}");
        await _client.PayOk(student.Id, branch.Id, 5000);

        var rows = await (await _client.GetAsync($"/students?search={token}")).ReadAs<List<StudentSummaryDto>>(HttpStatusCode.OK);

        var row = rows.Should().ContainSingle().Subject;
        row.Id.Should().Be(student.Id);
        row.Program.Should().Be(new ProgramRefDto(program.Id, program.Name));
        row.Branch.Should().Be(branch);
        row.TotalPayable.Should().Be(18000);
        row.TotalPaid.Should().Be(5000);
        row.Due.Should().Be(13000);
    }

    [Fact]
    public async Task List_WithoutSearch_ReturnsAllStudents_NewestFirst()
    {
        var branch = await _client.CreateBranch();
        var program = await _client.CreateProgram(1000);
        var older = await _client.Admit(branch.Id, program);
        var newer = await _client.Admit(branch.Id, program);

        var rows = await (await _client.GetAsync("/students")).ReadAs<List<StudentSummaryDto>>(HttpStatusCode.OK);

        var ids = rows.Select(r => r.Id).ToList();
        ids.Should().Contain([older.Id, newer.Id]);
        ids.IndexOf(newer.Id).Should().BeLessThan(ids.IndexOf(older.Id));
    }

    [Fact]
    public async Task Search_MatchesPartOfTheName_IgnoringCase()
    {
        var branch = await _client.CreateBranch();
        var program = await _client.CreateProgram(1000);
        var token = Guid.NewGuid().ToString("N")[..12];
        var student = await _client.Admit(branch.Id, program, name: $"Farhana {token} Akter");

        var rows = await (await _client.GetAsync($"/students?search={token.ToUpperInvariant()}"))
            .ReadAs<List<StudentSummaryDto>>(HttpStatusCode.OK);

        rows.Select(r => r.Id).Should().Equal(student.Id);
    }

    [Fact]
    public async Task Search_MatchesPartOfTheMobile()
    {
        var branch = await _client.CreateBranch();
        var program = await _client.CreateProgram(1000);
        var mobile = TestApi.UniqueMobile();
        var fragment = mobile[3..];
        var student = await _client.Admit(branch.Id, program, mobile: mobile);

        var rows = await (await _client.GetAsync($"/students?search={fragment}"))
            .ReadAs<List<StudentSummaryDto>>(HttpStatusCode.OK);

        rows.Select(r => r.Id).Should().Contain(student.Id);
        rows.Should().OnlyContain(r => r.Mobile.Contains(fragment) || r.Name.Contains(fragment));
    }

    [Fact]
    public async Task Details_ShowPaymentsWithReceiptsAndReversals()
    {
        var branch = await _client.CreateBranch();
        var program = await _client.CreateProgram(20000);
        var student = await _client.Admit(branch.Id, program);
        var kept = await _client.PayOk(student.Id, branch.Id, 3000);
        var reversed = await _client.PayOk(student.Id, branch.Id, 4000);
        await _client.ReverseOk(reversed.Id, "Wrong student");

        var details = await _client.GetStudent(student.Id);

        details.Payments.Select(p => p.Id).Should().Equal(kept.Id, reversed.Id);
        details.Payments[0].Reversal.Should().BeNull();
        details.Payments[1].Reversal!.Reason.Should().Be("Wrong student");
        details.TotalPaid.Should().Be(3000);
        details.Due.Should().Be(17000);
    }

    [Fact]
    public async Task Details_OfAnUnknownStudent_Returns404()
    {
        var problem = await (await _client.GetAsync("/students/987654321")).ReadProblem(HttpStatusCode.NotFound);

        problem.Code.Should().Be("not_found");
    }

    [Fact]
    public async Task FeeChange_AfterAdmission_DoesNotChangeEarlierStudents()
    {
        var branch = await _client.CreateBranch();
        var program = await _client.CreateProgram(10000);
        var earlier = await _client.Admit(branch.Id, program, discountPercent: 10m);
        await _client.PayOk(earlier.Id, branch.Id, 1000);

        (await _client.PatchAsJsonAsync($"/courses/{program.Courses[0].Id}", new { fee = 50000L }))
            .StatusCode.Should().Be(HttpStatusCode.OK);
        var after = await _client.GetStudent(earlier.Id);
        var later = await _client.Admit(branch.Id, program, discountPercent: 10m);

        after.Courses.Single().Should().Be(new StudentCourseDto(program.Courses[0].Id, "Course 1", 10000, 1000, 9000));
        after.TotalFee.Should().Be(10000);
        after.TotalDiscount.Should().Be(1000);
        after.TotalPayable.Should().Be(9000);
        after.Due.Should().Be(8000);
        later.TotalFee.Should().Be(50000);
        later.TotalPayable.Should().Be(45000);
    }
}
