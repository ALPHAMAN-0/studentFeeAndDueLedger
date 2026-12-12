using System.Net;
using Ledger.Api.Tests.Integration.Infrastructure;
using Microsoft.Extensions.Time.Testing;

namespace Ledger.Api.Tests.Integration;

/// <summary>Daily collection report, with a controllable clock so day boundaries can be tested.</summary>
public sealed class CollectionReportTests(InfrastructureFixture infra) : IAsyncLifetime
{
    // 12:00 noon on 11 Dec 2026 in Dhaka.
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 12, 11, 6, 0, 0, TimeSpan.Zero));
    private LedgerApiFactory _factory = null!;
    private HttpClient _client = null!;

    public ValueTask InitializeAsync()
    {
        _factory = infra.CreateFactory(_clock);
        _client = _factory.CreateClient();
        return ValueTask.CompletedTask;
    }

    public ValueTask DisposeAsync() => _factory.DisposeAsync();

    [Fact]
    public async Task Payments_CountOnTheBangladeshDayOfTheirReceivedAt()
    {
        var branch = await _client.CreateBranch();
        var student = await _client.Admit(branch.Id, await _client.CreateProgram(100000));
        var lateOn10th = await _client.PayOk(student.Id, branch.Id, 1000, receivedAt: "2026-12-10T23:59:00");  // Dhaka time
        var earlyOn11th = await _client.PayOk(student.Id, branch.Id, 2000, receivedAt: "2026-12-10T18:01:00Z"); // 00:01 in Dhaka
        var noon11th = await _client.PayOk(student.Id, branch.Id, 4000);                                         // server now

        var dec10 = await _client.GetCollections(branch.Id, "2026-12-10");
        var dec11 = await _client.GetCollections(branch.Id, "2026-12-11");

        dec10.Payments.Select(p => p.PaymentId).Should().Equal(lateOn10th.Id);
        dec10.TotalCollected.Should().Be(1000);
        dec11.Payments.Select(p => p.PaymentId).Should().Equal(earlyOn11th.Id, noon11th.Id);
        dec11.TotalCollected.Should().Be(6000);
        dec11.Date.Should().Be("2026-12-11");
        dec11.TimeZone.Should().Be("Asia/Dhaka");
    }

    [Fact]
    public async Task Report_ShowsEachPaymentAndReversal_WithCountsTotalsAndNet()
    {
        var branch = await _client.CreateBranch();
        var student = await _client.Admit(branch.Id, await _client.CreateProgram(100000));
        var kept = await _client.PayOk(student.Id, branch.Id, 5000);
        var reversed = await _client.PayOk(student.Id, branch.Id, 3000);
        var reversal = await _client.ReverseOk(reversed.Id, "Wrong amount");

        var report = await _client.GetCollections(branch.Id, "2026-12-11");

        report.Branch.Should().Be(branch);
        report.Payments.Should().BeEquivalentTo(new[]
        {
            new CollectionPaymentDto(kept.Id, kept.ReceiptNo, student.Id, student.Name, 5000, kept.ReceivedAt),
            new CollectionPaymentDto(reversed.Id, reversed.ReceiptNo, student.Id, student.Name, 3000, reversed.ReceivedAt),
        });
        report.Reversals.Should().ContainSingle().Which.Should().BeEquivalentTo(new CollectionReversalDto(
            reversal.Id, reversed.Id, reversed.ReceiptNo, student.Id, student.Name, 3000, "Wrong amount",
            reversal.ReversedAt, reversed.ReceivedAt));
        report.PaymentCount.Should().Be(2);
        report.TotalCollected.Should().Be(8000);
        report.ReversalCount.Should().Be(1);
        report.TotalReversed.Should().Be(3000);
        report.NetCollection.Should().Be(5000);
    }

    [Fact]
    public async Task LaterReversal_CountsOnItsOwnDay_AtThePaymentsBranch_AndNeverChangesTheEarlierDay()
    {
        var paidAt = await _client.CreateBranch();
        var reversedFrom = await _client.CreateBranch();
        var student = await _client.Admit(paidAt.Id, await _client.CreateProgram(100000));
        var payment = await _client.PayOk(student.Id, paidAt.Id, 7000); // 11 Dec
        var before = await (await _client.GetAsync($"/branches/{paidAt.Id}/collections?date=2026-12-11")).Content.ReadAsStringAsync();

        _clock.SetUtcNow(new DateTimeOffset(2026, 12, 12, 4, 0, 0, TimeSpan.Zero)); // 10:00 on 12 Dec in Dhaka
        await _client.ReverseOk(payment.Id, "Wrong student", reversedFrom.Id);

        var after = await (await _client.GetAsync($"/branches/{paidAt.Id}/collections?date=2026-12-11")).Content.ReadAsStringAsync();
        var dec12AtPaymentBranch = await _client.GetCollections(paidAt.Id, "2026-12-12");
        var dec12AtReversingBranch = await _client.GetCollections(reversedFrom.Id, "2026-12-12");

        after.Should().Be(before);
        dec12AtPaymentBranch.Payments.Should().BeEmpty();
        dec12AtPaymentBranch.Reversals.Should().ContainSingle().Which.PaymentId.Should().Be(payment.Id);
        dec12AtPaymentBranch.TotalReversed.Should().Be(7000);
        dec12AtPaymentBranch.NetCollection.Should().Be(-7000);
        dec12AtReversingBranch.Reversals.Should().BeEmpty();
    }

    [Fact]
    public async Task Payment_CountsAtTheBranchThatTookIt_NotTheAdmissionBranch()
    {
        var admittedAt = await _client.CreateBranch();
        var paidAt = await _client.CreateBranch();
        var student = await _client.Admit(admittedAt.Id, await _client.CreateProgram(10000));

        var payment = await _client.PayOk(student.Id, paidAt.Id, 1000);

        (await _client.GetCollections(paidAt.Id, "2026-12-11")).Payments.Select(p => p.PaymentId).Should().Equal(payment.Id);
        (await _client.GetCollections(admittedAt.Id, "2026-12-11")).Payments.Should().BeEmpty();
    }

    [Fact]
    public async Task WithoutADate_TheReportIsForTodayInBangladesh()
    {
        _clock.SetUtcNow(new DateTimeOffset(2026, 12, 11, 18, 30, 0, TimeSpan.Zero)); // 00:30 on 12 Dec in Dhaka
        var branch = await _client.CreateBranch();

        var report = await (await _client.GetAsync($"/branches/{branch.Id}/collections"))
            .ReadAs<CollectionReportDto>(HttpStatusCode.OK);

        report.Date.Should().Be("2026-12-12");
    }

    [Theory]
    [InlineData("2026-13-40")]
    [InlineData("12-12-2026")]
    [InlineData("today")]
    public async Task InvalidDate_Returns400(string date)
    {
        var branch = await _client.CreateBranch();

        var problem = await (await _client.GetAsync($"/branches/{branch.Id}/collections?date={date}"))
            .ReadProblem(HttpStatusCode.BadRequest);

        problem.Errors.Should().ContainKey("date");
    }

    [Fact]
    public async Task UnknownBranch_Returns404()
    {
        var problem = await (await _client.GetAsync("/branches/987654321/collections?date=2026-12-11"))
            .ReadProblem(HttpStatusCode.NotFound);

        problem.Code.Should().Be("not_found");
    }
}
