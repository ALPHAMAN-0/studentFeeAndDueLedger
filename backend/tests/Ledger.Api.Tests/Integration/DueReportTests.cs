using System.Net;
using Ledger.Api.Tests.Integration.Infrastructure;

namespace Ledger.Api.Tests.Integration;

/// <summary>Bonus: total due of the students admitted at a branch, split by program.</summary>
public sealed class DueReportTests(InfrastructureFixture infra)
{
    private readonly HttpClient _client = infra.CreateClient();

    [Fact]
    public async Task DueReport_SplitsTheDueOfTheBranchsStudentsByProgram()
    {
        var branch = await _client.CreateBranch();
        var otherBranch = await _client.CreateBranch();
        var web = await _client.CreateProgram(15000, 15000);
        var data = await _client.CreateProgram(10000);
        var paidElsewhere = await _client.Admit(branch.Id, web, discountPercent: 15m); // payable 25500
        await _client.Admit(branch.Id, web, discountPercent: 15m);                      // payable 25500
        var dataStudent = await _client.Admit(branch.Id, data);                          // payable 10000
        await _client.Admit(otherBranch.Id, web);                                        // admitted elsewhere: not counted
        await _client.PayOk(paidElsewhere.Id, otherBranch.Id, 5000);                     // paid at another branch: still lowers the due
        var reversed = await _client.PayOk(dataStudent.Id, branch.Id, 2000);
        await _client.ReverseOk(reversed.Id);                                            // reversed: does not count

        var report = await (await _client.GetAsync($"/branches/{branch.Id}/dues")).ReadAs<DueReportDto>(HttpStatusCode.OK);

        report.Branch.Should().Be(branch);
        report.Programs.Should().BeEquivalentTo(new[]
        {
            new ProgramDueDto(web.Id, web.Name, 2, 51000, 5000, 46000),
            new ProgramDueDto(data.Id, data.Name, 1, 10000, 0, 10000),
        });
        report.StudentCount.Should().Be(3);
        report.TotalPayable.Should().Be(61000);
        report.TotalPaid.Should().Be(5000);
        report.TotalDue.Should().Be(56000);
    }

    [Fact]
    public async Task DueReport_ForABranchWithoutStudents_IsEmpty()
    {
        var branch = await _client.CreateBranch();

        var report = await (await _client.GetAsync($"/branches/{branch.Id}/dues")).ReadAs<DueReportDto>(HttpStatusCode.OK);

        report.Programs.Should().BeEmpty();
        report.TotalDue.Should().Be(0);
    }

    [Fact]
    public async Task DueReport_ForAnUnknownBranch_Returns404()
    {
        var problem = await (await _client.GetAsync("/branches/987654321/dues")).ReadProblem(HttpStatusCode.NotFound);

        problem.Code.Should().Be("not_found");
    }
}
