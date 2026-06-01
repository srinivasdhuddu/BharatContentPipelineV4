using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace ApiGateway;

/// <summary>
/// SEC.7 — CORS policy locked to the configured Angular origins.  Reads
/// <c>BHARAT_CORS__ORIGINS</c> as a comma-separated list (defaults to the
/// dev-only <c>http://localhost:4200</c>).
/// </summary>
public static class BharatCors
{
    public const string PolicyName = "Dashboard";

    public static IServiceCollection AddBharatCors(this IServiceCollection services, IConfiguration config)
    {
        var origins = (config["BHARAT_CORS__ORIGINS"] ?? "http://localhost:4200,http://dashboard")
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        services.AddCors(o => o.AddPolicy(PolicyName, p => p
            .WithOrigins(origins)
            .AllowAnyHeader()
            .AllowAnyMethod()
            .AllowCredentials()                  // SEC.7 — required for SignalR auth-cookie
            .WithExposedHeaders(
                "X-Correlation-Id",
                "X-Bharat-User",
                "X-Bharat-Roles")));
        return services;
    }
}
