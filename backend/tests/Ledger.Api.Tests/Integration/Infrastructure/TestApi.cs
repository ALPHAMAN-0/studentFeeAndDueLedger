using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;

namespace Ledger.Api.Tests.Integration.Infrastructure;

// JSON shapes from docs/api.md. The tests read responses into these records on purpose, so the tests
// check the published contract rather than the API's internal types.
public sealed record BranchDto(int Id, string Name, string Code);

public sealed record CourseDto(int Id, int ProgramId, string Name, long Fee);

public sealed record ProgramDto(int Id, string Name, List<CourseDto> Courses);

public sealed record ProgramRefDto(int Id, string Name);

public sealed record StudentCourseDto(int CourseId, string Name, long Fee, long Discount, long Payable);

public sealed record ReversalDto(
    long Id, long PaymentId, string Reason, DateTimeOffset ReversedAt, BranchDto Branch, BranchDto? PerformedAtBranch);

public sealed record PaymentDto(
    long Id, int StudentId, string ReceiptNo, long Amount, DateTimeOffset ReceivedAt, DateTimeOffset RecordedAt,
    BranchDto Branch, ReversalDto? Reversal);

public sealed record StudentSummaryDto(
    int Id, string Name, string Mobile, BranchDto Branch, ProgramRefDto Program, decimal DiscountPercent,
    long TotalPayable, long TotalPaid, long Due, DateTimeOffset AdmittedAt);

public sealed record StudentDetailsDto(
    int Id, string Name, string Mobile, BranchDto Branch, ProgramRefDto Program, decimal DiscountPercent,
    long TotalPayable, long TotalPaid, long Due, DateTimeOffset AdmittedAt,
    List<StudentCourseDto> Courses, long TotalFee, long TotalDiscount, List<PaymentDto> Payments);

public sealed record CollectionPaymentDto(
    long PaymentId, string ReceiptNo, int StudentId, string StudentName, long Amount, DateTimeOffset ReceivedAt);

public sealed record CollectionReversalDto(
    long ReversalId, long PaymentId, string ReceiptNo, int StudentId, string StudentName, long Amount, string Reason,
    DateTimeOffset ReversedAt, DateTimeOffset PaymentReceivedAt);

public sealed record CollectionReportDto(
    BranchDto Branch, string Date, string TimeZone, List<CollectionPaymentDto> Payments,
    List<CollectionReversalDto> Reversals, int PaymentCount, long TotalCollected, int ReversalCount,
    long TotalReversed, long NetCollection);

public sealed record ProgramDueDto(
    int ProgramId, string ProgramName, int StudentCount, long TotalPayable, long TotalPaid, long TotalDue);

public sealed record DueReportDto(
    BranchDto Branch, List<ProgramDueDto> Programs, int StudentCount, long TotalPayable, long TotalPaid, long TotalDue);

public sealed record HealthDto(string Status, string Database, string Redis);

public sealed record ProblemDto(string? Title, int Status, string? Detail, string? Code, Dictionary<string, string[]>? Errors);

public static class TestApi
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static string Unique(string prefix) => $"{prefix} {Guid.NewGuid():N}";

    public static string UniqueMobile() => $"017{Random.Shared.Next(0, 100_000_000):D8}";

    public static int Sequence(this PaymentDto payment) => int.Parse(payment.ReceiptNo[3..]);

    public static async Task<T> ReadAs<T>(this HttpResponseMessage response, HttpStatusCode expected)
    {
        var body = await response.Content.ReadAsStringAsync();
        response.StatusCode.Should().Be(expected, "the response body was: {0}", body);
        return JsonSerializer.Deserialize<T>(body, Json)!;
    }

    public static async Task<ProblemDto> ReadProblem(this HttpResponseMessage response, HttpStatusCode expected)
    {
        var problem = await response.ReadAs<ProblemDto>(expected);
        response.Content.Headers.ContentType?.MediaType.Should().Be("application/problem+json");
        problem.Detail.Should().NotBeNullOrWhiteSpace("every error carries a message for the user");
        return problem;
    }

    public static Task<HttpResponseMessage> PostJson(this HttpClient client, string url, object body, string? idempotencyKey = null) =>
        client.Send(HttpMethod.Post, url, JsonContent.Create(body, options: Json), idempotencyKey);

    public static Task<HttpResponseMessage> PostRaw(this HttpClient client, string url, string json) =>
        client.Send(HttpMethod.Post, url, new StringContent(json, Encoding.UTF8, "application/json"), null);

    public static Task<HttpResponseMessage> PatchRaw(this HttpClient client, string url, string json) =>
        client.Send(HttpMethod.Patch, url, new StringContent(json, Encoding.UTF8, "application/json"), null);

    public static async Task<BranchDto> CreateBranch(this HttpClient client, string? name = null) =>
        await (await client.PostJson("/branches", new { name = name ?? Unique("Branch") }))
            .ReadAs<BranchDto>(HttpStatusCode.Created);

    public static async Task<ProgramDto> CreateProgram(this HttpClient client, params long[] fees) =>
        await (await client.PostJson("/programs", new
            {
                name = Unique("Program"),
                courses = fees.Select((fee, i) => new { name = $"Course {i + 1}", fee }).ToArray(),
            }))
            .ReadAs<ProgramDto>(HttpStatusCode.Created);

    public static async Task<StudentDetailsDto> Admit(
        this HttpClient client,
        int branchId,
        ProgramDto program,
        decimal discountPercent = 0,
        string? name = null,
        string? mobile = null,
        IEnumerable<int>? courseIds = null) =>
        await (await client.PostJson("/students", new
            {
                name = name ?? Unique("Student"),
                mobile = mobile ?? UniqueMobile(),
                branchId,
                programId = program.Id,
                courseIds = (courseIds ?? program.Courses.Select(c => c.Id)).ToArray(),
                discountPercent,
            }))
            .ReadAs<StudentDetailsDto>(HttpStatusCode.Created);

    public static Task<HttpResponseMessage> Pay(
        this HttpClient client, int studentId, int branchId, long amount, string? receivedAt = null, string? idempotencyKey = null)
    {
        var body = new Dictionary<string, object> { ["branchId"] = branchId, ["amount"] = amount };
        if (receivedAt is not null)
        {
            body["receivedAt"] = receivedAt;
        }

        return client.PostJson($"/students/{studentId}/payments", body, idempotencyKey);
    }

    public static async Task<PaymentDto> PayOk(
        this HttpClient client, int studentId, int branchId, long amount, string? receivedAt = null) =>
        await (await client.Pay(studentId, branchId, amount, receivedAt)).ReadAs<PaymentDto>(HttpStatusCode.Created);

    public static Task<HttpResponseMessage> Reverse(
        this HttpClient client, long paymentId, string reason = "Wrong amount entered", int? branchId = null, string? idempotencyKey = null) =>
        client.PostJson($"/payments/{paymentId}/reversal", new { reason, branchId }, idempotencyKey);

    public static async Task<ReversalDto> ReverseOk(this HttpClient client, long paymentId, string reason = "Wrong amount entered", int? branchId = null) =>
        await (await client.Reverse(paymentId, reason, branchId)).ReadAs<ReversalDto>(HttpStatusCode.Created);

    public static async Task<StudentDetailsDto> GetStudent(this HttpClient client, int studentId) =>
        await (await client.GetAsync($"/students/{studentId}")).ReadAs<StudentDetailsDto>(HttpStatusCode.OK);

    public static async Task<CollectionReportDto> GetCollections(this HttpClient client, int branchId, string date) =>
        await (await client.GetAsync($"/branches/{branchId}/collections?date={date}")).ReadAs<CollectionReportDto>(HttpStatusCode.OK);

    private static Task<HttpResponseMessage> Send(
        this HttpClient client, HttpMethod method, string url, HttpContent content, string? idempotencyKey)
    {
        var request = new HttpRequestMessage(method, url) { Content = content };
        if (idempotencyKey is not null)
        {
            request.Headers.Add("Idempotency-Key", idempotencyKey);
        }

        return client.SendAsync(request);
    }
}
