using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Options;
using HttpJsonOptions = Microsoft.AspNetCore.Http.Json.JsonOptions;

namespace Ledger.Api.Infrastructure.Http;

/// <summary>
/// Writes JSON that is already serialized: a cached catalog list, or the stored first response of an
/// idempotent request, which is replayed byte for byte.
/// </summary>
public sealed class JsonTextResult(int statusCode, string json, string? location = null, bool replayed = false) : IResult
{
    public const string ReplayedHeader = "Idempotent-Replayed";

    public Task ExecuteAsync(HttpContext httpContext)
    {
        var response = httpContext.Response;
        response.StatusCode = statusCode;
        response.ContentType = "application/json; charset=utf-8";
        if (location is not null)
        {
            response.Headers.Location = location;
        }

        if (replayed)
        {
            response.Headers[ReplayedHeader] = "true";
        }

        return response.WriteAsync(json, Encoding.UTF8);
    }
}

/// <summary>Serializes exactly like the HTTP responses do (camelCase, UTC times ending in Z).</summary>
public sealed class ApiJson(IOptions<HttpJsonOptions> options)
{
    public JsonSerializerOptions Options => options.Value.SerializerOptions;

    public string Serialize<T>(T value) => JsonSerializer.Serialize(value, Options);

    public static void Configure(JsonSerializerOptions options)
    {
        options.NumberHandling = JsonNumberHandling.Strict; // "amount": "100" or 10.5 is an error, not a guess
        options.Converters.Add(new UtcDateTimeOffsetConverter());
    }
}

/// <summary>Writes every instant in UTC with a Z, for example 2026-12-12T04:30:00Z, whatever the server's time zone.</summary>
public sealed class UtcDateTimeOffsetConverter : JsonConverter<DateTimeOffset>
{
    public override DateTimeOffset Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        DateTimeOffset.TryParse(reader.GetString(), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var value)
            ? value.ToUniversalTime()
            : throw new JsonException("Expected an ISO 8601 date and time.");

    public override void Write(Utf8JsonWriter writer, DateTimeOffset value, JsonSerializerOptions options) =>
        writer.WriteStringValue(Format(value));

    public static string Format(DateTimeOffset value)
    {
        var utc = value.UtcDateTime;
        var text = utc.ToString("yyyy-MM-dd'T'HH:mm:ss", CultureInfo.InvariantCulture);
        var fraction = utc.Ticks % TimeSpan.TicksPerSecond;
        return fraction == 0
            ? text + "Z"
            : text + "." + fraction.ToString("D7", CultureInfo.InvariantCulture).TrimEnd('0') + "Z";
    }
}
