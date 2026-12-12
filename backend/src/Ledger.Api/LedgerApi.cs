using Ledger.Api.Data;
using Ledger.Api.Features;
using Ledger.Api.Infrastructure;
using Ledger.Api.Infrastructure.Caching;
using Ledger.Api.Infrastructure.Http;
using Scalar.AspNetCore;

namespace Ledger.Api;

/// <summary>The composition root: services, middleware and endpoints.</summary>
public static class LedgerApi
{
    private const string UiCorsPolicy = "ui";

    public static WebApplicationBuilder AddLedgerApi(this WebApplicationBuilder builder)
    {
        // Hosts such as Render say which port to listen on through PORT.
        if (Environment.GetEnvironmentVariable("PORT") is { Length: > 0 } port)
        {
            builder.WebHost.UseUrls($"http://0.0.0.0:{port}");
        }

        // Every request body here is a small JSON object; refuse anything larger than 64 KB.
        builder.WebHost.ConfigureKestrel(kestrel => kestrel.Limits.MaxRequestBodySize = 64 * 1024);

        var config = builder.Configuration;
        var postgres = LedgerSettings.PostgresConnectionString(config);
        var redis = LedgerSettings.RedisConfiguration(config);
        var services = builder.Services;

        services.AddDbContext<LedgerDbContext>(options => LedgerDbContext.Configure(options, postgres));
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton(sp => new RedisConnection(redis, sp.GetRequiredService<ILogger<RedisConnection>>()));
        services.AddSingleton<CatalogCache>();
        services.AddSingleton<ApiJson>();
        services.AddScoped<IdempotencyGuard>();
        services.AddHostedService<IdempotencyPurgeService>();

        services.ConfigureHttpJsonOptions(options => ApiJson.Configure(options.SerializerOptions));
        services.Configure<RouteHandlerOptions>(options => options.ThrowOnBadRequest = true); // handled by ApiExceptionHandler
        services.AddProblemDetails();
        services.AddExceptionHandler<ApiExceptionHandler>();
        services.AddLedgerOpenApi();
        services.AddCors(options => options.AddPolicy(UiCorsPolicy, policy => policy
            .WithOrigins(LedgerSettings.AllowedOrigins(config))
            .WithMethods("GET", "POST", "PATCH")
            .WithHeaders("Accept", "Content-Type", IdempotencyGuard.HeaderName)
            .WithExposedHeaders("Location", JsonTextResult.ReplayedHeader)));

        return builder;
    }

    public static WebApplication UseLedgerApi(this WebApplication app)
    {
        app.Use((context, next) =>
        {
            // Set when the response starts, so error responses written by the exception handler get them too.
            context.Response.OnStarting(() =>
            {
                context.Response.Headers.XContentTypeOptions = "nosniff";
                context.Response.Headers["Referrer-Policy"] = "no-referrer";
                return Task.CompletedTask;
            });
            return next(context);
        });
        app.UseExceptionHandler();
        app.UseStatusCodePages();
        app.UseCors(UiCorsPolicy);

        app.UseLedgerSwaggerUi(); // /swagger: try every endpoint from the browser
        app.MapOpenApi();          // /openapi/v1.json
        app.MapScalarApiReference(options => options.WithTitle(OpenApiDocs.Title)); // /scalar: the same document, another reader
        app.MapGet("/", () => Results.Redirect("/swagger")).ExcludeFromDescription();

        app.MapCatalogEndpoints();
        app.MapStudentEndpoints();
        app.MapPaymentEndpoints();
        app.MapReportEndpoints();
        return app;
    }
}
