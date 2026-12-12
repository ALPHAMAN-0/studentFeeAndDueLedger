using System.Net;
using Ledger.Api.Tests.Integration.Infrastructure;

namespace Ledger.Api.Tests.Integration;

/// <summary>
/// "Several cashiers at one branch, hundreds of payments a minute, several app instances."
/// Every test here fires requests in parallel at two separate API instances that share one database.
/// </summary>
public sealed class ConcurrencyTests(InfrastructureFixture infra)
{
    private readonly HttpClient _instanceA = infra.CreateClient();

    [Fact]
    public async Task ParallelPayments_OnTwoInstances_NeverTakeMoreThanTheDue_AndLeaveNoReceiptGaps()
    {
        await using var second = infra.CreateFactory();
        var instanceB = second.CreateClient();
        var branch = await _instanceA.CreateBranch();
        var student = await _instanceA.Admit(branch.Id, await _instanceA.CreateProgram(25000));

        var responses = await Task.WhenAll(Enumerable.Range(0, 40)
            .Select(i => (i % 2 == 0 ? _instanceA : instanceB).Pay(student.Id, branch.Id, 1000)));

        responses.Count(r => r.StatusCode == HttpStatusCode.Created).Should().Be(25);
        responses.Count(r => (int)r.StatusCode == 422).Should().Be(15);
        var details = await _instanceA.GetStudent(student.Id);
        details.TotalPaid.Should().Be(25000);
        details.Due.Should().Be(0);
        details.Payments.Select(p => p.Sequence()).Order().Should().Equal(Enumerable.Range(1, 25));
    }

    [Fact]
    public async Task ParallelPayments_ForManyStudents_KeepOneBranchsReceiptsGapless()
    {
        await using var second = infra.CreateFactory();
        var instanceB = second.CreateClient();
        var branch = await _instanceA.CreateBranch();
        var program = await _instanceA.CreateProgram(5000);
        var students = new List<StudentDetailsDto>();
        for (var i = 0; i < 3; i++)
        {
            students.Add(await _instanceA.Admit(branch.Id, program));
        }

        // 8 attempts of 1000 per student: 5 fit in the due, 3 must fail with 422 — and must not burn numbers.
        var responses = await Task.WhenAll(students
            .SelectMany(s => Enumerable.Range(0, 8).Select(i => (s.Id, i)))
            .Select(x => (x.i % 2 == 0 ? _instanceA : instanceB).Pay(x.Id, branch.Id, 1000)));

        responses.Count(r => r.StatusCode == HttpStatusCode.Created).Should().Be(15);
        responses.Count(r => (int)r.StatusCode == 422).Should().Be(9);
        var sequences = new List<int>();
        foreach (var student in students)
        {
            sequences.AddRange((await _instanceA.GetStudent(student.Id)).Payments.Select(p => p.Sequence()));
        }

        sequences.Order().Should().Equal(Enumerable.Range(1, 15));
    }

    [Fact]
    public async Task ParallelReversals_OfOnePayment_SucceedExactlyOnce()
    {
        await using var second = infra.CreateFactory();
        var instanceB = second.CreateClient();
        var branch = await _instanceA.CreateBranch();
        var student = await _instanceA.Admit(branch.Id, await _instanceA.CreateProgram(10000));
        var payment = await _instanceA.PayOk(student.Id, branch.Id, 4000);

        var responses = await Task.WhenAll(Enumerable.Range(0, 10)
            .Select(i => (i % 2 == 0 ? _instanceA : instanceB).Reverse(payment.Id, $"Attempt {i}")));

        responses.Count(r => r.StatusCode == HttpStatusCode.Created).Should().Be(1);
        responses.Count(r => r.StatusCode == HttpStatusCode.Conflict).Should().Be(9);
        (await _instanceA.GetStudent(student.Id)).Due.Should().Be(10000);
    }

    [Fact]
    public async Task ParallelPaymentAndReversal_OnOneStudent_KeepTheBooksConsistent()
    {
        await using var second = infra.CreateFactory();
        var instanceB = second.CreateClient();
        var branch = await _instanceA.CreateBranch();
        var student = await _instanceA.Admit(branch.Id, await _instanceA.CreateProgram(10000));
        var paid = await _instanceA.PayOk(student.Id, branch.Id, 10000);

        await Task.WhenAll(
            _instanceA.Reverse(paid.Id, "Wrong student"),
            instanceB.Pay(student.Id, branch.Id, 10000),
            _instanceA.Pay(student.Id, branch.Id, 5000));

        var details = await _instanceA.GetStudent(student.Id);
        var active = details.Payments.Where(p => p.Reversal is null).Sum(p => p.Amount);
        details.TotalPaid.Should().Be(active);
        details.TotalPaid.Should().BeLessThanOrEqualTo(details.TotalPayable);
        details.Due.Should().Be(details.TotalPayable - active);
    }

    [Fact]
    public async Task ParallelRequests_WithOneIdempotencyKey_CreateOnePayment()
    {
        await using var second = infra.CreateFactory();
        var instanceB = second.CreateClient();
        var branch = await _instanceA.CreateBranch();
        var student = await _instanceA.Admit(branch.Id, await _instanceA.CreateProgram(10000));
        var key = Guid.NewGuid().ToString();

        var responses = await Task.WhenAll(Enumerable.Range(0, 10)
            .Select(i => (i % 2 == 0 ? _instanceA : instanceB).Pay(student.Id, branch.Id, 1000, idempotencyKey: key)));

        responses.Should().OnlyContain(r => r.StatusCode == HttpStatusCode.Created);
        var ids = new HashSet<long>();
        foreach (var response in responses)
        {
            ids.Add((await response.ReadAs<PaymentDto>(HttpStatusCode.Created)).Id);
        }

        ids.Should().ContainSingle();
        (await _instanceA.GetStudent(student.Id)).Payments.Should().ContainSingle();
    }
}
