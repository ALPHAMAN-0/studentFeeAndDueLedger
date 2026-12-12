using System.Net;
using Ledger.Api.Tests.Integration.Infrastructure;

namespace Ledger.Api.Tests.Integration;

public sealed class ReversalsApiTests(InfrastructureFixture infra)
{
    private readonly HttpClient _client = infra.CreateClient();

    [Fact]
    public async Task Reversal_Returns201_AndGivesTheMoneyBackToTheDue()
    {
        var branch = await _client.CreateBranch();
        var student = await _client.Admit(branch.Id, await _client.CreateProgram(10000));
        var payment = await _client.PayOk(student.Id, branch.Id, 4000);

        var reversal = await (await _client.Reverse(payment.Id, "Wrong amount entered", branch.Id))
            .ReadAs<ReversalDto>(HttpStatusCode.Created);

        reversal.PaymentId.Should().Be(payment.Id);
        reversal.Reason.Should().Be("Wrong amount entered");
        reversal.Branch.Should().Be(branch);
        reversal.ReversedAt.Should().BeCloseTo(DateTimeOffset.UtcNow, TimeSpan.FromMinutes(1));
        var details = await _client.GetStudent(student.Id);
        details.TotalPaid.Should().Be(0);
        details.Due.Should().Be(10000);
    }

    [Fact]
    public async Task Reversal_KeepsThePaymentOnRecord()
    {
        var branch = await _client.CreateBranch();
        var student = await _client.Admit(branch.Id, await _client.CreateProgram(10000));
        var payment = await _client.PayOk(student.Id, branch.Id, 4000);

        await _client.ReverseOk(payment.Id);

        var kept = (await _client.GetStudent(student.Id)).Payments.Should().ContainSingle().Subject;
        kept.ReceiptNo.Should().Be(payment.ReceiptNo);
        kept.Amount.Should().Be(4000);
        kept.Reversal.Should().NotBeNull();
    }

    [Fact]
    public async Task SecondReversal_Returns409()
    {
        var branch = await _client.CreateBranch();
        var student = await _client.Admit(branch.Id, await _client.CreateProgram(10000));
        var payment = await _client.PayOk(student.Id, branch.Id, 4000);
        await _client.ReverseOk(payment.Id);

        var problem = await (await _client.Reverse(payment.Id, "Again")).ReadProblem(HttpStatusCode.Conflict);

        problem.Code.Should().Be("payment_already_reversed");
        (await _client.GetStudent(student.Id)).Due.Should().Be(10000);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Reversal_RequiresAReason(string reason)
    {
        var branch = await _client.CreateBranch();
        var student = await _client.Admit(branch.Id, await _client.CreateProgram(10000));
        var payment = await _client.PayOk(student.Id, branch.Id, 4000);

        var problem = await (await _client.Reverse(payment.Id, reason)).ReadProblem(HttpStatusCode.BadRequest);

        problem.Errors.Should().ContainKey("reason");
    }

    [Fact]
    public async Task Reversal_OfAnUnknownPayment_Returns404()
    {
        var problem = await (await _client.Reverse(987654321)).ReadProblem(HttpStatusCode.NotFound);

        problem.Code.Should().Be("not_found");
    }

    [Fact]
    public async Task Reversal_FromAnUnknownBranch_IsRejected()
    {
        var branch = await _client.CreateBranch();
        var student = await _client.Admit(branch.Id, await _client.CreateProgram(10000));
        var payment = await _client.PayOk(student.Id, branch.Id, 4000);

        var problem = await (await _client.Reverse(payment.Id, "Wrong", 987654321)).ReadProblem(HttpStatusCode.BadRequest);

        problem.Errors.Should().ContainKey("branchId");
    }

    [Fact]
    public async Task ReversedReceiptNumber_IsNeverGivenAgain()
    {
        var branch = await _client.CreateBranch();
        var student = await _client.Admit(branch.Id, await _client.CreateProgram(10000));
        var reversed = await _client.PayOk(student.Id, branch.Id, 4000);
        await _client.ReverseOk(reversed.Id);

        var next = await _client.PayOk(student.Id, branch.Id, 4000);

        reversed.Sequence().Should().Be(1);
        next.Sequence().Should().Be(2);
    }

    [Fact]
    public async Task Reversal_MadeFromAnotherBranch_StaysWithThePaymentsBranch()
    {
        var paidAt = await _client.CreateBranch();
        var reversedFrom = await _client.CreateBranch();
        var student = await _client.Admit(paidAt.Id, await _client.CreateProgram(10000));
        var payment = await _client.PayOk(student.Id, paidAt.Id, 4000);

        var reversal = await _client.ReverseOk(payment.Id, "Wrong student", reversedFrom.Id);

        reversal.Branch.Should().Be(paidAt);
        reversal.PerformedAtBranch.Should().Be(reversedFrom);
    }

    [Fact]
    public async Task SameIdempotencyKey_ReturnsTheFirstReversal_InsteadOfA409()
    {
        var branch = await _client.CreateBranch();
        var student = await _client.Admit(branch.Id, await _client.CreateProgram(10000));
        var payment = await _client.PayOk(student.Id, branch.Id, 4000);
        var key = Guid.NewGuid().ToString();

        var first = await (await _client.Reverse(payment.Id, "Wrong", idempotencyKey: key)).ReadAs<ReversalDto>(HttpStatusCode.Created);
        var replay = await _client.Reverse(payment.Id, "Wrong", idempotencyKey: key);
        var second = await replay.ReadAs<ReversalDto>(HttpStatusCode.Created);

        second.Should().BeEquivalentTo(first);
        replay.Headers.GetValues("Idempotent-Replayed").Should().ContainSingle().Which.Should().Be("true");
    }
}
