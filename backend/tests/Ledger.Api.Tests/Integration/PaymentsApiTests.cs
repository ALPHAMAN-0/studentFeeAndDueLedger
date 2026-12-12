using System.Globalization;
using System.Net;
using Ledger.Api.Tests.Integration.Infrastructure;
using Microsoft.Extensions.Time.Testing;

namespace Ledger.Api.Tests.Integration;

public sealed class PaymentsApiTests(InfrastructureFixture infra)
{
    private readonly HttpClient _client = infra.CreateClient();

    [Fact]
    public async Task Payment_GetsTheBranchsFirstReceiptNumber_AndLowersTheDue()
    {
        var branch = await _client.CreateBranch();
        var student = await _client.Admit(branch.Id, await _client.CreateProgram(25000));

        var payment = await _client.PayOk(student.Id, branch.Id, 5000);

        payment.ReceiptNo.Should().Be($"{branch.Code}0000001");
        payment.Amount.Should().Be(5000);
        payment.StudentId.Should().Be(student.Id);
        payment.Branch.Should().Be(branch);
        payment.Reversal.Should().BeNull();
        payment.ReceivedAt.Should().BeCloseTo(DateTimeOffset.UtcNow, TimeSpan.FromMinutes(1));
        (await _client.GetStudent(student.Id)).Due.Should().Be(20000);
    }

    [Fact]
    public async Task ReceiptNumbers_RunInOrderPerBranch()
    {
        var branchA = await _client.CreateBranch();
        var branchB = await _client.CreateBranch();
        var student = await _client.Admit(branchA.Id, await _client.CreateProgram(100000));

        var receipts = new List<string>();
        foreach (var branch in new[] { branchA, branchB, branchA, branchB, branchA })
        {
            receipts.Add((await _client.PayOk(student.Id, branch.Id, 100)).ReceiptNo);
        }

        receipts.Should().Equal(
            $"{branchA.Code}0000001", $"{branchB.Code}0000001", $"{branchA.Code}0000002",
            $"{branchB.Code}0000002", $"{branchA.Code}0000003");
    }

    [Fact]
    public async Task Payment_CanBeTakenAtAnyBranch_AndCarriesThatBranchsReceiptNumber()
    {
        var admittedAt = await _client.CreateBranch();
        var paidAt = await _client.CreateBranch();
        var student = await _client.Admit(admittedAt.Id, await _client.CreateProgram(5000));

        var payment = await _client.PayOk(student.Id, paidAt.Id, 1000);

        payment.Branch.Should().Be(paidAt);
        payment.ReceiptNo.Should().StartWith(paidAt.Code);
    }

    [Fact]
    public async Task Payment_AboveTheDue_Returns422_AndUsesNoReceiptNumber()
    {
        var branch = await _client.CreateBranch();
        var student = await _client.Admit(branch.Id, await _client.CreateProgram(3000));
        var first = await _client.PayOk(student.Id, branch.Id, 1000);

        var problem = await (await _client.Pay(student.Id, branch.Id, 2001)).ReadProblem((HttpStatusCode)422);
        var next = await _client.PayOk(student.Id, branch.Id, 2000);

        problem.Code.Should().Be("amount_exceeds_due");
        problem.Detail.Should().Contain("2,000"); // tells the cashier the due
        first.Sequence().Should().Be(1);
        next.Sequence().Should().Be(2); // the failed attempt left no gap
    }

    [Fact]
    public async Task Payment_OfExactlyTheDue_IsAllowed_ThenNothingMore()
    {
        var branch = await _client.CreateBranch();
        var student = await _client.Admit(branch.Id, await _client.CreateProgram(1750), discountPercent: 5m);

        await _client.PayOk(student.Id, branch.Id, 1662);
        var problem = await (await _client.Pay(student.Id, branch.Id, 1)).ReadProblem((HttpStatusCode)422);

        (await _client.GetStudent(student.Id)).Due.Should().Be(0);
        problem.Code.Should().Be("amount_exceeds_due");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-100)]
    [InlineData(10_000_001)]
    public async Task Payment_RejectsAmountsOutOfRange(long amount)
    {
        var branch = await _client.CreateBranch();
        var student = await _client.Admit(branch.Id, await _client.CreateProgram(1000));

        var problem = await (await _client.Pay(student.Id, branch.Id, amount)).ReadProblem(HttpStatusCode.BadRequest);

        problem.Errors.Should().ContainKey("amount");
    }

    [Fact]
    public async Task Payment_RejectsAFractionalAmount()
    {
        var branch = await _client.CreateBranch();
        var student = await _client.Admit(branch.Id, await _client.CreateProgram(1000));

        var problem = await (await _client.PostRaw($"/students/{student.Id}/payments",
                $$"""{ "branchId": {{branch.Id}}, "amount": 10.5 }"""))
            .ReadProblem(HttpStatusCode.BadRequest);

        problem.Code.Should().Be("invalid_json");
    }

    [Fact]
    public async Task Payment_RequiresAKnownBranch()
    {
        var branch = await _client.CreateBranch();
        var student = await _client.Admit(branch.Id, await _client.CreateProgram(1000));

        var unknown = await (await _client.Pay(student.Id, 987654321, 100)).ReadProblem(HttpStatusCode.BadRequest);
        var missing = await (await _client.PostJson($"/students/{student.Id}/payments", new { amount = 100 }))
            .ReadProblem(HttpStatusCode.BadRequest);

        unknown.Errors.Should().ContainKey("branchId");
        missing.Errors.Should().ContainKey("branchId");
    }

    [Fact]
    public async Task Payment_ForAnUnknownStudent_Returns404()
    {
        var branch = await _client.CreateBranch();

        var problem = await (await _client.Pay(987654321, branch.Id, 100)).ReadProblem(HttpStatusCode.NotFound);

        problem.Code.Should().Be("not_found");
    }

    [Fact]
    public async Task Payment_ReceivedInTheFuture_IsRejected()
    {
        var branch = await _client.CreateBranch();
        var student = await _client.Admit(branch.Id, await _client.CreateProgram(1000));
        var inOneHour = DateTimeOffset.UtcNow.AddHours(1).ToString("O", CultureInfo.InvariantCulture);

        var problem = await (await _client.Pay(student.Id, branch.Id, 100, receivedAt: inOneHour))
            .ReadProblem(HttpStatusCode.BadRequest);

        problem.Errors.Should().ContainKey("receivedAt");
    }

    [Theory]
    [InlineData("yesterday")]
    [InlineData("12/12/2026 10:30")]
    public async Task Payment_RejectsAnUnreadableReceivedAt(string receivedAt)
    {
        var branch = await _client.CreateBranch();
        var student = await _client.Admit(branch.Id, await _client.CreateProgram(1000));

        var problem = await (await _client.Pay(student.Id, branch.Id, 100, receivedAt: receivedAt))
            .ReadProblem(HttpStatusCode.BadRequest);

        problem.Errors.Should().ContainKey("receivedAt");
    }

    [Fact]
    public async Task Payment_ReceivedAtWithoutAnOffset_IsReadAsBangladeshTime()
    {
        var branch = await _client.CreateBranch();
        var student = await _client.Admit(branch.Id, await _client.CreateProgram(1000));

        var payment = await _client.PayOk(student.Id, branch.Id, 100, receivedAt: "2026-01-05T10:30:00");

        payment.ReceivedAt.Should().Be(new DateTimeOffset(2026, 1, 5, 4, 30, 0, TimeSpan.Zero));
    }

    [Fact]
    public async Task Payment_WithoutReceivedAt_UsesTheServersCurrentTime()
    {
        var now = new DateTimeOffset(2026, 12, 12, 5, 0, 0, TimeSpan.Zero);
        await using var factory = infra.CreateFactory(new FakeTimeProvider(now));
        var client = factory.CreateClient();
        var branch = await client.CreateBranch();
        var student = await client.Admit(branch.Id, await client.CreateProgram(1000));

        var payment = await client.PayOk(student.Id, branch.Id, 100);

        payment.ReceivedAt.Should().Be(now);
        payment.RecordedAt.Should().Be(now);
    }

    [Fact]
    public async Task Times_AreSentAsUtcWithAZ()
    {
        var branch = await _client.CreateBranch();
        var student = await _client.Admit(branch.Id, await _client.CreateProgram(1000));

        var body = await (await _client.Pay(student.Id, branch.Id, 100, receivedAt: "2026-03-01T09:15:00+06:00"))
            .Content.ReadAsStringAsync();

        body.Should().Contain("\"receivedAt\":\"2026-03-01T03:15:00Z\"");
    }

    [Fact]
    public async Task SameIdempotencyKey_ReturnsTheFirstPayment_InsteadOfASecondOne()
    {
        var branch = await _client.CreateBranch();
        var student = await _client.Admit(branch.Id, await _client.CreateProgram(10000));
        var key = Guid.NewGuid().ToString();

        var first = await (await _client.Pay(student.Id, branch.Id, 1000, idempotencyKey: key)).ReadAs<PaymentDto>(HttpStatusCode.Created);
        var replay = await _client.Pay(student.Id, branch.Id, 1000, idempotencyKey: key);
        var second = await replay.ReadAs<PaymentDto>(HttpStatusCode.Created);

        second.Should().BeEquivalentTo(first);
        replay.Headers.GetValues("Idempotent-Replayed").Should().ContainSingle().Which.Should().Be("true");
        var details = await _client.GetStudent(student.Id);
        details.Payments.Should().ContainSingle();
        details.TotalPaid.Should().Be(1000);
    }

    [Fact]
    public async Task SameIdempotencyKey_WithADifferentAmount_Returns422()
    {
        var branch = await _client.CreateBranch();
        var student = await _client.Admit(branch.Id, await _client.CreateProgram(10000));
        var key = Guid.NewGuid().ToString();
        (await _client.Pay(student.Id, branch.Id, 1000, idempotencyKey: key)).StatusCode.Should().Be(HttpStatusCode.Created);

        var problem = await (await _client.Pay(student.Id, branch.Id, 2000, idempotencyKey: key)).ReadProblem((HttpStatusCode)422);

        problem.Code.Should().Be("idempotency_key_reused");
    }
}
