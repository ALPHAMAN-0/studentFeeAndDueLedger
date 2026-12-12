using System.Globalization;
using Microsoft.AspNetCore.Mvc;

namespace Ledger.Api.Infrastructure.Http;

/// <summary>
/// Every error is an RFC 7807 problem (application/problem+json) with a stable <c>code</c> for the UI and a
/// <c>detail</c> written for the person using the app. Input errors also carry <c>errors</c>: field → messages.
/// </summary>
public static class ApiProblems
{
    public static IResult Validation(ErrorBag errors) =>
        Create(StatusCodes.Status400BadRequest, "Some fields are missing or invalid", errors.Summary(), "validation_failed", errors.ToDictionary());

    public static IResult InvalidJson(string? field)
    {
        const string detail = "The request is not valid JSON, or a value has the wrong type. Amounts are whole taka, for example 1500.";
        var errors = field is null ? null : new Dictionary<string, string[]> { [field] = ["This value has the wrong type."] };
        return Create(StatusCodes.Status400BadRequest, "The request body could not be read", detail, "invalid_json", errors);
    }

    public static IResult NotFound(string detail) =>
        Create(StatusCodes.Status404NotFound, "Not found", detail, "not_found");

    public static IResult Conflict(string code, string title, string detail) =>
        Create(StatusCodes.Status409Conflict, title, detail, code);

    public static IResult Unprocessable(string code, string title, string detail, IDictionary<string, string[]>? errors = null) =>
        Create(StatusCodes.Status422UnprocessableEntity, title, detail, code, errors);

    public static IResult Create(int status, string title, string detail, string code, IDictionary<string, string[]>? errors = null)
    {
        var problem = new ProblemDetails
        {
            Type = $"https://httpstatuses.io/{status.ToString(CultureInfo.InvariantCulture)}",
            Title = title,
            Status = status,
            Detail = detail,
        };
        problem.Extensions["code"] = code;
        if (errors is { Count: > 0 })
        {
            problem.Extensions["errors"] = errors;
        }

        return TypedResults.Problem(problem);
    }
}

/// <summary>Collects input errors per field, in the order they were found.</summary>
public sealed class ErrorBag
{
    private readonly Dictionary<string, List<string>> _errors = new(StringComparer.Ordinal);

    public bool Any => _errors.Count > 0;

    public bool Has(string field) => _errors.ContainsKey(field);

    public void Add(string field, string message)
    {
        if (!_errors.TryGetValue(field, out var messages))
        {
            _errors[field] = messages = [];
        }

        messages.Add(message);
    }

    public Dictionary<string, string[]> ToDictionary() =>
        _errors.ToDictionary(e => e.Key, e => e.Value.ToArray(), StringComparer.Ordinal);

    public string Summary() => string.Join(" ", _errors.Values.SelectMany(m => m).Distinct());
}
