using System;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace SharedLibrary.OpenApi;

/// <summary>
/// WIRE.1 — central OpenAPI 3.1 registration.  Every service opts in by calling
/// <see cref="AddBharatOpenApi"/> on <c>builder.Services</c> and
/// <see cref="MapBharatOpenApi"/> after <c>app.Build()</c>.
///
/// The route is <c>/openapi/v1.json</c> (kept stable so <c>ApiGateway/SwaggerAggregator</c>
/// can fan-in without per-service config).  Document title defaults to
/// <see cref="IHostEnvironment.ApplicationName"/>; override via the optional <paramref name="title"/>.
///
/// Adoption is intentionally opt-in (not auto-wired into <c>Program.cs</c>) so each service
/// owner reviews their endpoint surface before it is published — the helper is registered
/// here once so the 14 owners do not each rediscover the package combo.
/// </summary>
public static class OpenApiExtensions
{
    public const string Route = "/openapi/v1.json";

    public static IServiceCollection AddBharatOpenApi(this IServiceCollection services, string? title = null)
    {
        // Microsoft.AspNetCore.OpenApi is part of the 10.0 framework reference (already on
        // SharedLibrary via `<FrameworkReference Include="Microsoft.AspNetCore.App" />`).
        services.AddOpenApi("v1", o =>
        {
            o.AddDocumentTransformer((doc, _, _) =>
            {
                doc.Info.Title   = title ?? doc.Info.Title;
                doc.Info.Version = "v1";
                doc.Info.Description ??=
                    "Bharat Content Pipeline V3 — public surface. " +
                    "Every request carries `X-Bharat-SchemaVersion` (WIRE.4) and " +
                    "`X-Bharat-CorrelationId` (WIRE.6).  Errors follow RFC 7807 + " +
                    "`BharatProblemDetails` (WIRE.5).";
                return System.Threading.Tasks.Task.CompletedTask;
            });
        });
        return services;
    }

    /// <summary>
    /// Maps <c>/openapi/v1.json</c>.  Call once per service after <c>app.Build()</c>.
    /// Safe in production (read-only schema export); never gate behind <c>IsDevelopment</c>.
    /// </summary>
    public static IEndpointRouteBuilder MapBharatOpenApi(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapOpenApi(Route);
        return endpoints;
    }
}
