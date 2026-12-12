using System.Text.Json;
using System.Text.Json.Nodes;
using Ledger.Api.Contracts;
using Ledger.Api.Features;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace Ledger.Api.Infrastructure.Http;

/// <summary>An example request body, shown and sent by "Try it out" in Swagger UI and Scalar.</summary>
public sealed record RequestExample(string Json);

/// <summary>
/// The OpenAPI document (/openapi/v1.json) and Swagger UI (/swagger). The document is written so a tester can
/// use the API from it alone: how to try it, the rules that matter, a description for every parameter and
/// field, an example body for every request, and what each error response means.
/// </summary>
public static class OpenApiDocs
{
    public const string Title = "Student Fee & Due Ledger API";
    public const string DocumentPath = "/openapi/v1.json";

    private const string Description = """
        A fee and due ledger for a training institute with several branches. Cashiers admit students into a
        program's courses, take payments at any branch, reverse wrong payments, and read each branch's daily
        collection and due report.

        ## Try it in this order
        1. `POST /branches`: create a branch. Its 3-digit code starts every receipt number it issues.
        2. `POST /programs`: create a program with its courses and fees.
        3. `POST /students`: admit a student, using the branch and program ids (and course ids) from steps 1 and 2.
        4. `POST /students/{studentId}/payments`: take a payment. It cannot be more than the student's due.
        5. `POST /payments/{paymentId}/reversal`: reverse it, once, with a reason.
        6. `GET /branches/{branchId}/collections` for the day's collection, `GET /branches/{branchId}/dues` for the due report.

        Each request below has a working example body; change the ids to the ones you created.

        ## Rules worth knowing
        - **Money** is whole taka (integers). A discount is the total fee × percent ÷ 100, rounded half up
          (87.5 → 88, 86.5 → 87), and split across the courses so the parts add up exactly.
        - **Time**: responses give instants in UTC (ending in `Z`). A `receivedAt` sent without an offset is
          Bangladesh time (UTC+06:00), and a report `date` is a Bangladesh calendar day.
        - **Idempotency-Key**: admissions, payments and reversals accept this header. Send one key per
          submission: sending the same key with the same body again returns the first response, marked
          `Idempotent-Replayed: true`, instead of saving twice. Keys are kept for 24 hours.
        - **Errors** are `application/problem+json` with a stable `code` (for example `amount_exceeds_due`) and,
          for invalid input, `errors`: each field name with its messages.
        - Payments and reversals are never changed or deleted; a mistake is corrected with a reversal.
        - There is no sign-in: each request names the branch it is made at.
        """;

    private static readonly Dictionary<string, string> Tags = new()
    {
        ["Branches"] = "The institute's branches. Each gets a 3-digit code (101 to 999) that starts its receipt numbers.",
        ["Programs"] = "Programs and their courses, with the current fee of each course.",
        ["Students"] = "Admissions and students' accounts: what each owes, has paid and still owes.",
        ["Payments"] = "Taking payments, with gapless per-branch receipt numbers, and reversing them.",
        ["Reports"] = "A branch's daily collection and its due report.",
        ["Health"] = "Whether the database and Redis answer.",
    };

    private static readonly Dictionary<string, string> Parameters = new()
    {
        ["branchId"] = "Branch id, from `POST /branches` or `GET /branches`.",
        ["programId"] = "Program id, from `POST /programs` or `GET /programs`.",
        ["courseId"] = "Course id, from the `courses` of a program.",
        ["studentId"] = "Student id, from `POST /students` or `GET /students`.",
        ["paymentId"] = "Payment id, from the payment's response or the student's account.",
        ["search"] = "Optional. Part of the student's name (case ignored) or of the mobile number.",
        ["limit"] = $"Optional. How many students to return, 1 to {StudentEndpoints.MaxListLimit}. Default {StudentEndpoints.DefaultListLimit}.",
        ["date"] = "Optional. A Bangladesh calendar day, YYYY-MM-DD, from 2000-01-01 to 2100-12-31. Default: today in Bangladesh.",
        [IdempotencyGuard.HeaderName] =
            $"Optional, 1 to {IdempotencyGuard.MaxKeyLength} characters: make one (a UUID is good) per submission. Sending the " +
            "same key with the same body again returns the first response instead of saving twice. The same key with a " +
            "different body is refused (422 `idempotency_key_reused`); while the first request is still running, the " +
            "answer is 409 `request_in_progress`. Keys are kept for 24 hours.",
    };

    private static readonly Dictionary<string, string> ErrorResponses = new()
    {
        ["400"] = "The input is invalid. `errors` lists each bad field with its messages, for example `amount`.",
        ["404"] = "Nothing has the id in the path.",
        ["409"] = "Conflicts with what is already saved; `code` says how (a duplicate name, a payment already reversed, or the same Idempotency-Key still being processed).",
        ["422"] = "Valid input the ledger cannot accept; `code` says why (for example `amount_exceeds_due`, or `idempotency_key_reused`).",
    };

    /// <summary>Response fields that mean the same in every response, so they are described once.</summary>
    private static readonly Dictionary<string, string> Fields = new()
    {
        ["receiptNo"] = "10 digits: the branch code, then the branch's 7-digit sequence. Gapless per branch and never reused.",
        ["amount"] = "Whole taka.",
        ["fee"] = "Fee in whole taka. On a student's course: the fee at admission, which later fee changes do not touch.",
        ["discount"] = "Discount in whole taka.",
        ["payable"] = "Fee minus discount, in whole taka.",
        ["discountPercent"] = "The discount percentage given at admission.",
        ["totalFee"] = "Sum of the course fees, in whole taka.",
        ["totalDiscount"] = "Sum of the course discounts, in whole taka.",
        ["totalPayable"] = "What has to be paid in total, in whole taka.",
        ["totalPaid"] = "Paid so far, not counting reversed payments, in whole taka.",
        ["due"] = "Still to pay: totalPayable minus totalPaid, in whole taka.",
        ["totalDue"] = "Still to pay, in whole taka.",
        ["receivedAt"] = "When the money was received (UTC).",
        ["recordedAt"] = "When the payment was entered (UTC).",
        ["reversedAt"] = "When the payment was reversed (UTC).",
        ["admittedAt"] = "When the student was admitted (UTC).",
        ["paymentReceivedAt"] = "When the reversed payment's money was received (UTC).",
        ["mobile"] = "Bangladesh mobile number, saved as 11 digits starting with 01.",
        ["reason"] = "Why the payment was reversed.",
        ["date"] = "The Bangladesh calendar day of the report, YYYY-MM-DD.",
        ["timeZone"] = "Always Asia/Dhaka: the report day is a Bangladesh day.",
        ["paymentCount"] = "Number of payments received that day.",
        ["totalCollected"] = "Sum of those payments, in whole taka.",
        ["reversalCount"] = "Number of reversals made that day.",
        ["totalReversed"] = "Sum of the reversed payments, in whole taka.",
        ["netCollection"] = "totalCollected minus totalReversed, in whole taka.",
        ["studentCount"] = "Number of students.",
    };

    public static RouteHandlerBuilder WithRequestExample(this RouteHandlerBuilder builder, object example) =>
        builder.WithMetadata(new RequestExample(JsonSerializer.Serialize(example)));

    public static IServiceCollection AddLedgerOpenApi(this IServiceCollection services) =>
        services.AddOpenApi(options =>
        {
            options.AddDocumentTransformer((document, _, _) =>
            {
                DescribeDocument(document);
                return Task.CompletedTask;
            });
            options.AddOperationTransformer((operation, context, _) =>
            {
                DescribeOperation(operation, context);
                return Task.CompletedTask;
            });
            options.AddSchemaTransformer((schema, context, _) =>
            {
                DescribeSchema(schema, context.JsonTypeInfo.Type);
                return Task.CompletedTask;
            });
        });

    public static WebApplication UseLedgerSwaggerUi(this WebApplication app)
    {
        app.UseSwaggerUI(options =>
        {
            options.SwaggerEndpoint(DocumentPath, $"{Title} v1");
            options.RoutePrefix = "swagger";
            options.DocumentTitle = Title;
            options.DisplayOperationId();
            options.DisplayRequestDuration();
            options.EnableTryItOutByDefault();
            options.ShowExtensions();
        });
        return app;
    }

    private static void DescribeDocument(OpenApiDocument document)
    {
        document.Info = new OpenApiInfo { Title = Title, Version = "v1", Description = Description };

        // Relative, so "Try it out" calls the address the page came from. Behind Render's HTTPS proxy the app sees
        // http://, and an absolute http:// address would be blocked by the browser on the https page.
        document.Servers = [new OpenApiServer { Url = "/", Description = "This server" }];

        document.Tags = new HashSet<OpenApiTag>(Tags.Select(t => new OpenApiTag { Name = t.Key, Description = t.Value }));
    }

    private static void DescribeOperation(OpenApiOperation operation, OpenApiOperationTransformerContext context)
    {
        if (context.Description.ActionDescriptor.EndpointMetadata.OfType<RequestExample>().LastOrDefault() is { } example
            && operation.RequestBody?.Content is { } content)
        {
            foreach (var media in content.Values.OfType<OpenApiMediaType>())
            {
                media.Example = JsonNode.Parse(example.Json);
            }
        }

        var idempotent = false;
        foreach (var parameter in (operation.Parameters ?? []).OfType<OpenApiParameter>())
        {
            if (parameter.Name is { } name && Parameters.TryGetValue(name, out var description))
            {
                parameter.Description = description;
            }

            if (parameter.Name == IdempotencyGuard.HeaderName)
            {
                idempotent = true;
                parameter.Example = JsonValue.Create("3f2c1a9e-7b4d-4e8a-9c61-2d5f0b8e4a17");
                if (parameter.Schema is OpenApiSchema schema)
                {
                    schema.MinLength = 1;
                    schema.MaxLength = IdempotencyGuard.MaxKeyLength;
                }
            }
        }

        foreach (var (status, response) in operation.Responses ?? [])
        {
            if (response is not OpenApiResponse concrete)
            {
                continue;
            }

            if (ErrorResponses.TryGetValue(status, out var description))
            {
                concrete.Description = description;
            }

            if (idempotent && status == "201")
            {
                concrete.Headers ??= new Dictionary<string, IOpenApiHeader>();
                concrete.Headers[JsonTextResult.ReplayedHeader] = new OpenApiHeader
                {
                    Description = "`true` when this is the saved response of an earlier request with the same Idempotency-Key: nothing new was saved.",
                    Schema = new OpenApiSchema { Type = JsonSchemaType.String },
                };
            }
        }
    }

    private static void DescribeSchema(OpenApiSchema schema, Type type)
    {
        if (type == typeof(ProblemDetails))
        {
            schema.Description = "An error (RFC 9457 problem details). `detail` is a message a cashier can read.";
            schema.Properties ??= new Dictionary<string, IOpenApiSchema>();
            schema.Properties["code"] = new OpenApiSchema
            {
                Type = JsonSchemaType.String,
                Description = "A stable error code for programs, for example `validation_failed`, `amount_exceeds_due` or `payment_already_reversed`.",
            };
            schema.Properties["errors"] = new OpenApiSchema
            {
                Type = JsonSchemaType.Object,
                Description = "For invalid input: each field name (for example `amount` or `courses[1].fee`) with its messages.",
                AdditionalProperties = new OpenApiSchema
                {
                    Type = JsonSchemaType.Array,
                    Items = new OpenApiSchema { Type = JsonSchemaType.String },
                },
            };
            return;
        }

        if (type == typeof(BranchDto) && schema.Properties?.TryGetValue("code", out var code) == true && code is OpenApiSchema codeSchema)
        {
            codeSchema.Description = "3-digit branch code, 101 to 999. Every receipt number of the branch starts with it.";
        }

        if (type == typeof(HealthDto))
        {
            schema.Description = "`ok` or `unavailable` for each part. Without the database the API cannot work (503); without Redis it still works, a little slower.";
        }

        foreach (var (name, property) in schema.Properties ?? new Dictionary<string, IOpenApiSchema>())
        {
            // Only plain values: an object schema is shared by every property that uses its type, so a description
            // set on it here would show up in the wrong places.
            if (property is OpenApiSchema value && string.IsNullOrEmpty(value.Description)
                && (value.Type & JsonSchemaType.Object) == 0 && Fields.TryGetValue(name, out var description))
            {
                value.Description = description;
            }
        }
    }
}
