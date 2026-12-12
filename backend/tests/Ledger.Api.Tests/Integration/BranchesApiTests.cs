using System.Net;
using Ledger.Api.Tests.Integration.Infrastructure;

namespace Ledger.Api.Tests.Integration;

public sealed class BranchesApiTests(InfrastructureFixture infra)
{
    private readonly HttpClient _client = infra.CreateClient();

    [Fact]
    public async Task Create_Returns201_WithAThreeDigitBranchCode()
    {
        var name = TestApi.Unique("Dhaka Main");

        var response = await _client.PostJson("/branches", new { name });

        var branch = await response.ReadAs<BranchDto>(HttpStatusCode.Created);
        branch.Name.Should().Be(name);
        branch.Code.Should().MatchRegex("^[1-9][0-9]{2}$");
        int.Parse(branch.Code).Should().BeInRange(101, 999);
        response.Headers.Location!.ToString().Should().EndWith($"/branches/{branch.Id}");
    }

    [Fact]
    public async Task Create_GivesEveryBranchItsOwnCode()
    {
        var first = await _client.CreateBranch();
        var second = await _client.CreateBranch();

        second.Code.Should().NotBe(first.Code);
    }

    [Fact]
    public async Task Create_TrimsTheName()
    {
        var name = TestApi.Unique("Sylhet");

        var branch = await (await _client.PostJson("/branches", new { name = $"  {name}  " }))
            .ReadAs<BranchDto>(HttpStatusCode.Created);

        branch.Name.Should().Be(name);
    }

    [Fact]
    public async Task List_ContainsTheCreatedBranches()
    {
        var created = await _client.CreateBranch();

        var branches = await (await _client.GetAsync("/branches")).ReadAs<List<BranchDto>>(HttpStatusCode.OK);

        branches.Should().ContainEquivalentOf(created);
    }

    [Fact]
    public async Task Create_RejectsADuplicateName_IgnoringCase()
    {
        var name = TestApi.Unique("Chattogram");
        await _client.CreateBranch(name);

        var problem = await (await _client.PostJson("/branches", new { name = name.ToUpperInvariant() }))
            .ReadProblem(HttpStatusCode.Conflict);

        problem.Code.Should().Be("duplicate_name");
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Create_RejectsAnEmptyName(string name)
    {
        var problem = await (await _client.PostJson("/branches", new { name })).ReadProblem(HttpStatusCode.BadRequest);

        problem.Code.Should().Be("validation_failed");
        problem.Errors.Should().ContainKey("name");
    }

    [Fact]
    public async Task Create_RejectsATooLongName()
    {
        var problem = await (await _client.PostJson("/branches", new { name = new string('x', 101) }))
            .ReadProblem(HttpStatusCode.BadRequest);

        problem.Errors.Should().ContainKey("name");
    }

    [Fact]
    public async Task Create_RejectsABodyThatIsNotJson()
    {
        var problem = await (await _client.PostRaw("/branches", "{ not json")).ReadProblem(HttpStatusCode.BadRequest);

        problem.Code.Should().Be("invalid_json");
    }
}
