using System.Text.Json;
using Microsoft.AspNetCore.Diagnostics;

namespace Ledger.Api.Infrastructure.Http;

/// <summary>
/// Turns a body that could not be read into a 400 problem, and anything unexpected into a 500 problem,
/// so the UI always gets a message it can show. Request handlers serialize their response before they
/// commit, so an exception here means the change was not saved.
/// </summary>
public sealed class ApiExceptionHandler(ILogger<ApiExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext http, Exception exception, CancellationToken cancellationToken)
    {
        var result = exception switch
        {
            BadHttpRequestException { InnerException: JsonException json } => ApiProblems.InvalidJson(FieldOf(json.Path)),
            BadHttpRequestException { StatusCode: StatusCodes.Status415UnsupportedMediaType } => ApiProblems.Create(
                StatusCodes.Status415UnsupportedMediaType,
                "Unsupported content type",
                "Send the request body as JSON, with the header Content-Type: application/json.",
                "unsupported_media_type"),
            BadHttpRequestException => ApiProblems.InvalidJson(field: null),
            _ => null,
        };

        if (result is null)
        {
            if (http.RequestAborted.IsCancellationRequested)
            {
                return true; // the client went away; nothing to answer
            }

            logger.LogError(exception, "Unhandled error in {Method} {Path}", http.Request.Method, http.Request.Path);
            result = ApiProblems.Create(
                StatusCodes.Status500InternalServerError,
                "Something went wrong",
                "The server could not complete this request. Please try again.",
                "internal_error");
        }

        await result.ExecuteAsync(http);
        return true;
    }

    /// <summary>"$.courses[1].fee" → "courses[1].fee"; the root ("$") has no field.</summary>
    private static string? FieldOf(string? jsonPath) =>
        jsonPath is null || jsonPath.Length <= 2 || !jsonPath.StartsWith("$.", StringComparison.Ordinal)
            ? null
            : jsonPath[2..];
}
