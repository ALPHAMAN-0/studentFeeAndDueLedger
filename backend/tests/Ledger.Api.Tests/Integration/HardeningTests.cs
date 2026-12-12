using System.Net;
using System.Text;
using Ledger.Api.Data;
using Ledger.Api.Infrastructure;
using Ledger.Api.Tests.Integration.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace Ledger.Api.Tests.Integration;

/// <summary>Defects found in the code review of the first working version.</summary>
public sealed class HardeningTests(InfrastructureFixture infra)
{
    [Fact]
    public async Task ABodyThatIsNotValidJson_StillCarriesTheCorsHeader_SoTheUiCanShowTheError()
    {
        var client = infra.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Post, "/programs")
        {
            Content = new StringContent("""{"name":"X","courses":[{"name":"A","fee":10.5}]}""", Encoding.UTF8, "application/json"),
        };
        request.Headers.Add("Origin", LedgerApiFactory.UiOrigin);

        var response = await client.SendAsync(request);

        (await response.ReadProblem(HttpStatusCode.BadRequest)).Code.Should().Be("invalid_json");
        response.Headers.TryGetValues("Access-Control-Allow-Origin", out var origins).Should().BeTrue();
        origins.Should().ContainSingle().Which.Should().Be(LedgerApiFactory.UiOrigin);
    }

    [Fact]
    public async Task Responses_TellTheBrowserNotToGuessTheContentType()
    {
        var response = await infra.CreateClient().GetAsync("/health");

        response.Headers.TryGetValues("X-Content-Type-Options", out var values).Should().BeTrue();
        values.Should().ContainSingle().Which.Should().Be("nosniff");
    }

    [Theory]
    [InlineData("9999-12-31")]
    [InlineData("0001-01-01")]
    [InlineData("1999-12-31")]
    public async Task Collections_ForADateFarOutsideTheLedgersLife_Is400(string date)
    {
        var client = infra.CreateClient();
        var branch = await client.CreateBranch();

        var problem = await (await client.GetAsync($"/branches/{branch.Id}/collections?date={date}"))
            .ReadProblem(HttpStatusCode.BadRequest);

        problem.Errors.Should().ContainKey("date");
    }

    [Fact]
    public async Task StudentList_ReturnsAtMostLimitStudents_NewestFirst()
    {
        var client = infra.CreateClient();
        var branch = await client.CreateBranch();
        var program = await client.CreateProgram(1000);
        var tag = TestApi.Unique("Limit");
        var first = await client.Admit(branch.Id, program, name: $"{tag} One");
        var second = await client.Admit(branch.Id, program, name: $"{tag} Two");
        var third = await client.Admit(branch.Id, program, name: $"{tag} Three");

        var page = await (await client.GetAsync($"/students?search={Uri.EscapeDataString(tag)}&limit=2"))
            .ReadAs<List<StudentSummaryDto>>(HttpStatusCode.OK);

        page.Select(s => s.Id).Should().Equal(third.Id, second.Id);
        page.Should().NotContain(s => s.Id == first.Id);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("501")]
    [InlineData("many")]
    public async Task StudentList_RejectsALimitOutsideOneTo500(string limit)
    {
        var problem = await (await infra.CreateClient().GetAsync($"/students?limit={limit}"))
            .ReadProblem(HttpStatusCode.BadRequest);

        problem.Errors.Should().ContainKey("limit");
    }

    [Fact]
    public async Task ReceiptCounter_CanOnlyMoveForwardOneAtATime_EvenDirectlyInTheDatabase()
    {
        var client = infra.CreateClient();
        var branch = await client.CreateBranch();
        var student = await client.Admit(branch.Id, await client.CreateProgram(5000));
        await client.PayOk(student.Id, branch.Id, 1000);

        await using var db = new NpgsqlConnection(infra.PostgresConnectionString);
        await db.OpenAsync();
        string[] statements =
        [
            $"UPDATE branch_receipt_counters SET last_sequence = last_sequence - 1 WHERE branch_id = {branch.Id}",
            $"UPDATE branch_receipt_counters SET last_sequence = last_sequence + 5 WHERE branch_id = {branch.Id}",
            $"DELETE FROM branch_receipt_counters WHERE branch_id = {branch.Id}",
        ];

        foreach (var sql in statements)
        {
            await using var command = new NpgsqlCommand(sql, db);
            var act = () => command.ExecuteNonQueryAsync();
            await act.Should().ThrowAsync<PostgresException>(sql);
        }
    }

    [Fact]
    public async Task IdempotencyRecords_OlderThanTheirLifetime_ArePurged_NewerOnesStay()
    {
        var client = infra.CreateClient();
        var branch = await client.CreateBranch();
        var student = await client.Admit(branch.Id, await client.CreateProgram(5000));
        var oldKey = Guid.NewGuid().ToString();
        var newKey = Guid.NewGuid().ToString();
        await (await client.Pay(student.Id, branch.Id, 1000, idempotencyKey: oldKey)).ReadAs<PaymentDto>(HttpStatusCode.Created);
        await (await client.Pay(student.Id, branch.Id, 1000, idempotencyKey: newKey)).ReadAs<PaymentDto>(HttpStatusCode.Created);

        await using (var db = new NpgsqlConnection(infra.PostgresConnectionString))
        {
            await db.OpenAsync();
            await using var age = new NpgsqlCommand(
                "UPDATE idempotency_records SET created_at = now() - interval '3 days' WHERE key = @key", db);
            age.Parameters.AddWithValue("key", oldKey);
            await age.ExecuteNonQueryAsync();
        }

        await using var scope = infra.CreateFactory().Services.CreateAsyncScope();
        var ledger = scope.ServiceProvider.GetRequiredService<LedgerDbContext>();
        var purged = await IdempotencyPurge.PurgeAsync(ledger, DateTimeOffset.UtcNow - IdempotencyPurge.Lifetime, TestContext.Current.CancellationToken);

        purged.Should().BeGreaterThanOrEqualTo(1);
        await using var check = new NpgsqlConnection(infra.PostgresConnectionString);
        await check.OpenAsync();
        await using var keys = new NpgsqlCommand("SELECT key FROM idempotency_records WHERE key = ANY(@keys)", check);
        keys.Parameters.AddWithValue("keys", new[] { oldKey, newKey });
        var left = new List<string>();
        await using (var reader = await keys.ExecuteReaderAsync())
        {
            while (await reader.ReadAsync())
            {
                left.Add(reader.GetString(0));
            }
        }

        left.Should().Equal(newKey);
    }
}
