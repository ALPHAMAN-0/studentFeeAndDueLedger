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

        services.ConfigureHttpJsonOptions(options => ApiJson.Configure(options.SerializerOptions));
        services.Configure<RouteHandlerOptions>(options => options.ThrowOnBadRequest = true); // handled by ApiExceptionHandler
        services.AddProblemDetails();
        services.AddExceptionHandler<ApiExceptionHandler>();
        services.AddOpenApi();
        services.AddCors(options => options.AddPolicy(UiCorsPolicy, policy => policy
            .WithOrigins(LedgerSettings.AllowedOrigins(config))
            .AllowAnyHeader()
            .AllowAnyMethod()
            .WithExposedHeaders("Location", JsonTextResult.ReplayedHeader)));

        return builder;
    }

    public static WebApplication UseLedgerApi(this WebApplication app)
    {
        app.UseExceptionHandler();
        app.UseStatusCodePages();
        app.UseCors(UiCorsPolicy);

        app.MapOpenApi();
        app.MapScalarApiReference(options => options.WithTitle("Student Fee & Due Ledger API"));
        app.MapGet("/", () => Results.Redirect("/scalar")).ExcludeFromDescription();

        app.MapCatalogEndpoints();
        app.MapStudentEndpoints();
        app.MapPaymentEndpoints();
        app.MapReportEndpoints();
        return app;
    }
}
