using System.Net;
using System.Net.Http.Json;
using Ledger.Api.Tests.Integration.Infrastructure;
using Npgsql;
using StackExchange.Redis;

namespace Ledger.Api.Tests.Integration;

public sealed class ResilienceTests(InfrastructureFixture infra)
{
    [Fact]
    public async Task Health_ReportsTheDatabaseAndRedis()
    {
        var health = await (await infra.CreateClient().GetAsync("/health")).ReadAs<HealthDto>(HttpStatusCode.OK);

        health.Should().Be(new HealthDto("ok", "ok", "ok"));
    }

    [Fact]
    public async Task Api_KeepsWorking_WhenRedisIsDown()
    {
        await using var factory = infra.CreateFactory(
            redisConnectionString: "127.0.0.1:1,abortConnect=false,connectTimeout=250,syncTimeout=250,asyncTimeout=250");
        var client = factory.CreateClient();

        var branch = await client.CreateBranch();
        var program = await client.CreateProgram(5000);
        var branches = await (await client.GetAsync("/branches")).ReadAs<List<BranchDto>>(HttpStatusCode.OK);
        var programs = await (await client.GetAsync("/programs")).ReadAs<List<ProgramDto>>(HttpStatusCode.OK);
        (await client.PatchAsJsonAsync($"/courses/{program.Courses[0].Id}", new { fee = 6000L }))
            .StatusCode.Should().Be(HttpStatusCode.OK);
        var student = await client.Admit(branch.Id, program);
        var payment = await client.PayOk(student.Id, branch.Id, 1000);
        var health = await (await client.GetAsync("/health")).ReadAs<HealthDto>(HttpStatusCode.OK);

        branches.Should().Contain(b => b.Id == branch.Id);
        programs.Should().Contain(p => p.Id == program.Id);
        student.TotalFee.Should().Be(6000);
        payment.Amount.Should().Be(1000);
        health.Database.Should().Be("ok");
        health.Redis.Should().Be("unavailable");
    }

    [Fact]
    public async Task BranchAndProgramLists_AreCachedInRedis()
    {
        var client = infra.CreateClient();
        await client.CreateProgram(1000);
        (await client.GetAsync("/programs")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await client.GetAsync("/branches")).StatusCode.Should().Be(HttpStatusCode.OK);

        await using var redis = await ConnectionMultiplexer.ConnectAsync(infra.RedisConnectionString);
        var server = redis.GetServer(redis.GetEndPoints().Single());
        var keys = server.Keys(pattern: "ledger:catalog:*").Select(k => k.ToString()).ToList();

        keys.Should().Contain(k => k.EndsWith(":programs")).And.Contain(k => k.EndsWith(":branches"));
    }

    [Fact]
    public async Task PaymentsAndReversals_CannotBeChangedOrDeleted_EvenDirectlyInTheDatabase()
    {
        var client = infra.CreateClient();
        var branch = await client.CreateBranch();
        var student = await client.Admit(branch.Id, await client.CreateProgram(5000));
        var payment = await client.PayOk(student.Id, branch.Id, 1000);
        await client.ReverseOk(payment.Id);

        await using var db = new NpgsqlConnection(infra.PostgresConnectionString);
        await db.OpenAsync();
        string[] statements =
        [
            $"UPDATE payments SET amount = amount + 1 WHERE id = {payment.Id}",
            $"DELETE FROM payments WHERE id = {payment.Id}",
            $"UPDATE payment_reversals SET reason = 'edited' WHERE payment_id = {payment.Id}",
            $"DELETE FROM payment_reversals WHERE payment_id = {payment.Id}",
        ];

        foreach (var sql in statements)
        {
            await using var command = new NpgsqlCommand(sql, db);
            var act = () => command.ExecuteNonQueryAsync();
            (await act.Should().ThrowAsync<PostgresException>(sql)).Which.MessageText.Should().Contain("cannot be changed");
        }
    }
}
