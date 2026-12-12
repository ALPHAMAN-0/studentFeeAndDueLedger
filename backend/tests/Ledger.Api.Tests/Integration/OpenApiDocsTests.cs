using System.Net;
using System.Text.Json.Nodes;
using Ledger.Api.Tests.Integration.Infrastructure;

namespace Ledger.Api.Tests.Integration;

/// <summary>
/// The OpenAPI document and the Swagger UI on top of it are how a tester learns and tries the API, so they are
/// tested like any other output: complete descriptions, working examples, and a server address that works
/// behind an HTTPS proxy.
/// </summary>
public sealed class OpenApiDocsTests(InfrastructureFixture infra)
{
    private static readonly string[] IdempotentOperations =
    [
        "POST /students",
        "POST /students/{studentId}/payments",
        "POST /payments/{paymentId}/reversal",
    ];

    private readonly HttpClient _client = infra.CreateClient();

    [Fact]
    public async Task SwaggerUi_IsServed_AndLoadsTheApisOpenApiDocument()
    {
        var page = await _client.GetAsync("/swagger/index.html");

        page.StatusCode.Should().Be(HttpStatusCode.OK);
        page.Content.Headers.ContentType!.MediaType.Should().Be("text/html");
        var html = await page.Content.ReadAsStringAsync();
        html.Should().Contain("swagger-ui");

        var script = await _client.GetAsync("/swagger/index.js");
        var config = html + (script.IsSuccessStatusCode ? await script.Content.ReadAsStringAsync() : "");
        config.Should().Contain("/openapi/v1.json");
    }

    [Fact]
    public async Task TheRoot_OpensSwagger()
    {
        var response = await _client.GetAsync("/");

        var landedOn = response.RequestMessage!.RequestUri!.AbsolutePath;
        var location = response.Headers.Location?.ToString() ?? "";
        (landedOn.StartsWith("/swagger", StringComparison.Ordinal) || location.StartsWith("/swagger", StringComparison.Ordinal))
            .Should().BeTrue($"/ should open Swagger, but landed on {landedOn} {location}");
    }

    [Fact]
    public async Task TheDocument_ExplainsTheApi_AndHowToTryIt()
    {
        var info = (await Document())["info"]!;

        info["title"]!.GetValue<string>().Should().Be("Student Fee & Due Ledger API");
        var description = info["description"]!.GetValue<string>();
        description.Should().Contain("Idempotency-Key").And.Contain("Bangladesh").And.Contain("taka")
            .And.Contain("POST /branches").And.Contain("code").And.Contain("errors");
    }

    [Fact]
    public async Task TheServerAddress_IsRelative_SoTryItOutWorksBehindAnHttpsProxy()
    {
        // Render ends HTTPS before the app, so an absolute address built from the request would be http://...
        // and the browser would block every "Try it out" call from the https page.
        var servers = (await Document())["servers"]?.AsArray() ?? [];

        servers.Select(s => s!["url"]!.GetValue<string>()).Should().AllSatisfy(url => url.Should().StartWith("/"));
    }

    [Fact]
    public async Task EveryOperation_HasAUniqueId_ASummary_ADescription_AndATag()
    {
        var operations = Operations(await Document()).ToList();

        operations.Should().HaveCount(16);
        foreach (var (key, op) in operations)
        {
            (op["operationId"]?.GetValue<string>()).Should().NotBeNullOrWhiteSpace($"{key} needs an operationId");
            (op["summary"]?.GetValue<string>()).Should().NotBeNullOrWhiteSpace($"{key} needs a summary");
            (op["description"]?.GetValue<string>()).Should().NotBeNullOrWhiteSpace($"{key} needs a description");
            op["tags"]!.AsArray().Should().NotBeEmpty($"{key} needs a tag");
        }
        operations.Select(o => o.Op["operationId"]!.GetValue<string>()).Should().OnlyHaveUniqueItems();
    }

    [Fact]
    public async Task EveryParameter_HasADescription()
    {
        foreach (var (key, op) in Operations(await Document()))
        {
            foreach (var parameter in op["parameters"]?.AsArray() ?? [])
            {
                (parameter!["description"]?.GetValue<string>()).Should()
                    .NotBeNullOrWhiteSpace($"{key} parameter {parameter["name"]} needs a description");
            }
        }
    }

    [Fact]
    public async Task IdempotentOperations_DocumentTheKeyHeader_AndTheReplayHeader()
    {
        var operations = Operations(await Document()).ToDictionary(o => o.Key, o => o.Op);

        foreach (var key in IdempotentOperations)
        {
            var header = operations[key]["parameters"]!.AsArray()
                .Single(p => p!["in"]!.GetValue<string>() == "header" && p["name"]!.GetValue<string>() == "Idempotency-Key")!;
            header["description"]!.GetValue<string>().Should().Contain("same key");
            header["example"].Should().NotBeNull($"{key} should show an example key");

            var created = operations[key]["responses"]!["201"]!;
            (created["headers"]?["Idempotent-Replayed"]?["description"]?.GetValue<string>())
                .Should().NotBeNullOrWhiteSpace($"{key} should document the Idempotent-Replayed header");
        }
    }

    [Fact]
    public async Task EveryRequestBody_HasAnExample_AndEveryRequestFieldADescription()
    {
        var document = await Document();
        var schemas = document["components"]!["schemas"]!;

        foreach (var (key, op) in Operations(document).Where(o => o.Op["requestBody"] is not null))
        {
            var json = op["requestBody"]!["content"]!["application/json"]!;
            json["example"].Should().NotBeNull($"{key} needs an example body for Try it out");

            var schemaName = json["schema"]!["$ref"]!.GetValue<string>().Split('/')[^1];
            foreach (var (name, property) in schemas[schemaName]!["properties"]!.AsObject())
            {
                (property!["description"]?.GetValue<string>()).Should()
                    .NotBeNullOrWhiteSpace($"{schemaName}.{name} needs a description");
            }
        }
    }

    [Fact]
    public async Task ErrorResponses_DescribeTheCodeAndErrorsFields()
    {
        var problem = (await Document())["components"]!["schemas"]!["ProblemDetails"]!["properties"]!;

        (problem["code"]?["description"]?.GetValue<string>()).Should().NotBeNullOrWhiteSpace();
        (problem["errors"]?["description"]?.GetValue<string>()).Should().NotBeNullOrWhiteSpace();
    }

    [Fact]
    public async Task TheExamples_AreAcceptedByTheApi_InTheDocumentedOrder()
    {
        // The database is shared with other tests, so ids and unique names are swapped for real ones; every
        // other field is sent exactly as the example shows it.
        var examples = Operations(await Document())
            .Where(o => o.Op["requestBody"] is not null)
            .ToDictionary(o => o.Key, o => o.Op["requestBody"]!["content"]!["application/json"]!["example"]!.DeepClone().AsObject());

        var branchBody = examples["POST /branches"];
        branchBody["name"] = TestApi.Unique("Example branch");
        var branch = await (await _client.PostRaw("/branches", branchBody.ToJsonString())).ReadAs<BranchDto>(HttpStatusCode.Created);

        var programBody = examples["POST /programs"];
        programBody["name"] = TestApi.Unique("Example program");
        var program = await (await _client.PostRaw("/programs", programBody.ToJsonString())).ReadAs<ProgramDto>(HttpStatusCode.Created);

        var feeBody = examples["PATCH /courses/{courseId}"];
        await (await _client.PatchRaw($"/courses/{program.Courses[0].Id}", feeBody.ToJsonString())).ReadAs<CourseDto>(HttpStatusCode.OK);

        var admitBody = examples["POST /students"];
        admitBody["branchId"] = branch.Id;
        admitBody["programId"] = program.Id;
        admitBody["courseIds"] = new JsonArray(program.Courses.Select(c => (JsonNode)c.Id).ToArray());
        var student = await (await _client.PostRaw("/students", admitBody.ToJsonString())).ReadAs<StudentDetailsDto>(HttpStatusCode.Created);

        var payBody = examples["POST /students/{studentId}/payments"];
        payBody["branchId"] = branch.Id;
        var payment = await (await _client.PostRaw($"/students/{student.Id}/payments", payBody.ToJsonString())).ReadAs<PaymentDto>(HttpStatusCode.Created);

        var reverseBody = examples["POST /payments/{paymentId}/reversal"];
        reverseBody["branchId"] = branch.Id;
        await (await _client.PostRaw($"/payments/{payment.Id}/reversal", reverseBody.ToJsonString())).ReadAs<ReversalDto>(HttpStatusCode.Created);
    }

    private async Task<JsonNode> Document()
    {
        var response = await _client.GetAsync("/openapi/v1.json");
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        return JsonNode.Parse(await response.Content.ReadAsStringAsync())!;
    }

    private static IEnumerable<(string Key, JsonObject Op)> Operations(JsonNode document) =>
        document["paths"]!.AsObject().SelectMany(path => path.Value!.AsObject()
            .Select(method => ($"{method.Key.ToUpperInvariant()} {path.Key}", method.Value!.AsObject())));
}
